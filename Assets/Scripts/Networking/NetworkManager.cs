using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine.SceneManagement;

// 씬 이름 정의 (프로젝트 전역에서 사용)
public static class SceneNames
{
    public const string MAIN_SCENE_NAME = "MainScene";
    public const string ROOM_SCENE_NAME = "RoomScene";
    public const string GAME_SCENE_NAME = "GameScene";
    public const string ENDING_SCENE_NAME = "EndingScene";
}

namespace MysteryHouse.Managers
{
    public class NetworkManager : MonoBehaviourPunCallbacks
    {
        // IsConnecting 플래그를 사용하여 연결 시도 상태를 수동으로 관리
        private bool isConnecting = false;

        private void Start()
        {
            Connect();
        }

        // --- 1. 연결 함수 ---
        public void Connect()
        {
            if (PhotonNetwork.IsConnected)
            {
                Debug.Log("[NetworkManager] 이미 연결되어 있습니다.");
                return;
            }

            isConnecting = true;
            Debug.Log("[NetworkManager] Photon Master Server에 연결 시도...");
            PhotonNetwork.ConnectUsingSettings();

            // 임시 닉네임 설정
            PhotonNetwork.NickName = "Player_" + Random.Range(1000, 9999);
        }

        // --- 2. 매칭 함수 (UI 버튼에서 호출됨) ---

        /// <summary>
        /// 랜덤 방 입장 시도 (버튼 클릭 시 호출되어야 함)
        /// </summary>
        public void JoinRandomRoom()
        {
            if (!PhotonNetwork.IsConnectedAndReady ||
        PhotonNetwork.Server != ServerConnection.MasterServer)
            {
                Debug.LogWarning("[NetworkManager] 아직 서버와 연결 준비가 완료되지 않았습니다.");
                return;
            }

            Debug.Log("[NetworkManager] 랜덤 방 입장 시도...");
            // 이 함수는 버튼 클릭 시에만 호출되어야 합니다.
            PhotonNetwork.JoinRandomRoom();
        }

        /// <summary>
        /// 코드로 특정 방 입장
        /// </summary>
        public void JoinRoomByCode(string roomName)
        {
            if (!PhotonNetwork.IsConnectedAndReady)
            {
                Debug.LogWarning("[NetworkManager] 서버와 연결되지 않았습니다.");
                return;
            }

            Debug.Log($"[NetworkManager] 코드 '{roomName}'로 방 입장 시도...");
            // 방이 없으면 생성하도록 JoinOrCreateRoom 사용 (사용자 친화적)
            RoomOptions roomOptions = new RoomOptions() { MaxPlayers = 2 };
            PhotonNetwork.JoinOrCreateRoom(roomName, roomOptions, TypedLobby.Default);
        }

        // --- 3. 연결 상태 확인 함수 ---

        public string GetConnectionStatus()
        {
            if (PhotonNetwork.InRoom)
                return "In Room";
            else if (PhotonNetwork.InLobby)
                return "Connected: Ready for Match";
            else if (PhotonNetwork.IsConnected)
                // 로비 진입이 진행 중인 상태
                return "Connecting to Lobby...";
            else if (isConnecting)
                // 연결 시도 중
                return "Connecting...";
            else
                return "Disconnected";
        }

        // --- 4. Photon 콜백 함수 (매칭 로직) ---

        // 1️⃣ 마스터 서버 연결 성공
        public override void OnConnectedToMaster()
        {
            Debug.Log("[NetworkManager] 마스터 서버 연결 성공");

            // 방장이 씬을 로드할 때 모든 게스트가 자동으로 따라가도록 설정
            PhotonNetwork.AutomaticallySyncScene = true;

            // 이 로직은 MainScene에서 버튼을 누를 때까지 대기해야 하므로 로비 진입은 주석 처리합니다.
            // PhotonNetwork.JoinLobby(); 
        }

        // 2️⃣ 로비 입장 성공
        public override void OnJoinedLobby()
        {
            Debug.Log("[NetworkManager] 로비 입장 완료. MainScene에 머무르며 버튼 클릭을 기다립니다.");
            // 씬 전환 없음! MainScene에 그대로 머물러야 합니다.
        }

        // 3️⃣ 랜덤 방 입장 실패 시 (방 없음)
        public override void OnJoinRandomFailed(short returnCode, string message)
        {
            Debug.Log("[NetworkManager] 랜덤 방 없음, 새 방 생성...");
            RoomOptions roomOptions = new RoomOptions() { MaxPlayers = 2 };
            PhotonNetwork.CreateRoom(null, roomOptions);
        }

        // 4️⃣ 방 입장 성공 시 (이때 씬 전환이 일어납니다!)
        public override void OnJoinedRoom()
        {
            Debug.Log($"[NetworkManager] 방 입장 성공. 현재 인원: {PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}");

            // 🟢 방에 입장하면 ROOM SCENE으로 전환합니다.
            SceneManager.LoadScene(SceneNames.ROOM_SCENE_NAME);
        }

        // 5️⃣ 연결 해제
        public override void OnDisconnected(DisconnectCause cause)
        {
            isConnecting = false;
            Debug.LogError($"[NetworkManager] 연결 해제됨 : {cause}");
            // 연결이 끊기면 다시 메인 씬으로 돌아갑니다.
            if (SceneManager.GetActiveScene().name != SceneNames.MAIN_SCENE_NAME)
            {
                SceneManager.LoadScene(SceneNames.MAIN_SCENE_NAME);
            }
        }
    }
}
