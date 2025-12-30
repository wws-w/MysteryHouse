using MysteryHouse.DataModels;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace MysteryHouse.Managers
{
    public class OllamaClient : MonoBehaviour
    {
        public static OllamaClient Instance { get; private set; }

        [Header("LLM Settings")]
        public string modelName = "qwen2.5:7b";

        [Header("Ollama Endpoint")]
        public string endpoint = "http://localhost:11434/api/generate";

        // =========================
        // SYSTEM PROMPTS
        // =========================
        private const string SYSTEM_KO_TEXT_ONLY =
            "너는 반드시 한국어로만 답한다. " +
            "영문 알파벳(A-Z, a-z)을 출력하지 마라. " +
            "인사/설명/서두 없이 결과만 출력하라. " +
            "JSON 출력 금지.";

        private const string SYSTEM_KO_JSON_ONLY =
            "너는 반드시 JSON만 출력한다. " +
            "설명/인사/서두 금지. " +
            "JSON 앞뒤로 어떤 텍스트도 붙이지 마라. " +
            "코드블럭 금지. " +
            "반드시 유효한 JSON 1개만 출력.";

        private const string SYSTEM_EN =
            "You respond in English. Output only the final answer without extra preface.";

        private static readonly Regex LatinRegex = new Regex("[A-Za-z]", RegexOptions.Compiled);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        // =========================
        // Ollama DTO
        // =========================
        [Serializable]
        private class RequestFormat
        {
            public string model;
            public string prompt;
            public string system;
            public bool stream = false;
            public Options options; // ✅ 속도/랜덤성 제어
        }

        [Serializable]
        private class Options
        {
            public int num_predict = 700;     // ✅ 응답 길이 제한 (속도에 직결)
            public float temperature = 0.8f;  // 적당히 변주
            public float top_p = 0.9f;
            public int seed = -1;             // ✅ 판마다 바뀌게 강제
        }

        [Serializable]
        private class ResponseFormat
        {
            public string response;
            public bool done;
        }

        // =========================
        // Common Send (stream=false)
        // =========================
        private IEnumerator SendGenerate(string prompt, string system, Options opt, Action<string> onComplete)
        {
            var req = new RequestFormat
            {
                model = modelName,
                prompt = prompt,
                system = system,
                stream = false,
                options = opt
            };

            string json = JsonUtility.ToJson(req);

            using (UnityWebRequest www = new UnityWebRequest(endpoint, "POST"))
            {
                www.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");

                yield return www.SendWebRequest();

                if (www.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[OllamaClient] 요청 실패: {www.error}");
                    onComplete?.Invoke(null);
                    yield break;
                }

                string raw = www.downloadHandler.text;
                string extracted = TryExtractResponse(raw);
                onComplete?.Invoke(string.IsNullOrWhiteSpace(extracted) ? null : extracted.Trim());
            }
        }

        private string TryExtractResponse(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            // 1) 단일 JSON 파싱 시도
            try
            {
                var one = JsonUtility.FromJson<ResponseFormat>(raw.Trim());
                if (one != null && !string.IsNullOrWhiteSpace(one.response))
                    return one.response;
            }
            catch { /* ignore */ }

            // 2) 스트리밍 라인 형태일 수 있으니 합치기(방어)
            try
            {
                var sb = new StringBuilder();
                var lines = raw.Split('\n');

                for (int i = 0; i < lines.Length; i++)
                {
                    string ln = lines[i].Trim();
                    if (string.IsNullOrEmpty(ln)) continue;

                    ResponseFormat part = null;
                    try { part = JsonUtility.FromJson<ResponseFormat>(ln); } catch { part = null; }

                    if (part != null && !string.IsNullOrEmpty(part.response))
                        sb.Append(part.response);
                }

                string merged = sb.ToString();
                return string.IsNullOrWhiteSpace(merged) ? raw : merged;
            }
            catch
            {
                return raw;
            }
        }

        // =========================
        // Story text helpers
        // =========================
        private bool ContainsLatin(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            return LatinRegex.IsMatch(s);
        }

        private string LightCleanForStory(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";

            string text = raw.Trim().Replace("\r\n", "\n");
            var lines = text.Split('\n');
            var kept = new List<string>();

            foreach (var lineRaw in lines)
            {
                string line = lineRaw.Trim();
                if (line.Length == 0) continue;

                string lower = line.ToLowerInvariant();
                if (lower.StartsWith("title:") || lower.StartsWith("background:") || lower.StartsWith("story:"))
                    continue;

                if (line.StartsWith("제목") || line.StartsWith("배경") || line.StartsWith("규칙") || line.StartsWith("출력"))
                    continue;

                if (line.StartsWith("-") || line.StartsWith("*") || line.StartsWith("•"))
                    continue;

                kept.Add(line);
            }

            return string.Join(" ", kept).Trim();
        }

        private List<string> SplitToSentences(string text)
        {
            char[] ends = { '.', '!', '?', '…', '。' };
            List<string> result = new List<string>();
            var sb = new StringBuilder();

            foreach (char c in text)
            {
                sb.Append(c);
                if (Array.IndexOf(ends, c) >= 0)
                {
                    string s = sb.ToString().Trim();
                    sb.Clear();
                    if (s.Length >= 6) result.Add(s);
                }
            }

            string tail = sb.ToString().Trim();
            if (tail.Length >= 6) result.Add(tail);

            return result;
        }

        private string ClampSentences6to10(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";

            var sents = SplitToSentences(text);
            if (sents == null || sents.Count == 0)
                return text.Trim();

            int take = Mathf.Min(sents.Count, 10);
            return string.Join(" ", sents.GetRange(0, take)).Trim();
        }

        private IEnumerator TranslateAndPolishToKoreanStory(string mixed, Action<string> onComplete)
        {
            string prompt =
$@"다음 텍스트를 게임 UI에 그대로 출력할 '한국어 스토리 본문'으로 변환하라.

규칙:
- 영어는 모두 자연스러운 한국어로 번역
- Title/Background/Here is/Thank you 같은 메타 문장 제거
- 6~10문장
- 오직 사건/상황 묘사만 (플레이어에게 말 걸지 마라)
- 목록/불릿/JSON/따옴표 꾸밈 금지

입력:
{mixed}

출력: 한국어 본문만.";

            string raw = null;
            var opt = new Options { num_predict = 450, temperature = 0.3f, top_p = 0.9f, seed = UnityEngine.Random.Range(1, int.MaxValue) };
            yield return StartCoroutine(SendGenerate(prompt, SYSTEM_KO_TEXT_ONLY, opt, r => raw = r));

            if (string.IsNullOrWhiteSpace(raw))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            string cleaned = LightCleanForStory(raw);
            cleaned = ClampSentences6to10(cleaned);
            onComplete?.Invoke(cleaned);
        }

        // =========================
        // ✅ Public: GenerateText (스토리 표시용, 기존 유지)
        // =========================
        public IEnumerator GenerateText(string prompt, Action<string> onComplete)
        {
            string firstRaw = null;
            var opt = new Options { num_predict = 500, temperature = 0.7f, top_p = 0.9f, seed = UnityEngine.Random.Range(1, int.MaxValue) };
            yield return StartCoroutine(SendGenerate(prompt, SYSTEM_KO_TEXT_ONLY, opt, r => firstRaw = r));

            if (string.IsNullOrWhiteSpace(firstRaw))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            if (ContainsLatin(firstRaw))
            {
                string polished = null;
                yield return StartCoroutine(TranslateAndPolishToKoreanStory(firstRaw, r => polished = r));
                if (!string.IsNullOrWhiteSpace(polished))
                {
                    onComplete?.Invoke(polished);
                    yield break;
                }
            }

            string fallback = ClampSentences6to10(LightCleanForStory(firstRaw));
            onComplete?.Invoke(string.IsNullOrWhiteSpace(fallback) ? firstRaw.Trim() : fallback);
        }

        // =========================
        // ✅ Public: GenerateLongStory (10~14문장, 스토리 길게)
        // =========================
        public IEnumerator GenerateLongStory(string prompt, Action<string> onComplete)
        {
            // 1) 1차 생성(길게)
            string firstRaw = null;
            var opt = new Options
            {
                num_predict = 1100,
                temperature = 0.75f,
                top_p = 0.9f,
                seed = UnityEngine.Random.Range(1, int.MaxValue)
            };

            yield return StartCoroutine(SendGenerate(prompt, SYSTEM_KO_TEXT_ONLY, opt, r => firstRaw = r));

            if (string.IsNullOrWhiteSpace(firstRaw))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            // 2) 영어가 섞였으면 번역/자연화(길게) 1회 더
            if (ContainsLatin(firstRaw))
            {
                string polished = null;
                yield return StartCoroutine(TranslateAndPolishToKoreanStoryLong(firstRaw, r => polished = r));

                if (!string.IsNullOrWhiteSpace(polished))
                {
                    onComplete?.Invoke(polished);
                    yield break;
                }
            }

            // 3) fallback: 가벼운 정리 + 10~14문장 컷
            string fallback = LightCleanForStory(firstRaw);
            fallback = ClampSentences10to14(fallback);

            onComplete?.Invoke(string.IsNullOrWhiteSpace(fallback) ? firstRaw.Trim() : fallback);
        }

        // =========================
        // Puzzle generation core
        // =========================

        // ✅ “사물/주변/환경 찾아라” 류 유도 차단 (우회 표현까지)
        private bool ContainsEnvironmentDirective(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;

            string t = s.ToLowerInvariant();
            string[] bad =
            {
                // 행동 지시
                "찾아", "찾아봐", "살펴", "살펴봐", "조사", "확인", "탐색", "둘러", "뒤져",
                "가서", "가서 봐", "만져", "눌러", "열어", "뒤집", "옮겨", "밀어",

                // 환경/오브젝트 의존
                "주변", "환경", "현장", "화면", "맵", "지도",
                "방 안", "방안", "벽", "바닥", "천장", "구석", "서랍", "선반", "책장", "책상",
                "사물", "오브젝트", "표식", "낙서", "적힌", "붙어", "새겨",

                // 환경/화면 의존(시각)
                "주변", "환경", "현장", "화면", "맵", "지도", "방", "벽", "바닥", "천장", "오브젝트",
                "표식", "낙서", "적힌", "붙어", "새겨", "눈으로", "카메라",

                // ✅ 환경/외부 의존(청각/매체)
                "소리", "음악", "노래", "멜로디", "리듬", "박자", "들어", "들어봐", "귀", "청각",
                "녹음", "라디오", "스피커", "전화", "방송", "주파수",

                // ✅ “어딘가에 있다”류 우회 표현
                "어딘가", "어느 곳", "어느쪽", "어느 쪽", "근처", "안쪽", "바깥쪽", "쪽에", "곳에",

                // 영어도 차단
                "look around", "search", "inspect", "check the room", "find in the room",
            };

            for (int i = 0; i < bad.Length; i++)
            {
                if (t.Contains(bad[i])) return true;
            }
            return false;
        }

        // ✅ A/B 단서 형식 체크
        private bool LooksFrontBackCoopFormat(PuzzleData p)
        {
            if (p == null) return false;

            string qd = (p.question ?? "") + "\n" + (p.puzzle_description ?? "");
            string h = p.hint ?? "";

            bool aFront = Regex.IsMatch(qd, @"플레이어A\s*단서\(\s*앞2자리\s*\)\s*:\s*.+");
            bool bFront = Regex.IsMatch(qd, @"플레이어B\s*단서\(\s*앞2자리\s*\)\s*:\s*.+");

            bool aBack = Regex.IsMatch(h, @"플레이어A\s*단서\(\s*뒤2자리\s*\)\s*:\s*.+");
            bool bBack = Regex.IsMatch(h, @"플레이어B\s*단서\(\s*뒤2자리\s*\)\s*:\s*.+");

            return aFront && bFront && aBack && bBack;
        }

        // ✅ 퍼즐 배치 검증: 6개/전부 다름/전부 형식 준수/전부 4자리/금칙어 없음
        private bool IsBadPuzzleBatch(List<PuzzleData> puzzles)
        {
            if (puzzles == null) return true;
            if (puzzles.Count != 6) return true;

            var answerSet = new HashSet<string>();
            var titleSet = new HashSet<string>();
            var qSet = new HashSet<string>();
            var hSet = new HashSet<string>();

            int coopCount = 0;

            for (int i = 0; i < puzzles.Count; i++)
            {
                var p = puzzles[i];
                if (p == null) return true;

                string title = (p.puzzle_title ?? "").Trim();
                string q = (p.question ?? "").Trim();
                string d = (p.puzzle_description ?? "").Trim();
                string h = (p.hint ?? "").Trim();
                string a = (p.puzzle_answer ?? "").Trim();

                if (title.Length < 2) return true;
                if ((q.Length < 5) && (d.Length < 5)) return true;
                if (h.Length < 5) return true;

                if (ContainsEnvironmentDirective(q) || ContainsEnvironmentDirective(d) || ContainsEnvironmentDirective(h))
                    return true;

                if (!Regex.IsMatch(a, @"^\d{4}$")) return true;

                if (!answerSet.Add(a)) return true;
                if (!titleSet.Add(title)) return true;

                string qKey = string.IsNullOrWhiteSpace(q) ? d : q;
                qKey = Regex.Replace(qKey, @"\s+", " ").Trim();
                string hKey = Regex.Replace(h, @"\s+", " ").Trim();

                if (!qSet.Add(qKey)) return true;
                if (!hSet.Add(hKey)) return true;

                if (LooksFrontBackCoopFormat(p)) coopCount++;
            }

            return coopCount < 6;
        }

        // ✅ JSON 정리(배열만 잘라내기 + 꼬리쉼표 제거 + 코드블럭 제거)
        private string SanitizeJsonArray(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return raw;

            string s = raw.Trim();
            s = s.Replace("```json", "").Replace("```", "").Trim();

            // 배열만 남기기
            int b = s.IndexOf('[');
            int e = s.LastIndexOf(']');
            if (b >= 0 && e > b)
                s = s.Substring(b, e - b + 1);

            // 스마트 따옴표 정리
            s = s.Replace('“', '"').Replace('”', '"').Replace('’', '\'');

            // 제어문자 일부 정리
            s = s.Replace("\r", "").Replace("\t", " ");

            // ✅ (핵심) 배열 요소 사이 콤마 누락 복구:  } {  →  },{
            s = Regex.Replace(s, @"}\s*{", "},{");

            // 꼬리 쉼표 제거
            s = Regex.Replace(s, @",\s*]", "]");
            s = Regex.Replace(s, @",\s*}", "}");

            return s.Trim();
        }

        [Serializable]
        private class PuzzleListWrapper
        {
            public List<PuzzleData> puzzles;
        }

        // ✅ Public (AIManager에서 호출)
        public List<PuzzleData> ParsePuzzleList(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            string trimmed = json.Trim();

            // 배열이면 wrapper로 감싸기
            if (trimmed.StartsWith("["))
                trimmed = "{\"puzzles\":" + trimmed + "}";

            try
            {
                return JsonUtility.FromJson<PuzzleListWrapper>(trimmed)?.puzzles;
            }
            catch (Exception e)
            {
                // ✅ 1회: 콤마 누락/꼬리쉼표 등 수리 후 재시도
                string repaired = SanitizeJsonArray(json);
                string repairedWrapped = repaired.Trim();
                if (repairedWrapped.StartsWith("["))
                    repairedWrapped = "{\"puzzles\":" + repairedWrapped + "}";

                try
                {
                    return JsonUtility.FromJson<PuzzleListWrapper>(repairedWrapped)?.puzzles;
                }
                catch
                {
                    Debug.LogError("[OllamaClient] JSON parse failed: " + e.Message);
                    return null;
                }
            }
        }

        // ✅ “스토리에서만 단서가 나오게” 프롬프트 강화
        private string BuildCoopPuzzlePrompt(string story, bool isRetry)
        {
            var sb = new StringBuilder();

            sb.AppendLine("너는 2인 협동 미스터리 퍼즐 게임의 퍼즐 출제기다.");
            sb.AppendLine("중요: 단서는 '스토리 텍스트' 안에만 존재한다. 화면/오브젝트/환경을 보라는 말은 절대 쓰지 마라.");
            sb.AppendLine();

            sb.AppendLine("출력: JSON 배열 1개만. (설명/서두/코드블럭 금지)");
            sb.AppendLine("퍼즐 수: 정확히 6개.");
            sb.AppendLine("각 객체 필드: puzzle_id, puzzle_title, question, puzzle_description, hint, puzzle_answer");
            sb.AppendLine();

            sb.AppendLine("정답 규칙:");
            sb.AppendLine("- puzzle_answer는 정확히 4자리 숫자 문자열 ABCD.");
            sb.AppendLine("- question+puzzle_description: 앞2자리 AB만 유추 가능하게(뒤2자리 CD는 절대 언급/암시 금지).");
            sb.AppendLine("- hint: 뒤2자리 CD만 유추 가능하게(앞2자리 AB는 절대 언급/암시 금지).");
            sb.AppendLine();

            sb.AppendLine("협동 규칙(6개 전부 반드시 포함):");
            sb.AppendLine("- question 또는 puzzle_description 안에 아래 2줄을 반드시 포함:");
            sb.AppendLine("  플레이어A 단서(앞2자리): ...");
            sb.AppendLine("  플레이어B 단서(앞2자리): ...");
            sb.AppendLine("- hint 안에 아래 2줄을 반드시 포함:");
            sb.AppendLine("  플레이어A 단서(뒤2자리): ...");
            sb.AppendLine("  플레이어B 단서(뒤2자리): ...");
            sb.AppendLine("- 단서 문장은 '스토리의 특정 문장/표현'을 변형한 텍스트여야 한다(스토리 밖 설정 금지).");
            sb.AppendLine();

            sb.AppendLine("금지(하나라도 포함되면 실패):");
            sb.AppendLine("- 찾아/살펴/조사/확인/둘러봐/탐색/뒤져/가서/만져/눌러/열어");
            sb.AppendLine("- 주변/환경/벽/바닥/천장/오브젝트/맵/화면/방 안/서랍/선반/책장");
            sb.AppendLine("- '사물에서 답을 찾아라' 류 문장 전부");
            sb.AppendLine("- 소리/음악/노래/멜로디/리듬/녹음/라디오/스피커/듣기");
            sb.AppendLine();

            sb.AppendLine("다양성 규칙(중요):");
            sb.AppendLine("- 6개 퍼즐의 puzzle_answer는 서로 모두 달라야 한다.");
            sb.AppendLine("- question(또는 description)과 hint 내용도 서로 달라야 한다.");
            sb.AppendLine("- 각 퍼즐의 규칙(변환/순서/암호화 방식)을 서로 다르게 구성하라.");
            sb.AppendLine();

            sb.AppendLine("스토리 기반 강제 규칙:");
            sb.AppendLine("- 퍼즐/힌트/단서는 반드시 '스토리 문장'에서 발췌한 표현을 변형해서 만들 것.");
            sb.AppendLine("- 각 퍼즐은 서로 다른 스토리 문장/표현을 기반으로 해야 한다(6개가 같은 문장 쓰면 실패).");
            sb.AppendLine("- '어딘가에 적혀 있다/들어라/찾아라/확인해라/눌러라/열어라' 같은 행동 지시가 1글자라도 있으면 실패.");
            sb.AppendLine("- 소리/음악/멜로디/리듬/녹음/라디오/대사에서 듣기 금지(텍스트만으로 풀 수 있어야 한다).");
            sb.AppendLine();
            sb.AppendLine("제작 절차(출력하지 말 것):");
            sb.AppendLine("1) 스토리에서 6개의 서로 다른 '핵심 표현'을 고른다(횟수/순서/짝/반복/묶기 등 숫자로 바꿀 수 있는 표현).");
            sb.AppendLine("2) 각 핵심 표현으로 AB를 만들 수 있게 question/description을 구성한다(AB만).");
            sb.AppendLine("3) 같은 퍼즐의 hint는 스토리의 다른 표현을 사용해 CD만 만들 수 있게 구성한다(CD만).");
            sb.AppendLine("4) puzzle_answer는 ABCD(0~9 숫자) 4자리. 6개 모두 서로 달라야 한다.");
            sb.AppendLine();

            sb.AppendLine("- 소리/음악/대사/녹음/라디오 등 '듣기'를 요구하는 퍼즐은 절대 금지다.");

            if (isRetry)
            {
                sb.AppendLine("재시도 경고:");
                sb.AppendLine("- 금지 단어 1글자라도 있으면 즉시 실패다.");
                sb.AppendLine("- 앞2/뒤2 분리 규칙을 어기면 즉시 실패다.");
                sb.AppendLine("- 6개 전부 협동 4줄 형식을 넣지 않으면 즉시 실패다.");
                sb.AppendLine();
            }

            sb.AppendLine("스토리(단서의 유일한 출처):");
            sb.AppendLine(story);

            return sb.ToString();
        }

        // ✅ 강재시도: “파싱 성공 + 검증 통과”할 때까지 (최대 8회)
        public IEnumerator GeneratePuzzleJsonFromStory(string story, Action<string> onComplete)
        {
            const int MAX_TRY = 8;
            string lastClean = null;

            for (int attempt = 0; attempt < MAX_TRY; attempt++)
            {
                bool isRetry = attempt > 0;

                string prompt = BuildCoopPuzzlePrompt(story, isRetry);
                string raw = null;

                // ✅ 판마다 달라지게 seed 랜덤
                var opt = new Options
                {
                    num_predict = 900, // 6개 JSON이라 조금 여유
                    temperature = isRetry ? 0.6f : 0.85f,
                    top_p = 0.9f,
                    seed = UnityEngine.Random.Range(1, int.MaxValue)
                };

                yield return StartCoroutine(SendGenerate(prompt, SYSTEM_KO_JSON_ONLY, opt, r => raw = r));

                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                string cleaned = raw.Trim();

                // 배열/객체 시작~끝만 잘라내기(방어)
                int b = cleaned.IndexOfAny(new[] { '{', '[' });
                int e = cleaned.LastIndexOfAny(new[] { '}', ']' });
                if (b >= 0 && e > b) cleaned = cleaned.Substring(b, e - b + 1).Trim();

                cleaned = SanitizeJsonArray(cleaned);
                if (string.IsNullOrWhiteSpace(cleaned))
                    continue;

                lastClean = cleaned;

                var puzzles = ParsePuzzleList(cleaned);
                if (puzzles != null && !IsBadPuzzleBatch(puzzles))
                {
                    onComplete?.Invoke(cleaned);
                    yield break;
                }
            }

            Debug.LogWarning("[OllamaClient] 퍼즐 생성이 규칙을 완전히 만족하지 못했습니다. (마지막 결과 반환)");
            onComplete?.Invoke(lastClean);
        }

        // =========================
        // Ending image prompt
        // =========================
        public IEnumerator GenerateEndingImagePrompt(string endingStoryKo, Action<string> onComplete)
        {
            string prompt = BuildEndingImagePrompt(endingStoryKo);
            string raw = null;

            // 이미지 프롬프트는 짧아야 하므로 더 줄임
            var opt = new Options { num_predict = 120, temperature = 0.5f, top_p = 0.9f, seed = UnityEngine.Random.Range(1, int.MaxValue) };
            yield return StartCoroutine(SendGenerate(prompt, SYSTEM_EN, opt, r => raw = r));

            if (string.IsNullOrWhiteSpace(raw))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            onComplete?.Invoke(raw.Trim());
        }

        private string BuildEndingImagePrompt(string endingStoryKo)
        {
            var sb = new StringBuilder();
            sb.AppendLine("You are generating a concise image prompt for a 2D game ending card.");
            sb.AppendLine("Based on this ending story (Korean):");
            sb.AppendLine(endingStoryKo);
            sb.AppendLine();
            sb.AppendLine("Constraints:");
            sb.AppendLine("- Describe a single scene suitable for a 2D illustration.");
            sb.AppendLine("- Do NOT mention text, UI, captions, or typography.");
            sb.AppendLine("- Keep it atmospheric, cinematic, and coherent.");
            sb.AppendLine("- Include the camera angle (for example: wide shot, top-down, close-up).");
            sb.AppendLine("- Output just one or two sentences, no list, no JSON, no additional explanation.");
            return sb.ToString();
        }

        // =========================
        // Long story helpers (10~14)
        // =========================
        private string ClampSentences10to14(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";

            var sents = SplitToSentences(text);
            if (sents == null || sents.Count == 0) return text.Trim();

            int take = Mathf.Min(sents.Count, 14);
            return string.Join(" ", sents.GetRange(0, take)).Trim();
        }

        private IEnumerator TranslateAndPolishToKoreanStoryLong(string mixed, Action<string> onComplete)
        {
            string prompt =
$@"다음 텍스트를 게임 UI에 그대로 출력할 '한국어 스토리 본문'으로 변환하라.

규칙:
- 영어는 모두 자연스러운 한국어로 번역
- Title/Background/Here is/Thank you/문장 수 안내 같은 형식/메타 문장 제거
- 10~14문장
- 오직 사건/상황 묘사만 (독자/플레이어에게 말 걸지 마라)
- 목록/불릿/JSON/따옴표로 꾸미는 형식 금지
- 환경/사물/소리/음악/상호작용으로 단서를 찾으라고 지시 금지

입력:
{mixed}

출력: 한국어 본문만.";

            string raw = null;
            var opt = new Options { num_predict = 900, temperature = 0.35f, top_p = 0.9f, seed = UnityEngine.Random.Range(1, int.MaxValue) };
            yield return StartCoroutine(SendGenerate(prompt, SYSTEM_KO_TEXT_ONLY, opt, r => raw = r));

            if (string.IsNullOrWhiteSpace(raw))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            string cleaned = LightCleanForStory(raw);
            cleaned = ClampSentences10to14(cleaned);
            onComplete?.Invoke(cleaned);
        }
    }
}
