using MysteryHouse.Managers;
using Photon.Pun;
using UnityEngine;

public class RoomExit : MonoBehaviourPun
{
    [Header("Room IDs (Auto-Filled)")]
    public string currentRoomId;
    public string targetRoomId;

    private Door door;

    private void Start()   // Awake → Start로 변경 (Door 설정 완료 후 실행)
    {
        door = GetComponent<Door>();

        if (door == null)
        {
            Debug.LogError("[RoomExit] ❌ Door 컴포넌트 없음");
            return;
        }

        // Door에서 targetRoomId 자동 설정됨
        targetRoomId = door.targetRoomId;

        // Room 이름 자동 추출
        currentRoomId = transform.root.name.Replace("Room_", "");

        Debug.Log($"[RoomExit] AutoSetup → currentRoom = {currentRoomId}, targetRoom = {targetRoomId}");
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        PlayerController player = col.GetComponent<PlayerController>();

        if (player == null || !player.pv.IsMine)
            return;

        if (door.IsLocked)
        {
            Debug.Log("[RoomExit] 🚫 문이 잠겨있어서 이동 불가");
            return;
        }

        if (string.IsNullOrEmpty(targetRoomId))
        {
            Debug.LogError("[RoomExit] ❌ targetRoomId 없음 (문 자동 셋업 실패)");
            return;
        }

        string finalTargetRoomId = targetRoomId;
        string current = currentRoomId;

        // 1) LAST ROOM(6-1)으로 들어가는 경우 → "어디서 왔는지" 기록
        if (current != "6-1" && targetRoomId == "6-1")
        {
            MapManager.Instance.RegisterLastRoomBeforeLast(player.pv.ViewID, current);
            Debug.Log($"[RoomExit] ▶ LAST ROOM 입장: From={current}, To=6-1");
        }
        // 2) LAST ROOM(6-1)에서 나가는 경우 → 기록된 방으로 되돌리기
        else if (current == "6-1")
        {
            if (MapManager.Instance.TryGetLastRoomBeforeLast(player.pv.ViewID, out string prevRoom))
            {
                finalTargetRoomId = prevRoom;
                Debug.Log($"[RoomExit] ◀ LAST ROOM 퇴장: BackTo={prevRoom}");
            }
            else
            {
                // 기록이 없다면 기본 targetRoomId(예: 5-1)로 fallback
                Debug.LogWarning($"[RoomExit] ⚠ 이전 방 기록 없음, 기본 타겟 사용: {targetRoomId}");
            }
        }

        Debug.Log($"[RoomExit] 방 이동 → {currentRoomId} → {finalTargetRoomId}");
        MapManager.Instance.MovePlayerToRoom(player.gameObject, finalTargetRoomId);
    }
}
