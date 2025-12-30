using System;

public interface IRewardedAdProvider
{
    /// <summary>
    /// 보상형 광고가 재생 가능한 상태인지
    /// </summary>
    bool IsReady();

    /// <summary>
    /// 광고 재생
    /// onReward : 광고 끝까지 시청 성공
    /// onFail   : 중단 / 실패
    /// </summary>
    void Show(Action onReward, Action onFail = null);
}
