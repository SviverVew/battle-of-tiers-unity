using UnityEngine;
using Photon.Pun;

public class ProjectileSkill : Skill
{
    public GameObject projectilePrefab;
    public Transform spawnPoint;
    public float projectileSpeed = 10f;
    public int projectileDamage = 10;

    protected override void Use(GameObject user)
    {
        if (projectilePrefab == null || spawnPoint == null) return;

        Vector3 spawnPos = spawnPoint.position;
        Quaternion spawnRot = Quaternion.identity;

        // 🔁 Nếu đang trong phòng Photon thì dùng PhotonNetwork.Instantiate để cả 2 client đều thấy viên đạn
        GameObject proj;
        if (PhotonNetwork.InRoom)
        {
            // LƯU Ý: prefab phải đặt trong Resources và trên prefab phải có PhotonView
            proj = PhotonNetwork.Instantiate(projectilePrefab.name, spawnPos, spawnRot);
        }
        else
        {
            // fallback khi chơi offline
            proj = Object.Instantiate(projectilePrefab, spawnPos, spawnRot);
        }

        var rb = proj.GetComponent<Rigidbody2D>();
        var projScript = proj.GetComponent<Projectile>();
        var sr = user.GetComponent<SpriteRenderer>();

        float dir = 1f;
        if (sr != null && sr.flipX) dir = -1f;
        else if (user.transform.localScale.x < 0) dir = -1f;

        if (projScript != null)
        {
            projScript.damage = projectileDamage;
            projScript.owner = user;
        }

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(dir * projectileSpeed, 0f);
        }
    }
}