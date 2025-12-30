using UnityEngine;
using UnityEngine.SceneManagement;

namespace MysteryHouse.Managers
{
    public class BgmManager : MonoBehaviour
    {
        public static BgmManager Instance { get; private set; }

        [Header("Scene Name")]
        [Tooltip("게임 씬 이름(유니티 Scene 이름과 동일)")]
        [SerializeField] private string gameSceneName = "GameScene";

        [Header("Audio Source")]
        [SerializeField] private AudioSource audioSource;

        [Header("GameScene BGM Clips (여러 개 넣으면 랜덤 1개 선택)")]
        [SerializeField] private AudioClip[] gameSceneBgmClips;

        private const string PREF_MUTE = "BGM_MUTED";
        private bool isMuted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.loop = true;
            audioSource.playOnAwake = false;

            isMuted = PlayerPrefs.GetInt(PREF_MUTE, 0) == 1;
            ApplyMute();

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // ✅ GameScene 진입 시 자동 재생(랜덤 1개 선택)
            if (scene.name == gameSceneName)
            {
                PlayRandomGameSceneBgm(forcePickNewClip: false);
            }
        }

        /// <summary>
        /// GameScene BGM을 랜덤으로 1개 선택해서 무한 루프로 재생.
        /// forcePickNewClip=true면 이미 재생 중이어도 새로 뽑음.
        /// </summary>
        public void PlayRandomGameSceneBgm(bool forcePickNewClip)
        {
            if (gameSceneBgmClips == null || gameSceneBgmClips.Length == 0)
            {
                Debug.LogWarning("[BgmManager] gameSceneBgmClips가 비어있습니다.");
                return;
            }

            // 이미 클립 있고 재생 중이면 굳이 안 바꿔도 됨(원하면 forcePickNewClip)
            if (!forcePickNewClip && audioSource.isPlaying && audioSource.clip != null)
            {
                ApplyMute();
                return;
            }

            // 랜덤 선택 (같은 것 연속 방지)
            AudioClip next = PickRandomClipAvoidSame(gameSceneBgmClips, audioSource.clip);
            audioSource.clip = next;

            audioSource.Play();
            ApplyMute();

            Debug.Log($"[BgmManager] GameScene BGM 재생: {(next != null ? next.name : "null")}");
        }

        private AudioClip PickRandomClipAvoidSame(AudioClip[] clips, AudioClip current)
        {
            if (clips.Length == 1) return clips[0];

            int safety = 20;
            while (safety-- > 0)
            {
                int idx = Random.Range(0, clips.Length);
                if (clips[idx] != current && clips[idx] != null)
                    return clips[idx];
            }

            // fallback
            return clips[Random.Range(0, clips.Length)];
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
            PlayerPrefs.SetInt(PREF_MUTE, isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMute();
        }

        public bool IsMuted() => isMuted;

        private void ApplyMute()
        {
            if (audioSource == null) return;
            audioSource.mute = isMuted;
        }
    }
}
