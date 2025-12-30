using System.Collections.Generic;

namespace MysteryHouse.DataModels
{
    [System.Serializable]
    public class GameSeedData
    {
        public string seed_id;
        public string theme;
        public string theme_name;
        public string story;
        public string ending_story;
        public List<RoomData> rooms;
        public List<PuzzleData> puzzles;
        public List<ItemData> items;
    }

    [System.Serializable]
    public class RoomData
    {
        public string room_id;
        public string room_name;
        public string room_location_id;
        public string connected_rooms;
        public string top_room;
        public string bottom_room;
        public List<PuzzleData> puzzles;
    }

    [System.Serializable]
    public class PuzzleData
    {
        public string puzzle_id;
        public string question;
        public string solution;
        public string hint;
        public string puzzle_text;
        public string puzzle_title;
        public string puzzle_description;
        public string puzzle_answer;
        public string room_id;

        public bool is_final;
    }

    [System.Serializable]
    public class ItemData
    {
        public string item_id;
        public string item_name;
        public string description;
        public string room_id;
    }
}
