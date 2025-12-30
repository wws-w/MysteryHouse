using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MysteryHouse.Managers
{
    public class ImportantChoiceManager : MonoBehaviourPunCallbacks
    {
        public static ImportantChoiceManager Instance { get; private set; }

        [Header("UI 참조")]
        [SerializeField] private ImportantChoiceUI choiceUI;

        private readonly Dictionary<int, int> _playerChoices = new Dictionary<int, int>();
        private bool _isFinalDecisionStarted = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // =====================================================
        // 최종 선택 시작
        // =====================================================
        public void StartFinalDecision()
        {
            if (_isFinalDecisionStarted) return;
            if (!PhotonNetwork.IsConnected || PhotonNetwork.CurrentRoom == null) return;

            if (choiceUI == null)
            {
                Debug.LogError("[ImportantChoiceManager] choiceUI 미할당");
                return;
            }

            _isFinalDecisionStarted = true;
            _playerChoices.Clear();

            string question = "마지막 선택입니다.\n서로를 믿고 함께 이 집을 탈출하시겠습니까?";
            string[] options =
            {
                "동료를 믿는다",
                "혼자 나간다"
            };

            photonView.RPC(nameof(RPC_OpenChoiceUI), RpcTarget.All, question, options);
        }

        [PunRPC]
        private void RPC_OpenChoiceUI(string question, string[] options)
        {
            choiceUI.Open(question, options, OnLocalChoiceSelected);
        }

        private void OnLocalChoiceSelected(int choiceIndex)
        {
            int actorNumber = PhotonNetwork.LocalPlayer.ActorNumber;

            photonView.RPC(
                nameof(RPC_SubmitChoice),
                RpcTarget.MasterClient,
                actorNumber,
                choiceIndex
            );
        }

        // =====================================================
        // ✅ 단 하나의 RPC_SubmitChoice
        // =====================================================
        [PunRPC]
        private void RPC_SubmitChoice(int actorNumber, int choiceIndex)
        {
            if (!PhotonNetwork.IsMasterClient)
                return;

            _playerChoices[actorNumber] = choiceIndex;

            // 1명만 선택했을 때 → 상대에게 알림
            if (_playerChoices.Count == 1)
            {
                photonView.RPC(
                    nameof(RPC_OtherPlayerSelected),
                    RpcTarget.Others
                );
                return;
            }

            // 2명 모두 선택
            if (_playerChoices.Count >= 2)
            {
                var values = _playerChoices.Values.ToList();
                bool same = values.All(v => v == values[0]);

                CoopEndingType type = same
                    ? CoopEndingType.TrueEnding
                    : CoopEndingType.BadEnding;

                string story = same
                    ? "두 사람은 끝까지 서로를 믿었고, 미스터리 하우스는 조용히 문을 열었다."
                    : "의심이 스며든 순간, 집은 다시 어둠 속으로 가라앉았다.";

                photonView.RPC(
                    nameof(RPC_FinishDecision),
                    RpcTarget.All,
                    (int)type,
                    story
                );
            }
        }

        // =====================================================
        // 상대방이 먼저 선택했을 때
        // =====================================================
        [PunRPC]
        private void RPC_OtherPlayerSelected()
        {
            if (choiceUI != null)
                choiceUI.ShowOtherPlayerSelected();
        }

        // =====================================================
        // 엔딩 확정
        // =====================================================
        [PunRPC]
        private void RPC_FinishDecision(int endingTypeInt, string story)
        {
            CoopEndingResult.LastEnding = (CoopEndingType)endingTypeInt;
            CoopEndingResult.EndingStory = story;

            SceneManager.LoadScene("EndingScene");
        }

        public override void OnPlayerLeftRoom(Photon.Realtime.Player otherPlayer)
        {
            if (_isFinalDecisionStarted && choiceUI != null)
            {
                choiceUI.ShowWaiting("상대방이 연결을 종료했습니다.\n잠시 후 메인으로 이동합니다...");
            }
        }
    }
}
