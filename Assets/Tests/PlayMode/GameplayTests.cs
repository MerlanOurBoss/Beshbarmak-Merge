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
            Assert.AreEqual(200, game.Score);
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
        public IEnumerator DishStuckAboveTheLineEndsTheGame()
        {
            var b = game.SpawnForTest(6, World.U(120, 180));
            b.Rb.bodyType = RigidbodyType2D.Kinematic;
            b.Rb.linearVelocity = Vector2.zero;
            float limit = Time.realtimeSinceStartup + 10f;
            while (game.Phase != GameController.State.Over && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(GameController.State.Over, game.Phase);
            Assert.IsTrue(game.modals.over.IsOpen);
            Assert.AreEqual(0f, Time.timeScale, "the game is paused behind the dialog");
            Assert.AreEqual(1, game.Profile.gamesPlayed);
        }
    }
}
