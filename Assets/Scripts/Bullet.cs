using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    public float lifeTime = 4f;
    public int damage = 20;
    public GameObject owner;        // set by spawner (Tower / Player / Creep)
    public bool ignoreOwner = true;
    public bool destroyOnHit = true;
    public LayerMask hitMask = ~0;  // layers this bullet can hit (default: everything)

    [Header("Homing")]
    public Transform seekTarget;    // assigned at runtime by spawner
    public float speed = 12f;       // travel speed
    public float turnSpeed = 20f;   // how fast velocity rotates toward target (units/sec)

    [Header("Hit/Animation")]
    public string hitAnimName = "isTouch";
    public bool rotateToVelocity = true;

    Rigidbody2D rb;
    SpriteRenderer sr;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        if (rb == null) Debug.LogWarning("[Bullet] Rigidbody2D missing on " + name);
        else
        {
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        if (lifeTime > 0f) Destroy(gameObject, lifeTime);
    }

    // initialize velocity if needed (Tower also sets seekTarget)
    public void Init(Vector2 direction, float initialSpeed)
    {
        speed = initialSpeed;
        if (rb != null) rb.linearVelocity = direction.normalized * speed;
    }

    void FixedUpdate()
    {
        // homing behavior: smoothly rotate velocity towards target
        if (seekTarget != null && rb != null)
        {
            Vector2 toTarget = (Vector2)(seekTarget.position - transform.position);
            if (toTarget.sqrMagnitude > 0.01f)
            {
                Vector2 desiredVel = toTarget.normalized * speed;
                rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVel, turnSpeed * Time.fixedDeltaTime);
            }
        }
    }

    void Update()
    {
        // rotate sprite to follow velocity
        if (rotateToVelocity && rb != null)
        {
            Vector2 v = rb.linearVelocity;
            if (v.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }

    bool AnimatorHasParam(Animator a, string name)
    {
        if (a == null) return false;
        foreach (var p in a.parameters)
            if (p.name == name) return true;
        return false;
    }

    void HandleHit(GameObject hitObj)
    {
        if (hitObj == null) return;

        // owner check (ignore owner and its children)
        bool isOwnerHit = owner != null && (hitObj == owner || hitObj.transform.IsChildOf(owner.transform));
        if (ignoreOwner && isOwnerHit)
        {
            Debug.Log($"[Bullet] Ignored owner or owner's child: {hitObj.name}");
            return;
        }

        int hitLayer = hitObj.layer;
        bool layerOk = ((1 << hitLayer) & hitMask.value) != 0;
        Debug.Log($"[Bullet] HitCandidate={hitObj.name} layer={LayerMask.LayerToName(hitLayer)} layerOk={layerOk} owner={(owner?owner.name:"null")} damage={damage}");

        // try find Health on collider, parent or children
        var hp = hitObj.GetComponent<Health>() ?? hitObj.GetComponentInParent<Health>() ?? hitObj.GetComponentInChildren<Health>();

        if (hp != null)
        {
            if (!layerOk)
                Debug.LogWarning($"[Bullet] Target {hitObj.name} has Health but its layer is NOT in hitMask ({hitMask.value}). Applying damage anyway for robustness.");

            hp.TakeDamage(damage);
            Debug.Log($"[Bullet] Applied {damage} to {hp.gameObject.name}");

            // trigger hit animation on the hit object (if any)
            var anim = hitObj.GetComponent<Animator>() ?? hitObj.GetComponentInParent<Animator>();
            if (anim != null && !string.IsNullOrEmpty(hitAnimName) && AnimatorHasParam(anim, hitAnimName))
                anim.SetTrigger(hitAnimName);

            if (destroyOnHit) Destroy(gameObject);
            return;
        }

        // no Health found: if layer matches, still trigger animation + destroy
        if (layerOk)
        {
            var anim = hitObj.GetComponent<Animator>() ?? hitObj.GetComponentInParent<Animator>();
            if (anim != null && !string.IsNullOrEmpty(hitAnimName) && AnimatorHasParam(anim, hitAnimName))
                anim.SetTrigger(hitAnimName);

            if (destroyOnHit) Destroy(gameObject);
            return;
        }

        Debug.Log($"[Bullet] Hit {hitObj.name} ignored (no Health and layer not in hitMask).");
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        Debug.Log($"[Bullet] OnTriggerEnter2D: {name} hit {other.gameObject.name}");
        HandleHit(other.gameObject);
    }

    void OnCollisionEnter2D(Collision2D col)
    {
        Debug.Log($"[Bullet] OnCollisionEnter2D: {name} collided {col.gameObject.name}");
        HandleHit(col.collider.gameObject);
    }
}