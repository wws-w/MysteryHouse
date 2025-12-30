using Photon.Pun;
using UnityEngine;

/// <summary>
/// 모든 상호작용 가능한 오브젝트의 기반 클래스
/// 퍼즐, 문, 아이템 등이 전부 이걸 상속함
/// </summary>
[RequireComponent(typeof(Collider2D))]
public abstract class Interactable : MonoBehaviourPun
{
    protected PhotonView pv;

    [Header("Interaction Settings")]
    public string interactionMessage = "Interact";

    protected virtual void Awake()
    {
        pv = GetComponent<PhotonView>();
    }

    /// <summary>
    /// 실제 상호작용 동작 (각 자식 클래스에서 구현)
    /// </summary>
    public abstract void Interact(PhotonView playerView);

    // ─────────────────────────────────────────────
    //  플레이어가 트리거 안/밖으로 들어올 때
    // ─────────────────────────────────────────────
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 🔥 자식에 Collider2D, 부모에 PlayerController 있어도 찾게
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null)
        {
            Debug.Log($"[Interactable] OnTriggerEnter2D / PlayerController 못 찾음 → other = {other.name}");
            return;
        }

        if (player.pv != null && player.pv.IsMine)
        {
            Debug.Log($"[Interactable] {name} 에 {player.name} 진입 → currentInteractable 세팅");
            player.SetCurrentInteractable(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player != null && player.pv != null && player.pv.IsMine)
        {
            Debug.Log($"[Interactable] {name} 에서 {player.name} 퇴장 → currentInteractable 해제");
            player.ClearCurrentInteractable();
        }
    }
}
