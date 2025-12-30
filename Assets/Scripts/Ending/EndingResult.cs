using UnityEngine;

namespace MysteryHouse.Managers
{
    public enum EndingType
    {
        TrueEnding,
        BadEnding
    }

    /// <summary>
    /// 어떤 엔딩으로 끝났는지 & 엔딩 스토리를 씬 넘어가도 유지하는 전역 저장소
    /// </summary>
    public static class EndingResult
    {
        public static EndingType LastEnding = EndingType.TrueEnding;
        public static string EndingStory = "";
    }
}
