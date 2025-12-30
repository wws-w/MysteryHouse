using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using MysteryHouse.Managers; // ✅ BgmManager 네임스페이스

public class StoryUIManager : MonoBehaviour
{
    public static StoryUIManager Instance { get; private set; }

    [Header("UI")]
    public GameObject panel;
    public TMP_Text themeText;
    public TMP_Text storyText;
    public Button closeButton;

    [SerializeField] private ScrollRect scrollRect;

    [Header("BGM Mute UI (스토리 버튼 아래에 만든 버튼 연결)")]
    [SerializeField] private Button muteButton;
    [SerializeField] private TMP_Text muteButtonLabel; // 버튼 글자(선택)

    [Header("Brief")]
    public float briefSeconds = 3.0f;

    private Coroutine briefCo;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        if (closeButton != null)
        {
            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(Hide);
        }

        // ✅ 음소거 버튼 연결
        if (muteButton != null)
        {
            muteButton.onClick.RemoveAllListeners();
            muteButton.onClick.AddListener(OnClickMute);
        }

        if (panel != null) panel.SetActive(false);
    }

    private void Start()
    {
        RefreshMuteLabel();
    }

    private void OnClickMute()
    {
        if (BgmManager.Instance == null)
        {
            Debug.LogWarning("[StoryUIManager] BgmManager.Instance 없음");
            return;
        }

        BgmManager.Instance.ToggleMute();
        RefreshMuteLabel();
    }

    private void RefreshMuteLabel()
    {
        if (muteButtonLabel == null) return;

        bool muted = (BgmManager.Instance != null) && BgmManager.Instance.IsMuted();
        muteButtonLabel.text = muted ? "음소거: ON" : "음소거: OFF";
    }

    public void SetStory(string themeName, string story)
    {
        if (themeText != null) themeText.text = themeName ?? "";
        if (storyText != null) storyText.text = story ?? "";
    }

    public void ShowBrief()
    {
        Show();

        if (briefCo != null) StopCoroutine(briefCo);
        briefCo = StartCoroutine(BriefRoutine());
    }

    private IEnumerator BriefRoutine()
    {
        yield return new WaitForSecondsRealtime(briefSeconds);
        Hide();
        briefCo = null;
    }

    public void Toggle()
    {
        if (panel == null) return;
        if (panel.activeSelf) Hide();
        else Show();

        ResetScrollToTop();
    }

    public void Show()
    {
        if (panel != null) panel.SetActive(true);
        ResetScrollToTop();
    }

    public void Hide()
    {
        if (panel != null) panel.SetActive(false);
    }

    private void ResetScrollToTop()
    {
        if (scrollRect == null) return;
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 1f; // 1 = top
    }
}
