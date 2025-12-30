using UnityEngine;
using Photon.Pun;
using MysteryHouse.Managers;

public class FinalDecisionObject : Interactable
{
    [TextArea]
    public string question = "이 집의 진실을 마주할까, 여기서 떠날까?";

    public string[] options = new string[]
    {
        "끝까지 진실을 파헤친다",
        "여기서 탈출한다"
    };

    public override void Interact(PhotonView playerView)
    {
        if (playerView == null || !playerView.IsMine) return;

        // 🔹 Host만 이벤트 시작 (중복 방지)
        if (!PhotonNetwork.IsMasterClient) return;

        if (ImportantChoiceManager.Instance == null)
        {
            Debug.LogError("[FinalDecisionObject] ImportantChoiceManager.Instance 없음");
            return;
        }

        // 지금 구조에선 StartFinalDecision이 파라미터 없이 내부에서 질문/옵션을 결정함
        ImportantChoiceManager.Instance.StartFinalDecision();
    }
}
