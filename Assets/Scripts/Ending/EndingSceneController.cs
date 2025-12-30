using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

namespace MysteryHouse.Managers
{
    public class EndingSceneController : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private TextMeshProUGUI subtitleText;   // 없어도 됨
        [SerializeField] private Image endingImage;              // Panel/EndingImage (선택)
        [SerializeField] private Image backgroundOverlay;        // (선택) Panel에 Image 하나 추가해서 연결

        [Header("Buttons")]
        [SerializeField] private Button backToTitleButton;
        [SerializeField] private Button skipButton;

        [Header("Typing")]
        [SerializeField, Range(0.005f, 0.2f)] private float charInterval = 0.03f;
        [SerializeField] private bool allowTapToSkip = true;

        [Header("Ending Visuals (선택)")]
        [SerializeField] private Sprite trueEndingSprite;
        [SerializeField] private Sprite badEndingSprite;

        [Header("Audio (선택)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip trueEndingBgm;
        [SerializeField] private AudioClip badEndingBgm;
        [SerializeField] private AudioClip typeTickSfx;
        [SerializeField, Range(0f, 1f)] private float typeTickVolume = 0.2f;

        [Header("Prompt UI")]
        [SerializeField] private GameObject promptLoadingGroup; // EndingPromptLoadingGroup
        [SerializeField] private TextMeshProUGUI promptText;    // EndingPromptText
        [SerializeField] private string loadingMessage = "엔딩 이미지 구상 중...";
        [SerializeField] private string promptLabel = "AI Ending Image Prompt";


        private Coroutine typingCo;
        private bool isTyping = false;
        private string fullStory = "";

        // Ollama prompt 표시용
        private bool promptReceived = false;
        private string endingImagePrompt = null;

        private void Awake()
        {
            if (audioSource == null) audioSource = FindObjectOfType<AudioSource>();

            if (backToTitleButton != null)
            {
                backToTitleButton.onClick.RemoveAllListeners();
                backToTitleButton.onClick.AddListener(OnClickBackToTitle);
            }

            if (skipButton != null)
            {
                skipButton.onClick.RemoveAllListeners();
                skipButton.onClick.AddListener(OnSkipPressed);
            }
        }

        private void Start()
        {
            if (titleText == null || bodyText == null)
            {
                Debug.LogError("[EndingSceneController] titleText/bodyText가 연결되지 않았습니다.");
                return;
            }

            // 1) 엔딩 UI 세팅 (진/배드)
            ApplyEndingPresentation();

            // 2) 타이핑 시작
            BeginTyping(fullStory);

            SetPromptLoading(true);
            SetPromptText(null);


            // 3) Ollama로 엔딩 이미지 프롬프트(영문 1~2문장) 요청 → UI에 표시
            if (OllamaClient.Instance != null && !string.IsNullOrWhiteSpace(fullStory))
            {
                StartCoroutine(RequestEndingImagePrompt());
            }
        }

        private void Update()
        {
            if (!allowTapToSkip) return;

            bool tap =
                (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                || Input.GetMouseButtonDown(0);

            if (!tap) return;

            // 타이핑 중일 때만 스킵
            if (isTyping) RevealAll();
        }

        // =========================================================
        // ✅ 엔딩 연출 적용 (진/배드)
        // =========================================================
        private void ApplyEndingPresentation()
        {
            // 너 프로젝트에서 쓰는 엔딩 저장소 기준(이미 너가 잘 되게 해둔 것)
            // - CoopEndingResult.LastEnding
            // - CoopEndingResult.EndingStory
            CoopEndingType type = CoopEndingResult.LastEnding;

            // Story
            if (!string.IsNullOrWhiteSpace(CoopEndingResult.EndingStory))
                fullStory = CoopEndingResult.EndingStory;
            else
                fullStory = "엔딩 스토리를 불러오지 못했습니다.\n하지만 당신의 선택은 이 집에 깊이 새겨졌습니다.";

            // Title / Subtitle
            if (type == CoopEndingType.TrueEnding)
            {
                titleText.text = "진 엔딩 : 함께 탈출";
                if (subtitleText != null) subtitleText.text = "서로를 끝까지 믿은 두 사람.";
            }
            else
            {
                titleText.text = "배드 엔딩 : 무너진 신뢰";
                if (subtitleText != null) subtitleText.text = "의심은 이 집을 더 어둡게 만들었다.";
            }

            // Image Sprite(선택)
            if (endingImage != null)
            {
                Sprite sprite = (type == CoopEndingType.TrueEnding) ? trueEndingSprite : badEndingSprite;
                if (sprite != null)
                {
                    endingImage.sprite = sprite;
                    endingImage.enabled = true;
                }
                else
                {
                    endingImage.enabled = false; // 아직 스프라이트 없으면 숨김
                }
            }

            // Overlay mood(선택)
            if (backgroundOverlay != null)
            {
                if (type == CoopEndingType.TrueEnding)
                    backgroundOverlay.color = new Color(0f, 0f, 0f, 0.15f);
                else
                    backgroundOverlay.color = new Color(0f, 0f, 0f, 0.45f);
            }

            // BGM(선택)
            if (audioSource != null)
            {
                AudioClip bgm = (type == CoopEndingType.TrueEnding) ? trueEndingBgm : badEndingBgm;
                if (bgm != null)
                {
                    audioSource.loop = true;
                    audioSource.clip = bgm;
                    audioSource.Play();
                }
            }
        }

        // =========================================================
        // ✅ 타이핑 / 스킵
        // =========================================================
        private void BeginTyping(string story)
        {
            if (bodyText == null) return;

            if (typingCo != null) StopCoroutine(typingCo);

            bodyText.text = "";
            typingCo = StartCoroutine(TypeRoutine(story));
        }

        private IEnumerator TypeRoutine(string story)
        {
            isTyping = true;

            if (string.IsNullOrEmpty(story))
            {
                bodyText.text = "";
                isTyping = false;
                yield break;
            }

            for (int i = 0; i < story.Length; i++)
            {
                bodyText.text += story[i];

                // 타이핑 SFX(선택) - 3글자에 1번 정도
                if (typeTickSfx != null && audioSource != null && (i % 3 == 0))
                    audioSource.PlayOneShot(typeTickSfx, typeTickVolume);

                yield return new WaitForSecondsRealtime(charInterval);
            }

            isTyping = false;

            // 타이핑 끝났으면 프롬프트가 이미 도착해있을 수 있음
            AppendPromptIfReady();
        }

        public void OnSkipPressed()
        {
            if (isTyping)
                RevealAll();
            // 이미 전체 표시 상태면 아무 것도 안 함 (원하면 여기서 타이틀로 보내도 됨)
        }

        private void RevealAll()
        {
            if (typingCo != null)
            {
                StopCoroutine(typingCo);
                typingCo = null;
            }

            bodyText.text = fullStory;
            isTyping = false;

            AppendPromptIfReady();
        }

        // =========================================================
        // ✅ Ollama: 엔딩 이미지 프롬프트(텍스트) 받아와서 표시
        // =========================================================
        private IEnumerator RequestEndingImagePrompt()
        {
            // 로딩 ON
            if (promptLoadingGroup != null)
            {
                SetPromptLoading(true);

                // 로딩 텍스트가 따로 있으면 여기서 바꿀 수 있음(없으면 무시됨)
                var loadingTMP = promptLoadingGroup.GetComponentInChildren<TextMeshProUGUI>(true);
                if (loadingTMP != null) loadingTMP.text = loadingMessage;
            }

            string promptTextRaw = null;

            yield return OllamaClient.Instance.GenerateEndingImagePrompt(
                fullStory,
                prompt => { promptTextRaw = prompt; }
            );

            // 로딩 OFF
            SetPromptLoading(false);

            if (string.IsNullOrWhiteSpace(promptTextRaw))
            {
                Debug.LogWarning("[EndingScene] 엔딩 이미지 프롬프트를 받지 못했습니다.");
                SetPromptText("프롬프트 생성 실패");
                yield break;
            }

            endingImagePrompt = promptTextRaw.Trim();
            promptReceived = true;

            Debug.Log("[EndingScene] 🎨 엔딩 이미지 프롬프트:\n" + endingImagePrompt);

            // ✅ UI에 별도 표시(추천)
            SetPromptText($"<size=18><color=#BBBBBB>※ {promptLabel}\n{endingImagePrompt}</color></size>");

            // (원하면) 스토리 텍스트에도 붙이기
            AppendPromptIfReady();
        }


        private void AppendPromptIfReady()
        {
            if (!promptReceived) return;
            if (bodyText == null) return;
            if (isTyping) return;

            // 중복 방지
            if (bodyText.text.Contains("AI Ending Image Prompt")) return;

            bodyText.text +=
                "\n\n<size=18><color=#BBBBBB>※ AI Ending Image Prompt\n" +
                endingImagePrompt +
                "</color></size>";
        }

        // =========================================================
        // ✅ 타이틀로 돌아가기 (Photon 정리 포함)
        // =========================================================
        public void OnClickBackToTitle()
        {
            StartCoroutine(ReturnToTitleRoutine());
        }

        private IEnumerator ReturnToTitleRoutine()
        {
            PhotonNetwork.AutomaticallySyncScene = false;

            if (PhotonNetwork.InRoom)
            {
                PhotonNetwork.LeaveRoom();
                while (PhotonNetwork.InRoom)
                    yield return null;
            }

            if (!PhotonNetwork.IsConnected)
            {
                PhotonNetwork.ConnectUsingSettings();
                while (PhotonNetwork.NetworkClientState != Photon.Realtime.ClientState.ConnectedToMaster)
                    yield return null;
            }

            SceneManager.LoadScene("MainScene");
        }

        private void SetPromptLoading(bool on)
        {
            if (promptLoadingGroup != null)
                promptLoadingGroup.SetActive(on);
        }

        private void SetPromptText(string text)
        {
            if (promptText == null) return;

            if (string.IsNullOrWhiteSpace(text))
            {
                promptText.gameObject.SetActive(false);
                promptText.text = "";
            }
            else
            {
                promptText.gameObject.SetActive(true);
                promptText.text = text;
            }
        }

    }
}
