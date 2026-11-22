using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Progress kept between games: best score, album, achievements, daily challenge streak.</summary>
    [Serializable]
    public class Profile
    {
        public int best;
        public int discoveredMask;
        public int gamesPlayed;
        public List<string> achievements = new();
        public string dailyDoneDate = "";
        public int dailyStreak;

        public bool IsDiscovered(int level) => (discoveredMask & (1 << level)) != 0;

        /// <summary>Marks the dish as seen; returns true the first time.</summary>
        public bool Discover(int level)
        {
            if (IsDiscovered(level)) return false;
            discoveredMask |= 1 << level;
            return true;
        }

        public int DiscoveredCount
        {
            get
            {
                int n = 0;
                for (int m = discoveredMask; m != 0; m &= m - 1) n++;
                return n;
            }
        }

        public bool Has(string achievement) => achievements.Contains(achievement);

        public bool Unlock(string achievement)
        {
            if (Has(achievement)) return false;
            achievements.Add(achievement);
            return true;
        }

        public bool DailyDone(DateTime today) => dailyDoneDate == DayKey(today);

        /// <summary>Records today's challenge as done and updates the streak of consecutive days.</summary>
        public bool CompleteDaily(DateTime today)
        {
            string key = DayKey(today);
            if (dailyDoneDate == key) return false;
            dailyStreak = dailyDoneDate == DayKey(today.AddDays(-1)) ? dailyStreak + 1 : 1;
            dailyDoneDate = key;
            return true;
        }

        /// <summary>Streak as it should be shown today (it is lost after a missed day).</summary>
        public int CurrentStreak(DateTime today) =>
            dailyDoneDate == DayKey(today) || dailyDoneDate == DayKey(today.AddDays(-1)) ? dailyStreak : 0;

        public static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static class ProfileStore
    {
        const string Key = "dk_profile";

        public static Profile Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            Profile p = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { p = JsonUtility.FromJson<Profile>(json); }
                catch (ArgumentException) { p = null; }
            }
            p ??= new Profile();
            p.achievements ??= new List<string>();
            p.dailyDoneDate ??= "";
            if (p.best == 0) p.best = PlayerPrefs.GetInt("dk_best", 0); // record from the first version
            return p;
        }

        public static void Save(Profile p)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(p));
            PlayerPrefs.Save();
        }
    }

    public enum DailyKind { Score, Dish, Combo, Count }

    /// <summary>One goal per calendar day, the same for everyone on that date.</summary>
    [Serializable]
    public struct DailyChallenge
    {
        public DailyKind kind;
        public int a; // score / dish level / combo / dish level
        public int b; // how many times (Count only)

        static readonly int[] Scores = { 800, 1200, 1500, 2000 };
        static readonly (int level, int times)[] Counts = { (5, 3), (6, 2), (7, 2) };

        public static DailyChallenge For(DateTime date)
        {
            var r = new System.Random(date.Year * 10000 + date.Month * 100 + date.Day);
            var c = new DailyChallenge { kind = (DailyKind)r.Next(4) };
            switch (c.kind)
            {
                case DailyKind.Score: c.a = Scores[r.Next(Scores.Length)]; break;
                case DailyKind.Dish: c.a = 6 + r.Next(4); break;
                case DailyKind.Combo: c.a = 3 + r.Next(2); break;
                default:
                    var (level, times) = Counts[r.Next(Counts.Length)];
                    c.a = level;
                    c.b = times;
                    break;
            }
            return c;
        }

        public bool IsDone(GameStats s) => kind switch
        {
            DailyKind.Score => s.score >= a,
            DailyKind.Dish => s.maxLevel >= a,
            DailyKind.Combo => s.maxCombo >= a,
            _ => a < s.made.Length && s.made[a] >= b,
        };

        public string Describe(DishCatalog catalog) => kind switch
        {
            DailyKind.Score => Loc.F("daily_score", a),
            DailyKind.Dish => Loc.F("daily_dish", catalog.LocalName(a)),
            DailyKind.Combo => Loc.F("daily_combo", a),
            _ => Loc.F("daily_count", catalog.LocalName(a), b),
        };
    }

    /// <summary>Achievement list. Titles are Loc keys "ach_&lt;id&gt;" and "ach_&lt;id&gt;_d".</summary>
    public static class Achievements
    {
        public const int DishCount = 11;

        public readonly struct Def
        {
            public readonly string id;
            public readonly Func<GameStats, Profile, bool> done;

            public Def(string id, Func<GameStats, Profile, bool> done)
            {
                this.id = id;
                this.done = done;
            }
        }

        public static readonly Def[] All =
        {
            new("first_merge", (s, p) => s.merges > 0),
            new("beshbarmak", (s, p) => s.maxLevel >= 10),
            new("toy", (s, p) => s.toys > 0),
            new("combo3", (s, p) => s.maxCombo >= 3),
            new("combo5", (s, p) => s.maxCombo >= 5),
            new("score1000", (s, p) => s.score >= 1000),
            new("score3000", (s, p) => s.score >= 3000),
            new("score6000", (s, p) => s.score >= 6000),
            new("album", (s, p) => p.DiscoveredCount >= DishCount),
            new("no_helpers", (s, p) => s.helpersUsed == 0 && s.score >= 1500),
            new("daily3", (s, p) => p.dailyStreak >= 3),
            new("games10", (s, p) => p.gamesPlayed >= 10),
        };

        /// <summary>Unlocks everything that is now done; returns the ids unlocked by this call.</summary>
        public static List<string> Check(GameStats stats, Profile profile)
        {
            var unlocked = new List<string>();
            foreach (var d in All)
                if (!profile.Has(d.id) && d.done(stats, profile) && profile.Unlock(d.id))
                    unlocked.Add(d.id);
            return unlocked;
        }
    }
}
