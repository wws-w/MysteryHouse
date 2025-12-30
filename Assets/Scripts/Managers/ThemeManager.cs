using UnityEngine;

namespace MysteryHouse.Managers
{
    public enum StoryTheme
    {
        Laboratory,
        Prison,
        Basement,
        Warehouse,
    }

    public class ThemeManager : MonoBehaviour
    {
        public static ThemeManager Instance { get; private set; }

        [Header("랜덤 테마 풀(여기서만 뽑음)")]
        [SerializeField]
        private StoryTheme[] themePool =
        {
            StoryTheme.Laboratory,
            StoryTheme.Prison,
            StoryTheme.Basement,
            StoryTheme.Warehouse
        };

        public StoryTheme CurrentTheme { get; private set; } = StoryTheme.Laboratory;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public StoryTheme PickRandomTheme()
        {
            if (themePool == null || themePool.Length == 0)
                themePool = new[] { StoryTheme.Laboratory };

            CurrentTheme = themePool[Random.Range(0, themePool.Length)];
            Debug.Log($"[ThemeManager] 🎲 Random Theme = {CurrentTheme}");
            return CurrentTheme;
        }

        public void SetTheme(StoryTheme theme)
        {
            CurrentTheme = theme;
            Debug.Log($"[ThemeManager] Theme set by Host = {CurrentTheme}");
        }

        public static string ThemeToEnglish(StoryTheme theme) => theme switch
        {
            StoryTheme.Laboratory => "abandoned research laboratory",
            StoryTheme.Prison => "old underground prison",
            StoryTheme.Basement => "sealed basement under a mansion",
            StoryTheme.Warehouse => "dark storage warehouse",
            _ => "mysterious house"
        };
    }
}
