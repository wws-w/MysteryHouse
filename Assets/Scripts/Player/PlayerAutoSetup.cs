using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerAutoSetup : MonoBehaviour
{
    private PhotonView pv;
    private Rigidbody2D rb;
    private PlayerController controller;

    private void Awake()
    {
        pv = GetComponent<PhotonView>();
        rb = GetComponent<Rigidbody2D>();
        controller = GetComponent<PlayerController>();

        // 🔹 PlayerController 가 PhotonView 받을 수 있도록 자동 세팅
        controller.pv = pv;

        // 🔹 Rigidbody2D 자동 설정
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        // 🔹 PhotonView ObservedComponents 자동 구성
        if (!pv.ObservedComponents.Contains(controller))
            pv.ObservedComponents.Add(controller);

        if (!pv.ObservedComponents.Contains(rb))
            pv.ObservedComponents.Add(rb);

        Debug.Log("[PlayerAutoSetup] ✔ PlayerPrefab 자동 세팅 완료");
    }

    private void Start()
    {
        if (!pv.IsMine)
        {
            rb.isKinematic = true;
            return;
        }

        // 🔹 조이스틱 자동 연결
        if (controller.joystick == null)
            controller.joystick = FindAnyObjectByType<Joystick>();

        // 🔹 카메라 자동 연결
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraFollow follow = cam.GetComponent<CameraFollow>();
            if (follow == null)
                follow = cam.gameObject.AddComponent<CameraFollow>();

            follow.SetTarget(transform);
        }
    }
}
