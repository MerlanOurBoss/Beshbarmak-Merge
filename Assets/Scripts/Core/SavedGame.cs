using System;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>An unfinished game, written when the app is paused or closed and continued at the next start.</summary>
    [Serializable]
    public class SavedGame
    {
        public const string Key = "dk_game";

        [Serializable]
        public struct Dish
        {
            public int level;
            public Vector2 pos, vel;
            public float rot, spin;
        }

        /// <summary>Day the game was started: only that day's challenges count in it.</summary>
        public string day;
        public int score, current, next, lastDropped, dropped, maxLevel, guestDropsLeft;
        public int spoons, shakes, rewardsGiven;
        public float gameTime, feastLeft, overT;
        public bool swapped, rescueUsed;
        /// <summary>JsonUtility writes a null object as an empty one, so "no guest" needs its own flag.</summary>
        public bool hasGuest;
        public GuestOrder guest;
        public bool[] discovered;
        public GameStats stats;
        public Dish[] dishes;

        /// <summary>The save fits the current dish list (a broken or outdated one is dropped, not continued).</summary>
        public bool IsValid(int dishCount)
        {
            bool Level(int l) => l >= 0 && l < dishCount;
            if (dishes == null || discovered == null || discovered.Length != dishCount) return false;
            if (stats?.made == null || stats.made.Length != dishCount) return false;
            if (!Level(current) || !Level(next) || !Level(maxLevel)) return false;
            if (hasGuest && (guest == null || !Level(guest.level))) return false;
            foreach (var d in dishes) if (!Level(d.level)) return false;
            return true;
        }

        public static SavedGame FromJson(string json, int dishCount)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var s = JsonUtility.FromJson<SavedGame>(json);
                return s != null && s.IsValid(dishCount) ? s : null;
            }
            catch (ArgumentException) { return null; }
        }

        public static SavedGame Load(int dishCount) => FromJson(PlayerPrefs.GetString(Key, ""), dishCount);

        public void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));

        public static void Clear() => PlayerPrefs.DeleteKey(Key);
    }
}
