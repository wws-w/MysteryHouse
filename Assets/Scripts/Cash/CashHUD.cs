using TMPro;
using UnityEngine;

public class CashHUD : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI cashCountText;

    private void OnEnable()
    {
        CurrencyWallet.OnChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        CurrencyWallet.OnChanged -= Refresh;
    }

    public void Refresh()
    {
        if (cashCountText == null) return;
        cashCountText.text = $"캐시 x{CurrencyWallet.GetCashHintCount()}";
    }
}
