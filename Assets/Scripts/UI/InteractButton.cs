using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

public class InteractButton : MonoBehaviour
{
    private Button button;
    private PlayerController localPlayer;

    private void Awake()
    {
        button = GetComponent<Button>();
        if (button == null)
        {
            Debug.LogError("[InteractButton] Button 컴포넌트를 찾을 수 없습니다.");
            return;
        }

        button.onClick.AddListener(OnClick);
    }

    private void Update()
    {
        if (localPlayer == null)
        {
            FindLocalPlayer();
        }
    }

    private void FindLocalPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject p in players)
        {
            PhotonView pv = p.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                localPlayer = p.GetComponent<PlayerController>();
                Debug.Log("[InteractButton] 로컬 PlayerController 연결 완료");
                break;
            }
        }
    }

    private void OnClick()
    {
        if (localPlayer == null)
        {
            Debug.LogWarning("[InteractButton] 로컬 플레이어를 아직 찾지 못했습니다.");
            return;
        }

        Debug.Log("[InteractButton] 버튼 클릭 → OnInteractButtonPressed 호출");
        localPlayer.OnInteractButtonPressed();
    }
}
