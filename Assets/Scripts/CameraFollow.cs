using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using System.Linq;

public class CameraFollow : MonoBehaviour
{
    // 카메라가 따라다닐 목표물(로컬 플레이어의 Transform)
    private Transform target;

    // 카메라 이동 속도 (부드러운 추적을 위해)
    [SerializeField]
    private float smoothSpeed = 0.125f;

    // 카메라가 바라볼 최종 위치(Z축 조정)
    [SerializeField]
    private Vector3 offset = new Vector3(0, 0, -10f);

    // PlayerController에서 직접 연결할 수 있는 함수
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    private void Start()
    {
        // 자동으로 로컬 플레이어 찾기 시도
        target = GetLocalPlayerTarget();
    }

    private void FixedUpdate()
    {
        // 타겟이 없으면 다시 찾기
        if (target == null)
        {
            target = GetLocalPlayerTarget();
            return;
        }

        Vector3 desiredPosition = target.position + offset;
        Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed);

        transform.position = smoothedPosition;
    }

    // PhotonView를 사용하여 로컬 플레이어만 찾는 함수
    private Transform GetLocalPlayerTarget()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        foreach (GameObject player in players)
        {
            PhotonView pv = player.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                return player.transform;
            }
        }
        return null;
    }
}
