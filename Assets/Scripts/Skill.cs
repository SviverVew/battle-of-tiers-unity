using UnityEngine;

public abstract class Skill : MonoBehaviour
{
    [Header("Skill")]
    public float cooldown = 1f;

    float timer;

    // Try to use skill; returns true if used (cooldown ready)
    public bool TryUse(GameObject user)
    {
        if (timer <= 0f)
        {
            Use(user);
            timer = cooldown;
            return true;
        }
        return false;
    }

    protected abstract void Use(GameObject user);

    void Update()
    {
        if (timer > 0f) timer -= Time.deltaTime;
    }
}