using UnityEngine;
using Photon.Pun;

// 획득 가능한 모든 아이템의 기반 클래스
public class Item : Interactable
{
    public string itemID = "DefaultItem";
    public string itemName = "기본 아이템";
    public bool destroyOnPickup = true;

    protected void Start()
    {
        interactionMessage = $"{itemName} 획득 [E]";
    }

    public override void Interact(PhotonView interactorPV)
    {
        if (!interactorPV.IsMine)
        {
            Debug.LogWarning("로컬 플레이어만 아이템 획득을 시도할 수 있습니다.");
            return;
        }

        InventoryManager inventory = interactorPV.GetComponent<InventoryManager>();

        if (inventory == null)
        {
            Debug.LogError("[Item] InventoryManager를 찾을 수 없습니다.");
            return;
        }

        if (inventory.AddItem(itemID))
        {
            Debug.Log($"[Item] {itemName} 획득 / ID: {itemID}");

            if (destroyOnPickup)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    PhotonNetwork.Destroy(gameObject);
                }
                else
                {
                    pv.RPC(nameof(RequestDestroyItem), RpcTarget.MasterClient);
                }
            }
        }
        else
        {
            Debug.Log($"[Item] {itemName} 획득 실패 (이미 가진 아이템일 가능성).");
        }
    }

    [PunRPC]
    public void RequestDestroyItem()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
}
