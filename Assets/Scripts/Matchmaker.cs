using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using TMPro;

public class Matchmaker : MonoBehaviourPunCallbacks
{
    public TextMeshProUGUI statusText;
    public Button matchButton;
    public Button cancelButton;

    void Start()
    {
        statusText.text = "Đang kết nối đến Photon...";
        Debug.Log("[MATCHMAKER] Bắt đầu kết nối Photon...");
        PhotonNetwork.ConnectUsingSettings();
        cancelButton.gameObject.SetActive(false);
        matchButton.interactable = false;
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("[MATCHMAKER] Đã kết nối thành công đến Master Server!");
        statusText.text = "Kết nối thành công!";
        matchButton.interactable = true;

        // đảm bảo auto join lobby được bật
        PhotonNetwork.AutomaticallySyncScene = true;
        PhotonNetwork.SendRate = 60;
        PhotonNetwork.SerializationRate = 30;
        PhotonNetwork.JoinLobby();
        Debug.Log("[MATCHMAKER] Đang vào Lobby...");
    }

    public void OnClick_Match()
    {
        Debug.Log("[MATCHMAKER] Người chơi nhấn Tìm Trận");
        matchButton.interactable = false;
        cancelButton.gameObject.SetActive(true);
        statusText.text = "Đang tìm trận...";
        
        bool joined = PhotonNetwork.JoinRandomRoom();
        Debug.Log("[MATCHMAKER] JoinRandomRoom() = " + joined);
    }

    public void OnClick_Cancel()
    {
        Debug.Log("[MATCHMAKER] Người chơi hủy tìm trận");
        PhotonNetwork.LeaveRoom();
        statusText.text = "Đã hủy tìm trận";
        matchButton.interactable = true;
        cancelButton.gameObject.SetActive(false);
    }

    public override void OnJoinRandomFailed(short returnCode, string message)
    {
        Debug.LogWarning($"[MATCHMAKER] JoinRandomFailed - Code: {returnCode}, Message: {message}");
        statusText.text = "Không có phòng trống, tạo phòng mới...";
        
        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = 2;
        bool created = PhotonNetwork.CreateRoom(null, roomOptions);
        Debug.Log("[MATCHMAKER] CreateRoom() = " + created);
    }

    public override void OnCreatedRoom()
    {
        Debug.Log("[MATCHMAKER] Đã tạo phòng thành công!");
    }

    public override void OnJoinedRoom()
    {
        Debug.Log($"[MATCHMAKER] Đã vào phòng! PlayerCount = {PhotonNetwork.CurrentRoom.PlayerCount}");
        statusText.text = $"Đã vào phòng! Người chơi hiện tại: {PhotonNetwork.CurrentRoom.PlayerCount}/2";

        // chỉ MasterClient mới được chuyển scene, các client khác sẽ tự sync (AutomaticallySyncScene)
        if (PhotonNetwork.CurrentRoom.PlayerCount == 2 && PhotonNetwork.IsMasterClient)
        {
            Debug.Log("[MATCHMAKER] Đủ người chơi, chuyển sang GameScene!");
            statusText.text = "Tìm thấy đủ người! Đang vào trận...";
            PhotonNetwork.LoadLevel("GameScene");
        }
    }

    public override void OnPlayerEnteredRoom(Photon.Realtime.Player newPlayer)
    {
        Debug.Log($"[MATCHMAKER] Có người mới vào phòng: {newPlayer.NickName}");
        Debug.Log($"[MATCHMAKER] PlayerCount hiện tại: {PhotonNetwork.CurrentRoom.PlayerCount}");

        // chỉ MasterClient mới được chuyển scene, các client khác sẽ tự sync (AutomaticallySyncScene)
        if (PhotonNetwork.CurrentRoom.PlayerCount == 2 && PhotonNetwork.IsMasterClient)
        {
            Debug.Log("[MATCHMAKER] Đủ người chơi, chuyển sang GameScene!");
            statusText.text = "Tìm thấy đủ người! Đang vào trận...";
            PhotonNetwork.LoadLevel("GameScene");
        }
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        Debug.LogError("[MATCHMAKER] Mất kết nối! Lý do: " + cause);
        statusText.text = "Mất kết nối đến server!";
        matchButton.interactable = false;
        cancelButton.gameObject.SetActive(false);
    }
    public override void OnJoinedLobby()
    {
        Debug.Log("[MATCHMAKER] Đã vào Lobby!");
        statusText.text = "Đã vào sảnh chờ!";
        matchButton.interactable = true;
    }

}
