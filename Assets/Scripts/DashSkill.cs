using System.Collections;
using UnityEngine;

public class DashSkill : Skill
{
    [Header("Dash")]
    public float dashDistance = 3f;       // tổng quãng đường dash (deprecated if dashSpeed>0)
    public float dashDuration = 0.18f;    // thời gian hoàn thành dash
    public float dashSpeed = 0f;          // nếu > 0 thì dùng speed trực tiếp (units/s)
    public bool disableGravityDuringDash = false; // default false so jump still works
    public bool preserveVertical = true;  // nếu true giữ vertical velocity khi dash
    public bool stopAfterDash = true;     // dừng player sau khi dash (horizontal)

    protected override void Use(GameObject user)
    {
        var rb = user.GetComponent<Rigidbody2D>();
        var sr = user.GetComponent<SpriteRenderer>();
        if (rb == null) return;

        float dir = 1f;
        if (sr != null && sr.flipX) dir = -1f;
        else if (user.transform.localScale.x < 0) dir = -1f;

        Debug.Log("[DashSkill] Use called, dir=" + dir);
        StartCoroutine(PerformDash(rb, dir));
    }

    IEnumerator PerformDash(Rigidbody2D rb, float dir)
    {
        float elapsed = 0f;
        float speed = dashSpeed > 0f ? Mathf.Abs(dashSpeed) : Mathf.Abs(dashDistance / Mathf.Max(0.0001f, dashDuration));
        float originalGravity = rb.gravityScale;
        float originalDrag = rb.linearDamping;
        float originalY = rb.linearVelocity.y;

        if (disableGravityDuringDash) rb.gravityScale = 0f;
        rb.linearDamping = 0f;

        while (elapsed < dashDuration)
        {
            float yVel = preserveVertical ? rb.linearVelocity.y : (disableGravityDuringDash ? 0f : rb.linearVelocity.y);
            rb.linearVelocity = new Vector2(dir * speed, yVel);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (disableGravityDuringDash) rb.gravityScale = originalGravity;
        rb.linearDamping = originalDrag;

        if (stopAfterDash)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        else
            rb.linearVelocity = new Vector2(0f, originalY);
    }
}