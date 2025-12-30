using System;
using System.Collections;
using System.Collections.Generic;
using System.Text; // ✅ [ADD]
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using MysteryHouse.DataModels;
using System.Text.RegularExpressions;
using MysteryHouse.UI;
using MysteryHouse.Managers;

namespace MysteryHouse.Managers
{
    public class GameSceneManager : MonoBehaviourPunCallbacks
    {
        public static GameSceneManager Instance { get; private set; }

        [Header("Managers")]
        public MapManager mapManager;
        public AIManager aiManager;
        public OllamaClient ollamaClient;
        public LoadingScreenUI loadingUI;

        [Header("Player")]
        public GameObject playerPrefab;

        private const string GAME_SEED_KEY = "GAME_SEED";
        private GameSeedData gameSeed;

        // ─────────────────────────────────────────────
        // Theme (영문 표준) + 한글 표시/프롬프트용 매핑
        // ─────────────────────────────────────────────
        [Serializable]
        private struct ThemeInfo
        {
            public string id;
            public string en;
            public string ko;
        }

        private static readonly ThemeInfo[] ThemeTable =
        {
            new ThemeInfo { id = "LAB",       en = "Laboratory", ko = "실험실" },
            new ThemeInfo { id = "PRISON",    en = "Prison",     ko = "감옥" },
            new ThemeInfo { id = "BASEMENT",  en = "Basement",   ko = "지하실" },
            new ThemeInfo { id = "WAREHOUSE", en = "Warehouse",  ko = "창고" },
        };

        private readonly string[] themePool =
        {
            "Laboratory", "Prison", "Basement", "Warehouse"
        };

        // ✅ 퍼즐방 패턴 (절대 유지)
        private static readonly HashSet<string> RequiredPuzzleRooms = new HashSet<string>
        {
            "1-1","2-2","3-1","4-2","5-1","6-1"
        };

        // ✅ CleanStory에서 JSON 파싱용
        [Serializable]
        private class StoryJsonForParse
        {
            public string theme_id;
            public string theme_name;
            public string story;
            public string ending_story;
        }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (mapManager == null) mapManager = FindObjectOfType<MapManager>();
            if (aiManager == null) aiManager = FindObjectOfType<AIManager>();
            if (loadingUI == null) loadingUI = FindObjectOfType<LoadingScreenUI>();
        }

        private IEnumerator Start()
        {
            Debug.Log("[GameSceneManager] Start() 진입");

            loadingUI?.Show("AI가 방을 준비 중입니다...");

            while (!PhotonNetwork.IsConnectedAndReady)
                yield return null;

            if (PhotonNetwork.IsMasterClient)
                StartCoroutine(HostFlow());
            else
                StartCoroutine(GuestFlow());
        }

        private IEnumerator HostFlow()
        {
            Debug.Log("[GameSceneManager] HOST MODE 시작");

            LoadingScreenUI.Instance?.Show("AI가 스토리와 퍼즐을 준비 중입니다...");

            string themeEn = PickRandomTheme();
            ThemeInfo theme = ResolveTheme(themeEn);
            string themeKo = theme.ko;

            Debug.Log($"[GameSceneManager] HOST 테마 선택 = {theme.en} ({theme.ko})");

            LoadingScreenUI.Instance?.SetMessage("스토리를 생성하는 중...");

            string storyPrompt = BuildStoryPrompt(themeKo);
            string story = null;

            yield return StartCoroutine(ollamaClient.GenerateText(storyPrompt, result =>
            {
                story = CleanStory(result);

                if (string.IsNullOrWhiteSpace(story))
                    story = "안개 낀 밤, 낯선 공간에서 두 사람은 서로 다른 문 앞에 서 있었다...";
            }));

            Debug.Log("[GameSceneManager] HOST 스토리 생성 완료");

            LoadingScreenUI.Instance?.SetMessage("퍼즐과 힌트를 생성하는 중...");

            GameSeedData builtSeed = null;
            yield return StartCoroutine(aiManager.BuildSeedWithAIPuzzles(story, seed =>
            {
                builtSeed = seed;
            }));

            if (builtSeed == null)
            {
                Debug.LogError("[GameSceneManager] HOST Seed 생성 실패 (builtSeed=null)");
                yield break;
            }

            // ✅✅✅ [ADD] 스토리 힌트 보강(너 코드 유지)
            LoadingScreenUI.Instance?.SetMessage("스토리 힌트를 보강하는 중...");

            string patternSeed = BuildPatternHintSeed(builtSeed.puzzles);
            string objectSeed = BuildThemeObjectHintSeed(themeKo);
            string enrichPrompt = BuildStoryEnrichPrompt(themeKo, story, patternSeed, objectSeed);

            string enrichedStory = null;
            yield return StartCoroutine(ollamaClient.GenerateText(enrichPrompt, result =>
            {
                enrichedStory = CleanStory(result);
            }));

            if (!string.IsNullOrWhiteSpace(enrichedStory))
                story = enrichedStory;
            // ✅✅✅ [ADD END]

            builtSeed.theme = themeKo;
            builtSeed.story = story;

            EnforcePuzzleRoomPattern(builtSeed);

            gameSeed = builtSeed;

            Debug.Log("[GameSceneManager] HOST Seed 생성 완료");

            // ✅✅✅ 핵심 변경 1) 브로드캐스트를 먼저 (원본 A+B 단서 보존)
            BroadcastSeedData(gameSeed);
            Debug.Log("[GameSceneManager] HOST Seed 브로드캐스트 완료");

            // ✅✅✅ 핵심 변경 2) 로컬에서는 플레이어A 단서만 남기기 (UI 안 건드려도 2줄 문제 해결)
            StripCluesForThisClient(gameSeed, isPlayerA: true);

            // ✅✅✅ 핵심 변경 3) 로컬 필터 후 적용
            aiManager?.ApplyReceivedSeed(gameSeed);

            LoadingScreenUI.Instance?.SetMessage("맵을 배치하는 중...");

            mapManager.Initialize(gameSeed);
            mapManager.GenerateMap();

            LoadingScreenUI.Instance?.SetMessage("플레이어를 배치하는 중...");
            yield return StartCoroutine(SpawnRoutine());

            ShowStoryBriefIfPossible();

            yield return new WaitForSeconds(0.3f);
            LoadingScreenUI.Instance?.Hide();
        }


        private IEnumerator GuestFlow()
        {
            Debug.Log("[GameSceneManager] GUEST MODE 시작");

            LoadingScreenUI.Instance?.Show("호스트가 방을 준비 중입니다...");
            LoadingScreenUI.Instance?.SetMessage("시드를 동기화하는 중...");

            yield return StartCoroutine(WaitForSeed());

            Debug.Log("[GameSceneManager] GUEST Seed 수신 완료");

            if (gameSeed == null)
            {
                Debug.LogError("[GameSceneManager] GUEST gameSeed가 null 입니다.");
                yield break;
            }

            if (!string.IsNullOrWhiteSpace(gameSeed.theme))
                Debug.Log($"[GameSceneManager] GUEST 테마 적용 = {gameSeed.theme}");

            EnforcePuzzleRoomPattern(gameSeed);

            // ✅✅✅ 핵심 변경) Apply 전에 로컬에서는 플레이어B 단서만 남기기
            StripCluesForThisClient(gameSeed, isPlayerA: false);

            aiManager?.ApplyReceivedSeed(gameSeed);

            LoadingScreenUI.Instance?.SetMessage("맵을 배치하는 중...");

            mapManager.Initialize(gameSeed);
            mapManager.GenerateMap();

            LoadingScreenUI.Instance?.SetMessage("플레이어를 배치하는 중...");
            yield return StartCoroutine(SpawnRoutine());

            ShowStoryBriefIfPossible();

            yield return new WaitForSeconds(0.3f);
            LoadingScreenUI.Instance?.Hide();
        }


        private void BroadcastSeedData(GameSeedData seed)
        {
            string json = JsonUtility.ToJson(seed);

            ExitGames.Client.Photon.Hashtable table = new ExitGames.Client.Photon.Hashtable();
            table[GAME_SEED_KEY] = json;

            PhotonNetwork.CurrentRoom.SetCustomProperties(table);

            Debug.Log("[GameSceneManager] Seed 브로드캐스트 완료 (CustomProperties)");
        }

        private IEnumerator WaitForSeed()
        {
            Debug.Log("[GameSceneManager] WaitForSeed() 시작");

            while (true)
            {
                var room = PhotonNetwork.CurrentRoom;
                if (room != null &&
                    room.CustomProperties != null &&
                    room.CustomProperties.TryGetValue(GAME_SEED_KEY, out object jsonObj))
                {
                    string json = jsonObj as string;
                    if (!string.IsNullOrEmpty(json))
                    {
                        gameSeed = JsonUtility.FromJson<GameSeedData>(json);
                        Debug.Log("[GameSceneManager] WaitForSeed() → Seed 파싱 성공");
                        yield break;
                    }
                }
                yield return null;
            }
        }

        private IEnumerator SpawnRoutine()
        {
            while (!mapManager.IsMapReady)
                yield return null;

            string targetRoomId = PhotonNetwork.IsMasterClient ? "1-1" : "1-2";

            if (!mapManager.TryGetRoomCenter(targetRoomId, out Vector3 spawnPos))
            {
                spawnPos = Vector3.zero;
                Debug.LogWarning($"[Spawn] Room {targetRoomId} 위치 없음 → (0,0,0) 스폰");
            }

            PhotonNetwork.Instantiate("PlayerPrefab", spawnPos, Quaternion.identity);

            Debug.Log($"[Spawn] {(PhotonNetwork.IsMasterClient ? "HOST" : "GUEST")} → {targetRoomId} 방에 스폰됨");
        }

        private string PickRandomTheme()
        {
            return themePool[UnityEngine.Random.Range(0, themePool.Length)];
        }

        private static ThemeInfo ResolveTheme(string themeEn)
        {
            if (string.IsNullOrWhiteSpace(themeEn))
                return new ThemeInfo { id = "UNKNOWN", en = "Unknown", ko = "미지의 공간" };

            for (int i = 0; i < ThemeTable.Length; i++)
            {
                if (string.Equals(ThemeTable[i].en, themeEn, StringComparison.OrdinalIgnoreCase))
                    return ThemeTable[i];
            }

            return new ThemeInfo { id = "UNKNOWN", en = themeEn, ko = themeEn };
        }

        private string BuildStoryPrompt(string themeKo)
        {
            return
        $@"너는 게임 UI에 그대로 출력될 '스토리 본문 텍스트'만 생성한다.
이 출력은 사람과 대화하는 답변이 아니다. 설명/인사/서두/제목/형식 안내가 섞이면 실패다.

배경 테마: {themeKo}

절대 금지:
- 영문 알파벳(A~Z, a~z) 한 글자라도 출력
- 'Title', 'Background', 'Story', 'Sentences', 'Here is', 'Thank you' 같은 표현
- '다음', '아래', '설명', '규칙', '요약', '배경 스토리', '스토리:' 같은 안내/메타 문장
- JSON, 중괄호, 따옴표, 번호목록, 불릿, 콜론으로 시작하는 형식(예: '제목: ~~')

작성 규칙:
- 반드시 한국어만 사용
- 6~10문장
- 오직 사건/상황 묘사만 (독자/플레이어에게 말 걸지 마라)
- 숫자 자물쇠에 영감을 줄 모티프 2~3개를 자연스럽게 암시하되, 정답/비밀번호는 직접 말하지 마라
- 두 사람이 서로 다른 방에서 정보를 공유해야 진행되는 분위기를 담아라

출력: 본문만.";
        }

        // ✅✅✅ [ADD] 스토리 보강 프롬프트 (패턴+오브젝트 힌트 삽입)
        private string BuildStoryEnrichPrompt(string themeKo, string baseStory, string patternSeed, string objectSeed)
        {
            return
$@"너는 게임 UI에 그대로 출력될 '한국어 스토리 본문'을 편집한다.

목표:
- 아래 [기본 스토리]의 분위기/사건 흐름을 유지한다.
- 스토리 안에 힌트를 자연스럽게 섞어 넣는다.

힌트 구성(반드시 둘 다):
- [패턴 힌트]에서 최소 3개 이상을 사건/묘사 속에 녹여라.
- [오브젝트 힌트]에서 최소 3개 이상을 사건/묘사 속에 녹여라.

절대 금지:
- 정답 숫자 직접 언급, 비밀번호 공개
- 메타 설명(규칙/요약/제목/형식 안내)
- 영문 알파벳(A~Z)

작성 규칙:
- 반드시 한국어만
- 8~12문장
- 오직 사건/상황 묘사만
- '이게 힌트다'처럼 티 내지 말 것

테마: {themeKo}

[패턴 힌트]
{patternSeed}

[오브젝트 힌트]
{objectSeed}

[기본 스토리]
{baseStory}

출력: 최종 스토리 본문만.";
        }

        // ✅✅✅ [ADD] 테마별 오브젝트 힌트 시드
        private string BuildThemeObjectHintSeed(string themeKo)
        {
            switch (themeKo)
            {
                case "감옥":
                    return
@"테마 오브젝트 소재:
- 수감번호 명찰/팔찌, 감방 문패, 점호 시간표, 교대 기록, 철문 각인
- 쇠사슬 고리 수, 발자국 횟수 같은 '세는 단서'";

                case "창고":
                    return
@"테마 오브젝트 소재:
- 박스 라벨(구역/행/열), 팔레트 번호, 출고 시간표, 재고 체크표, 랙 구획 번호
- 봉인 스티커 수, 테이프 감긴 횟수 같은 '세는 단서'";

                case "실험실":
                    return
@"테마 오브젝트 소재:
- 시약 라벨(농도/비율), 실험 로그 날짜, 계기판 눈금, 샘플 보관함 번호, 경고등 점멸
- 스위치 위치/눈금 관계 같은 '관계 단서'";

                case "지하실":
                    return
@"테마 오브젝트 소재:
- 차단기 번호, 계단 층수 표식, 오래된 달력의 찢긴 자리, 누수 자국의 반복 무늬
- 물방울 리듬 같은 '패턴 단서'";

                default:
                    return
@"테마 오브젝트 소재:
- 라벨/번호판/시간표/반복 무늬/대칭 구조 등";
            }
        }

        // ✅✅✅ [ADD] 퍼즐 리스트 → 패턴 힌트 시드 문자열
        private string BuildPatternHintSeed(List<PuzzleData> puzzles)
        {
            if (puzzles == null || puzzles.Count == 0) return "- (퍼즐 없음)";

            var sb = new StringBuilder();
            sb.AppendLine("퍼즐 정답 형태 힌트(정답 숫자 말하지 말 것):");

            // seed.puzzles에는 room_id가 있으니, 보장된 퍼즐방 순서대로 뽑아주는 게 더 안정적
            // (AI가 리스트 순서를 바꿔도 항상 같은 순서로 힌트를 넣기 위함)
            string[] order = { "1-1", "2-2", "3-1", "4-2", "5-1", "6-1" };

            int idx = 1;
            for (int i = 0; i < order.Length; i++)
            {
                string rid = order[i];
                var p = puzzles.Find(x => x != null && x.room_id == rid);
                if (p == null) continue;

                string tag = AnalyzeAnswerPattern(p.puzzle_answer);
                sb.AppendLine($"- {rid}(퍼즐{idx}): {tag}");
                idx++;
            }

            // 혹시 order로 못 찾은 경우 대비(최후)
            if (idx == 1)
            {
                int j = 1;
                foreach (var p in puzzles)
                {
                    if (p == null) continue;
                    sb.AppendLine($"- 퍼즐{j}: {AnalyzeAnswerPattern(p.puzzle_answer)}");
                    j++;
                    if (j > 6) break;
                }
            }

            return sb.ToString();
        }

        // ✅✅✅ 스토리 정제: JSON이 섞여도 "버리지 말고 story만 뽑는다"
        private string CleanStory(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";

            string text = raw.Trim();
            text = text.Replace("\r\n", "\n");

            // 1) JSON 블럭이 포함되면 story 필드 추출 시도
            int brace = text.IndexOf('{');
            if (brace >= 0)
            {
                int end = text.LastIndexOf('}');
                if (end > brace)
                {
                    string json = text.Substring(brace, end - brace + 1).Trim();

                    try
                    {
                        var parsed = JsonUtility.FromJson<StoryJsonForParse>(json);
                        if (parsed != null && !string.IsNullOrWhiteSpace(parsed.story))
                        {
                            return parsed.story.Trim().Replace("\\n", "\n");
                        }
                    }
                    catch
                    {
                        // 파싱 실패하면 아래 일반 정제로 계속
                    }

                    // story를 못 뽑았으면 JSON은 제거하고 앞 텍스트만 사용(최후 수단)
                    text = (brace > 0 ? text.Substring(0, brace) : "").Trim();
                }
                else
                {
                    // '{'만 있고 닫히는 '}'가 없다면 위험하니 '{' 이후는 제거
                    text = (brace > 0 ? text.Substring(0, brace) : "").Trim();
                }
            }

            // 2) 서두 제거
            var lines = text.Split('\n');

            int start = 0;
            while (start < lines.Length)
            {
                string l = lines[start].Trim();
                if (l.Length == 0) { start++; continue; }

                if (l.StartsWith("Thank", StringComparison.OrdinalIgnoreCase) ||
                    l.StartsWith("Here", StringComparison.OrdinalIgnoreCase) ||
                    l.StartsWith("좋", StringComparison.OrdinalIgnoreCase) ||
                    l.StartsWith("다음", StringComparison.OrdinalIgnoreCase))
                {
                    start++;
                    continue;
                }

                break;
            }

            return string.Join("\n", lines, start, lines.Length - start).Trim();
        }

        private void ShowStoryBriefIfPossible()
        {
            if (StoryUIManager.Instance == null || gameSeed == null) return;

            StoryUIManager.Instance.SetStory(gameSeed.theme, gameSeed.story);
            StoryUIManager.Instance.ShowBrief();
        }

        private void EnforcePuzzleRoomPattern(GameSeedData seed)
        {
            if (seed == null)
            {
                Debug.LogWarning("[Pattern] seed=null");
                return;
            }

            if (seed.puzzles == null)
            {
                Debug.LogWarning("[Pattern] seed.puzzles=null");
                return;
            }

            foreach (var roomId in RequiredPuzzleRooms)
            {
                bool exists = seed.puzzles.Exists(p => p != null && p.room_id == roomId);
                if (!exists)
                    Debug.LogWarning($"[Pattern] ⚠ 필수 퍼즐방 누락: {roomId}");
            }

            foreach (var p in seed.puzzles)
            {
                if (p == null) continue;
                if (string.IsNullOrWhiteSpace(p.room_id))
                {
                    Debug.LogWarning($"[Pattern] ⚠ room_id 비어있음: puzzle_id={p.puzzle_id}");
                    continue;
                }

                if (!RequiredPuzzleRooms.Contains(p.room_id))
                {
                    Debug.LogWarning($"[Pattern] ⚠ 퍼즐 room_id가 패턴에서 벗어남: puzzle_id={p.puzzle_id}, room_id={p.room_id}");
                }
            }
        }

        public override void OnPlayerEnteredRoom(Player newPlayer)
        {
            Debug.Log($"[Photon] Player Entered → {newPlayer.NickName}");
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            Debug.Log($"[Photon] Player Left → {otherPlayer.NickName}");
        }

        // ✅ (기존에 있던 함수 유지) 정답(4자리)에서 "패턴"만 추출
        private string AnalyzeAnswerPattern(string ans4)
        {
            if (string.IsNullOrWhiteSpace(ans4)) return "불명";
            ans4 = ans4.Trim();
            if (ans4.Length != 4) return "불명";

            char a = ans4[0], b = ans4[1], c = ans4[2], d = ans4[3];

            // 반복/대칭/교차 같은 강한 패턴 먼저
            if (a == b && b == c && c == d) return "전부 동일(AAAA)";
            if (a == b && c == d && a != c) return "두쌍 반복(AABB)";
            if (a == c && b == d && a != b) return "교차 반복(ABAB)";
            if (a == d && b == c && a != b) return "거울 대칭(ABBA)";
            if (a == b && b == c && c != d) return "끝만 다름(AAAB)";
            if (a != b && b == c && c == d) return "처음만 다름(ABBB)";

            // 증가/감소 느낌(완전 수학 규칙은 아니고 분위기용)
            bool nonDecreasing = a <= b && b <= c && c <= d;
            bool nonIncreasing = a >= b && b >= c && c >= d;
            if (nonDecreasing && !(a == b && b == c && c == d)) return "점점 커짐";
            if (nonIncreasing && !(a == b && b == c && c == d)) return "점점 작아짐";

            return "혼합(규칙 약함)";
        }
        private void StripCluesForThisClient(GameSeedData seed, bool isPlayerA)
        {
            if (seed == null || seed.puzzles == null) return;

            foreach (var p in seed.puzzles)
            {
                if (p == null) continue;

                // question/desc에는 "앞2자리" 단서만 남기기
                p.question = PickMyClueLine(p.question, isPlayerA, true);
                p.puzzle_description = PickMyClueLine(p.puzzle_description, isPlayerA, true);

                // hint에는 "뒤2자리" 단서만 남기기
                p.hint = PickMyClueLine(p.hint, isPlayerA, false);
            }
        }

        private string PickMyClueLine(string text, bool isPlayerA, bool isFront)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;

            string who = isPlayerA ? "플레이어A" : "플레이어B";
            string part = isFront ? "앞2자리" : "뒤2자리";

            // "플레이어A 단서(앞2자리): ...." 한 줄만 뽑기
            var m = Regex.Match(text, $@"^{who}\s*단서\({part}\)\s*:\s*(.+)$", RegexOptions.Multiline);
            if (m.Success)
                return $"{who} 단서({part}): {m.Groups[1].Value.Trim()}";

            // 형식이 조금 깨져도 A/B 라인이 있으면 그 줄만 뽑기
            m = Regex.Match(text, $@"^{who}\s*단서.*:\s*(.+)$", RegexOptions.Multiline);
            if (m.Success)
                return $"{who} 단서: {m.Groups[1].Value.Trim()}";

            // A/B 라인 자체가 없으면 원문 그대로
            return text.Trim();
        }
    }
}
