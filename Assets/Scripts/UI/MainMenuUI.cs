using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MysteryHouse.Managers;
using UnityEngine.UI;
using TMPro;

namespace MysteryHouse.UI
{
    public class MainMenuUI : MonoBehaviour
    {
        // 인스펙터에서 연결할 UI 요소들
        public TMP_Text connectionStatusText;
        public TMP_InputField roomCodeInput;
        public Button randomMatchButton;
        public Button joinRoomButton;

        private NetworkManager networkManager;

        private void Start()
        {
            // Managers 오브젝트에 연결된 NetworkManager
            networkManager = FindObjectOfType<NetworkManager>();

            if(networkManager == null)
            {
                Debug.LogError("[MainMenuUI] NetworkManager를 찾을 수 없습니다! Managers 오브젝트를 확인하세요.");
            }

            // 버튼 클릭 리스너 연결(인스펙터에서도 연결 가능하지만 코드가 더 안정적입니다.)
            randomMatchButton.onClick.AddListener(OnRandomMatchClicked);
            joinRoomButton.onClick.AddListener(OnJoinRoomClicked);
        }

        private void Update()
        {
            // NetworkManager로 부터 상태를 받아와 UI에 업데이트 합니다.
            if(networkManager != null && connectionStatusText != null)
            {
                connectionStatusText.text = networkManager.GetConnectionStatus();
            }
        }

        public void OnRandomMatchClicked()
        {
            if(networkManager != null)
            {
                // NetworkManager에 랜덤 매칭을 요청합니다.
                networkManager.JoinRandomRoom();
            }
        }

        public void OnJoinRoomClicked()
        {
            if(networkManager != null && !string.IsNullOrEmpty(roomCodeInput.text))
            {
                string roomName = roomCodeInput.text;
                // NetworkManager에 특정 코드로 방 입장을 요청합니다.
                networkManager.JoinRoomByCode(roomName);
            }
        }
    }
}

