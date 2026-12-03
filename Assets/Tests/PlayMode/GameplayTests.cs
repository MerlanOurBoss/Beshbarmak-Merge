using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Beshbarmak.Tests
{
    /// <summary>
    /// Runs the real Game scene. Saved progress (PlayerPrefs) is backed up before each test and restored after,
    /// so running the tests doesn't touch the player's record, album or achievements.
    /// </summary>
    public class GameplayTests
    {
        static readonly string[] Keys = { "dk_profile", "dk_best", "dk_game", "dk_lang", "dk_music", "dk_sfx" };
        readonly string[] saved = new string[Keys.Length];
        GameController game;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            for (int i = 0; i < Keys.Length; i++) saved[i] = PlayerPrefs.HasKey(Keys[i]) ? Read(Keys[i]) : null;
            PlayerPrefs.DeleteKey("dk_profile");
            PlayerPrefs.DeleteKey("dk_best");
            SavedGame.Clear();
            PlayerPrefs.SetFloat("dk_music", 0f); // quiet tests
            PlayerPrefs.SetFloat("dk_sfx", 0f);
            yield return LoadGame();
            game.NewGame();
        }

        IEnumerator LoadGame()
        {
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;
            game = Object.FindAnyObjectByType<GameController>();
            Assert.IsNotNull(game, "GameController not found in the Game scene");
            game.SaveOnExit = false;
        }

        [UnityTearDown]
        public IEnumerator Restore()
        {
            Time.timeScale = 1f;
            for (int i = 0; i < Keys.Length; i++)
            {
                if (saved[i] == null) PlayerPrefs.DeleteKey(Keys[i]);
                else Write(Keys[i], saved[i]);
            }
            PlayerPrefs.Save();
            yield return null;
        }

        static string Read(string key) => key is "dk_music" or "dk_sfx" ? PlayerPrefs.GetFloat(key).ToString("R") : key == "dk_best" ? PlayerPrefs.GetInt(key).ToString() : PlayerPrefs.GetString(key);

        static void Write(string key, string value)
        {
            if (key is "dk_music" or "dk_sfx") PlayerPrefs.SetFloat(key, float.Parse(value));
            else if (key == "dk_best") PlayerPrefs.SetInt(key, int.Parse(value));
            else PlayerPrefs.SetString(key, value);
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator TwoSameDishesMerge()
        {
            game.SpawnForTest(2, World.U(200, 700));
            game.SpawnForTest(2, World.U(202, 640));
            yield return Wait(1f);
            Assert.AreEqual(1, game.BodyCount);
            Assert.AreEqual(10, game.Score, "samsa is worth 10");
            Assert.AreEqual(1, game.Stats.merges);
        }

        [UnityTest]
        public IEnumerator ChainOfMergesIsACombo()
        {
            game.SpawnForTest(2, World.U(260, 760));
            game.SpawnForTest(1, World.U(258, 680));
            game.SpawnForTest(1, World.U(262, 640));
            yield return Wait(1.2f);
            Assert.AreEqual(2, game.Stats.maxCombo);
            Assert.AreEqual(6 + 10 * 2, game.Score, "kymyz ×1 then samsa ×2");
        }

        [UnityTest]
        public IEnumerator TwoBeshbarmaksMakeAToy()
        {
            game.SpawnForTest(10, World.U(260, 700));
            game.SpawnForTest(10, World.U(262, 480));
            game.SpawnForTest(0, World.U(80, 560));
            game.SpawnForTest(GameController.ToyClearsUpTo, World.U(430, 560));
            game.SpawnForTest(GameController.ToyClearsUpTo + 1, World.U(400, 300));
            yield return Wait(1.2f);
            Assert.AreEqual(1, game.Stats.toys);
            Assert.AreEqual(game.catalog.finalMergeScore, game.Score);
            Assert.AreEqual(1, game.BodyCount, "the small dishes are eaten too");
            Assert.AreEqual(GameController.ToyClearsUpTo + 1, game.Bodies[0].Level);
        }

        [UnityTest]
        public IEnumerator DropRespectsCooldown()
        {
            yield return Wait(0.3f); // start-of-game cooldown
            game.SetAimForTest(120f);
            game.Drop();
            game.Drop();
            Assert.AreEqual(1, game.Dropped, "second drop is blocked by the cooldown");
            yield return Wait(GameController.DropCooldown + 0.1f);
            game.Drop();
            Assert.AreEqual(2, game.Dropped);
        }

        [UnityTest]
        public IEnumerator SpoonRemovesADish()
        {
            var b = game.SpawnForTest(4, World.U(260, 700));
            yield return null;
            game.ToggleSpoon();
            Assert.IsTrue(game.SpoonMode);
            game.UseSpoonOn(b);
            yield return null;
            Assert.AreEqual(0, game.BodyCount);
            Assert.AreEqual(0, game.Helpers.Spoons);
            Assert.AreEqual(1, game.Stats.helpersUsed);
            Assert.IsFalse(game.SpoonMode);
        }

        [UnityTest]
        public IEnumerator MergedDishIsHappy()
        {
            game.SpawnForTest(2, World.U(200, 700));
            game.SpawnForTest(2, World.U(202, 640));
            yield return Wait(0.3f);
            var made = Object.FindAnyObjectByType<DishBody>();
            Assert.IsNotNull(made);
            Assert.AreEqual(3, made.Level);
            Assert.AreEqual(DishBody.Mood.Happy, made.Face);
        }

        static DishBody Stuck(GameController game, int level, float x)
        {
            var b = game.SpawnForTest(level, World.U(x, 180));
            b.Rb.bodyType = RigidbodyType2D.Kinematic;
            b.Rb.linearVelocity = Vector2.zero;
            return b;
        }

        static IEnumerator Until(System.Func<bool> condition, float seconds = 10f)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < limit) yield return null;
        }

        [UnityTest]
        public IEnumerator OverflowOffersARescueOnceThenEndsTheGame()
        {
            Stuck(game, 6, 120);
            yield return Until(() => game.modals.rescue.IsOpen);
            Assert.IsTrue(game.modals.rescue.IsOpen, "the rescue is offered");
            Assert.AreEqual(0f, Time.timeScale, "the game waits for the answer");

            game.modals.OnRescueYes();
            yield return null;
            Assert.AreEqual(GameController.State.Play, game.Phase);
            Assert.AreEqual(0, game.BodyCount, "the stuck dish was taken away");
            Assert.IsTrue(game.RescueUsed);
            Assert.AreEqual(1, game.Stats.helpersUsed);

            Stuck(game, 6, 120);
            yield return Until(() => game.Phase == GameController.State.Over);
            Assert.AreEqual(GameController.State.Over, game.Phase, "no second rescue");
            Assert.IsTrue(game.modals.over.IsOpen);
            Assert.AreEqual(0f, Time.timeScale, "the game is paused behind the dialog");
            Assert.AreEqual(1, game.Profile.gamesPlayed);
        }

        [UnityTest]
        public IEnumerator RestartingInTheMiddleKeepsTheRecord()
        {
            yield return Wait(0.3f);
            game.Drop();
            game.SpawnForTest(6, World.U(100, 700));
            game.SpawnForTest(6, World.U(102, 560));
            yield return Wait(1f);
            int score = game.Score;
            Assert.Greater(score, 0);
            game.SaveAll();
            game.modals.OnConfirmYes();
            Assert.AreEqual(0, game.Score);
            Assert.AreEqual(score, game.Profile.best);
            Assert.AreEqual(score, ProfileStore.Load().best, "written to disk too");
            Assert.AreEqual(1, game.Profile.gamesPlayed);
            Assert.IsNull(SavedGame.Load(game.catalog.Count), "the dropped game must not come back");

            game.NewGame(); // nothing was played
            Assert.AreEqual(1, game.Profile.gamesPlayed);
        }

        [UnityTest]
        public IEnumerator UnfinishedGameContinuesAfterReload()
        {
            yield return Wait(0.3f);
            game.SpawnForTest(6, World.U(150, 700));
            game.SpawnForTest(6, World.U(152, 560));
            game.Drop();
            game.UseShake();
            yield return Wait(3f);
            game.SetGuestForTest(5, 2);
            game.Guest.served = 1;
            game.SetQueueForTest(2, 4);
            int score = game.Score, bodies = game.BodyCount, dropped = game.Dropped;
            float time = game.GameTime;
            Assert.AreEqual(1, game.Stats.made[7], "the two kazy merged");
            Vector2 pos = First(7).Rb.position;
            game.SaveAll();

            yield return LoadGame();
            Assert.AreEqual(score, game.Score);
            Assert.AreEqual(bodies, game.BodyCount);
            Assert.AreEqual(dropped, game.Dropped);
            Assert.AreEqual(1, game.Stats.made[7]);
            Assert.AreEqual(7, game.MaxLevel);
            Assert.GreaterOrEqual(game.GameTime, time);
            Assert.AreEqual(2, game.Current);
            Assert.AreEqual(4, game.Next);
            Assert.AreEqual(5, game.Guest.level);
            Assert.AreEqual(1, game.Guest.served);
            Assert.AreEqual(0, game.Helpers.Shakes, "the used helper stays used");
            Assert.Less((First(7).Rb.position - pos).magnitude, 0.3f, "dishes lie where they were");
        }

        DishBody First(int level)
        {
            foreach (var b in game.Bodies) if (b.Level == level) return b;
            return null;
        }

        [UnityTest]
        public IEnumerator ClosingDuringTheRescueOfferKeepsTheOffer()
        {
            yield return Wait(0.3f);
            game.Drop();
            Stuck(game, 6, 120);
            yield return Until(() => game.modals.rescue.IsOpen);
            game.SaveAll();
            yield return LoadGame();
            Assert.AreEqual(1, game.Dropped, "the game continues");
            Assert.IsFalse(game.RescueUsed, "the player hasn't answered yet");
        }

        [UnityTest]
        public IEnumerator ClosingDuringTheEndingDoesNotContinueTheGame()
        {
            yield return Wait(0.3f);
            game.Drop();
            game.SaveAll();
            game.TriggerEnd();
            game.SaveAll();
            Assert.IsNull(SavedGame.Load(game.catalog.Count));
            Assert.AreEqual(1, game.Profile.gamesPlayed);
            yield return Until(() => game.Phase == GameController.State.Over);
            game.modals.OnAgain();
            Assert.AreEqual(1, game.Profile.gamesPlayed, "counted once");
        }

        [UnityTest]
        public IEnumerator DailyChallengesGiveHelpersForTheNextGameOnly()
        {
            yield return Wait(0.3f);
            game.Drop();
            game.Stats.score = 1000000; // enough for every kind of challenge
            game.Stats.maxLevel = game.Stats.maxCombo = game.Stats.guestsServed = 100;
            for (int i = 0; i < game.Stats.made.Length; i++) game.Stats.made[i] = 100;
            game.TriggerEnd();
            Assert.AreEqual(DailyChallenge.PerDay, game.Profile.DailyDoneCount(GameController.Today));
            Assert.AreEqual(2, game.Profile.bonusSpoons);
            Assert.AreEqual(2, game.Profile.bonusShakes);

            for (int i = 0; i < 2; i++) // a restart before the first drop must not lose the gift
            {
                game.NewGame();
                Assert.AreEqual(HelperBank.StartCharges + 2, game.Helpers.Spoons);
                Assert.AreEqual(HelperBank.StartCharges + 2, game.Helpers.Shakes);
            }
            yield return Wait(0.3f);
            game.Drop();
            Assert.AreEqual(0, game.Profile.bonusSpoons + game.Profile.bonusShakes);
            game.NewGame();
            Assert.AreEqual(HelperBank.StartCharges, game.Helpers.Spoons, "the gift is for one game");
        }

        [UnityTest]
        public IEnumerator GameFromAnotherDayDoesNotCountForTodaysChallenges()
        {
            yield return Wait(0.3f);
            game.Drop();
            Assert.IsTrue(game.DailyCounts);
            game.SaveAll();
            var s = SavedGame.Load(game.catalog.Count);
            s.day = "2020-01-01";
            s.stats.score = 1000000;
            s.stats.maxLevel = s.stats.maxCombo = s.stats.guestsServed = 100;
            s.Save();
            yield return LoadGame();
            Assert.IsFalse(game.DailyCounts);
            StringAssert.Contains(Loc.T("dailyOldGame"), Modals.DailyText(game, game.catalog));
            game.TriggerEnd();
            Assert.AreEqual(0, game.Profile.DailyDoneCount(GameController.Today));
            game.NewGame();
            Assert.IsTrue(game.DailyCounts);
        }

        [UnityTest]
        public IEnumerator BrokenSaveStartsANewGame()
        {
            PlayerPrefs.SetString(SavedGame.Key, "{\"dishes\":[{\"level\":99}]}");
            yield return LoadGame();
            Assert.AreEqual(0, game.Dropped);
            Assert.AreEqual(0, game.BodyCount);
            Assert.AreEqual(GameController.State.Play, game.Phase);
        }

        [UnityTest]
        public IEnumerator DecliningTheRescueEndsTheGame()
        {
            Stuck(game, 6, 120);
            yield return Until(() => game.modals.rescue.IsOpen);
            game.modals.OnRescueNo();
            yield return Until(() => game.Phase == GameController.State.Over);
            Assert.AreEqual(GameController.State.Over, game.Phase);
            Assert.IsTrue(game.modals.over.IsOpen);
        }

        [UnityTest]
        public IEnumerator RescueTakesTheThreeHighestDishes()
        {
            var low = game.SpawnForTest(0, World.U(260, 780));
            for (int i = 0; i < 3; i++) Stuck(game, 4 + i, 100 + i * 140);
            yield return null;
            game.Rescue();
            yield return null;
            Assert.AreEqual(1, game.BodyCount);
            Assert.IsTrue(low != null && !low.Dead, "the lowest dish stays");
        }

        [UnityTest]
        public IEnumerator ServingAGuestPaysPoints()
        {
            game.SpawnForTest(3, World.U(260, 760));
            game.SetGuestForTest(3, 1);
            yield return Wait(0.5f);
            Assert.IsNotNull(game.FindServable());
            game.ServeGuest();
            yield return null;
            Assert.AreEqual(0, game.BodyCount);
            Assert.AreEqual(10 * GuestOrder.PointsPerScore, game.Score);
            Assert.AreEqual(1, game.Stats.guestsServed);
            Assert.IsNull(game.Guest, "the guest leaves happy");
            Assert.AreEqual(HelperBank.StartCharges, game.Helpers.Spoons, "guests no longer give helpers");
        }

        [UnityTest]
        public IEnumerator FirstGuestShowsATipOnceAndApaSmilesWhenServed()
        {
            game.SpawnForTest(3, World.U(260, 760));
            game.CallGuestForTest();
            Assert.AreEqual(1, game.Stats.guestsCome);
            Assert.IsTrue(game.hud.tipGroup.gameObject.activeSelf, "tip on the first guest ever");
            Assert.IsTrue((game.Profile.tipsSeen & (int)Tip.Guest) != 0);
            game.Guest.level = 3;
            game.Guest.need = 1;
            yield return Wait(0.5f);
            Assert.AreSame(game.hud.guestWaitSprite, game.hud.guestFace.sprite, "apa waits");
            game.ServeGuest();
            yield return null;
            Assert.AreSame(game.hud.guestHappySprite, game.hud.guestFace.sprite, "apa is pleased");
            yield return Wait(1.6f);
            Assert.IsFalse(game.hud.tipGroup.gameObject.activeSelf, "the tip goes away once the guest is served");

            game.CallGuestForTest();
            yield return null;
            Assert.IsFalse(game.hud.tipGroup.gameObject.activeSelf, "never shown twice");
        }

        [UnityTest]
        public IEnumerator GuestWantingTwoStaysUntilBothAreServed()
        {
            game.SpawnForTest(2, World.U(150, 760));
            game.SetGuestForTest(2, 2);
            yield return Wait(0.5f);
            game.ServeGuest();
            yield return null;
            Assert.IsNotNull(game.Guest);
            Assert.AreEqual(1, game.Guest.served);
            Assert.IsNull(game.FindServable());
            game.ServeGuest(); // nothing to serve: no change
            Assert.AreEqual(1, game.Guest.served);
            Assert.AreEqual(0, game.Stats.guestsServed);
        }

        [UnityTest]
        public IEnumerator SwapExchangesHandAndNextOncePerDrop()
        {
            game.SetQueueForTest(0, 3);
            game.Swap();
            Assert.AreEqual(3, game.Current);
            Assert.AreEqual(0, game.Next);
            game.Swap();
            Assert.AreEqual(3, game.Current, "only one swap per drop");
            yield return Wait(0.3f);
            game.Drop();
            Assert.IsFalse(game.Swapped, "dropping allows the next swap");
        }

        [UnityTest]
        public IEnumerator BigMergeStartsAFeastThatDoublesPoints()
        {
            game.SpawnForTest(7, World.U(200, 700));
            game.SpawnForTest(7, World.U(204, 520));
            yield return Wait(1f);
            Assert.AreEqual(1, game.Stats.feasts);
            Assert.IsTrue(game.FeastActive);
            Assert.AreEqual(game.catalog[8].score * Feast.Multiplier, game.Score, "the kuyrdak that starts the feast counts double");
        }
    }
}
