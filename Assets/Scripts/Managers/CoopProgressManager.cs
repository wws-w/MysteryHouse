using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

public class CoopProgressManager : MonoBehaviourPun
{
    public static CoopProgressManager Instance { get; private set; }

    // ===== Final puzzle =====
    private bool finalLeftSolved = false;
    private bool finalRightSolved = false;

    // ===== Cash hint state per floor =====
    [System.Serializable]
    public class CashHintState
    {
        public bool frontUnlocked; // 퍼즐 푸는 쪽: 앞 2자리
        public bool backUnlocked;  // 힌트 보는 쪽: 뒤 2자리
        public string front2;      // "12"
        public string back2;       // "34"
    }

    private readonly Dictionary<string, CashHintState> _cashHintByFloor = new();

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

    // ------------------------------
    // Final puzzle (기존 기능 유지)
    // ------------------------------
    [PunRPC]
    public void RPC_MarkFinalSolved(string puzzleId)
    {
        if (puzzleId == "FINAL_LEFT") finalLeftSolved = true;
        else if (puzzleId == "FINAL_RIGHT") finalRightSolved = true;

        Debug.Log($"[CoopProgress] FinalSolved: left={finalLeftSolved}, right={finalRightSolved}");

        if (finalLeftSolved && finalRightSolved)
        {
            Debug.Log("[CoopProgress] 두 플레이어의 마지막 퍼즐 모두 해결 → 엔딩씬으로 이동");
            PhotonNetwork.LoadLevel("EndingScene");
        }
    }

    public void MarkFinalSolved(string puzzleId)
    {
        photonView.RPC(nameof(RPC_MarkFinalSolved), RpcTarget.All, puzzleId);
    }

    // ------------------------------
    // Cash hint state
    // ------------------------------
    public CashHintState GetCashHintState(string floor)
    {
        if (string.IsNullOrWhiteSpace(floor)) floor = "UNKNOWN";

        if (!_cashHintByFloor.TryGetValue(floor, out var state) || state == null)
        {
            state = new CashHintState();
            _cashHintByFloor[floor] = state;
        }
        return state;
    }

    public void UnlockFront2(string floor, string front2)
    {
        photonView.RPC(nameof(RPC_UnlockFront2), RpcTarget.All, floor, front2);
    }

    public void UnlockBack2(string floor, string back2)
    {
        photonView.RPC(nameof(RPC_UnlockBack2), RpcTarget.All, floor, back2);
    }

    [PunRPC]
    private void RPC_UnlockFront2(string floor, string front2)
    {
        var state = GetCashHintState(floor);
        state.frontUnlocked = true;
        state.front2 = front2;
        Debug.Log($"[CoopProgress] floor={floor} front2 unlocked={front2}");
    }

    [PunRPC]
    private void RPC_UnlockBack2(string floor, string back2)
    {
        var state = GetCashHintState(floor);
        state.backUnlocked = true;
        state.back2 = back2;
        Debug.Log($"[CoopProgress] floor={floor} back2 unlocked={back2}");
    }
}
