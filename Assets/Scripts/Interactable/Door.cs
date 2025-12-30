using UnityEngine;
using Photon.Pun;
using MysteryHouse.Managers;

public class Door : Interactable
{
    [Header("Door Settings")]
    public string targetRoomId;              // 이동할 방 ID (자동 설정)
    [SerializeField] private bool isLocked = true;
    public bool IsLocked => isLocked;

    [Header("Door Animation")]
    public Vector3 closedPosition;           // 로컬 기준 닫힌 위치
    public Vector3 openPosition;             // 로컬 기준 열린 위치
    public float openSpeed = 3f;

    private bool isOpen = false;
    private bool isPlayerInside = false;
    private PlayerController player;
    private Transform roomRoot;

    [Header("Door FX")]
    [SerializeField] private AudioClip unlockSfx;
    [SerializeField] private AudioClip openSfx;
    [SerializeField] private SpriteRenderer sr;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private Collider2D doorCollider;

    [Header("Locked FX")]
    [SerializeField] private AudioClip lockedSfx;
    [SerializeField] private float lockedSfxCooldown = 0.7f;
    private float lastLockedSfxTime = -999f;


    private AudioSource audioSource;

    private void Awake()
    {
        // 이 문이 속한 Room 오브젝트 (예: Room_1-1)
        roomRoot = transform.root;

        // 프리팹에서 배치한 위치를 그대로 닫힌 위치로 사용
        closedPosition = transform.localPosition;

        // 인스펙터에서 안 넣었으면 기본값은 닫힌 위치와 동일
        if (openPosition == Vector3.zero)
            openPosition = closedPosition;

        // ✅ AudioSource가 자식에 있을 수도 있으니 둘 다 체크
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = GetComponentInChildren<AudioSource>();
    }

    public void TryAutoSetup()
    {
        if (roomRoot == null || !roomRoot.name.StartsWith("Room_"))
        {
            Debug.LogWarning($"[Door] Room 이름이 잘못되었습니다: {roomRoot?.name}");
            return;
        }

        string roomId = roomRoot.name.Replace("Room_", "");
        string[] parts = roomId.Split('-');

        if (parts.Length != 2
            || !int.TryParse(parts[0], out int row)
            || !int.TryParse(parts[1], out int col))
        {
            Debug.LogError($"[Door] RoomID 파싱 실패 → {roomId}");
            return;
        }

        bool isTopDoor = transform.localPosition.y > 0f;
        int targetRow = isTopDoor ? row + 1 : row - 1;
        int targetCol = col;

        // ⭐ 라스트 룸(6-1) 특수 처리
        if (isTopDoor && row == 5)
        {
            targetRow = 6;
            targetCol = 1;   // 무조건 6-1로 보내기 (5-1이든 5-2든)
        }

        if (targetRow < 1 || targetRow > 6)
        {
            targetRoomId = null;
            Debug.LogWarning($"[Door] {roomId} 에서 유효하지 않은 targetRow: {targetRow}");
            return;
        }

        // row==6은 무조건 6-1만 존재
        if (targetRow == 6)
            targetRoomId = "6-1";
        else
            targetRoomId = $"{targetRow}-{targetCol}";

        Debug.Log($"[Door] AutoSetup: {roomId} → {(isTopDoor ? "TOP" : "BOTTOM")} → {targetRoomId}");
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        if (!col.CompareTag("Player")) return;

        player = col.GetComponent<PlayerController>();
        isPlayerInside = (player != null);

        // ✅ 잠긴 문이면 부딪히는 순간 잠김 사운드
        if (isPlayerInside && player.pv != null && player.pv.IsMine)
        {
            PlayLockedFx();
        }
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        if (!col.CompareTag("Player")) return;

        isPlayerInside = false;
        player = null;
    }

    private void Update()
    {
        if (!isPlayerInside || player == null) return;
        if (!player.pv.IsMine) return;

        if (Input.GetKeyDown(KeyCode.E))
            TryEnter();
    }

    // ------------------------------------------------------------------
    // 퍼즐에서 호출: 문 열기
    // ------------------------------------------------------------------
    public void Unlock()
    {
        if (!isLocked) return;

        // 네트워크 RPC 대신, 그냥 로컬로 열기
        RPC_OpenDoor_Local();
    }

    // 더 이상 PunRPC 아님 (로컬용 메서드)
    private void RPC_OpenDoor_Local()
    {
        if (isOpen) return;

        isLocked = false;
        isOpen = true;

        // ✅ 열림 FX는 “열림 확정 순간”에 한 번 실행
        PlayOpenFx();

        StartCoroutine(OpenDoorRoutine());
    }

    private System.Collections.IEnumerator OpenDoorRoutine()
    {
        while (Vector3.Distance(transform.localPosition, openPosition) > 0.01f)
        {
            transform.localPosition = Vector3.Lerp(
                transform.localPosition,
                openPosition,
                Time.deltaTime * openSpeed
            );
            yield return null;
        }

        transform.localPosition = openPosition;
    }

    public override void Interact(PhotonView pv)
    {
        TryEnter();
    }

    public void TryEnter()
    {
        if (isLocked)
        {
            Debug.Log("[Door] 🚫 잠겨있음 (퍼즐 필요)");
            return;
        }

        if (player == null)
        {
            Debug.Log("[Door] player null");
            return;
        }

        if (string.IsNullOrEmpty(targetRoomId))
        {
            Debug.LogWarning("[Door] targetRoomId 가 설정되지 않았습니다.");
            return;
        }

        MapManager.Instance.MovePlayerToRoom(player.gameObject, targetRoomId);
    }

    private void PlayOpenFx()
    {
        // ✅ 디버그: 뭐가 빠졌는지 바로 보이게
        Debug.Log($"[Door] PlayOpenFx audio={(audioSource != null)} unlockClip={(unlockSfx != null)} openClip={(openSfx != null)}");

        if (audioSource != null && unlockSfx != null) audioSource.PlayOneShot(unlockSfx);
        if (sr != null && openSprite != null) sr.sprite = openSprite;
        if (audioSource != null && openSfx != null) audioSource.PlayOneShot(openSfx);

        // 실제 통과는 연출 타이밍에 맞춰
        if (doorCollider != null) doorCollider.isTrigger = true;

        ToastUI.Instance?.Show("🔓 문이 열렸습니다!");
    }

    private void PlayLockedFx()
    {
        if (!isLocked) return;
        if (audioSource == null) return;
        if (lockedSfx == null) return;

        // 너무 자주 울리는 것 방지
        if (Time.time - lastLockedSfxTime < lockedSfxCooldown) return;
        lastLockedSfxTime = Time.time;

        audioSource.PlayOneShot(lockedSfx);
        ToastUI.Instance?.Show("🔒 잠겨있다… 퍼즐을 풀어야 해!");
    }

}
