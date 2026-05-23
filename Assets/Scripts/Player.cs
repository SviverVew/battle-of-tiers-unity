using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Photon.Pun;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(SpriteRenderer))]
public class Player : MonoBehaviourPun
{
    [Header("Movement")]
    [SerializeField] float moveSpeed = 5f;
    [SerializeField] float jumpForce = 12f;
    private Vector3 targetPosition;
    private Vector2 networkVelocity;
    private float targetRotation;

    [Header("Networking")]
    [SerializeField] float remotePositionLerpSpeed = 12f;
    [SerializeField] float remoteRotationLerpSpeed = 12f;

    [Header("Jump")]
    [SerializeField] int maxJumps = 2; // double jump if set to 2

    [Header("Gravity")]
    [SerializeField] float fallMultiplier = 2.5f;
    [SerializeField] float lowJumpMultiplier = 2f;

    [Header("Ground Check")]
    [SerializeField] Transform groundCheck;
    [SerializeField] float groundCheckRadius = 0.12f;
    [SerializeField] LayerMask groundLayer;

    [Header("Combat")]
    [Header("Team Info")]
    public string team = "Red"; // hoặc "Blue"

    [SerializeField] float attackCooldown = 0.5f;
    [SerializeField] float attackAnimDuration = 0.5f; // set to your attack animation length

    // --- ADDED: attack settings
    [Header("Attack / Skill Ranges")]
    public Transform attackPoint; // empty transform at player's front (optional)
    public float attackRange = 1.2f;
    public int attackDamage = 20;
    public LayerMask enemyLayer; // set to Creep layer

    [Header("Animator Triggers/Params")]
    [SerializeField] string attackTriggerName = "Attack";
    [SerializeField] string skill1TriggerName = "skill1"; // match your Animator parameter
    [SerializeField] string skill2TriggerName = "skill2"; // match your Animator parameter
    [SerializeField] string knockOutTriggerName = "KnockOut";

    [Header("Skills")]
    [SerializeField] Skill skill1; // assign a Skill-derived component (DashSkill, ProjectileSkill, ...)
    [SerializeField] Skill skill2;

    [Header("Skill Animation Durations")]
    [SerializeField] float skill1AnimDuration = 0.5f;
    [SerializeField] float skill2AnimDuration = 0.7f;

    SpriteRenderer sr;
    Rigidbody2D rb;
    Animator anim;

    // store initial local pos of attackPoint so we can flip it
    Vector3 attackPointInitialLocalPos;

    float horizontal;
    bool isGrounded;
    bool prevIsGrounded;
    int jumpCount; // how many jumps used since last grounded
    float attackTimer;

    // input flags
    bool jumpPressed;
    bool jumpHeld;
    bool attackPressed;
    bool skill1Pressed;
    bool skill2Pressed;

    bool isAttacking = false;
    bool isUsingSkill1 = false;
    bool isUsingSkill2 = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (rb == null) Debug.LogError("Rigidbody2D missing on Player.");
        if (anim == null) Debug.LogWarning("Animator missing on Player.");
        if (sr == null) Debug.LogWarning("SpriteRenderer missing on Player.");
        if (groundCheck == null) Debug.LogWarning("groundCheck not assigned in inspector.");

        targetPosition = transform.position;
        targetRotation = rb.rotation;
        networkVelocity = Vector2.zero;

        if (attackPoint != null)
            attackPointInitialLocalPos = attackPoint.localPosition;

        if (!photonView.IsMine)
        {
            rb.isKinematic = true;
        }
    }

    bool AnimatorHasParam(string name)
    {
        if (anim == null) return false;
        foreach (var p in anim.parameters)
            if (p.name == name) return true;
        return false;
    }

    void Update()
    {
        if (!photonView.IsMine)
        {
            transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * remotePositionLerpSpeed);
            float newRot = Mathf.LerpAngle(transform.eulerAngles.z, targetRotation, Time.deltaTime * remoteRotationLerpSpeed);
            transform.rotation = Quaternion.Euler(0f, 0f, newRot);

            if (sr != null)
            {
                if (networkVelocity.x > 0.05f) sr.flipX = false;
                else if (networkVelocity.x < -0.05f) sr.flipX = true;
            }

            if (anim != null)
            {
                if (AnimatorHasParam("isRunning"))
                    anim.SetBool("isRunning", Mathf.Abs(networkVelocity.x) > 0.05f && isGrounded);
                if (AnimatorHasParam("isAttacking"))
                    anim.SetBool("isAttacking", isAttacking);
            }

            return;
        }

        // local player
        ReadInput();
        UpdateTimers();
        HandleActions();
        UpdateAttackPointFlip();
        UpdateAnimations();
    }


    void FixedUpdate()
    {
        if (!photonView.IsMine) return;

        // 🚀 Bên local: xử lý vật lý riêng của mình
        CheckGround();
        ApplyMovement();
        ApplyExtraGravity();
    }


    void ReadInput()
    {
        horizontal = 0f;
        jumpPressed = false;
        jumpHeld = false;
        attackPressed = false;
        skill1Pressed = false;
        skill2Pressed = false;

        var kb = Keyboard.current;
        var gp = Gamepad.current;

        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) horizontal -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) horizontal += 1f;

            jumpPressed = kb.spaceKey.wasPressedThisFrame;
            jumpHeld = kb.spaceKey.isPressed;
            attackPressed = kb.jKey.wasPressedThisFrame;
            skill1Pressed = kb.kKey.wasPressedThisFrame;
            skill2Pressed = kb.lKey.wasPressedThisFrame;
        }

        if (gp != null)
        {
            horizontal += gp.leftStick.x.ReadValue();
            if (gp.buttonSouth.wasPressedThisFrame) jumpPressed = true;
            if (gp.buttonSouth.isPressed) jumpHeld = true;
            if (gp.rightShoulder.wasPressedThisFrame) attackPressed = true;
            if (gp.leftShoulder.wasPressedThisFrame) skill1Pressed = true;
            if (gp.buttonEast.wasPressedThisFrame) skill2Pressed = true;
        }

        horizontal = Mathf.Clamp(horizontal, -1f, 1f);
    }

    void ApplyMovement()
    {
        // If using a skill that controls movement (dash), don't overwrite horizontal velocity here
        if (!isUsingSkill1 && !isUsingSkill2 && !isAttacking)
        {
            rb.linearVelocity = new Vector2(horizontal * moveSpeed, rb.linearVelocity.y);
        }
        // still flip sprite based on input direction for visuals
        if (horizontal > 0.01f) sr.flipX = false;
        else if (horizontal < -0.01f) sr.flipX = true;
    }

    // keep attackPoint local position mirrored with sprite facing
    void UpdateAttackPointFlip()
    {
        if (attackPoint == null) return;
        // if attackPoint was placed to the right initially, mirror its x
        float sign = sr != null && sr.flipX ? -1f : 1f;
        Vector3 p = attackPointInitialLocalPos;
        p.x = Mathf.Abs(p.x) * sign;
        attackPoint.localPosition = p;
    }

    // Extra gravity for snappier fall and low-jump
    void ApplyExtraGravity()
    {
        // avoid applying extra gravity while a skill may be manipulating velocity (e.g. dash)
        if (isUsingSkill1 || isUsingSkill2) return;

        if (rb.linearVelocity.y < 0f)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
        }
        else if (rb.linearVelocity.y > 0f && !jumpHeld)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.fixedDeltaTime;
        }
    }

    void CheckGround()
    {
        prevIsGrounded = isGrounded;
        if (groundCheck != null)
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        else
            isGrounded = false;

        if (isGrounded && !prevIsGrounded)
        {
            // landed, reset jump count
            jumpCount = 0;
            if (AnimatorHasParam("isJumping")) anim?.SetBool("isJumping", false);
        }
    }

    void UpdateAnimations()
    {
        if (anim == null) return;

        if (!isAttacking && !isUsingSkill1 && !isUsingSkill2)
        {
            if (AnimatorHasParam("isRunning"))
                anim.SetBool("isRunning", Mathf.Abs(horizontal) > 0.01f && isGrounded);
        }
        else
        {
            if (AnimatorHasParam("isRunning"))
                anim.SetBool("isRunning", false);
        }

        if (AnimatorHasParam("isGrounded"))
            anim.SetBool("isGrounded", isGrounded);

        if (AnimatorHasParam("isJumping"))
            anim.SetBool("isJumping", !isGrounded && rb.linearVelocity.y > 0.1f);

        if (AnimatorHasParam("isAttacking"))
            anim.SetBool("isAttacking", isAttacking);
    }

    void HandleActions()
    {
        // Jump with double jump support - still allowed while using skill
        if (jumpPressed)
        {
            if (jumpCount < maxJumps)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                jumpCount++;
                if (AnimatorHasParam("isJumping")) anim?.SetBool("isJumping", true);
            }
        }

        // Basic Attack
        if (attackPressed && attackTimer <= 0f && !isAttacking)
        {
            StartCoroutine(AttackRoutine());
            attackTimer = attackCooldown;
        }

        // Skill1
        if (skill1Pressed && skill1 != null && !isUsingSkill1)
        {
            if (skill1.TryUse(gameObject))
            {
                // set flag immediately so player input won't override skill motion
                StartCoroutine(Skill1Routine());
            }
        }

        // Skill2
        if (skill2Pressed && skill2 != null && !isUsingSkill2)
        {
            if (skill2.TryUse(gameObject))
            {
                // set flag immediately so player input won't override skill motion
                StartCoroutine(Skill2Routine());
            }
        }
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;
        if (anim != null && AnimatorHasParam(attackTriggerName))
        {
            // attackTriggerName might be trigger; use SetTrigger — animation state machine should handle transitions
            anim.SetTrigger(attackTriggerName);
        }

        // deal damage (or use Animation Event for precise timing)
        DoAttack();

        yield return new WaitForSeconds(attackAnimDuration);

        isAttacking = false;
        if (anim != null)
        {
            if (AnimatorHasParam(attackTriggerName))
            {
                // try reset trigger to be safe (ResetTrigger is harmless if param is not trigger)
                anim.ResetTrigger(attackTriggerName);
            }
            if (AnimatorHasParam("isAttacking")) anim.SetBool("isAttacking", false);
        }
    }

    IEnumerator Skill1Routine()
    {
        isUsingSkill1 = true;
        anim?.SetTrigger(skill1TriggerName);

        yield return new WaitForSeconds(skill1AnimDuration);

        isUsingSkill1 = false;
        if (anim != null) anim.ResetTrigger(skill1TriggerName);
    }

    IEnumerator Skill2Routine()
    {
        isUsingSkill2 = true;
        anim?.SetTrigger(skill2TriggerName);

        yield return new WaitForSeconds(skill2AnimDuration);

        isUsingSkill2 = false;
        if (anim != null) anim.ResetTrigger(skill2TriggerName);
    }

    void UpdateTimers()
    {
        if (attackTimer > 0f) attackTimer -= Time.deltaTime;
        // skill cooldowns handled by Skill objects themselves
    }

    // fixed DoAttack signature
    void DoAttack()
    {
        Vector2 origin;
        float dir = (sr != null && sr.flipX) ? -1f : 1f;

        if (attackPoint != null)
        {
            origin = attackPoint.position;
        }
        else
        {
            origin = (Vector2)transform.position + new Vector2(dir * (attackRange * 0.5f), 0f);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, attackRange, enemyLayer);
        Debug.Log($"[Player] DoAttack origin={origin} dir={dir} range={attackRange} hits={hits.Length}");
        foreach (var h in hits)
        {
            Debug.Log($"[Player] Hit {h.gameObject.name} (layer={LayerMask.LayerToName(h.gameObject.layer)})");
            var hp = h.GetComponent<Health>();
            if (hp != null)
            {
                hp.TakeDamage(attackDamage);
            }
        }

        // fallback debug: if nothing found, log any Health in radius to diagnose layer issues
        if (hits.Length == 0)
        {
            var all = Physics2D.OverlapCircleAll(origin, attackRange);
            foreach (var h in all)
            {
                var hp = h.GetComponent<Health>();
                if (hp != null)
                    Debug.Log($"[Player] fallback detection found {h.gameObject.name} (layer={LayerMask.LayerToName(h.gameObject.layer)})");
            }
        }
    }

    public void OnHit()
    {
        if (anim != null && AnimatorHasParam("isTakeHit"))
            anim.SetTrigger("isTakeHit");
    }

    // Call this when player dies
    public void Die()
    {
        anim?.SetTrigger(knockOutTriggerName);
        // optional: disable input / physics here
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);

        // draw attack range
        if (attackPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(attackPoint.position, attackRange);
        }
        else
        {
            // draw approximate based on transform if no attackPoint
            Gizmos.color = Color.red;
            Vector2 origin = (Vector2)transform.position;
            Gizmos.DrawWireSphere(origin + new Vector2(attackRange * 0.5f, 0), attackRange);
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(rb.position);
            stream.SendNext(rb.rotation);
            stream.SendNext(rb.linearVelocity);
            stream.SendNext(horizontal);
            stream.SendNext(isGrounded);
            stream.SendNext(isAttacking);
        }
        else
        {
            Vector2 receivedPos = (Vector2)stream.ReceiveNext();
            targetPosition = receivedPos;
            targetRotation = (float)stream.ReceiveNext();
            networkVelocity = (Vector2)stream.ReceiveNext();
            horizontal = (float)stream.ReceiveNext();
            isGrounded = (bool)stream.ReceiveNext();
            isAttacking = (bool)stream.ReceiveNext();
        }
    }




}
