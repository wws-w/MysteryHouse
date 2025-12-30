using System;
using System.Collections.Generic;
using UnityEngine;

namespace MysteryHouse.Managers
{
    public class RoundVisualManager : MonoBehaviour
    {
        public static RoundVisualManager Instance { get; private set; }

        [Header("이번 판에 랜덤으로 사용할 퍼즐/힌트 스프라이트 풀")]
        public Sprite[] puzzleSprites;
        public Sprite[] hintSprites;

        // floor: 1~6
        private Sprite[] chosenPuzzle = new Sprite[7];
        private Sprite[] chosenHint = new Sprite[7];

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// seedId(Host/Guest 동일) 기반으로 이번 판의 스프라이트 조합을 결정론적으로 뽑는다.
        /// </summary>
        public void PrepareForSeed(string seedId)
        {
            if (string.IsNullOrEmpty(seedId))
                seedId = "DEFAULT_SEED";

            int seed = StableHash(seedId);

            // 퍼즐/힌트 각각 “층별 1개” 고정 배치니까 1~6층용 6개씩 뽑아두기
            var puzzleBag = BuildShuffledBag(puzzleSprites, seed ^ 0x13579BDF);
            var hintBag = BuildShuffledBag(hintSprites, seed ^ 0x2468ACE0);

            for (int floor = 1; floor <= 6; floor++)
            {
                chosenPuzzle[floor] = GetFromBag(puzzleBag, floor - 1);
                chosenHint[floor] = GetFromBag(hintBag, floor - 1);
            }

            Debug.Log($"[RoundVisualManager] PrepareForSeed 완료 seedId={seedId}");
        }

        public Sprite GetPuzzleSprite(int floor)
        {
            if (floor < 1 || floor > 6) return null;
            return chosenPuzzle[floor];
        }

        public Sprite GetHintSprite(int floor)
        {
            if (floor < 1 || floor > 6) return null;
            return chosenHint[floor];
        }

        // -------------------------
        // 내부 유틸
        // -------------------------
        private static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                for (int i = 0; i < s.Length; i++)
                    h = h * 31 + s[i];
                return h;
            }
        }

        private static List<Sprite> BuildShuffledBag(Sprite[] src, int seed)
        {
            var list = new List<Sprite>();
            if (src == null || src.Length == 0) return list;

            list.AddRange(src);

            // Fisher–Yates shuffle (결정론)
            var rng = new System.Random(seed);
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        private static Sprite GetFromBag(List<Sprite> bag, int index)
        {
            if (bag == null || bag.Count == 0) return null;
            // 스프라이트가 6개보다 적어도 돌아가게
            return bag[index % bag.Count];
        }
    }
}
