using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

// 플레이어에게 붙어 아이템을 관리하는 매니저
public class InventoryManager : MonoBehaviourPunCallbacks, IPunObservable
{
    // 인벤토리 아이템 목록(획득한 아이템 ID를 저장)
    // ✅ 소모형 아이템은 같은 ID가 여러 번 들어갈 수 있게 사용한다.
    public List<string> items = new List<string>();

    // UI 업데이트를 위한 델리게이트 (선택 사항 : 나중에 UI 연결용)
    public delegate void OnItemChanged();
    public OnItemChanged onItemChangedCallback;

    private void Start()
    {
        // 플레이어 프리팹에 붙어 있는지 확인
        if (GetComponent<PlayerController>() == null)
        {
            Debug.LogError("InventoryManager는 PlayerController와 함께 PlayerPrefab에 붙어야 함");
        }
    }

    /// <summary>
    /// (기존 유지) 비소모/고유 아이템을 인벤토리에 추가합니다. (중복 방지)
    /// </summary>
    public bool AddItem(string itemID)
    {
        if (!photonView.IsMine) return false;

        if (!items.Contains(itemID))
        {
            items.Add(itemID);

            onItemChangedCallback?.Invoke();
            Debug.Log($"[InventoryManager] 로컬 인벤토리에 {itemID} 추가 완료.");
            return true;
        }
        return false;
    }

    /// <summary>
    /// ✅ 소모형 아이템 추가 (중복 허용)
    /// </summary>
    public bool AddConsumable(string itemID, int amount = 1)
    {
        if (!photonView.IsMine) return false;
        if (string.IsNullOrWhiteSpace(itemID) || amount <= 0) return false;

        for (int i = 0; i < amount; i++)
            items.Add(itemID);

        onItemChangedCallback?.Invoke();
        Debug.Log($"[InventoryManager] 로컬 인벤토리에 소모형 {itemID} x{amount} 추가 완료.");
        return true;
    }

    // 아이템이 인벤토리에 있는지 확인
    public bool HasItem(string itemID)
    {
        return items.Contains(itemID);
    }

    public int CountItem(string itemID)
    {
        if (string.IsNullOrWhiteSpace(itemID)) return 0;
        int cnt = 0;
        for (int i = 0; i < items.Count; i++)
            if (items[i] == itemID) cnt++;
        return cnt;
    }

    /// <summary>
    /// ✅ 소모형 아이템 사용/제거
    /// </summary>
    public bool ConsumeItem(string itemID, int amount = 1)
    {
        if (!photonView.IsMine) return false;
        if (string.IsNullOrWhiteSpace(itemID) || amount <= 0) return false;

        int have = CountItem(itemID);
        if (have < amount) return false;

        // 뒤에서부터 지우면 안전
        int removed = 0;
        for (int i = items.Count - 1; i >= 0 && removed < amount; i--)
        {
            if (items[i] == itemID)
            {
                items.RemoveAt(i);
                removed++;
            }
        }

        onItemChangedCallback?.Invoke();
        Debug.Log($"[InventoryManager] 소모형 {itemID} x{amount} 사용 완료. 남은 개수={CountItem(itemID)}");
        return true;
    }

    /// <summary>
    /// (기존 유지) 아이템 사용/제거 시 호출 (퍼즐 해제 시 사용)
    /// </summary>
    public void RemoveItem(string itemID)
    {
        if (!photonView.IsMine) return;

        if (items.Contains(itemID))
        {
            items.Remove(itemID);

            onItemChangedCallback?.Invoke();
            Debug.Log($"[InventoryManager] 로컬 인벤토리에서 {itemID} 제거 완료.");
        }
    }

    // IPunObservable 구현 : 아이템 목록을 동기화 (네트워크 동기화 핵심)
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(items.Count);
            foreach (string itemID in items)
            {
                stream.SendNext(itemID);
            }
        }
        else
        {
            items.Clear();

            int count = (int)stream.ReceiveNext();
            for (int i = 0; i < count; i++)
            {
                string itemID = (string)stream.ReceiveNext();
                items.Add(itemID);
            }

            onItemChangedCallback?.Invoke();
        }
    }
}
