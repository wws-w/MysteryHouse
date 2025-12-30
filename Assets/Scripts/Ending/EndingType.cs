using UnityEngine;

namespace MysteryHouse.Managers
{
    /// <summary>
    /// 2인 협동 엔딩 타입
    /// </summary>
    public enum CoopEndingType
    {
        TrueEnding,
        BadEnding
    }

    /// <summary>
    /// 씬이 바뀌어도 유지되는 협동 엔딩 결과
    /// </summary>
    public static class CoopEndingResult
    {
        public static CoopEndingType LastEnding = CoopEndingType.TrueEnding;
        public static string EndingStory = "";
    }
}
