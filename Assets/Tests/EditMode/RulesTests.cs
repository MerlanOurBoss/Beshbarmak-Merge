using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Beshbarmak.Tests
{
    public class SpawnPickerTests
    {
        static readonly int[] Weights = { 32, 26, 20, 13, 9 };

        [TestCase(0f, 0)]
        [TestCase(0.31f, 0)]
        [TestCase(0.33f, 1)]
        [TestCase(0.57f, 1)]
        [TestCase(0.59f, 2)]
        [TestCase(0.90f, 3)]
        [TestCase(0.92f, 4)]
        [TestCase(0.9999f, 4)]
        public void PickFollowsWeights(float roll, int expected) => Assert.AreEqual(expected, SpawnPicker.Pick(Weights, roll));

        [Test]
        public void NeverThreeOfTheSameInARow()
        {
            for (float r = 0f; r < 1f; r += 0.01f)
                Assert.AreNotEqual(0, SpawnPicker.Pick(Weights, r, 0, 0, false), $"roll {r}");
            Assert.AreEqual(0, SpawnPicker.Pick(Weights, 0f, 0, 1, false), "two different before: anything goes");
        }

        [Test]
        public void OnlySmallDishesInDanger()
        {
            for (float r = 0f; r < 1f; r += 0.01f)
                Assert.Less(SpawnPicker.Pick(Weights, r, -1, -1, true), SpawnPicker.DangerLevels, $"roll {r}");
        }

        [Test]
        public void DangerAndRepeatTogetherStillGiveADish()
        {
            for (float r = 0f; r < 1f; r += 0.05f)
            {
                int x = SpawnPicker.Pick(Weights, r, 1, 1, true);
                Assert.That(x, Is.EqualTo(0).Or.EqualTo(2), $"roll {r}");
            }
        }
    }

    public class ComboTests
    {
        [Test]
        public void MergesCloseInTimeBuildACombo()
        {
            var c = new ComboTracker();
            Assert.AreEqual(1, c.Register(10f));
            Assert.AreEqual(2, c.Register(11f));
            Assert.AreEqual(3, c.Register(11f + ComboTracker.Window)); // exactly at the edge still counts
            Assert.AreEqual(3, c.Best);
        }

        [Test]
        public void PauseLongerThanWindowStartsOver()
        {
            var c = new ComboTracker();
            c.Register(0f);
            c.Register(1f);
            Assert.AreEqual(1, c.Register(1f + ComboTracker.Window + 0.01f));
            Assert.AreEqual(2, c.Best);
        }

        [Test]
        public void MultiplierIsCapped()
        {
            var c = new ComboTracker();
            for (int i = 0; i < 8; i++) c.Register(i * 0.1f);
            Assert.AreEqual(8, c.Count);
            Assert.AreEqual(ComboTracker.MaxMultiplier, c.Multiplier);
        }

        [TestCase(10, 0, 10)]
        [TestCase(10, 1, 10)]
        [TestCase(10, 3, 30)]
        [TestCase(10, 9, 50)]
        public void ApplyMultipliesPoints(int points, int combo, int expected) => Assert.AreEqual(expected, ComboTracker.Apply(points, combo));

        [Test]
        public void ResetClearsEverything()
        {
            var c = new ComboTracker();
            c.Register(0f);
            c.Register(0.5f);
            c.Reset();
            Assert.AreEqual(0, c.Count);
            Assert.AreEqual(0, c.Best);
            Assert.AreEqual(1, c.Register(0.6f));
        }
    }

    public class HelperBankTests
    {
        [Test]
        public void StartsWithOneOfEach()
        {
            var h = new HelperBank();
            Assert.AreEqual(1, h.Spoons);
            Assert.AreEqual(1, h.Shakes);
        }

        [Test]
        public void EachChargeCostsMoreThanThePrevious()
        {
            CollectionAssert.AreEqual(new[] { 500, 1600, 3300, 5600, 8500 }, Enumerable.Range(1, 5).Select(HelperBank.Threshold).ToArray());
        }

        [Test]
        public void ChargesAreEarnedAtThresholdsAlternating()
        {
            var h = new HelperBank();
            Assert.AreEqual(0, h.OnScore(499));
            Assert.AreEqual(1, h.OnScore(500));
            Assert.AreEqual(2, h.Spoons);
            Assert.AreEqual(0, h.OnScore(1599));
            Assert.AreEqual(1, h.OnScore(1600));
            Assert.AreEqual(2, h.Shakes);
            Assert.AreEqual(2, h.OnScore(5600)); // spoon, shake
            Assert.AreEqual(3, h.Spoons);
            Assert.AreEqual(3, h.Shakes);
            Assert.AreEqual(0, h.OnScore(5600), "the same score must not pay twice");
            Assert.AreEqual(8500, h.NextThreshold);
        }

        [Test]
        public void UsingNeedsACharge()
        {
            var h = new HelperBank();
            Assert.IsTrue(h.TryUse(Helper.Spoon));
            Assert.IsFalse(h.TryUse(Helper.Spoon));
            Assert.AreEqual(0, h.Spoons);
            Assert.AreEqual(1, h.Shakes);
            h.Reset();
            Assert.AreEqual(1, h.Spoons);
        }
    }

    public class DailyChallengeTests
    {
        [Test]
        public void SameDayGivesSameChallenges()
        {
            var d = new DateTime(2026, 11, 22);
            CollectionAssert.AreEqual(DailyChallenge.For(d), DailyChallenge.For(d));
        }

        [Test]
        public void ThreeDifferentKindsFromEasyToHard()
        {
            var seen = new bool[5];
            var start = new DateTime(2026, 1, 1);
            for (int i = 0; i < 120; i++)
            {
                var list = DailyChallenge.For(start.AddDays(i));
                Assert.AreEqual(DailyChallenge.PerDay, list.Length);
                CollectionAssert.AllItemsAreUnique(list.Select(c => c.kind));
                for (int t = 0; t < list.Length; t++)
                {
                    var c = list[t];
                    Assert.AreEqual(t, c.tier);
                    seen[(int)c.kind] = true;
                    switch (c.kind)
                    {
                        case DailyKind.Score: Assert.That(c.a, Is.InRange(3000, 15000)); break;
                        case DailyKind.Dish: Assert.That(c.a, Is.InRange(7, 10)); break;
                        case DailyKind.Combo: Assert.That(c.a, Is.InRange(5, 9)); break;
                        case DailyKind.Guests: Assert.That(c.a, Is.InRange(3, 10)); break;
                        case DailyKind.Count:
                            Assert.That(c.a, Is.InRange(5, 8));
                            Assert.That(c.b, Is.InRange(3, 6));
                            break;
                    }
                }
            }
            CollectionAssert.AreEqual(new[] { true, true, true, true, true }, seen);
        }

        [Test]
        public void HarderTiersAskForMore()
        {
            var start = new DateTime(2026, 1, 1);
            for (int i = 0; i < 200; i++)
                foreach (var c in DailyChallenge.For(start.AddDays(i)))
                    if (c.kind == DailyKind.Score)
                        Assert.That(c.a, c.tier == 0 ? Is.LessThan(5000) : c.tier == 1 ? Is.InRange(5000, 10000) : Is.GreaterThan(10000));
        }

        [Test]
        public void HarderTiersPayMore()
        {
            (int, int) Reward(int tier) { var c = new DailyChallenge { tier = tier }; return (c.RewardSpoons, c.RewardShakes); }
            Assert.AreEqual((1, 0), Reward(0));
            Assert.AreEqual((0, 1), Reward(1));
            Assert.AreEqual((1, 1), Reward(2));
        }

        [Test]
        public void IsDoneChecksTheRightStat()
        {
            var s = new GameStats(11) { score = 1500, maxLevel = 7, maxCombo = 3, guestsServed = 2 };
            s.made[6] = 2;
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Score, a = 1500 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Score, a = 2000 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Dish, a = 7 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Dish, a = 8 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Combo, a = 3 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Combo, a = 4 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Count, a = 6, b = 2 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Count, a = 6, b = 3 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Guests, a = 2 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Guests, a = 4 }.IsDone(s));
        }
    }

    public class ProfileTests
    {
        [Test]
        public void DiscoverCountsOnlyTheFirstTime()
        {
            var p = new Profile();
            Assert.IsTrue(p.Discover(3));
            Assert.IsFalse(p.Discover(3));
            p.Discover(10);
            Assert.AreEqual(2, p.DiscoveredCount);
            Assert.IsTrue(p.IsDiscovered(10));
            Assert.IsFalse(p.IsDiscovered(0));
        }

        [Test]
        public void DailyStreakGrowsOnConsecutiveDaysAndResetsAfterAGap()
        {
            var p = new Profile();
            var d = new DateTime(2026, 11, 20);
            Assert.IsTrue(p.CompleteDaily(d, 0));
            Assert.AreEqual(1, p.dailyStreak);
            Assert.IsFalse(p.CompleteDaily(d, 0), "same challenge twice");
            Assert.IsTrue(p.CompleteDaily(d, 2), "another challenge the same day");
            Assert.AreEqual(1, p.dailyStreak, "the streak counts days, not challenges");
            Assert.AreEqual(2, p.DailyDoneCount(d));
            Assert.IsTrue(p.DailyDone(d, 2));
            Assert.IsFalse(p.DailyDone(d, 1));
            Assert.IsTrue(p.CompleteDaily(d.AddDays(1), 1));
            Assert.AreEqual(2, p.dailyStreak);
            Assert.IsFalse(p.DailyDone(d.AddDays(1), 2), "yesterday's challenges don't carry over");
            Assert.IsTrue(p.CompleteDaily(d.AddDays(3), 0));
            Assert.AreEqual(1, p.dailyStreak);
        }

        [Test]
        public void ShownStreakIsLostAfterAMissedDay()
        {
            var p = new Profile();
            var d = new DateTime(2026, 11, 20);
            p.CompleteDaily(d, 0);
            p.CompleteDaily(d.AddDays(1), 0);
            Assert.AreEqual(2, p.CurrentStreak(d.AddDays(1)));
            Assert.AreEqual(2, p.CurrentStreak(d.AddDays(2)), "still alive the next day");
            Assert.AreEqual(0, p.CurrentStreak(d.AddDays(3)));
        }

        [Test]
        public void AWeekOfStreakGivesAFreezeThatSavesAMissedDay()
        {
            var p = new Profile();
            var d = new DateTime(2026, 11, 1);
            for (int i = 0; i < Profile.FreezeEvery; i++) p.CompleteDaily(d.AddDays(i), 0);
            Assert.AreEqual(7, p.dailyStreak);
            Assert.AreEqual(1, p.streakFreezes);

            var after = d.AddDays(Profile.FreezeEvery + 1); // one day missed
            Assert.AreEqual(7, p.CurrentStreak(after), "the freeze keeps the streak alive");
            p.CompleteDaily(after, 0);
            Assert.AreEqual(8, p.dailyStreak);
            Assert.AreEqual(0, p.streakFreezes);

            p.CompleteDaily(after.AddDays(2), 0); // missed again, no freeze left
            Assert.AreEqual(1, p.dailyStreak);
        }

        [Test]
        public void FreezesAreCapped()
        {
            var p = new Profile();
            var d = new DateTime(2026, 1, 1);
            for (int i = 0; i < Profile.FreezeEvery * 5; i++) p.CompleteDaily(d.AddDays(i), 0);
            Assert.AreEqual(Profile.MaxFreezes, p.streakFreezes);
        }

        [Test]
        public void EachTipIsShownOnceEver()
        {
            var p = new Profile();
            Assert.IsTrue(p.SeeTip(Tip.Guest));
            Assert.IsFalse(p.SeeTip(Tip.Guest));
            Assert.IsTrue(p.SeeTip(Tip.Feast), "tips are independent");
            var q = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(p));
            Assert.IsFalse(q.SeeTip(Tip.Guest), "remembered in the save");
            Assert.IsTrue(q.SeeTip(Tip.Swap));
        }

        [Test]
        public void OldSaveGetsAStarForEveryDiscoveredDish()
        {
            var p = ProfileStore.FromJson("{\"best\":500,\"discoveredMask\":7,\"dailyDoneDate\":\"2026-11-20\",\"dailyStreak\":2}");
            Assert.AreEqual(3, p.TotalStars);
            Assert.AreEqual(1, p.Cooked(2));
            Assert.AreEqual(0, p.Cooked(3));
            Assert.AreEqual(500, p.best);
            Assert.AreEqual(2, p.dailyStreak);
        }

        [Test]
        public void CookingEarnsAlbumStars()
        {
            var p = new Profile();
            int second = Profile.StarSteps(3)[1];
            Assert.AreEqual(1, p.Cook(3), "first time: first star");
            for (int i = 2; i < second; i++) Assert.AreEqual(0, p.Cook(3));
            Assert.AreEqual(2, p.Cook(3), $"{second} times: second star");
            Assert.AreEqual(2, p.Stars(3));
            Assert.Less(Profile.StarSteps(10)[1], second, "big dishes need fewer");
            CookToSecondStar(p, 10);
            Assert.AreEqual(4, p.TotalStars);
        }

        /// <summary>Cooks a dish until it has its second album star.</summary>
        internal static void CookToSecondStar(Profile p, int level)
        {
            while (p.Stars(level) < 2) p.Cook(level);
        }

        [Test]
        public void SkinsUnlockWithStars()
        {
            var p = new Profile();
            Assert.IsTrue(Skins.Unlocked(0, p));
            for (int i = 0; i < 11; i++) p.Cook(i);
            Assert.AreEqual(11, p.TotalStars);
            Assert.IsFalse(Skins.Unlocked(1, p), "seeing every dish once is not enough for the first kazan");
            for (int lv = 10; p.TotalStars < Skins.All[1].stars; lv--) CookToSecondStar(p, lv);
            Assert.IsTrue(Skins.Unlocked(1, p));
            Assert.IsFalse(Skins.Unlocked(2, p));
            int s1 = Skins.All[1].stars;
            CollectionAssert.AreEqual(new[] { 1 }, Skins.NewlyUnlocked(s1 - 1, s1).ToArray());
            CollectionAssert.IsEmpty(Skins.NewlyUnlocked(s1, s1 + 2).ToArray());
        }

        [Test]
        public void SurvivesJson()
        {
            var p = new Profile { best = 1234, gamesPlayed = 7, dailyStreak = 2, dailyDoneDate = "2026-11-22", dailyMask = 5, streakFreezes = 1, skin = 2 };
            p.Discover(5);
            p.Unlock("toy");
            p.Cook(4);
            p.Cook(4);
            var q = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(p));
            Assert.AreEqual(1234, q.best);
            Assert.AreEqual(7, q.gamesPlayed);
            Assert.IsTrue(q.IsDiscovered(5));
            Assert.IsTrue(q.Has("toy"));
            Assert.AreEqual("2026-11-22", q.dailyDoneDate);
            Assert.AreEqual(5, q.dailyMask);
            Assert.AreEqual(1, q.streakFreezes);
            Assert.AreEqual(2, q.skin);
            Assert.AreEqual(2, q.Cooked(4));
        }
    }

    public class AchievementTests
    {
        [Test]
        public void UnlocksOnceWhenReached()
        {
            var p = new Profile();
            var s = new GameStats(11);
            CollectionAssert.IsEmpty(Achievements.Check(s, p));
            s.merges = 1;
            CollectionAssert.AreEqual(new[] { "first_merge" }, Achievements.Check(s, p));
            CollectionAssert.IsEmpty(Achievements.Check(s, p));
        }

        [Test]
        public void AlbumNeedsStars()
        {
            var p = new Profile();
            var s = new GameStats(11);
            for (int i = 0; i < 11; i++) p.Cook(i);
            Assert.IsFalse(Achievements.Check(s, p).Contains("album"), "11 stars are not enough");
            for (int lv = 10; p.TotalStars < Achievements.AlbumStars; lv--) ProfileTests.CookToSecondStar(p, lv);
            Assert.AreEqual(Achievements.AlbumStars, p.TotalStars);
            Assert.IsTrue(Achievements.Check(s, p).Contains("album"));
        }

        [Test]
        public void NearestIsTheClosestLockedGoal()
        {
            var p = new Profile { gamesPlayed = 9 };
            var s = new GameStats(11) { score = 500, helpersUsed = 1 };
            Assert.AreEqual("games10", Achievements.All[Achievements.Nearest(s, p)].id);
            p.Unlock("games10");
            Assert.AreEqual("score1000", Achievements.All[Achievements.Nearest(s, p)].id);
        }

        [Test]
        public void NoHelpersFailsIfAHelperWasUsed()
        {
            var s = new GameStats(11) { score = 2000, helpersUsed = 1 };
            Assert.IsFalse(Achievements.Check(s, new Profile()).Contains("no_helpers"));
            s.helpersUsed = 0;
            Assert.IsTrue(Achievements.Check(s, new Profile()).Contains("no_helpers"));
        }

        [Test]
        public void IdsAreUniqueAndTranslated()
        {
            var ids = Achievements.All.Select(a => a.id).ToList();
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (Lang l in Enum.GetValues(typeof(Lang)))
                foreach (string id in ids)
                {
                    Assert.IsTrue(Loc.Has("ach_" + id, l), $"{l}: ach_{id}");
                    Assert.IsTrue(Loc.Has("ach_" + id + "_d", l), $"{l}: ach_{id}_d");
                }
        }
    }

    public class LocTests
    {
        [Test]
        public void AllLanguagesHaveTheSameKeys()
        {
            var ru = Loc.Keys(Lang.Ru).OrderBy(k => k).ToList();
            CollectionAssert.AreEquivalent(ru, Loc.Keys(Lang.Kz).ToList(), "Kazakh");
            CollectionAssert.AreEquivalent(ru, Loc.Keys(Lang.En).ToList(), "English");
        }

        [Test]
        public void PlaceholdersMatchAcrossLanguages()
        {
            foreach (string key in Loc.Keys(Lang.Ru))
            {
                string Holes(Lang l) => string.Join(",", Regex.Matches(Loc.T(key, l), @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x));
                Assert.AreEqual(Holes(Lang.Ru), Holes(Lang.Kz), key);
                Assert.AreEqual(Holes(Lang.Ru), Holes(Lang.En), key);
            }
        }

        [TestCase(SystemLanguage.Russian, Lang.Ru)]
        [TestCase(SystemLanguage.Unknown, Lang.Ru)] // Kazakh too
        [TestCase(SystemLanguage.English, Lang.En)]
        [TestCase(SystemLanguage.German, Lang.En)]
        public void FirstLaunchLanguageFollowsTheSystem(SystemLanguage system, Lang expected) =>
            Assert.AreEqual(expected, Loc.ForSystem(system));

        [Test]
        public void ToggleCyclesThroughAllLanguages()
        {
            var saved = Loc.Lang;
            string savedPref = PlayerPrefs.GetString("dk_lang", "ru");
            try
            {
                Loc.Lang = Lang.Ru;
                Loc.Toggle();
                Assert.AreEqual(Lang.Kz, Loc.Lang);
                Loc.Toggle();
                Assert.AreEqual(Lang.En, Loc.Lang);
                Loc.Toggle();
                Assert.AreEqual(Lang.Ru, Loc.Lang);
            }
            finally
            {
                Loc.Lang = saved;
                PlayerPrefs.SetString("dk_lang", savedPref);
            }
        }
    }

    public class CatalogAssetTests
    {
        DishCatalog cat;

        [SetUp]
        public void Load()
        {
            cat = AssetDatabase.LoadAssetAtPath<DishCatalog>("Assets/Data/DishCatalog.asset");
            Assert.IsNotNull(cat, "Run Beshbarmak / Rebuild Game Scene first");
        }

        [Test]
        public void ElevenDishesGrowingInSize()
        {
            Assert.AreEqual(Achievements.DishCount, cat.Count);
            for (int i = 1; i < cat.Count; i++)
            {
                Assert.Greater(cat[i].radius, cat[i - 1].radius, $"radius of {i}");
                Assert.Greater(cat[i].score, cat[i - 1].score, $"score of {i}");
            }
            Assert.LessOrEqual(cat.spawnWeights.Length, cat.Count);
        }

        [Test]
        public void EveryDishHasPicturesAndTexts()
        {
            int[] blinking = { 0, 2, 3, 5, 6, 7, 9 };
            for (int i = 0; i < cat.Count; i++)
            {
                var d = cat[i];
                Assert.IsNotNull(d.sprite, $"sprite {i}");
                if (blinking.Contains(i)) Assert.IsNotNull(d.blinkSprite, $"blink sprite {i}");
                foreach (var s in new[] { d.kz, d.ru, d.en, d.descRu, d.descKz, d.descEn, d.factRu, d.factKz, d.factEn })
                    Assert.IsFalse(string.IsNullOrWhiteSpace(s), $"text of dish {i}");
            }
        }
    }

    public class SynthTests
    {
        [Test]
        public void PluckStaysInRangeAndFades()
        {
            var d = Synth.Pluck(293.66f, 1f, new System.Random(1));
            Assert.AreEqual(Synth.SampleRate, d.Length);
            Assert.That(d.All(x => x >= -1f && x <= 1f && !float.IsNaN(x)));
            float Energy(int from, int to) => d.Skip(from).Take(to - from).Sum(x => x * x);
            Assert.Less(Energy(d.Length * 9 / 10, d.Length), Energy(0, d.Length / 10));
        }

        [Test]
        public void MusicLoopIsNormalizedAndAboutTwentyFiveSeconds()
        {
            const int rate = 22050; // half rate keeps the test quick
            var mix = Music.Compose(rate);
            float seconds = mix.Length / (float)rate;
            Assert.That(seconds, Is.InRange(20f, 30f));
            float peak = mix.Max(x => Mathf.Abs(x));
            Assert.That(peak, Is.InRange(0.79f, 0.81f));
            Assert.That(mix.All(x => !float.IsNaN(x)));
        }
    }
}
