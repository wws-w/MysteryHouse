using System.Collections;
using UnityEngine;
using TMPro;

public class ToastUI : MonoBehaviour
{
    public static ToastUI Instance { get; private set; }

    [SerializeField] private TMP_Text toastText;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private float showTime = 1.2f;

    Coroutine co;

    void Awake()
    {
        Instance = this;
        group.alpha = 0f;
        gameObject.SetActive(true);
    }

    public void Show(string msg)
    {
        if (co != null) StopCoroutine(co);
        co = StartCoroutine(CoShow(msg));
    }

    IEnumerator CoShow(string msg)
    {
        toastText.text = msg;
        yield return Fade(1f, 0.12f);
        yield return new WaitForSeconds(showTime);
        yield return Fade(0f, 0.18f);
    }

    IEnumerator Fade(float target, float dur)
    {
        float start = group.alpha;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(start, target, t / dur);
            yield return null;
        }
        group.alpha = target;
    }
}
