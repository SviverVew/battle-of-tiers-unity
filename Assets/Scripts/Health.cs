using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 100;
    public int currentHealth;

    [Header("Animation (optional)")]
    public string hitTriggerName = "isTakeHit";
    public string knockOutTriggerName = "KnockOut";

    public UnityEvent onDeath;
    public UnityEvent<int> onHealthChanged; // pass current health

    Animator anim;

    void Awake()
    {
        currentHealth = maxHealth;
        anim = GetComponent<Animator>();
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0) return;

        int prev = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - amount);
        Debug.Log($"[Health] {gameObject.name} took {amount} damage. HP {prev} -> {currentHealth}");

        onHealthChanged?.Invoke(currentHealth);
        // Gọi animation bị đánh nếu có
        var creep = GetComponent<CreepJungle>();
        if (creep != null)
        {
            creep.OnHit();
        }
        var player = GetComponent<Player>();
        if (player != null)
        {
            player.OnHit();
        }


        // trigger hit animation if parameter exists
        if (anim != null && !string.IsNullOrEmpty(hitTriggerName))
        {
            foreach (var p in anim.parameters)
            {
                if (p.name == hitTriggerName)
                {
                    anim.SetTrigger(hitTriggerName);
                    break;
                }
            }
        }

        if (currentHealth == 0)
        {
            // trigger knock out animation if param exists
            if (anim != null && !string.IsNullOrEmpty(knockOutTriggerName))
            {
                foreach (var p in anim.parameters)
                {
                    if (p.name == knockOutTriggerName)
                    {
                        anim.SetTrigger(knockOutTriggerName);
                        break;
                    }
                }
            }

            Debug.Log($"[Health] {gameObject.name} died.");
            onDeath?.Invoke();
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0) return;
        int prev = currentHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        Debug.Log($"[Health] {gameObject.name} healed {amount}. HP {prev} -> {currentHealth}");
        onHealthChanged?.Invoke(currentHealth);
    }
}