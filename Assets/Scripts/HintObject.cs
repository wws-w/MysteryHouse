using Photon.Pun;
using UnityEngine;

public class HintObject : Interactable
{
    [TextArea] public string hintText;
    public string roomId;

    [Header("Visual (Optional)")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
    }

    public void ApplySprite(Sprite sprite)
    {
        if (spriteRenderer == null) return;
        if (sprite == null) return;
        spriteRenderer.sprite = sprite;
    }

    public override void Interact(PhotonView playerView)
    {
        if (!playerView.IsMine) return;

        if (HintUIManager.Instance == null)
        {
            Debug.LogWarning("[HintObject] HintUIManager.Instance 없음");
            return;
        }

        HintUIManager.Instance.ShowHint(hintText, roomId);
    }
}
