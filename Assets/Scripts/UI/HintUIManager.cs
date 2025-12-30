using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class HintUIManager : MonoBehaviour
{
    public static HintUIManager Instance { get; private set; }

    [Header("Optional Shop")]
    public MonoBehaviour shopUI; // IShopUI 구현체 연결

    [Header("Hint Panel")]
    public GameObject panel;
    public TextMeshProUGUI hintText;

    [Header("Cash Hint (Back 2 digits)")]
    public Button cashHintButton;
    public TextMeshProUGUI cashHintText;

    private string currentHintRoomId = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (panel != null) panel.SetActive(false);

        if (cashHintButton != null)
        {
            cashHintButton.onClick.RemoveAllListeners();
            cashHintButton.onClick.AddListener(OnClickCashHintBack2);
        }

        if (cashHintText != null) cashHintText.text = "";
    }

    public void ShowHint(string text, string roomId)
    {
        if (panel == null || hintText == null)
        {
            Debug.LogError("[HintUIManager] UI 연결 안됨");
            return;
        }

        currentHintRoomId = roomId;
        hintText.text = text;
        panel.SetActive(true);

        RefreshCashHintIfUnlocked();
    }

    // 호환용(남아있으면 roomId null)
    public void ShowHint(string text) => ShowHint(text, null);

    public void HideHint()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void OnClickCashHintBack2()
    {
        if (cashHintText == null) return;

        if (CoopProgressManager.Instance == null)
        {
            cashHintText.text = "진행 매니저가 없어.";
            return;
        }

        if (string.IsNullOrWhiteSpace(currentHintRoomId))
        {
            cashHintText.text = "roomId가 없어 캐시 힌트를 못 써. (HintObject가 ShowHint(text, roomId)로 호출해야 함)";
            return;
        }

        string floor = ExtractFloor(currentHintRoomId);
        var state = CoopProgressManager.Instance.GetCashHintState(floor);

        // 이미 해금
        if (state.backUnlocked && !string.IsNullOrWhiteSpace(state.back2))
        {
            cashHintText.text = $"뒤 2자리: {state.back2}";
            return;
        }

        // 정답 찾기
        if (MysteryHouse.Managers.AIManager.Instance == null)
        {
            cashHintText.text = "AIManager가 없어.";
            return;
        }

        string ans = MysteryHouse.Managers.AIManager.Instance
            .FindLinkedPuzzleAnswerFromHintRoom(currentHintRoomId);

        // ✅ 여기 없어서 지금 “진행사항없음/안나옴”으로 보였을 확률 큼
        if (string.IsNullOrWhiteSpace(ans))
        {
            cashHintText.text = "연결된 퍼즐 정답을 못 찾았어. (같은 층 퍼즐 room_id/answer 연결 확인)";
            return;
        }
        ans = ans.Trim();

        if (ans.Length < 2)
        {
            cashHintText.text = $"정답 형식이 이상해. (ans='{ans}')";
            return;
        }

        // ✅ 캐시 차감(딱 1번)
        if (!CurrencyWallet.TrySpendCashHint(1))
        {
            cashHintText.text = $"캐시 부족 (보유: {CurrencyWallet.GetCashHintCount()})";
            TryOpenShop();
            return;
        }

        state.back2 = ans.Substring(ans.Length - 2, 2);
        state.backUnlocked = true;

        cashHintText.text = $"뒤 2자리: {state.back2}";
    }

    private void TryOpenShop()
    {
        if (shopUI == null) return;

        if (shopUI is IShopUI opener) opener.OpenShop();
        else Debug.LogWarning("[HintUI] shopUI가 IShopUI를 구현하지 않았어.");
    }

    private void RefreshCashHintIfUnlocked()
    {
        if (cashHintText == null || CoopProgressManager.Instance == null) return;

        if (string.IsNullOrWhiteSpace(currentHintRoomId))
        {
            cashHintText.text = "";
            return;
        }

        string floor = ExtractFloor(currentHintRoomId);
        var state = CoopProgressManager.Instance.GetCashHintState(floor);

        cashHintText.text = (state.backUnlocked && !string.IsNullOrWhiteSpace(state.back2))
            ? $"뒤 2자리: {state.back2}"
            : "";
    }

    private static string ExtractFloor(string roomId)
    {
        var parts = roomId.Split('-');
        return (parts.Length >= 1) ? parts[0] : "0";
    }
}
