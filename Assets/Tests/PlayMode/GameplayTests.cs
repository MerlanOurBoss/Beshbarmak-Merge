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
        static readonly string[] Keys = { "dk_profile", "dk_best", "dk_lang", "dk_music", "dk_sfx" };
        readonly string[] saved = new string[Keys.Length];
        GameController game;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            for (int i = 0; i < Keys.Length; i++) saved[i] = PlayerPrefs.HasKey(Keys[i]) ? Read(Keys[i]) : null;
            PlayerPrefs.DeleteKey("dk_profile");
            PlayerPrefs.SetFloat("dk_music", 0f); // quiet tests
            PlayerPrefs.SetFloat("dk_sfx", 0f);
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;
            game = Object.FindAnyObjectByType<GameController>();
            Assert.IsNotNull(game, "GameController not found in the Game scene");
            game.NewGame();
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
            yield return Wait(1.2f);
            Assert.AreEqual(0, game.BodyCount);
            Assert.AreEqual(1, game.Stats.toys);
            Assert.AreEqual(400, game.Score);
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
