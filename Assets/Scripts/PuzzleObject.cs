using Photon.Pun;
using UnityEngine;
using MysteryHouse.Managers;
using MysteryHouse.DataModels;

public class PuzzleObject : Interactable
{
    [Header("Puzzle Data")]
    public PuzzleData data;
    private bool isSolved = false;

    [Header("Visual (Optional)")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
    }

    public void ApplySprite(Sprite sprite)
    {
        if (spriteRenderer == null) return;
        if (sprite == null) return;
        spriteRenderer.sprite = sprite;
    }

    public void SetPuzzleData(PuzzleData data)
    {
        this.data = data;
        Debug.Log($"[Puzzle] 데이터 설정됨 → {data.puzzle_id} / {data.room_id}");
    }

    public override void Interact(PhotonView playerView)
    {
        if (playerView == null || !playerView.IsMine)
            return;

        if (isSolved)
        {
            Debug.Log("[Puzzle] 이미 해결된 퍼즐입니다.");
            return;
        }

        if (PuzzleUIManager.Instance == null)
        {
            Debug.LogError("[Puzzle] PuzzleUIManager.Instance 없음");
            return;
        }

        PuzzleUIManager.Instance.OpenPuzzleUI(this);
    }

    public void TrySolve(string answer)
    {
        if (data == null)
        {
            Debug.LogError("[Puzzle] PuzzleData가 설정되지 않았습니다.");
            return;
        }

        string correct = (data.puzzle_answer ?? "").Trim();
        string input = (answer ?? "").Trim();

        if (string.Equals(correct, input, System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.Log($"[Puzzle] 정답! ({input})");
            OnPuzzleSolved();
        }
        else
        {
            Debug.Log($"[Puzzle] 오답 입력: {input} / 정답: {correct}");
        }
    }

    private string GetPairRoomId(string roomId)
    {
        if (string.IsNullOrEmpty(roomId))
            return null;

        var parts = roomId.Split('-');
        if (parts.Length != 2)
            return null;

        if (!int.TryParse(parts[0], out int row))
            return null;
        if (!int.TryParse(parts[1], out int col))
            return null;

        if (row == 6)
            return null;

        int otherCol = (col == 1) ? 2 : 1;
        return $"{row}-{otherCol}";
    }

    public void OnPuzzleSolved()
    {
        if (isSolved) return;
        isSolved = true;

        Debug.Log($"[Puzzle] 퍼즐 해결됨: {data?.puzzle_id} / {data?.room_id}");

        string puzzleRoomId = data?.room_id;
        string pairRoomId = GetPairRoomId(puzzleRoomId);

        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && MapManager.Instance != null)
        {
            MapManager.Instance.photonView.RPC("RPC_OpenDoorForRoom", RpcTarget.All, puzzleRoomId);

            if (!string.IsNullOrEmpty(pairRoomId))
                MapManager.Instance.photonView.RPC("RPC_OpenDoorForRoom", RpcTarget.All, pairRoomId);
        }
        else if (MapManager.Instance != null)
        {
            MapManager.Instance.OpenDoorForRoomLocal(puzzleRoomId);

            if (!string.IsNullOrEmpty(pairRoomId))
                MapManager.Instance.OpenDoorForRoomLocal(pairRoomId);
        }

        if (data != null && data.room_id == "6-1")
        {
            if (PhotonNetwork.IsMasterClient && ImportantChoiceManager.Instance != null)
            {
                Debug.Log("[PuzzleObject] 6-1 퍼즐 해결 → 최종 선택 이벤트 시작");
                ImportantChoiceManager.Instance.StartFinalDecision();
            }
            else
            {
                Debug.LogWarning("[PuzzleObject] 6-1 퍼즐 해결됨, 하지만 ImportantChoiceManager 또는 MasterClient 조건 불충족");
            }
        }

        gameObject.SetActive(false);
    }
}
