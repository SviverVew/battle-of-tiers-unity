using UnityEngine;
using Unity.Cinemachine;
using Photon.Pun;

public class CameraFollowPlayer : MonoBehaviourPun
{
    public CinemachineCamera  virtualCamera;

    void Start()
    {
        // chỉ làm với player của mình
        GameObject player = GameObject.FindWithTag("Player"); // chắc chắn player được tag "Player"
        if (player != null)
        {
            var photonView = player.GetComponent<PhotonView>();
            if (photonView != null && photonView.IsMine)
            {
                virtualCamera.Follow = player.transform;
                virtualCamera.LookAt = player.transform;
            }
        }
    }
}
