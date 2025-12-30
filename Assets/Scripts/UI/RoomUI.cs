using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using System.Text;
using TMPro;
using ExitGames.Client.Photon; // Photon의 Hashtable 사용
using UnityEngine.SceneManagement;

namespace MysteryHouse.UI
{
    public class RoomUI : MonoBehaviourPunCallbacks
    {
        // 💡 UI 요소 연결 (Inspector에서 연결 필수)
        public TextMeshProUGUI roomNameText;
        public TextMeshProUGUI playerListText;
        public Button readyButton;
        public Button startGameButton;
        public Button leaveButton;

        // 플레이어 커스텀 속성 키
        private const string PLAYER_READY_KEY = "IsReady";
        private bool isLocalPlayerReady = false;

        private void Start()
        {
            // 💡 버튼 클릭 이벤트 등록
            readyButton.onClick.AddListener(OnReadyButtonClicked);
            startGameButton.onClick.AddListener(OnStartGameButtonClicked);
            leaveButton.onClick.AddListener(OnLeaveButtonClicked);

            // 💡 초기화 (네트워크 관련 코드는 OnJoinedRoom()으로 이동)
            UpdateRoomInfo();
            UpdatePlayerList();

            // 💡 방장/게스트 역할에 따른 버튼 가시성 설정 (Start()에서 설정)
            bool isMaster = PhotonNetwork.IsMasterClient;
            startGameButton.gameObject.SetActive(isMaster);
            readyButton.gameObject.SetActive(!isMaster);

            // 방장이 아니더라도 StartGame 버튼은 게스트 준비가 완료될 때까지 비활성화
            if (isMaster)
            {
                startGameButton.interactable = false;
            }
        }

        // 💡 중요 수정: OnJoinedRoom 콜백에서 초기 Ready 상태 설정
        public override void OnJoinedRoom()
        {
            // 💡 네트워크 연결이 완전히 안정화된 후, 초기 Ready 상태를 false로 설정
            isLocalPlayerReady = false;
            // 게스트만 Ready 상태를 초기화합니다.
            if (!PhotonNetwork.IsMasterClient)
            {
                SetLocalPlayerReady(false);
            }
            // 방장에게는 게스트가 Ready 상태가 될 때까지 시작 버튼을 비활성화합니다.
            CheckAllPlayersReady();
        }

        // --- 1. Photon Callbacks ---

        public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
        {
            if (changedProps.ContainsKey(PLAYER_READY_KEY))
            {
                UpdatePlayerList();
            }
        }

        public override void OnPlayerEnteredRoom(Player newPlayer)
        {
            UpdatePlayerList();
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            UpdatePlayerList();
            // 방장이 나가면 자동으로 MasterClientSwitched가 호출되므로 여기서 별도 로직은 필요 없습니다.
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            // 방장이 바뀌면 버튼 가시성을 즉시 업데이트
            bool isMaster = PhotonNetwork.IsMasterClient;
            startGameButton.gameObject.SetActive(isMaster);
            readyButton.gameObject.SetActive(!isMaster);

            // 새 방장도 시작 버튼 상호작용 상태를 다시 확인해야 합니다.
            CheckAllPlayersReady();
            UpdateRoomInfo();
            UpdatePlayerList();
        }

        // --- 2. UI Update ---

        private void UpdateRoomInfo()
        {
            if (PhotonNetwork.CurrentRoom != null)
            {
                string masterPrefix = PhotonNetwork.IsMasterClient ? " (HOST) " : "";
                roomNameText.text = $"Room: {PhotonNetwork.CurrentRoom.Name}{masterPrefix} ({PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers})";
            }
        }

        private void UpdatePlayerList()
        {
            if (PhotonNetwork.CurrentRoom == null) return;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("--- Current Players ---");

            foreach (var playerEntry in PhotonNetwork.CurrentRoom.Players)
            {
                Player player = playerEntry.Value;

                bool isReady = false;
                if (player.CustomProperties.ContainsKey(PLAYER_READY_KEY))
                    isReady = (bool)player.CustomProperties[PLAYER_READY_KEY];

                string status = isReady ? "<color=green>READY</color>" : "<color=red>NOT READY</color>";
                string masterIndicator = player.IsMasterClient ? "(Host)" : "";

                sb.AppendLine($"- {player.NickName} {masterIndicator} [{status}]");
            }

            playerListText.text = sb.ToString();
            CheckAllPlayersReady();
        }

        private void CheckAllPlayersReady()
        {
            if (!PhotonNetwork.IsMasterClient) return; // 방장만 시작 버튼 활성화 여부를 체크

            int readyCount = 0;
            int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount;

            // 플레이어가 1명 뿐이면 시작 불가능 (최소 인원 2명)
            if (totalPlayers < 2)
            {
                startGameButton.interactable = false;
                return;
            }

            foreach (var playerEntry in PhotonNetwork.CurrentRoom.Players)
            {
                Player p = playerEntry.Value;

                // 방장은 준비 상태를 확인할 필요가 없으므로 건너뜁니다.
                if (p.IsMasterClient) continue;

                // 게스트 플레이어의 준비 상태 확인
                if (p.CustomProperties.ContainsKey(PLAYER_READY_KEY) && (bool)p.CustomProperties[PLAYER_READY_KEY])
                    readyCount++;
            }

            // 게스트 플레이어 수 (전체 - 1)와 준비된 게스트 수가 같으면 시작 가능
            bool canStart = readyCount == (totalPlayers - 1);
            startGameButton.interactable = canStart;
        }

        // --- 3. Button Actions ---

        private void SetLocalPlayerReady(bool readyState)
        {
            Hashtable props = new Hashtable { { PLAYER_READY_KEY, readyState } };
            // 플레이어 속성 설정 -> OnPlayerPropertiesUpdate 콜백이 호출됨
            PhotonNetwork.SetPlayerCustomProperties(props);

            var text = readyButton.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
                text.text = readyState ? "CANCEL" : "READY";

            isLocalPlayerReady = readyState;
        }

        public void OnReadyButtonClicked()
        {
            SetLocalPlayerReady(!isLocalPlayerReady);
        }

        public void OnStartGameButtonClicked()
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                Debug.LogWarning("게임 시작은 방장만 가능합니다.");
                return;
            }

            // 모든 플레이어가 동기화된 씬으로 이동하도록 방을 닫고 명령
            PhotonNetwork.CurrentRoom.IsOpen = false;
            PhotonNetwork.CurrentRoom.IsVisible = false;

            // 씬 동기화가 NetworkManager에서 true로 설정되어 있어 모두 함께 이동
            PhotonNetwork.LoadLevel("GameScene");
        }

        public void OnLeaveButtonClicked()
        {
            PhotonNetwork.LeaveRoom();
        }

        public override void OnLeftRoom()
        {
            // 방을 떠났을 때 로컬에서 MainScene으로 전환
            SceneManager.LoadScene("MainScene");
        }
    }
}