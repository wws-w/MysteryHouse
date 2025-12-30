using UnityEngine;
using Photon.Pun;

public class PlayerController : MonoBehaviourPun, IPunObservable
{
    [Header("Movement")]
    public float moveSpeed = 4f;
    private Rigidbody2D rb;
    private Vector2 moveInput;

    [Header("Joystick")]
    [SerializeField] public Joystick joystick;   // 🔥 외부 접근 보호
    public Joystick Joystick => joystick;        // 🔥 Public Getter 추가

    [Header("Interaction")]
    private Interactable currentInteractable;

    [Header("Photon")]
    public PhotonView pv;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        pv = GetComponent<PhotonView>();

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
    }

    private void Start()
    {
        // 🔹 내 캐릭터가 아니면 Physics 비활성화
        if (!pv.IsMine)
        {
            if (rb != null)
                rb.isKinematic = true;
            return;
        }

        // 🔹 조이스틱 자동 연결
        if (joystick == null)
            joystick = FindAnyObjectByType<Joystick>();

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

    private void Update()
    {
        if (!pv.IsMine) return;

        float h = joystick != null ? joystick.Horizontal : Input.GetAxisRaw("Horizontal");
        float v = joystick != null ? joystick.Vertical : Input.GetAxisRaw("Vertical");

        moveInput = new Vector2(h, v).normalized;

        // 퍼즐 UI 열려 있으면 상호작용 키 무시
        if (PuzzleUIManager.Instance != null &&
            PuzzleUIManager.Instance.gameObject.activeInHierarchy &&
            PuzzleUIManager.Instance.puzzlePanel.activeSelf)   // puzzlePanel은 public 또는 프로퍼티로
        {
            return;
        }

        // 그 외 상황에서만 E로 상호작용
        if (Input.GetKeyDown(KeyCode.E))
        {
            TryInteract();
        }
    }

    private void FixedUpdate()
    {
        if (!pv.IsMine || rb == null) return;
        rb.velocity = moveInput * moveSpeed;
    }

    // ────────────────────────────────
    // Interaction
    // ────────────────────────────────
    public void SetCurrentInteractable(Interactable target)
    {
        if (!pv.IsMine) return;
        currentInteractable = target;
    }

    public void ClearCurrentInteractable()
    {
        if (!pv.IsMine) return;
        currentInteractable = null;
    }

    private void TryInteract()
    {
        if (!pv.IsMine) return;

        Debug.Log($"[PlayerController] TryInteract 호출 / currentInteractable = {currentInteractable}");

        if (currentInteractable != null)
            currentInteractable.Interact(pv);
    }


    public void OnInteractButtonPressed()
    {
        Debug.Log("[PlayerController] Interact 버튼 눌림");
        TryInteract();
    }

    public bool HasInteractable => currentInteractable != null;

    // ────────────────────────────────
    // Photon Sync
    // ────────────────────────────────
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (rb == null) return;

        if (stream.IsWriting)
        {
            stream.SendNext(rb.position);
        }
        else
        {
            rb.position = (Vector2)stream.ReceiveNext();
        }
    }

    // ────────────────────────────────
    // External Setter (자동 세팅용)
    // ────────────────────────────────
    public void SetJoystick(Joystick js)
    {
        joystick = js;
    }
}
