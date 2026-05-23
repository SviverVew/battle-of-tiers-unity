using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(CircleCollider2D))] // dùng trigger để detect
public class Tower : MonoBehaviour
{
    [Header("Team Info")]
    public string team = "Red"; // hoặc "Blue"

    [Header("Targeting")]
    public float attackRange = 8f;
    public LayerMask targetLayer;               // include Player and Creep layers
    public bool preferPlayer = true;

    [Header("Attack")]
    public float fireRate = 1f;                 // shots per second
    public int attackDamage = 40;
    public Transform firePoint;                 // where projectile spawns
    public GameObject projectilePrefab;         // prefab should contain Bullet + Rigidbody2D + Collider2D
    public float projectileSpeed = 12f;
    public string attackAnimParam = "isAttack";

    [Header("Optional UI")]
    public HealthBar healthBarPrefab;
    public Transform uiParent;

    [Header("End Game")]
    public string endGameSceneName = "EndGame";
    public float endGameDelay = 1.2f; // delay to let TowerBroke animation play

    Health hp;
    Animator anim;
    float cooldown;
    HealthBar instantiatedBar;

    // targets tracked by trigger in order of entry (first entered = index 0)
    List<Transform> targetsInRange = new List<Transform>();
    CircleCollider2D rangeTrigger;

    bool isBroken = false;

    void Awake()
    {
        hp = GetComponent<Health>();
        anim = GetComponent<Animator>();

        rangeTrigger = GetComponent<CircleCollider2D>();
        if (rangeTrigger != null)
        {
            rangeTrigger.isTrigger = true;
            rangeTrigger.radius = attackRange; // sync collider radius with attackRange
        }

        if (hp != null)
        {
            hp.onDeath.AddListener(OnDeath);
        }

        if (hp != null && healthBarPrefab != null)
        {
            Transform parent = uiParent;
            if (parent == null)
            {
                var c = FindObjectOfType<Canvas>();
                if (c != null) parent = c.transform;
            }
            instantiatedBar = Instantiate(healthBarPrefab, parent);
            if (instantiatedBar != null) instantiatedBar.Bind(hp);
        }

        cooldown = 0f; // allow immediate fire when target enters
    }

    void OnValidate()
    {
        var col = GetComponent<CircleCollider2D>();
        if (col != null)
        {
            col.isTrigger = true;
            col.radius = attackRange;
        }
    }

    void Update()
    {
        if (isBroken) return; // don't do anything if broken

        cooldown -= Time.deltaTime;

        // clean up nulls and out-of-range entries (small epsilon)
        targetsInRange.RemoveAll(t => t == null || Vector2.Distance(t.position, transform.position) > attackRange + 0.05f);

        Transform chosen = null;
        if (targetsInRange.Count > 0)
        {
            chosen = targetsInRange[0];
        }
        else
        {
            // fallback: overlap (only used if trigger didn't populate)
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, attackRange, targetLayer);
            if (hits != null && hits.Length > 0)
            {
                if (preferPlayer)
                {
                    foreach (var c in hits)
                    {
                        if (c == null) continue;
                        if (c.GetComponent<Player>() != null)
                        {
                            chosen = c.transform;
                            break;
                        }
                    }
                }
                if (chosen == null)
                {
                    float best = float.MaxValue;
                    foreach (var c in hits)
                    {
                        if (c == null) continue;
                        var h = c.GetComponent<Health>();
                        if (h == null || h.currentHealth <= 0) continue;
                        float d = (c.transform.position - transform.position).sqrMagnitude;
                        if (d < best) { best = d; chosen = c.transform; }
                    }
                }
            }
        }

        if (chosen == null) return;

        // extra safety: require chosen truly within attackRange (avoid firing on transient/edge cases)
        float distToChosen = Vector2.Distance(transform.position, chosen.position);
        if (distToChosen > attackRange + 0.01f)
        {
            // don't fire if not actually in range
            return;
        }

        FaceTarget(chosen);

        if (cooldown <= 0f)
        {
            FireAt(chosen);
            cooldown = 1f / Mathf.Max(0.0001f, fireRate);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;

        // tránh tự add chính mình
        if (other.gameObject == gameObject || other.transform.IsChildOf(transform))
            return;

        // chỉ add nếu thuộc targetLayer (vd: Player, Creep)
        if (((1 << other.gameObject.layer) & targetLayer.value) == 0) return;

        // chỉ add nếu có máu và còn sống
        var h = other.GetComponent<Health>();
        if (h == null || h.currentHealth <= 0) return;

        // 🔥 THÊM PHẦN NÀY — kiểm tra phe
        var targetTeam = "Neutral"; // fallback
        if (other.CompareTag("Player"))
        {
            var player = other.GetComponent<Player>();
            if (player != null) targetTeam = player.team;
        }
        else if (other.GetComponent<CreepJungle>() != null)
        {
            targetTeam = other.GetComponent<CreepJungle>().team;
        }
        else if (other.GetComponent<Tower>() != null)
        {
            targetTeam = other.GetComponent<Tower>().team;
        }

        // nếu cùng phe thì bỏ qua
        if (targetTeam == team) return;

        // thêm vào danh sách nếu là địch
        if (!targetsInRange.Contains(other.transform))
            targetsInRange.Add(other.transform);
    }



    void OnTriggerExit2D(Collider2D other)
    {
        if (other == null) return;
        if (targetsInRange.Contains(other.transform))
        {
            targetsInRange.Remove(other.transform);
            Debug.Log($"[Tower] Target exited: {other.gameObject.name}");
        }
    }

    void FireAt(Transform target)
    {
        if (target == null || target == transform)
            {
                Debug.LogWarning("[Tower] Tried to fire at itself or null — skipping fire.");
                return;
            }
        if (isBroken) return;
        if (projectilePrefab == null || firePoint == null || target == null) return;

        Vector2 dir = (target.position - firePoint.position).normalized;
        var proj = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
        var rb = proj.GetComponent<Rigidbody2D>();
        var bulletScript = proj.GetComponent<Bullet>();

        if (bulletScript != null)
        {
            bulletScript.owner = gameObject;
            bulletScript.damage = attackDamage;
            bulletScript.hitMask = targetLayer;
            bulletScript.seekTarget = target;          // set homing target so bullet chases
            bulletScript.speed = projectileSpeed;     // ensure bullet speed
            Debug.Log($"[Tower] Spawned bullet owner={gameObject.name} dmg={attackDamage} hitMask={targetLayer.value} seekTarget={(target?target.name:"null")}");
            bulletScript.Init(dir, projectileSpeed);
        }
        else
        {
            Debug.LogWarning("[Tower] projectilePrefab missing Bullet component");
            if (rb != null) rb.linearVelocity = dir * projectileSpeed;
        }

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        Debug.Log($"[Tower] Fired at {target.name}");

        if (anim != null && !string.IsNullOrEmpty(attackAnimParam))
        {
            var p = GetAnimatorParam(attackAnimParam);
            if (p != null && p.type == AnimatorControllerParameterType.Trigger)
                anim.SetTrigger(attackAnimParam);
            else if (p != null && p.type == AnimatorControllerParameterType.Bool)
                anim.SetBool(attackAnimParam, true);
        }
    }

    void OnDeath()
    {
        // play broke animation and disable firing
        isBroken = true;
        if (anim != null && GetAnimatorParam("TowerBroke") != null)
            anim.SetTrigger("TowerBroke");
        // disable trigger so no new targets are queued
        if (rangeTrigger != null) rangeTrigger.enabled = false;

        // optionally disable collider so bullets won't hit tower again
        var col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        Debug.Log("[Tower] Destroyed / broken. Ending game in " + endGameDelay + "s");
        StartCoroutine(EndGameCoroutine());
    }

    IEnumerator EndGameCoroutine()
    {
        yield return new WaitForSeconds(endGameDelay);
        if (!string.IsNullOrEmpty(endGameSceneName))
            SceneManager.LoadScene(endGameSceneName);
    }

    UnityEngine.AnimatorControllerParameter GetAnimatorParam(string name)
    {
        if (anim == null) return null;
        foreach (var p in anim.parameters)
            if (p.name == name) return p;
        return null;
    }

    void FaceTarget(Transform t)
    {
        var sr = GetComponent<SpriteRenderer>();
        if (sr == null || t == null) return;
        sr.flipX = t.position.x < transform.position.x;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, attackRange);
        if (firePoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(firePoint.position, 0.06f);
        }
    }
}