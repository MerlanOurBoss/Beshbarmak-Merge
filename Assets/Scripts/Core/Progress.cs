using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Progress kept between games: best score, album (with how many times each dish was cooked),
    /// achievements, daily challenges and their streak, the chosen kazan skin.
    /// </summary>
    [Serializable]
    public class Profile
    {
        public const int MaxFreezes = 2;
        /// <summary>Every this many days of streak gives a freeze that saves the streak over one missed day.</summary>
        public const int FreezeEvery = 7;

        public int best;
        public int discoveredMask;
        public int gamesPlayed;
        public List<string> achievements = new();
        /// <summary>Last day on which at least one daily challenge was done.</summary>
        public string dailyDoneDate = "";
        /// <summary>Which of that day's challenges are done (bit per challenge).</summary>
        public int dailyMask;
        public int dailyStreak;
        public int streakFreezes;
        /// <summary>Helpers won by daily challenges, waiting for the next game.</summary>
        public int bonusSpoons, bonusShakes;
        /// <summary>Guests served over all games.</summary>
        public int guestsTotal;
        /// <summary>How many times each dish appeared in the kazan (dropped or made), over all games.</summary>
        public int[] cooked = new int[Achievements.DishCount];
        public int skin;
        /// <summary>Tutorial tips already shown (bit per <see cref="Tip"/>); each is shown once ever.</summary>
        public int tipsSeen;

        /// <summary>Marks the tip as shown; returns true only the first time.</summary>
        public bool SeeTip(Tip tip)
        {
            if ((tipsSeen & (int)tip) != 0) return false;
            tipsSeen |= (int)tip;
            return true;
        }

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

        // ------------------------------------------------------------------ album stars

        /// <summary>Times a dish must be cooked for its 1st, 2nd and 3rd album star.</summary>
        public static int[] StarSteps(int level) => level <= 5 ? SmallSteps : level <= 8 ? MidSteps : BigSteps;

        static readonly int[] SmallSteps = { 1, 150, 600 }, MidSteps = { 1, 25, 100 }, BigSteps = { 1, 5, 20 };

        public static int StarsFor(int level, int times)
        {
            int s = 0;
            foreach (int step in StarSteps(level)) if (times >= step) s++;
            return s;
        }

        public int Cooked(int level) => cooked != null && level < cooked.Length ? cooked[level] : 0;

        public int Stars(int level) => StarsFor(level, Cooked(level));

        public int TotalStars
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Achievements.DishCount; i++) n += Stars(i);
                return n;
            }
        }

        /// <summary>Counts one more of this dish; returns the new star count if a star was just earned, else 0.</summary>
        public int Cook(int level)
        {
            if (cooked == null || cooked.Length < Achievements.DishCount) Array.Resize(ref cooked, Achievements.DishCount);
            int before = Stars(level);
            cooked[level]++;
            int after = Stars(level);
            return after > before ? after : 0;
        }

        // ------------------------------------------------------------------ achievements

        public bool Has(string achievement) => achievements.Contains(achievement);

        public bool Unlock(string achievement)
        {
            if (Has(achievement)) return false;
            achievements.Add(achievement);
            return true;
        }

        // ------------------------------------------------------------------ daily challenges

        public bool DailyDone(DateTime today, int task) => dailyDoneDate == DayKey(today) && (dailyMask & (1 << task)) != 0;

        public int DailyDoneCount(DateTime today)
        {
            if (dailyDoneDate != DayKey(today)) return 0;
            int n = 0;
            for (int m = dailyMask; m != 0; m &= m - 1) n++;
            return n;
        }

        /// <summary>
        /// Records one of today's challenges as done. The first one done on a day continues the streak
        /// (a missed day is covered by a freeze if there is one); every <see cref="FreezeEvery"/> days give a freeze.
        /// </summary>
        public bool CompleteDaily(DateTime today, int task)
        {
            string key = DayKey(today);
            if (dailyDoneDate == key)
            {
                if ((dailyMask & (1 << task)) != 0) return false;
                dailyMask |= 1 << task;
                return true;
            }

            int missed = DaysSinceLast(today) - 1;
            if (missed == 0) dailyStreak++;
            else if (missed > 0 && dailyStreak > 0 && missed <= streakFreezes)
            {
                streakFreezes -= missed;
                dailyStreak++;
            }
            else dailyStreak = 1;
            if (dailyStreak % FreezeEvery == 0) streakFreezes = Mathf.Min(MaxFreezes, streakFreezes + 1);

            dailyDoneDate = key;
            dailyMask = 1 << task;
            return true;
        }

        /// <summary>Streak as it should be shown today (it is lost after more missed days than there are freezes).</summary>
        public int CurrentStreak(DateTime today)
        {
            int missed = DaysSinceLast(today) - 1;
            return missed <= 0 || missed <= streakFreezes ? dailyStreak : 0;
        }

        /// <summary>Days from the last day a challenge was done to <paramref name="today"/> (large if never).</summary>
        int DaysSinceLast(DateTime today)
        {
            if (!DateTime.TryParseExact(dailyDoneDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last))
                return 100000;
            return (int)(today.Date - last.Date).TotalDays;
        }

        public static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>Tutorial tips shown at the moment a mechanic first appears.</summary>
    public enum Tip { Guest = 1, Swap = 2, Feast = 4 }

    public static class ProfileStore
    {
        const string Key = "dk_profile";

        public static Profile Load()
        {
            var p = FromJson(PlayerPrefs.GetString(Key, ""));
            if (p.best == 0) p.best = PlayerPrefs.GetInt("dk_best", 0); // record from the first version
            return p;
        }

        /// <summary>Reads a saved profile, filling in what older versions didn't save.</summary>
        public static Profile FromJson(string json)
        {
            Profile p = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { p = JsonUtility.FromJson<Profile>(json); }
                catch (ArgumentException) { p = null; }
            }
            p ??= new Profile();
            p.achievements ??= new List<string>();
            p.dailyDoneDate ??= "";
            var c = p.cooked ?? new int[0];
            if (c.Length < Achievements.DishCount) Array.Resize(ref c, Achievements.DishCount);
            // Saves from before the counter existed: every discovered dish was cooked at least once.
            for (int i = 0; i < Achievements.DishCount; i++) if (c[i] == 0 && p.IsDiscovered(i)) c[i] = 1;
            p.cooked = c;
            return p;
        }

        public static void Save(Profile p)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(p));
            PlayerPrefs.Save();
        }
    }

    /// <summary>Colour of the kazan's inside, unlocked by album stars. Names are Loc keys "skin_&lt;id&gt;".</summary>
    public static class Skins
    {
        public readonly struct Def
        {
            public readonly string id;
            public readonly int stars;
            public readonly Color top, bottom;

            public Def(string id, int stars, Color top, Color bottom)
            {
                this.id = id;
                this.stars = stars;
                this.top = top;
                this.bottom = bottom;
            }

            /// <summary>Colour for the swatch in the album.</summary>
            public Color Swatch => top.a <= 0f ? Hex.C("#3a3b42") : new Color(top.r, top.g, top.b, 1f);
        }

        public static readonly Def[] All =
        {
            new("iron", 0, Color.clear, Color.clear),
            new("copper", 14, Hex.C("#d9824a", 0.42f), Hex.C("#5c2410", 0.55f)),
            new("turquoise", 22, Hex.C("#3cc6c0", 0.36f), Hex.C("#0a3b4c", 0.55f)),
            new("gold", 30, Hex.C("#f2c448", 0.42f), Hex.C("#6b470a", 0.55f)),
        };

        public static bool Unlocked(int index, Profile p) => index >= 0 && index < All.Length && p.TotalStars >= All[index].stars;

        /// <summary>Indexes of skins that are unlocked at <paramref name="after"/> stars but were not at <paramref name="before"/>.</summary>
        public static IEnumerable<int> NewlyUnlocked(int before, int after)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].stars > before && All[i].stars <= after) yield return i;
        }
    }

    public enum DailyKind { Score, Dish, Combo, Count, Guests }

    /// <summary>Three goals per calendar day (easy, medium, hard), the same for everyone on that date.</summary>
    [Serializable]
    public struct DailyChallenge
    {
        public const int PerDay = 3;

        public DailyKind kind;
        public int tier; // 0 easy, 1 medium, 2 hard
        public int a; // score / dish level / combo / dish level / guests
        public int b; // how many times (Count only)

        static readonly int[][] Scores = { new[] { 3000, 4000 }, new[] { 7000, 8000 }, new[] { 12000, 15000 } };
        static readonly int[][] Dishes = { new[] { 7 }, new[] { 8 }, new[] { 9, 10 } };
        static readonly int[] Combos = { 5, 7, 9 };
        static readonly int[] Guests = { 3, 6, 10 };
        static readonly (int level, int times)[][] Counts =
        {
            new[] { (5, 6), (6, 3) },
            new[] { (6, 6), (7, 3) },
            new[] { (7, 6), (8, 3) },
        };

        /// <summary>Helpers for the next game: a spoon for the easy one, a shake for the medium one, both for the hard one.</summary>
        public int RewardSpoons => tier == 1 ? 0 : 1;
        public int RewardShakes => tier == 0 ? 0 : 1;

        /// <summary>Today's three challenges: different kinds, easy to hard.</summary>
        public static DailyChallenge[] For(DateTime date)
        {
            var r = new System.Random(date.Year * 10000 + date.Month * 100 + date.Day);
            var kinds = new List<DailyKind>((DailyKind[])Enum.GetValues(typeof(DailyKind)));
            var list = new DailyChallenge[PerDay];
            for (int t = 0; t < PerDay; t++)
            {
                int k = r.Next(kinds.Count);
                var c = new DailyChallenge { kind = kinds[k], tier = t };
                kinds.RemoveAt(k);
                switch (c.kind)
                {
                    case DailyKind.Score: c.a = Pick(Scores[t], r); break;
                    case DailyKind.Dish: c.a = Pick(Dishes[t], r); break;
                    case DailyKind.Combo: c.a = Combos[t]; break;
                    case DailyKind.Guests: c.a = Guests[t]; break;
                    default:
                        var (level, times) = Counts[t][r.Next(Counts[t].Length)];
                        c.a = level;
                        c.b = times;
                        break;
                }
                list[t] = c;
            }
            return list;
        }

        static int Pick(int[] options, System.Random r) => options[r.Next(options.Length)];

        public bool IsDone(GameStats s) => kind switch
        {
            DailyKind.Score => s.score >= a,
            DailyKind.Dish => s.maxLevel >= a,
            DailyKind.Combo => s.maxCombo >= a,
            DailyKind.Guests => s.guestsServed >= a,
            _ => a < s.made.Length && s.made[a] >= b,
        };

        public string Describe(DishCatalog catalog) => kind switch
        {
            DailyKind.Score => Loc.F("daily_score", a),
            DailyKind.Dish => Loc.F("daily_dish", catalog.LocalName(a)),
            DailyKind.Combo => Loc.F("daily_combo", a),
            DailyKind.Guests => Loc.F("daily_guests", a),
            _ => Loc.F("daily_count", catalog.LocalName(a), b),
        };
    }

    /// <summary>Achievement list. Titles are Loc keys "ach_&lt;id&gt;" and "ach_&lt;id&gt;_d".</summary>
    public static class Achievements
    {
        public const int DishCount = 11;
        public const int AlbumStars = 15;

        /// <summary>An achievement is done when <see cref="value"/> reaches <see cref="target"/>.</summary>
        public readonly struct Def
        {
            public readonly string id;
            public readonly int target;
            public readonly Func<GameStats, Profile, int> value;

            public Def(string id, int target, Func<GameStats, Profile, int> value)
            {
                this.id = id;
                this.target = target;
                this.value = value;
            }

            public bool Done(GameStats s, Profile p) => value(s, p) >= target;
        }

        public static readonly Def[] All =
        {
            new("first_merge", 1, (s, p) => s.merges),
            new("beshbarmak", 10, (s, p) => s.maxLevel),
            new("besh5", 5, (s, p) => p.Cooked(DishCount - 1)),
            new("besh20", 20, (s, p) => p.Cooked(DishCount - 1)),
            new("toy", 1, (s, p) => s.toys),
            new("combo3", 3, (s, p) => s.maxCombo),
            new("combo5", 5, (s, p) => s.maxCombo),
            new("combo12", 12, (s, p) => s.maxCombo),
            new("score1000", 1000, (s, p) => s.score),
            new("score3000", 3000, (s, p) => s.score),
            new("score6000", 6000, (s, p) => s.score),
            new("score15000", 15000, (s, p) => s.score),
            new("score30000", 30000, (s, p) => s.score),
            new("score50000", 50000, (s, p) => s.score),
            new("album", AlbumStars, (s, p) => p.TotalStars),
            new("no_helpers", 1500, (s, p) => s.helpersUsed == 0 ? s.score : 0),
            new("guests5", 5, (s, p) => s.guestsServed),
            new("guests100", 100, (s, p) => p.guestsTotal),
            new("feast", 1, (s, p) => s.feasts),
            new("daily3", 3, (s, p) => p.dailyStreak),
            new("daily14", 14, (s, p) => p.dailyStreak),
            new("games10", 10, (s, p) => p.gamesPlayed),
            new("games50", 50, (s, p) => p.gamesPlayed),
        };

        /// <summary>Unlocks everything that is now done; returns the ids unlocked by this call.</summary>
        public static List<string> Check(GameStats stats, Profile profile)
        {
            var unlocked = new List<string>();
            foreach (var d in All)
                if (!profile.Has(d.id) && d.Done(stats, profile) && profile.Unlock(d.id))
                    unlocked.Add(d.id);
            return unlocked;
        }

        /// <summary>The locked achievement the player is closest to (index into <see cref="All"/>), or -1.</summary>
        public static int Nearest(GameStats stats, Profile profile)
        {
            int best = -1;
            float bestRatio = 0f;
            for (int i = 0; i < All.Length; i++)
            {
                var d = All[i];
                if (profile.Has(d.id) || d.target <= 1) continue; // yes/no goals have no progress to show
                float ratio = Mathf.Clamp01(d.value(stats, profile) / (float)d.target);
                if (ratio < 1f && ratio > bestRatio)
                {
                    bestRatio = ratio;
                    best = i;
                }
            }
            return best;
        }
    }
}
