using UnityEngine;

public class RewardedCashHintButton : MonoBehaviour
{
    public CashHUD cashHUD;
    public int rewardAmount = 3;

    private IRewardedAdProvider ad;

    private void Awake()
    {
        // 실제 구현체(AdMob/UnityAds)를 여기에 주입
        ad = FindObjectOfType<MonoBehaviour>() as IRewardedAdProvider;
    }

    public void OnClickWatchAd()
    {
        if (ad == null)
        {
            ToastUI.Instance?.Show("광고 시스템이 준비되지 않았어.");
            return;
        }

        if (!ad.IsReady())
        {
            ToastUI.Instance?.Show("광고가 아직 준비되지 않았어.");
            return;
        }

        ad.Show(
            onReward: () =>
            {
                CurrencyWallet.AddCashHint(rewardAmount);
                cashHUD?.Refresh();
                ToastUI.Instance?.Show($"광고 보상! 캐시 힌트 {rewardAmount}개 획득");
            },
            onFail: () =>
            {
                ToastUI.Instance?.Show("광고 시청이 완료되지 않았어.");
            }
        );
    }
}
