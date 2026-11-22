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
        public void ChargesAreEarnedEveryStepAlternating()
        {
            var h = new HelperBank();
            Assert.AreEqual(0, h.OnScore(HelperBank.RewardStep - 1));
            Assert.AreEqual(1, h.OnScore(HelperBank.RewardStep));
            Assert.AreEqual(2, h.Spoons);
            Assert.AreEqual(1, h.OnScore(HelperBank.RewardStep * 2));
            Assert.AreEqual(2, h.Shakes);
            Assert.AreEqual(3, h.OnScore(HelperBank.RewardStep * 5)); // spoon, shake, spoon
            Assert.AreEqual(4, h.Spoons);
            Assert.AreEqual(3, h.Shakes);
            Assert.AreEqual(0, h.OnScore(HelperBank.RewardStep * 5), "the same score must not pay twice");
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
        public void SameDayGivesSameChallenge()
        {
            var d = new DateTime(2026, 11, 22);
            Assert.AreEqual(DailyChallenge.For(d), DailyChallenge.For(d));
        }

        [Test]
        public void EveryKindAppearsAndParametersAreSane()
        {
            var seen = new bool[4];
            var start = new DateTime(2026, 1, 1);
            for (int i = 0; i < 120; i++)
            {
                var c = DailyChallenge.For(start.AddDays(i));
                seen[(int)c.kind] = true;
                switch (c.kind)
                {
                    case DailyKind.Score: Assert.That(c.a, Is.InRange(800, 2000)); break;
                    case DailyKind.Dish: Assert.That(c.a, Is.InRange(6, 9)); break;
                    case DailyKind.Combo: Assert.That(c.a, Is.InRange(3, 4)); break;
                    case DailyKind.Count:
                        Assert.That(c.a, Is.InRange(5, 7));
                        Assert.That(c.b, Is.InRange(2, 3));
                        break;
                }
            }
            CollectionAssert.AreEqual(new[] { true, true, true, true }, seen);
        }

        [Test]
        public void IsDoneChecksTheRightStat()
        {
            var s = new GameStats(11) { score = 1500, maxLevel = 7, maxCombo = 3 };
            s.made[6] = 2;
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Score, a = 1500 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Score, a = 2000 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Dish, a = 7 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Dish, a = 8 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Combo, a = 3 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Combo, a = 4 }.IsDone(s));
            Assert.IsTrue(new DailyChallenge { kind = DailyKind.Count, a = 6, b = 2 }.IsDone(s));
            Assert.IsFalse(new DailyChallenge { kind = DailyKind.Count, a = 6, b = 3 }.IsDone(s));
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
            Assert.IsTrue(p.CompleteDaily(d));
            Assert.AreEqual(1, p.dailyStreak);
            Assert.IsFalse(p.CompleteDaily(d), "same day twice");
            Assert.IsTrue(p.CompleteDaily(d.AddDays(1)));
            Assert.AreEqual(2, p.dailyStreak);
            Assert.IsTrue(p.CompleteDaily(d.AddDays(3)));
            Assert.AreEqual(1, p.dailyStreak);
        }

        [Test]
        public void ShownStreakIsLostAfterAMissedDay()
        {
            var p = new Profile();
            var d = new DateTime(2026, 11, 20);
            p.CompleteDaily(d);
            p.CompleteDaily(d.AddDays(1));
            Assert.AreEqual(2, p.CurrentStreak(d.AddDays(1)));
            Assert.AreEqual(2, p.CurrentStreak(d.AddDays(2)), "still alive the next day");
            Assert.AreEqual(0, p.CurrentStreak(d.AddDays(3)));
        }

        [Test]
        public void SurvivesJson()
        {
            var p = new Profile { best = 1234, gamesPlayed = 7, dailyStreak = 2, dailyDoneDate = "2026-11-22" };
            p.Discover(5);
            p.Unlock("toy");
            var q = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(p));
            Assert.AreEqual(1234, q.best);
            Assert.AreEqual(7, q.gamesPlayed);
            Assert.IsTrue(q.IsDiscovered(5));
            Assert.IsTrue(q.Has("toy"));
            Assert.AreEqual("2026-11-22", q.dailyDoneDate);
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
        public void AlbumNeedsEveryDish()
        {
            var p = new Profile();
            var s = new GameStats(11);
            for (int i = 0; i < 10; i++) p.Discover(i);
            Assert.IsFalse(Achievements.Check(s, p).Contains("album"));
            p.Discover(10);
            Assert.IsTrue(Achievements.Check(s, p).Contains("album"));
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
