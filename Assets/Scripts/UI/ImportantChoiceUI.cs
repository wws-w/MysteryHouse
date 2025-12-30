using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ImportantChoiceUI : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject rootPanel;

    [Header("Texts")]
    [SerializeField] private TMP_Text questionText;
    [SerializeField] private TMP_Text statusText;

    [Header("Buttons")]
    [SerializeField] private Button[] choiceButtons;
    [SerializeField] private TMP_Text[] choiceTexts;

    [Header("Waiting UI")]
    [SerializeField] private GameObject loadingSpinner; // 🔄 회전 이미지

    private Action<int> _onSelected;
    private bool _selectedOnce = false;

    private void Awake()
    {
        rootPanel.SetActive(false);
        if (statusText != null) statusText.gameObject.SetActive(false);
        if (loadingSpinner != null) loadingSpinner.SetActive(false);
    }

    public void Open(string question, string[] options, Action<int> onSelected)
    {
        _onSelected = onSelected;
        _selectedOnce = false;

        questionText.text = question;

        statusText.gameObject.SetActive(false);
        loadingSpinner.SetActive(false);

        for (int i = 0; i < choiceButtons.Length; i++)
        {
            if (i < options.Length)
            {
                choiceButtons[i].gameObject.SetActive(true);
                choiceButtons[i].interactable = true;
                choiceTexts[i].text = options[i];

                int index = i;
                choiceButtons[i].onClick.RemoveAllListeners();
                choiceButtons[i].onClick.AddListener(() => OnClickChoice(index));
            }
            else
            {
                choiceButtons[i].gameObject.SetActive(false);
            }
        }

        rootPanel.SetActive(true);
    }

    private void OnClickChoice(int index)
    {
        if (_selectedOnce) return;
        _selectedOnce = true;

        LockButtons();
        ShowWaiting("상대방 선택을 기다리는 중...");

        _onSelected?.Invoke(index);
        _onSelected = null;
    }

    private void LockButtons()
    {
        foreach (var btn in choiceButtons)
            btn.interactable = false;
    }

    // ✅ 내가 선택한 직후
    public void ShowWaiting(string message)
    {
        statusText.text = message;
        statusText.gameObject.SetActive(true);

        if (loadingSpinner != null)
            loadingSpinner.SetActive(true);
    }

    // ✅ 상대방이 선택했을 때
    public void ShowOtherPlayerSelected()
    {
        statusText.text = "상대방이 선택했습니다.";
        if (loadingSpinner != null)
            loadingSpinner.SetActive(false);
    }

    public void Close()
    {
        rootPanel.SetActive(false);
        _onSelected = null;
        _selectedOnce = false;
    }
}
