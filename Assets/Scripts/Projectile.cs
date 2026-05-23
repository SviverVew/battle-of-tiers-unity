using UnityEngine;

public class Projectile : MonoBehaviour
{
    public float lifeTime = 3f;
    public int damage = 10;
    public GameObject owner; // set by spawner (ProjectileSkill)

    void Start()
    {
        Destroy(gameObject, lifeTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject == owner) return; // ignore owner
        var hp = other.GetComponent<Health>();
        if (hp != null)
        {
            hp.TakeDamage(damage);
        }
        Destroy(gameObject);
    }
}