using UnityEngine;
using UnityEngine.UI;

public class ShopUI : MonoBehaviour, IShopUI
{
    public static ShopUI Instance {  get; private set; }

    [Header("Panel")]
    [SerializeField] private GameObject panel;

    [Header("Buttons")]
    [SerializeField] private Button openButton;      // 스토리 옆 상점 버튼
    [SerializeField] private Button closeButton;
    [SerializeField] private Button buySmallButton;  // +5
    [SerializeField] private Button buyMiddleButton; // +10
    [SerializeField] private Button buyLargeButton;  // +99
    [SerializeField] private Button watchAdButton;   // 광고(다음 단계)

    [Header("Config")]
    [SerializeField] private int smallPackAmount = 5;
    [SerializeField] private int middlePackAmount = 10;
    [SerializeField] private int largePackAmount = 99;

    private void Awake()
    {
        Instance = this;

        if (panel != null) panel.SetActive(false);

        if (openButton != null)
            openButton.onClick.AddListener(Open);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (buySmallButton != null)
            buySmallButton.onClick.AddListener(() => GrantCash(smallPackAmount));

        if (buyMiddleButton != null)
            buyMiddleButton.onClick.AddListener(() => GrantCash(middlePackAmount));

        if (buyLargeButton != null)
            buyLargeButton.onClick.AddListener(() => GrantCash(largePackAmount));

        if (watchAdButton != null)
        {
            // 광고는 다음 단계에서 연결
            watchAdButton.onClick.AddListener(() =>
            {
                ToastUI.Instance?.Show("광고 기능은 다음 단계에서 연결할게.");
            });
        }
    }

    public void OpenShop()
    {
        Open();
    }

    public void Open()
    {
        if (panel != null) panel.SetActive(true);
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
    }

    // ✅ 지금은 “구매 성공”이라고 가정하고 지급 (IAP 붙일 때 여기만 콜백으로 호출하면 됨)
    private void GrantCash(int amount)
    {
        CurrencyWallet.AddCashHint(amount);
        ToastUI.Instance?.Show($"코인 {amount}개 획득!");
    }
}
