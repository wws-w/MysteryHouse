using System.Collections;
using UnityEngine;
using TMPro;

public class LoadingScreenUI : MonoBehaviour
{
    public static LoadingScreenUI Instance { get; private set; }

    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text messageText;

    [Header("Effect")]
    [SerializeField] private float fadeDuration = 0.3f;

    private Coroutine fadeCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        // 시작할 때는 바로 보이게 (GameScene 들어오자마자 로딩 보이도록)
        canvasGroup.alpha = 1f;
        gameObject.SetActive(true);
    }

    /// <summary>
    /// 로딩 화면을 보이게 + 메시지 설정
    /// </summary>
    public void Show(string message)
    {
        if (messageText != null)
            messageText.text = message;

        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        gameObject.SetActive(true);
        fadeCoroutine = StartCoroutine(Fade(1f));
    }

    /// <summary>
    /// 진행 중 메시지만 바꾸고 싶을 때
    /// </summary>
    public void SetMessage(string message)
    {
        if (messageText != null)
            messageText.text = message;
    }

    /// <summary>
    /// 로딩 화면 숨기기(페이드 아웃)
    /// </summary>
    public void Hide()
    {
        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        fadeCoroutine = StartCoroutine(Fade(0f));
    }

    private IEnumerator Fade(float target)
    {
        if (canvasGroup == null)
            yield break;

        gameObject.SetActive(true);

        float start = canvasGroup.alpha;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.deltaTime;
            float lerp = t / fadeDuration;
            canvasGroup.alpha = Mathf.Lerp(start, target, lerp);
            yield return null;
        }

        canvasGroup.alpha = target;

        if (Mathf.Approximately(target, 0f))
        {
            gameObject.SetActive(false);
        }

        fadeCoroutine = null;
    }
}
