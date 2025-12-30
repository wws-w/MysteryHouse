using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using MysteryHouse.DataModels;

namespace MysteryHouse.Managers
{
    public class AIManager : MonoBehaviour
    {
        public static AIManager Instance { get; private set; }

        public bool isDataLoaded = false;
        private GameSeedData currentSeed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public GameSeedData CreateSeedBase(string story)
        {
            Debug.Log("[AIManager] CreateSeedBase() 호출됨");

            if (string.IsNullOrEmpty(story))
                story = "Two explorers find themselves in a mysterious house filled with puzzles.";

            GameSeedData seed = new GameSeedData
            {
                seed_id = Guid.NewGuid().ToString(),
                ending_story = "",
                rooms = new List<RoomData>(),
                puzzles = new List<PuzzleData>(),
                items = new List<ItemData>()
            };

            seed.rooms.Add(new RoomData { room_id = "1-1" });
            seed.rooms.Add(new RoomData { room_id = "1-2" });
            seed.rooms.Add(new RoomData { room_id = "2-1" });
            seed.rooms.Add(new RoomData { room_id = "2-2" });
            seed.rooms.Add(new RoomData { room_id = "3-1" });
            seed.rooms.Add(new RoomData { room_id = "3-2" });
            seed.rooms.Add(new RoomData { room_id = "4-1" });
            seed.rooms.Add(new RoomData { room_id = "4-2" });
            seed.rooms.Add(new RoomData { room_id = "5-1" });
            seed.rooms.Add(new RoomData { room_id = "5-2" });
            seed.rooms.Add(new RoomData { room_id = "6-1" });

            seed.items.Add(new ItemData
            {
                item_id = "ITEM_KEY_1",
                room_id = "4-1",
                item_name = "Rusty Key",
                description = "Looks old but useful."
            });

            currentSeed = seed;
            isDataLoaded = true;
            return seed;
        }

        // =====================================================================
        // ✅ 핵심: (1) hint 사용 (2) 답 4자리 강제 (3) 퍼즐방/힌트방 고정 패턴
        // =====================================================================
        public IEnumerator BuildSeedWithAIPuzzles(string story, Action<GameSeedData> onComplete)
        {
            Debug.Log("[AIManager] BuildSeedWithAIPuzzles() 호출됨");

            GameSeedData seed = CreateSeedBase(story);

            List<PuzzleData> aiPuzzles = null;

            yield return OllamaClient.Instance.GeneratePuzzleJsonFromStory(story, raw =>
            {
                if (string.IsNullOrEmpty(raw))
                {
                    Debug.LogWarning("[AIManager] 퍼즐 JSON이 비어 있음 → 기본 퍼즐로 대체");
                    return;
                }

                aiPuzzles = OllamaClient.Instance.ParsePuzzleList(raw);
            });

            // 1) 풀 만들기 (Ollama 결과 정리)
            List<PuzzleData> pool = new List<PuzzleData>();

            if (aiPuzzles != null && aiPuzzles.Count > 0)
            {
                int idx = 0;
                foreach (var src in aiPuzzles)
                {
                    if (src == null) continue;

                    string title = string.IsNullOrWhiteSpace(src.puzzle_title) ? "수수께끼" : src.puzzle_title.Trim();

                    string question = string.IsNullOrWhiteSpace(src.question)
                        ? null
                        : src.question.Trim();

                    string desc = string.IsNullOrWhiteSpace(src.puzzle_description)
                        ? ""
                        : src.puzzle_description.Trim();

                    string hint = string.IsNullOrWhiteSpace(src.hint)
                        ? ""
                        : src.hint.Trim();

                    if (string.IsNullOrWhiteSpace(question))
                        question = "문에 입력할 4자리 숫자는 무엇일까?";

                    if (string.IsNullOrWhiteSpace(hint))
                    {
                        hint = string.IsNullOrWhiteSpace(desc)
                            ? "힌트 텍스트 안의 규칙(횟수/순서/치환/계산)만으로 뒤 2자리를 도출해 보세요."
                            : $"이 힌트 텍스트 안의 단서로 '{desc}'를 해석해 보세요.";
                    }

                    string answer4 = NormalizeAnswerTo4Digits(src.puzzle_answer);

                    pool.Add(new PuzzleData
                    {
                        puzzle_id = string.IsNullOrWhiteSpace(src.puzzle_id) ? $"PZ_RAW_{idx + 1}" : src.puzzle_id.Trim(),
                        room_id = src.room_id,
                        puzzle_title = title,
                        question = question,
                        puzzle_description = desc,
                        hint = hint,
                        puzzle_answer = answer4
                    });

                    idx++;
                }

                Debug.Log($"[AIManager] Ollama 퍼즐 풀 개수 = {pool.Count}");
            }

            // 2) 풀이 비면 기본 풀
            if (pool.Count == 0)
            {
                Debug.LogWarning("[AIManager] AI 퍼즐 없음 → 기본 퍼즐 풀 생성(4자리)");

                pool.Add(MakeBase("PZ_BASE_1", "낡은 현관 비밀번호", "문에 입력할 4자리 숫자는?", "벽 낙서에 ‘04/23’ 같은 표기가 남아 있다.", "월/일을 그대로 붙이면 된다.", "0423"));
                pool.Add(MakeBase("PZ_BASE_2", "실험 기록의 번호", "기록지의 4자리 번호는?", "찢어진 기록지에 2자리 숫자 2개가 따로 보인다.", "두 숫자를 위→아래 순서로 이어 붙여라.", "2719"));
                pool.Add(MakeBase("PZ_BASE_3", "감방의 규칙", "잠금장치 4자리 코드는?", "벽의 선(—) 개수와 점(.) 개수가 반복된다.", "점은 1, 선은 5로 바꿔 합산해라.", "1551"));
                pool.Add(MakeBase("PZ_BASE_4", "창고의 라벨", "상자의 4자리 코드는?", "라벨에 ‘A-12 / B-34’처럼 적혀있다.", "숫자만 추려서 순서대로.", "1234"));
                pool.Add(MakeBase("PZ_BASE_5", "지하실의 전등", "깜빡임이 의미하는 4자리 숫자는?", "짧게 2번, 길게 1번… 같은 패턴이 있다.", "짧음=1, 김=0으로 해석해라.", "1101"));
                pool.Add(MakeBase("PZ_BASE_FINAL", "최종 선택의 문", "마지막 4자리 숫자는?", "두 사람이 각자 가진 단서를 합쳐야 한다.", "앞 두 자리는 A, 뒤 두 자리는 B가 말해준다.", "9090"));
            }

            // 3) ✅ 퍼즐 방 고정 패턴 (절대 유지)
            string[] puzzleRooms = { "1-1", "2-2", "3-1", "4-2", "5-1" };
            string finalRoom = "6-1";

            List<PuzzleData> finalList = new List<PuzzleData>();
            int counter = 0;

            for (int i = 0; i < puzzleRooms.Length; i++)
            {
                PuzzleData src = pool[i % pool.Count];
                string roomId = puzzleRooms[i];

                counter++;

                string hint = string.IsNullOrWhiteSpace(src.hint) ? "" : src.hint.Trim();
                if (hint == src.question) hint = "단서의 ‘규칙/순서/변환’을 찾아 숫자로 바꿔보세요.";

                finalList.Add(new PuzzleData
                {
                    puzzle_id = $"PZ_{counter}",
                    room_id = roomId,
                    puzzle_title = $"{roomId} - {src.puzzle_title}",
                    question = src.question,
                    puzzle_description = src.puzzle_description,
                    hint = hint,
                    puzzle_answer = NormalizeAnswerTo4Digits(src.puzzle_answer),
                    is_final = false
                });
            }

            // 6-1 최종 퍼즐
            // ✅✅✅ [원상복구 핵심] puzzle_id를 PZ_FINAL 같은 걸로 만들지 말고, 프로젝트에서 쓰던 FINAL_1로 유지
            PuzzleData srcFinal = pool[Mathf.Clamp(pool.Count - 1, 0, pool.Count - 1)];

            finalList.Add(new PuzzleData
            {
                puzzle_id = "FINAL_1",              // ✅ 원복
                room_id = finalRoom,
                puzzle_title = $"마지막 퍼즐 - {srcFinal.puzzle_title}",
                question = string.IsNullOrWhiteSpace(srcFinal.question) ? "마지막 4자리 숫자는?" : srcFinal.question,
                puzzle_description = srcFinal.puzzle_description,
                hint = string.IsNullOrWhiteSpace(srcFinal.hint) ? "두 사람이 얻은 단서를 합쳐 최종 숫자를 만들어라." : srcFinal.hint,
                puzzle_answer = NormalizeAnswerTo4Digits(srcFinal.puzzle_answer),
                is_final = true
            });

            seed.puzzles = finalList;

            Debug.Log($"[AIManager] Seed.puzzles 최종 개수 = {seed.puzzles.Count}");
            foreach (var p in seed.puzzles)
            {
                Debug.Log($"[AIManager] puzzle_id={p.puzzle_id}, room={p.room_id}, q={p.question}, hint={p.hint}, ans={p.puzzle_answer}");
            }

            currentSeed = seed;
            isDataLoaded = true;
            onComplete?.Invoke(seed);
        }

        private PuzzleData MakeBase(string id, string title, string q, string desc, string hint, string ans4)
        {
            return new PuzzleData
            {
                puzzle_id = id,
                puzzle_title = title,
                question = q,
                puzzle_description = desc,
                hint = hint,
                puzzle_answer = NormalizeAnswerTo4Digits(ans4)
            };
        }

        // ✅ 어떤 입력이 와도 4자리 숫자로 정규화
        private string NormalizeAnswerTo4Digits(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return MakeRandom4Digits();

            StringBuilder sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsDigit(c)) sb.Append(c);
            }

            string digits = sb.ToString();

            if (digits.Length == 4) return digits;
            if (digits.Length > 4) return digits.Substring(0, 4);
            if (digits.Length > 0) return digits.PadLeft(4, '0');

            return MakeRandom4Digits();
        }

        // ✅✅✅ [수정 2] 무조건 0~9 랜덤 4자리 (0~4 같은 제한 절대 없음)
        private string MakeRandom4Digits()
        {
            int d0 = UnityEngine.Random.Range(0, 10);
            int d1 = UnityEngine.Random.Range(0, 10);
            int d2 = UnityEngine.Random.Range(0, 10);
            int d3 = UnityEngine.Random.Range(0, 10);
            return $"{d0}{d1}{d2}{d3}";
        }

        public void ApplyReceivedSeed(GameSeedData seed)
        {
            currentSeed = seed;
            isDataLoaded = true;

            Debug.Log("[AIManager] Host로부터 Seed 수신 완료");
        }

        public GameSeedData GetGameSeedData()
        {
            return currentSeed;
        }

        // (MapManager에서 쓰라고) 퍼즐방 ↔ 힌트방 매핑
        public static string GetHintRoomId(string puzzleRoomId)
        {
            return puzzleRoomId switch
            {
                "1-1" => "1-2",
                "2-2" => "2-1",
                "3-1" => "3-2",
                "4-2" => "4-1",
                "5-1" => "5-2",
                _ => null,
            };
        }

        public string FindPuzzleAnswerByRoomId(string roomId)
        {
            if (currentSeed == null || currentSeed.puzzles == null) return null;

            for (int i = 0; i < currentSeed.puzzles.Count; i++)
            {
                var p = currentSeed.puzzles[i];
                if (p == null) continue;
                if (p.room_id == roomId) return p.puzzle_answer;
            }
            return null;
        }

        public string FindLinkedPuzzleAnswerFromHintRoom(string hintRoomId)
        {
            if (string.IsNullOrWhiteSpace(hintRoomId)) return null;

            // 힌트방(예: "3-2") → 같은 층 퍼즐방(예: "3-1")으로 변환
            string puzzleRoomId = GetPuzzleRoomIdFromHintRoom(hintRoomId);
            if (string.IsNullOrWhiteSpace(puzzleRoomId))
                return null;

            return FindPuzzleAnswerByRoomId(puzzleRoomId);
        }

        public static string GetPuzzleRoomIdFromHintRoom(string hintRoomId)
        {
            if (string.IsNullOrWhiteSpace(hintRoomId)) return null;

            var parts = hintRoomId.Split('-');
            if (parts.Length != 2) return null;

            if (!int.TryParse(parts[0], out int floor)) return null;
            if (!int.TryParse(parts[1], out int col)) return null;

            if (floor == 6) return null; // 6층 힌트방 없음

            int otherCol = (col == 1) ? 2 : 1;
            return $"{floor}-{otherCol}";
        }


    }
}
