using System;
using UnityEngine;

public static class CurrencyWallet
{
    public const string CASH_HINT_ID = "CASH_SPLIT_HINT";
    private const string KEY_CASH_HINT = "WALLET_CASH_SPLIT_HINT";

    public static event Action OnChanged;

    public static int GetCashHintCount()
    {
        return PlayerPrefs.GetInt(KEY_CASH_HINT, 0);
    }

    public static void AddCashHint(int amount)
    {
        if (amount <= 0) return;

        int next = GetCashHintCount() + amount;
        PlayerPrefs.SetInt(KEY_CASH_HINT, next);
        PlayerPrefs.Save();

        OnChanged?.Invoke();
    }

    public static bool TrySpendCashHint(int amount)
    {
        if (amount <= 0) return true;

        int cur = GetCashHintCount();
        if (cur < amount) return false;

        PlayerPrefs.SetInt(KEY_CASH_HINT, cur - amount);
        PlayerPrefs.Save();

        OnChanged?.Invoke();
        return true;
    }

    // 테스트/디버그용(선택)
    public static void SetCashHintCount(int value)
    {
        value = Mathf.Max(0, value);
        PlayerPrefs.SetInt(KEY_CASH_HINT, value);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
