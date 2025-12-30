using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using System.Collections;

public class PuzzleUIManager : MonoBehaviourPun
{
    public static PuzzleUIManager Instance;

    [Header("UI Elements")]
    public GameObject puzzlePanel;
    public TextMeshProUGUI puzzleTitleText;
    public TextMeshProUGUI puzzleDescriptionText;
    public TMP_InputField answerInput;
    public Button submitButton;
    public Button closeButton;

    [Header("Cash Hint UI (Front 2 digits)")]
    public Button cashHintButton;
    public TextMeshProUGUI cashHintText;

    [Header("Optional Shop")]
    public MonoBehaviour shopUI;

    [Header("Wrong Answer FX")]
    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private float wrongShakeDuration = 0.25f;
    [SerializeField] private float wrongShakeMagnitude = 18f;

    private string correctAnswer = "";
    private PuzzleObject currentPuzzle;

    private UIShake shaker;
    private Coroutine shakeCo;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        if (puzzlePanel != null) puzzlePanel.SetActive(false);

        if (panelRoot == null && puzzlePanel != null)
            panelRoot = puzzlePanel.GetComponent<RectTransform>();

        shaker = GetComponent<UIShake>();
        if (shaker == null) shaker = gameObject.AddComponent<UIShake>();

        if (cashHintButton != null)
        {
            cashHintButton.onClick.RemoveAllListeners();
            cashHintButton.onClick.AddListener(OnClickCashHintFront2);
        }

        if (cashHintText != null) cashHintText.text = "";
    }

    public void OpenPuzzleUI(PuzzleObject puzzle)
    {
        if (puzzle == null || puzzle.data == null)
        {
            Debug.LogError("[PuzzleUI] 퍼즐 데이터가 비어있습니다!");
            return;
        }

        currentPuzzle = puzzle;

        puzzleTitleText.text = puzzle.data.puzzle_title;
        puzzleDescriptionText.text = string.IsNullOrWhiteSpace(puzzle.data.question)
            ? puzzle.data.puzzle_description
            : puzzle.data.question;

        correctAnswer = (puzzle.data.puzzle_answer ?? "").Trim();

        answerInput.text = "";
        puzzlePanel.SetActive(true);

        submitButton.onClick.RemoveAllListeners();
        submitButton.onClick.AddListener(OnSubmitAnswer);

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(ClosePuzzleUI);
        }

        shaker.Bind(panelRoot);
        RefreshCashHintTextIfUnlocked();
    }

    private void OnClickCashHintFront2()
    {
        if (cashHintText == null) return;

        if (currentPuzzle == null || currentPuzzle.data == null)
        {
            cashHintText.text = "퍼즐이 선택되지 않았어.";
            return;
        }

        if (CoopProgressManager.Instance == null)
        {
            cashHintText.text = "진행 매니저가 없어.";
            return;
        }

        string roomId = currentPuzzle.data.room_id;
        string floor = ExtractFloor(roomId);
        var state = CoopProgressManager.Instance.GetCashHintState(floor);

        if (state.frontUnlocked && !string.IsNullOrWhiteSpace(state.front2))
        {
            cashHintText.text = $"앞 2자리: {state.front2}";
            return;
        }

        if (string.IsNullOrWhiteSpace(correctAnswer) || correctAnswer.Length < 2)
        {
            cashHintText.text = $"정답 형식이 이상해. (answer='{correctAnswer}')";
            return;
        }

        if (!CurrencyWallet.TrySpendCashHint(1))
        {
            cashHintText.text = $"캐시 부족 (보유: {CurrencyWallet.GetCashHintCount()})";
            TryOpenShop();
            return;
        }

        state.front2 = correctAnswer.Substring(0, 2);
        state.frontUnlocked = true;

        cashHintText.text = $"앞 2자리: {state.front2}";
    }

    private void RefreshCashHintTextIfUnlocked()
    {
        if (cashHintText == null || CoopProgressManager.Instance == null) return;
        if (currentPuzzle == null || currentPuzzle.data == null) { cashHintText.text = ""; return; }

        string floor = ExtractFloor(currentPuzzle.data.room_id);
        var state = CoopProgressManager.Instance.GetCashHintState(floor);

        cashHintText.text = (state.frontUnlocked && !string.IsNullOrWhiteSpace(state.front2))
            ? $"앞 2자리: {state.front2}"
            : "";
    }

    private static string ExtractFloor(string roomId)
    {
        var parts = roomId.Split('-');
        return (parts.Length >= 1) ? parts[0] : "0";
    }

    private void TryOpenShop()
    {
        if (shopUI == null) return;

        if (shopUI is IShopUI opener) opener.OpenShop();
        else Debug.LogWarning("[PuzzleUI] shopUI가 IShopUI를 구현하지 않았어.");
    }

    public void OnSubmitAnswer()
    {
        string userAnswer = answerInput.text.Trim();
        if (string.IsNullOrEmpty(userAnswer)) return;

        if (userAnswer == correctAnswer)
        {
            puzzlePanel.SetActive(false);
            currentPuzzle?.OnPuzzleSolved();
        }
        else
        {
            OnWrongAnswerFX();
        }

        answerInput.DeactivateInputField();
    }

    private void OnWrongAnswerFX()
    {
#if UNITY_IOS || UNITY_ANDROID
        Handheld.Vibrate();
#endif
        if (panelRoot == null) return;

        if (shakeCo != null) StopCoroutine(shakeCo);
        shakeCo = StartCoroutine(shaker.Shake(panelRoot, wrongShakeDuration, wrongShakeMagnitude));
    }

    public void ClosePuzzleUI()
    {
        puzzlePanel.SetActive(false);
        answerInput.DeactivateInputField();
    }
}
