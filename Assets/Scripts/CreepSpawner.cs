using UnityEngine;
using System.Collections;
using Photon.Pun;
public class CreepSpawner : MonoBehaviour
{
    [Header("Prefab creep mỗi phe")]
    public GameObject redCreepPrefab;
    public GameObject blueCreepPrefab;

    [Header("Trụ chính mỗi phe (điểm spawn)")]
    public Transform redTowerSpawn;
    public Transform blueTowerSpawn;

    [Header("Cài đặt spawn")]
    public float spawnInterval = 30f;
    public int creepsPerWave = 3;
    public float creepSpawnDelay = 0.5f; // delay giữa các creep trong cùng 1 wave

    private void Start()
    {
        StartCoroutine(SpawnCreepRoutine());
    }

    IEnumerator SpawnCreepRoutine()
    {
        yield return new WaitForSeconds(2f);

        while (true)
        {
            if (PhotonNetwork.IsMasterClient) // chỉ master client spawn
            {
                SpawnWave(redTowerSpawn, redCreepPrefab, Vector2.right);
                SpawnWave(blueTowerSpawn, blueCreepPrefab, Vector2.left);
            }

            yield return new WaitForSeconds(spawnInterval);
        }
    }


    void SpawnWave(Transform tower, GameObject prefab, Vector2 direction)
    {
        StartCoroutine(SpawnCreeps(tower, prefab, direction));
    }

    IEnumerator SpawnCreeps(Transform tower, GameObject prefab, Vector2 direction)
    {
        for (int i = 0; i < creepsPerWave; i++)
        {
            // dùng PhotonNetwork.Instantiate để mọi client đều thấy creep
            GameObject creep = PhotonNetwork.Instantiate(prefab.name, tower.position, Quaternion.identity);
            var creepScript = creep.GetComponent<CreepJungle>();
            if (creepScript != null)
            {
                creepScript.SetDirection(direction);
                creepScript.SetTeam(tower.name.Contains("Red") ? "Red" : "Blue");
            }

            yield return new WaitForSeconds(creepSpawnDelay);
        }
    }

}
