using System.Collections;
using UnityEngine;

public class UIShake : MonoBehaviour
{
    private RectTransform bound;
    private Vector2 basePos;
    private bool hasBase;

    // ✅ 기준 위치를 한 번 고정
    public void Bind(RectTransform rt)
    {
        bound = rt;
        basePos = rt.anchoredPosition;
        hasBase = true;
    }

    public IEnumerator Shake(RectTransform rt, float duration = 0.25f, float magnitude = 18f)
    {
        // ✅ 처음 한 번만 기준값 저장 (또는 바인드된 rt면 그 기준 사용)
        if (!hasBase || bound != rt)
        {
            Bind(rt);
        }

        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            rt.anchoredPosition = basePos + Random.insideUnitCircle * magnitude;
            yield return null;
        }

        // ✅ 항상 “고정된 기준 위치”로 복귀
        rt.anchoredPosition = basePos;
    }

    // 만약 UI가 레이아웃 변화로 위치가 바뀌는 구조면,
    // 퍼즐 패널을 열 때마다 기준 위치를 다시 잡아주면 됨.
    public void RefreshBase()
    {
        if (bound == null) return;
        basePos = bound.anchoredPosition;
    }
}
