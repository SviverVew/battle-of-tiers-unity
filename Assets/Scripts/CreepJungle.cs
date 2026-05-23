using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public class CreepJungle : MonoBehaviour
{
    public Transform target; // assign Player transform (runtime)
    public Transform attackPoint;      // điểm gốc để raycast tấn công
    public float attackRange = 1.0f;   // tầm đánh (m)
    public int attackDamage = 10;      // sát thương mỗi đòn
    public LayerMask enemyLayer;       // layer kẻ địch
    public float moveSpeed = 2f;
    public float aggroRange = 6f;
    public float attackCooldown = 1.2f;
    public float attackAnimDuration = 0.6f; // animation length for attack
    public LayerMask targetLayer; // set to Player layer

    // AI / team / detection
    public string team;               // "Red" hoặc "Blue"
    public float detectRange = 1f;    // tầm phát hiện địch
    public LayerMask enemyMask;       // layer địch (Player, Creep, Tower)
    public Vector2 moveDir = Vector2.right; // hướng mặc định

    [Header("Optional UI")]
    public HealthBar healthBar; // assign HealthBar (Slider) in inspector

    Rigidbody2D rb;
    Health hp;
    Animator anim;
    SpriteRenderer sr;
    float attackTimer;
    bool isAttacking;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        hp = GetComponent<Health>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (hp != null)
        {
            hp.onDeath.AddListener(OnDeath);
            if (healthBar != null)
            {
                healthBar.target = hp;
            }
        }

        // defensive: ensure moveDir is valid (avoid dead-zero)
        if (moveDir.sqrMagnitude < 0.0001f)
            moveDir = Vector2.right;

        moveDir = moveDir.normalized;
    }

    void OnEnable()
    {
        // When spawned/enabled, force initial movement so creep doesn't stay stuck
        EnsureInitialMovement();
    }

    void Start()
    {
        // Another safety: if spawner sets direction after Instantiate via SetDirection,
        // OnEnable may run before that; Start runs after Awake but still before first Update.
        // Ensure movement here as well.
        EnsureInitialMovement();
    }

    void EnsureInitialMovement()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb == null) return;

        // If moveDir is zero for any reason, fallback to right
        if (moveDir.sqrMagnitude < 0.0001f)
            moveDir = Vector2.right;

        // small upward nudge to help exit potential overlapping collider on spawn
        Vector2 nudge = Vector2.up * 0.05f;

        rb.linearVelocity = new Vector2(moveDir.x * moveSpeed, rb.linearVelocity.y) + nudge;
    }

    public void SetTeam(string teamName)
    {
        team = teamName;
    }

    public void SetDirection(Vector2 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        moveDir = dir.normalized;

        // Immediately apply direction to velocity in case called after spawn
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.linearVelocity = new Vector2(moveDir.x * moveSpeed, rb.linearVelocity.y);
    }

    void FindTarget()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, detectRange, enemyMask);

        float best = float.MaxValue;
        Transform chosen = null;

        foreach (var h in hits)
        {
            if (h == null || h.transform == transform) continue;

            // Bỏ qua đồng minh (creep)
            var enemyCreep = h.GetComponent<CreepJungle>();
            if (enemyCreep != null && enemyCreep.team == team) continue;

            // Bỏ qua player cùng phe
            var player = h.GetComponent<Player>();
            if (player != null && player.team == team) continue;

            // Bỏ qua tower cùng phe (if Tower has team)
            var tower = h.GetComponent<Tower>();
            if (tower != null)
            {
                // if Tower has team field, avoid own tower (defensive)
                var towerTeamProp = tower.GetType().GetField("team");
                if (towerTeamProp != null)
                {
                    var towerTeam = towerTeamProp.GetValue(tower) as string;
                    if (!string.IsNullOrEmpty(towerTeam) && towerTeam == team) continue;
                }
            }

            var health = h.GetComponent<Health>();
            if (health == null || health.currentHealth <= 0) continue;

            float dist = Vector2.Distance(transform.position, h.transform.position);
            if (dist < best)
            {
                best = dist;
                chosen = h.transform;
            }
        }

        target = chosen;
    }

    void MoveToTarget()
    {
        if (target == null) return;
        Vector2 dir = (target.position - transform.position).normalized;
        rb.linearVelocity = new Vector2(dir.x * moveSpeed, rb.linearVelocity.y);

        // Flip hướng
        if (sr != null)
        {
            if (rb.linearVelocity.x > 0.05f) sr.flipX = false;
            else if (rb.linearVelocity.x < -0.05f) sr.flipX = true;
        }

        if (anim != null && HasParam("isRun"))
            anim.SetBool("isRun", Mathf.Abs(rb.linearVelocity.x) > 0.01f);
    }

    void Update()
    {
        if (hp != null && hp.currentHealth <= 0) return; // chết thì dừng

        attackTimer -= Time.deltaTime;

        // Nếu đang tấn công -> không di chuyển
        if (isAttacking)
        {
            rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
            return;
        }

        // Nếu chưa có target hoặc target đã chết → tìm lại
        if (target == null || target.GetComponent<Health>()?.currentHealth <= 0)
        {
            FindTarget();
        }

        // Có target địch
        if (target != null)
        {
            float d = Vector2.Distance(transform.position, target.position);
            if (d > attackRange)
            {
                MoveToTarget();
            }
            else
            {
                rb.linearVelocity = new Vector2(0, rb.linearVelocity.y);
                if (attackTimer <= 0f)
                {
                    StartCoroutine(AttackRoutine());
                    attackTimer = attackCooldown;
                }
            }
        }
        else
        {
            // Không có target thì đi thẳng (đảm bảo moveDir hợp lệ)
            if (moveDir.sqrMagnitude < 0.0001f) moveDir = Vector2.right;
            rb.linearVelocity = new Vector2(moveDir.x * moveSpeed, rb.linearVelocity.y);

            if (anim != null && HasParam("isRun")) anim.SetBool("isRun", true);
        }
    }


    IEnumerator AttackRoutine()
    {
        
        isAttacking = true;
        if (anim != null && HasParam("isRun"))
            anim.SetBool("isRun", false);




        // handle animator param (trigger or bool)
        if (anim != null && HasParam("isAttack"))
        {
            var p = GetParam("isAttack");
            if (p.type == AnimatorControllerParameterType.Trigger)
                anim.SetTrigger("isAttack");
            else
                anim.SetBool("isAttack", true);
        }

        // deal damage (or delay if you want hit frame later)
        DoAttack();

        // hold attack state during animation to prevent snapping back
        yield return new WaitForSeconds(attackAnimDuration);

        // reset anim param
        if (anim != null && HasParam("isAttack"))
        {
            var p = GetParam("isAttack");
            if (p.type == AnimatorControllerParameterType.Trigger)
                anim.ResetTrigger("isAttack");
            else
                anim.SetBool("isAttack", false);
        }

        isAttacking = false;
    }


    void DoAttack()
    {
        Vector2 origin;
        float dir = (sr != null && sr.flipX) ? -1f : 1f;

        if (attackPoint != null)
            origin = attackPoint.position;
        else
            origin = (Vector2)transform.position + new Vector2(dir * (attackRange * 0.5f), 0f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, attackRange, enemyLayer);
        Debug.Log($"[Player] DoAttack hits={hits.Length}");

        foreach (var h in hits)
        {
            if (h == null) continue;
            Debug.Log($"[Player] Hit {h.gameObject.name}");

            var hpTarget = h.GetComponent<Health>();
            if (hpTarget == null) continue;

            // --- Kiểm tra nếu là creep cùng team ---
            var creep = h.GetComponent<CreepJungle>();
            if (creep != null && creep.team == team) continue;

            // --- Kiểm tra nếu là player cùng team ---
            var otherPlayer = h.GetComponent<Player>();
            if (otherPlayer != null && otherPlayer.team == team) continue;

            // --- Kiểm tra nếu là tower cùng team ---
            var tower = h.GetComponent<Tower>();
            if (tower != null)
            {
                var towerTeamProp = tower.GetType().GetField("team");
                if (towerTeamProp != null)
                {
                    var towerTeam = towerTeamProp.GetValue(tower) as string;
                    if (!string.IsNullOrEmpty(towerTeam) && towerTeam == team) continue;
                }
            }

            // Nếu qua hết kiểm tra → đánh
            hpTarget.TakeDamage(attackDamage);
        }

        // fallback debug: nếu không trúng ai, in ra để test layer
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
        if (anim != null && HasParam("isTakeHit"))
            anim.SetTrigger("isTakeHit");
    }


    AnimatorControllerParameter GetParam(string name)
    {
        if (anim == null) return default;
        foreach (var p in anim.parameters)
            if (p.name == name) return p;
        return default;
    }

    bool HasParam(string name)
    {
        if (anim == null) return false;
        foreach (var p in anim.parameters)
            if (p.name == name) return true;
        return false;
    }

    void OnDeath()
    {
        rb.linearVelocity = Vector2.zero;
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        if (anim != null)
        {
            if (HasParam("isDead"))
                anim.SetBool("isDead", true);
            if (HasParam("KnockOut"))
                anim.SetTrigger("KnockOut");
        }

        Debug.Log($"[Creep] {gameObject.name} died.");
    }


    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }
}
