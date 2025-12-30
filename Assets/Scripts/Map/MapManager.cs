using MysteryHouse.DataModels;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MysteryHouse.Managers
{
    public class MapManager : MonoBehaviourPun
    {
        public static MapManager Instance { get; private set; }

        [Header("Prefabs")]
        public GameObject roomPrefab;
        public GameObject puzzlePrefab;
        public GameObject itemPrefab;
        public GameObject hintPrefab;

        private Dictionary<string, GameObject> roomObjects = new Dictionary<string, GameObject>();
        private Dictionary<string, GameObject> spawnedRooms = new();
        private GameSeedData currentSeed;

        private Dictionary<int, string> lastRoomBeforeLast = new();

        public bool IsMapReady { get; private set; } = false;

        private const float GAP_X = 12f;
        private const float GAP_Y = 10f;

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        // --------------------------
        // 1) Seed 세팅
        // --------------------------
        public void Initialize(GameSeedData seed)
        {
            currentSeed = seed;
            spawnedRooms.Clear();
            IsMapReady = false;

            // ✅ 이번 판(seed) 기준으로 퍼즐/힌트 스프라이트 조합 준비
            if (RoundVisualManager.Instance != null)
                RoundVisualManager.Instance.PrepareForSeed(currentSeed?.seed_id);

            Debug.Log("[MapManager] GameSeedData Initialized.");
        }

        // --------------------------
        // 2) 전체 맵 생성
        // --------------------------
        public void GenerateMap()
        {
            if (currentSeed == null)
            {
                Debug.LogError("[MapManager] ❌ GameSeedData 없음 → 맵 생성 불가");
                return;
            }

            foreach (var room in currentSeed.rooms)
                CreateRoom(room.room_id);

            Dictionary<int, PuzzleData> floorPuzzles = new Dictionary<int, PuzzleData>();

            foreach (var p in currentSeed.puzzles)
            {
                if (p == null || string.IsNullOrEmpty(p.room_id))
                    continue;

                var parts = p.room_id.Split('-');
                if (parts.Length != 2)
                    continue;

                if (!int.TryParse(parts[0], out int floor))
                    continue;

                if (floor < 1 || floor > 6)
                    continue;

                if (floorPuzzles.ContainsKey(floor))
                    continue;

                floorPuzzles[floor] = p;
            }

            for (int floor = 1; floor <= 6; floor++)
            {
                if (!floorPuzzles.TryGetValue(floor, out PuzzleData p))
                    continue;

                string puzzleRoomId = null;
                string hintRoomId = null;

                if (floor == 6)
                {
                    puzzleRoomId = "6-1";
                    hintRoomId = null;
                }
                else
                {
                    if (floor % 2 == 1)
                    {
                        puzzleRoomId = $"{floor}-1";
                        hintRoomId = $"{floor}-2";
                    }
                    else
                    {
                        puzzleRoomId = $"{floor}-2";
                        hintRoomId = $"{floor}-1";
                    }
                }

                p.room_id = puzzleRoomId;

                CreatePuzzle(p);

                if (!string.IsNullOrEmpty(hintRoomId))
                {
                    // 너는 지금 힌트 텍스트로 puzzle_description을 쓰고 있음(그대로 유지)
                    CreateHint(hintRoomId, p.puzzle_description);
                }
            }

            if (currentSeed.items != null)
            {
                foreach (var item in currentSeed.items)
                    CreateItem(item);
            }

            foreach (var door in FindObjectsOfType<Door>())
                door.TryAutoSetup();

            IsMapReady = true;
            Debug.Log("[MapManager] 🔥 Map Ready!!");
        }

        // --------------------------
        // 3) 방 생성
        // --------------------------
        private void CreateRoom(string roomId)
        {
            if (roomPrefab == null)
            {
                Debug.LogError("[MapManager] RoomPrefab 없음");
                return;
            }

            Vector3 pos = CalculateRoomPosition(roomId);

            GameObject room = Instantiate(roomPrefab, pos, Quaternion.identity);
            room.name = $"Room_{roomId}";

            spawnedRooms[roomId] = room;
            roomObjects[roomId] = room;

            Debug.Log($"[MapManager] Room {roomId} 생성 at {pos}");
        }

        private Vector3 CalculateRoomPosition(string roomId)
        {
            string[] p = roomId.Split('-');
            int row = int.Parse(p[0]);
            int col = int.Parse(p[1]);

            if (row == 6)
            {
                float y = (6 - 1) * GAP_Y;
                return new Vector3(0, y, 0);
            }

            float yNormal = (row - 1) * GAP_Y;
            float x = (col == 1 ? -1 : 1) * GAP_X;
            return new Vector3(x, yNormal, 0);
        }

        // --------------------------
        // 4) 퍼즐 생성 (+ 스프라이트 적용)
        // --------------------------
        private void CreatePuzzle(PuzzleData puzzle)
        {
            if (!spawnedRooms.TryGetValue(puzzle.room_id, out GameObject room))
                return;

            Vector3 pos = room.transform.position + new Vector3(2f, -2f, 0);
            GameObject obj = Instantiate(puzzlePrefab, pos, Quaternion.identity, room.transform);
            obj.name = $"Puzzle_{puzzle.puzzle_id}";

            var po = obj.GetComponent<PuzzleObject>();
            po.SetPuzzleData(puzzle);

            // ✅ floor 기반 퍼즐 스프라이트 적용
            int floor = ExtractFloor(puzzle.room_id);
            if (RoundVisualManager.Instance != null)
                po.ApplySprite(RoundVisualManager.Instance.GetPuzzleSprite(floor));

            Debug.Log($"[MapManager] Puzzle {puzzle.puzzle_id} 생성");
        }

        private int ExtractFloor(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return -1;
            var parts = roomId.Split('-');
            if (parts.Length != 2) return -1;
            if (int.TryParse(parts[0], out int f)) return f;
            return -1;
        }

        // --------------------------
        // 5) 아이템 생성
        // --------------------------
        private void CreateItem(ItemData item)
        {
            if (!spawnedRooms.TryGetValue(item.room_id, out GameObject room))
                return;

            Vector3 pos = room.transform.position + new Vector3(-2f, -2f, 0);

            GameObject obj = Instantiate(itemPrefab, pos, Quaternion.identity, room.transform);
            obj.name = $"Item_{item.item_id}";
        }

        public bool TryGetRoomCenter(string roomId, out Vector3 center)
        {
            center = Vector3.zero;

            if (!spawnedRooms.TryGetValue(roomId, out GameObject room))
                return false;

            Transform c = room.transform.Find("Center");
            center = (c != null ? c.position : room.transform.position);
            return true;
        }

        public void MovePlayerToRoom(GameObject player, string roomId)
        {
            if (!TryGetRoomCenter(roomId, out Vector3 pos))
            {
                Debug.LogError($"[MapManager] 이동 실패, {roomId} 없음");
                return;
            }

            PhotonView playerView = player.GetComponent<PhotonView>();
            if (playerView == null)
            {
                Debug.LogError("[MapManager] Player에 PhotonView가 없습니다.");
                return;
            }

            photonView.RPC(nameof(RPC_Teleport), RpcTarget.All, playerView.ViewID, pos);
        }

        [PunRPC]
        private void RPC_Teleport(int viewId, Vector3 pos)
        {
            PhotonView pv = PhotonView.Find(viewId);
            if (!pv) return;

            GameObject player = pv.gameObject;

            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb)
            {
                rb.velocity = Vector2.zero;
                rb.isKinematic = true;
            }

            player.transform.position = pos;

            if (rb)
                rb.isKinematic = false;
        }

        public Door FindDoorByRoom(string roomId)
        {
            if (!spawnedRooms.TryGetValue(roomId, out GameObject room))
                return null;

            return room.GetComponentInChildren<Door>();
        }

        public void RegisterLastRoomBeforeLast(int viewId, string roomId)
        {
            lastRoomBeforeLast[viewId] = roomId;
            Debug.Log($"[MapManager] LastRoom 기록: ViewID={viewId}, FromRoom={roomId}");
        }

        public bool TryGetLastRoomBeforeLast(int viewId, out string roomId)
        {
            return lastRoomBeforeLast.TryGetValue(viewId, out roomId);
        }

        // --------------------------
        // 힌트 생성 (+ 스프라이트 적용)
        // --------------------------
        private void CreateHint(string roomId, string hintText)
        {
            if (string.IsNullOrEmpty(roomId))
            {
                Debug.LogWarning("[MapManager] CreateHint 호출됨 - roomId가 null 또는 빈 문자열입니다. 힌트 생성 스킵.");
                return;
            }

            if (!roomObjects.TryGetValue(roomId, out GameObject roomRoot))
            {
                Debug.LogError($"[MapManager] 힌트 방을 찾을 수 없음: {roomId}");
                return;
            }

            Vector3 roomPos = roomRoot.transform.position;
            Vector3 offset = new Vector3(1.5f, 0.5f, 0);

            GameObject hintObj = Instantiate(hintPrefab, roomPos + offset, Quaternion.identity, roomRoot.transform);

            HintObject hint = hintObj.GetComponent<HintObject>();
            hint.hintText = hintText;
            hint.roomId = roomId;

            int floor = ExtractFloor(roomId);
            if (RoundVisualManager.Instance != null)
                hint.ApplySprite(RoundVisualManager.Instance.GetHintSprite(floor));
        }

        public void OpenDoorForRoomLocal(string roomId)
        {
            Door door = FindDoorByRoom(roomId);
            if (door != null)
            {
                Debug.Log($"[MapManager] OpenDoorForRoomLocal: {roomId}");
                door.Unlock();
            }
            else
            {
                Debug.LogWarning($"[MapManager] {roomId} 에 해당하는 Door를 찾지 못했습니다.");
            }
        }

        [PunRPC]
        public void RPC_OpenDoorForRoom(string roomId)
        {
            Debug.Log($"[MapManager] RPC_OpenDoorForRoom 호출: {roomId}");
            OpenDoorForRoomLocal(roomId);
        }
    }
}
