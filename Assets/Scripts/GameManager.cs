using UnityEngine;
using Photon.Pun;

public class GameManager : MonoBehaviourPunCallbacks
{
    public GameObject playerPrefab;
    public string team;

    public Transform redSpawnPos;   // thêm
    public Transform blueSpawnPos;  // thêm

    void Start()
    {
        if (PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.LocalPlayer.ActorNumber == 1)
                team = "Red";
            else
                team = "Blue";

            SpawnPlayer();
        }
    }

    void SpawnPlayer()
    {
        Vector3 spawnPos = (team == "Red") ? redSpawnPos.position : blueSpawnPos.position;
        PhotonNetwork.Instantiate(playerPrefab.name, spawnPos, Quaternion.identity);
    }
}
