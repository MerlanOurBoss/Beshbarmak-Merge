using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Random = UnityEngine.Random;

namespace Beshbarmak.Tests
{
    /// <summary>
    /// Balance bot: plays many games of the real Game scene (real physics, stepped by hand without frames)
    /// with a simple human-like policy, and writes Tools/balance/report.md: game length, the biggest dish,
    /// guests, feasts, helpers, and how many games it takes to earn album stars and unlock the kazans.
    /// Explicit: run it by name (Balance_200Games or Balance_Quick); normal test runs skip it.
    /// The player's saved progress is backed up and restored.
    /// </summary>
    [Category("Balance")]
    public class BalanceSimulation
    {
        const float Dt = 1f / 120f;
        const float MaxGameSeconds = 1800f;
        static readonly string[] Keys = { "dk_profile", "dk_best", "dk_game", "dk_music", "dk_sfx" };

        [UnityTest, Explicit, Timeout(7200000)]
        public IEnumerator Balance_200Games() => Run(200, "report.md", true);

        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Balance_Quick() => Run(30, "report_quick.md", true);

        /// <summary>Same as Balance_Quick but without guests, to see what guests change.</summary>
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Balance_QuickNoGuests() => Run(30, "report_quick_noguests.md", false);

        class GameResult
        {
            public int score, maxLevel, drops, maxCombo, toys, feasts, helpers;
            public int guestsCome, guestsServed, guestsLeft;
            public float seconds;
            public bool rescued, capped;
            public GameStats stats;
            public int starsAfter, achievementsAfter;
        }

        IEnumerator Run(int games, string reportName, bool guests)
        {
            var saved = Keys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (object)Read(k) : null);
            PlayerPrefs.SetFloat("dk_music", 0f);
            PlayerPrefs.SetFloat("dk_sfx", 0f);
            PlayerPrefs.DeleteKey("dk_profile");
            SavedGame.Clear();
            var oldMode = Physics2D.simulationMode;
            var results = new List<GameResult>();
            var unlockGame = new int[Skins.All.Length];
            float wall = Time.realtimeSinceStartup;
            try
            {
                SceneManager.LoadScene("Game");
                yield return null;
                yield return null;
                var game = UnityEngine.Object.FindAnyObjectByType<GameController>();
                Assert.IsNotNull(game);
                Physics2D.simulationMode = SimulationMode2D.Script;
                game.SimDriven = true;
                game.SaveOnExit = false;
                game.GuestsEnabled = guests;
                var profile = new Profile();
                game.SetProfileForSim(profile);
                Random.InitState(12345);
                var bot = new Bot(game, new System.Random(777));

                for (int n = 0; n < games; n++)
                {
                    game.NewGame();
                    bot.NewGame();
                    int steps = 0;
                    while (game.Phase != GameController.State.Over && game.GameTime < MaxGameSeconds)
                    {
                        if (game.modals.rescue.IsOpen) game.modals.OnRescueYes();
                        if (game.Phase == GameController.State.Play && !game.Paused) bot.Act(Dt);
                        game.SimStep(Dt);
                        if (++steps % 600 == 0) yield return null; // let frames run: destroyed dishes, popups, toasts
                    }
                    var s = game.Stats;
                    var r = new GameResult
                    {
                        score = game.Score, maxLevel = game.MaxLevel, drops = game.Dropped, maxCombo = s.maxCombo,
                        toys = s.toys, feasts = s.feasts, helpers = s.helpersUsed, guestsCome = s.guestsCome,
                        guestsServed = s.guestsServed, guestsLeft = s.guestsLeft, seconds = game.GameTime,
                        stats = s, rescued = game.RescueUsed, capped = game.Phase != GameController.State.Over,
                        starsAfter = profile.TotalStars, achievementsAfter = profile.achievements.Count,
                    };
                    results.Add(r);
                    for (int k = 0; k < Skins.All.Length; k++)
                        if (unlockGame[k] == 0 && profile.TotalStars >= Skins.All[k].stars) unlockGame[k] = n + 1;
                    if (game.modals.over.IsOpen) game.modals.Close(game.modals.over);
                    yield return null;
                }
                game.SimDriven = false;
                game.GuestsEnabled = true;
            }
            finally
            {
                Physics2D.simulationMode = oldMode;
                Time.timeScale = 1f;
                foreach (var kv in saved)
                {
                    if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
                    else Write(kv.Key, kv.Value);
                }
                PlayerPrefs.Save();
            }

            string report = Report(results, unlockGame, Time.realtimeSinceStartup - wall, guests);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "balance"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, reportName), report, new UTF8Encoding(false));
            Debug.Log("Balance report written to " + Path.Combine(dir, reportName) + "\n" + report);
            Assert.AreEqual(games, results.Count);
        }

        static object Read(string key) => key is "dk_music" or "dk_sfx" ? PlayerPrefs.GetFloat(key) : key == "dk_best" ? PlayerPrefs.GetInt(key) : PlayerPrefs.GetString(key);

        static void Write(string key, object v)
        {
            if (v is float f) PlayerPrefs.SetFloat(key, f);
            else if (v is int i) PlayerPrefs.SetInt(key, i);
            else PlayerPrefs.SetString(key, (string)v);
        }

        // ------------------------------------------------------------------ the bot

        /// <summary>
        /// Drops where the dish lands on a twin, avoids burying smaller dishes, swaps when "next" fits better,
        /// serves guests, spoons the top dish in danger. Plays like a person: thinks ~1 s per drop, aims with
        /// a spread, sometimes drops without thinking, notices a guest after a couple of seconds.
        /// </summary>
        class Bot
        {
            readonly GameController g;
            readonly System.Random rng;
            float think, helperCooldown, thinkTime, guestNoticed;
            const float AimSpread = 16f;      // px, typical error of a finger
            const float CarelessDrops = 0.1f; // share of drops made without looking
            const float SpoonInDanger = 0.6f; // chance to reach for the spoon when the kazan is almost full

            public Bot(GameController game, System.Random random)
            {
                g = game;
                rng = random;
            }

            public void NewGame()
            {
                think = 0.5f;
                helperCooldown = 0f;
                guestNoticed = 0f;
                thinkTime = 0.6f + (float)rng.NextDouble() * 0.8f; // this "player" is quick or slow
            }

            public void Act(float dt)
            {
                helperCooldown -= dt;
                if (g.Guest != null && g.FindServable() != null)
                {
                    if (guestNoticed <= 0f) guestNoticed = 1.5f + (float)rng.NextDouble() * 2.5f;
                    guestNoticed -= dt;
                    if (guestNoticed <= 0f) g.ServeGuest();
                }
                else guestNoticed = 0f;

                if (g.Danger && helperCooldown <= 0f)
                {
                    helperCooldown = 2f;
                    bool reaches = rng.NextDouble() < SpoonInDanger;
                    if (!reaches) { /* didn't think of the helpers this time */ }
                    else if (g.Helpers.Spoons > 0)
                    {
                        var top = g.Bodies.Where(b => !b.Dead).OrderBy(b => b.TopPx).FirstOrDefault();
                        if (top != null) g.UseSpoonOn(top);
                    }
                    else if (g.Helpers.Shakes > 0 && rng.NextDouble() < 0.5) g.UseShake();
                }

                think -= dt;
                if (think > 0f || !g.CanDrop) return;
                float bestCur = Best(g.Current, out float xCur);
                if (g.CanSwap && Best(g.Next, out _) > bestCur + 8f)
                {
                    g.Swap();
                    bestCur = Best(g.Current, out xCur);
                }
                float r = g.catalog[g.Current].radius;
                if (rng.NextDouble() < CarelessDrops) xCur = Mathf.Lerp(World.BoxL + r, World.BoxR - r, (float)rng.NextDouble());
                else xCur += Gauss() * AimSpread;
                g.SetAimForTest(Mathf.Clamp(xCur, World.BoxL + r + 1f, World.BoxR - r - 1f));
                g.Drop();
                think = GameController.DropCooldown + thinkTime;
            }

            float Gauss()
            {
                double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
                return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
            }

            /// <summary>Best place for a dish of this level: score and x (world pixels).</summary>
            float Best(int level, out float bestX)
            {
                float r = g.catalog[level].radius;
                float lo = World.BoxL + r + 1f, hi = World.BoxR - r - 1f;
                float best = float.NegativeInfinity;
                bestX = (lo + hi) / 2f;
                const int samples = 24;
                for (int i = 0; i < samples; i++)
                {
                    float x = lo + (hi - lo) * i / (samples - 1);
                    float s = Score(level, r, x) + (float)rng.NextDouble();
                    if (s > best)
                    {
                        best = s;
                        bestX = x;
                    }
                }
                return best;
            }

            float Score(int level, float r, float x)
            {
                // the first dish the falling one would touch (world pixels, y down)
                DishBody hit = null;
                float hitY = World.FloorAt(x) - r;
                foreach (var b in g.Bodies)
                {
                    if (b.Dead) continue;
                    float bx = World.PX(b.Rb.position.x), by = World.PY(b.Rb.position.y), br = b.RadiusPx;
                    float dx = Mathf.Abs(bx - x), reach = r + br;
                    if (dx >= reach) continue;
                    float y = by - Mathf.Sqrt(reach * reach - dx * dx);
                    if (y < hitY)
                    {
                        hitY = y;
                        hit = b;
                    }
                }
                float s;
                if (hit == null) s = 4f;
                else if (hit.Level == level) s = 50f + level * 3f;
                else if (hit.Level < level) s = -8f - (level - hit.Level) * 4f;
                else s = 2f - (hit.Level - level);

                // a twin next to where it lands also helps
                foreach (var b in g.Bodies)
                    if (!b.Dead && b != hit && b.Level == level)
                    {
                        float dx = World.PX(b.Rb.position.x) - x, dy = World.PY(b.Rb.position.y) - hitY;
                        if (dx * dx + dy * dy < (2f * r + 12f) * (2f * r + 12f)) s += 15f;
                    }
                float top = hitY - r;
                if (top < World.BoxTop + 160f) s -= (World.BoxTop + 160f - top) * 0.15f; // stay away from the line
                return s;
            }
        }

        // ------------------------------------------------------------------ report

        static string Report(List<GameResult> rs, int[] unlockGame, float wallSeconds, bool guests)
        {
            var sb = new StringBuilder();
            int n = rs.Count;
            sb.AppendLine("# Beshbarmak Merge — balance report");
            sb.AppendLine();
            sb.AppendLine($"Generated {DateTime.Now:yyyy-MM-dd HH:mm} by `BalanceSimulation` ({n} games, {wallSeconds / 60f:F1} min of real time).");
            sb.AppendLine("The bot is a simple heuristic player with human-like mistakes (see the test), so treat the numbers as relative: compare runs before and after a change.");
            if (!guests) sb.AppendLine("**Guests are switched off in this run.**");
            sb.AppendLine();
            sb.AppendLine("## Rules in this run");
            sb.AppendLine();
            sb.AppendLine($"- Guest: first after {GuestOrder.FirstAfterDrops} drops, then every {GuestOrder.GapDrops}; patience {GuestOrder.Patience} s; reward ×{GuestOrder.PointsPerScore} of the dish's points; asks for dishes up to {GuestOrder.MaxOrderLevel}.");
            sb.AppendLine($"- Helpers: start {HelperBank.StartCharges}+{HelperBank.StartCharges}, then at {string.Join(", ", Enumerable.Range(1, 6).Select(HelperBank.Threshold))}… points.");
            sb.AppendLine($"- Feast from dish {Feast.FirstLevel}: {Feast.Duration(8)} / {Feast.Duration(9)} / {Feast.Duration(10)} s, ×{Feast.Multiplier}.");
            sb.AppendLine($"- Kazans at {string.Join(" / ", Skins.All.Select(s => s.stars))} stars; album star steps {string.Join("/", Profile.StarSteps(0))} (small), {string.Join("/", Profile.StarSteps(6))} (middle), {string.Join("/", Profile.StarSteps(9))} (big).");
            sb.AppendLine();

            sb.AppendLine("## One game");
            sb.AppendLine();
            sb.AppendLine("| | p10 | median | p90 | mean |");
            sb.AppendLine("|---|---:|---:|---:|---:|");
            Row(sb, "Score", rs.Select(r => (float)r.score));
            Row(sb, "Length, minutes", rs.Select(r => r.seconds / 60f), "F1");
            Row(sb, "Drops", rs.Select(r => (float)r.drops));
            Row(sb, "Best combo", rs.Select(r => (float)r.maxCombo));
            Row(sb, "Guests came", rs.Select(r => (float)r.guestsCome));
            Row(sb, "Guests served", rs.Select(r => (float)r.guestsServed));
            Row(sb, "Guests left unserved", rs.Select(r => (float)r.guestsLeft));
            Row(sb, "Feasts", rs.Select(r => (float)r.feasts));
            Row(sb, "Helpers used", rs.Select(r => (float)r.helpers));
            sb.AppendLine();
            int come = rs.Sum(r => r.guestsCome), served = rs.Sum(r => r.guestsServed);
            sb.AppendLine($"- Guests served overall: {Pct(served, come)} of {come}.");
            sb.AppendLine($"- Rescue used in {Pct(rs.Count(r => r.rescued), n)} of games; at least one feast in {Pct(rs.Count(r => r.feasts > 0), n)}; a toy (two beshbarmaks) in {Pct(rs.Count(r => r.toys > 0), n)}.");
            int capped = rs.Count(r => r.capped);
            if (capped > 0) sb.AppendLine($"- {capped} games hit the {MaxGameSeconds / 60f:F0}-minute cap and were stopped.");
            sb.AppendLine();

            sb.AppendLine("## Biggest dish reached");
            sb.AppendLine();
            sb.AppendLine("| Dish | Games ending here | Reached at least |");
            sb.AppendLine("|---|---:|---:|");
            string[] names = { "Құрт", "Бауырсақ", "Қымыз", "Самса", "Мәнті", "Шелпек", "Қазы", "Лағман", "Қуырдақ", "Шақ-шақ", "Бешбармақ" };
            for (int lv = 0; lv < names.Length; lv++)
            {
                int here = rs.Count(r => r.maxLevel == lv), atLeast = rs.Count(r => r.maxLevel >= lv);
                if (atLeast == 0) continue;
                sb.AppendLine($"| {lv} {names[lv]} | {Pct(here, n)} | {Pct(atLeast, n)} |");
            }
            sb.AppendLine();

            sb.AppendLine("## Daily challenges: share of games that do them");
            sb.AppendLine();
            sb.AppendLine("| Kind | Easy | Medium | Hard |");
            sb.AppendLine("|---|---|---|---|");
            var variants = Enumerable.Range(0, 1500).SelectMany(d => DailyChallenge.For(new DateTime(2026, 1, 1).AddDays(d))).Distinct().ToList();
            foreach (DailyKind kind in Enum.GetValues(typeof(DailyKind)))
                sb.AppendLine($"| {kind} | " + string.Join(" | ", Enumerable.Range(0, DailyChallenge.PerDay).Select(t => string.Join(", ",
                    variants.Where(c => c.kind == kind && c.tier == t).OrderBy(c => c.a).Select(c => $"{c.a}{(c.b > 0 ? "×" + c.b : "")}: {Pct(rs.Count(r => c.IsDone(r.stats)), n)}")))) + " |");
            sb.AppendLine();

            sb.AppendLine("## Progress over many games (one player profile)");
            sb.AppendLine();
            sb.AppendLine("| After game | Album stars (of 33) | Achievements |");
            sb.AppendLine("|---:|---:|---:|");
            foreach (int k in new[] { 1, 3, 5, 10, 20, 50, 100, 200 })
                if (k <= n) sb.AppendLine($"| {k} | {rs[k - 1].starsAfter} | {rs[k - 1].achievementsAfter} |");
            sb.AppendLine();
            sb.AppendLine("| Kazan | Stars | Unlocked after game |");
            sb.AppendLine("|---|---:|---:|");
            for (int k = 0; k < Skins.All.Length; k++)
                sb.AppendLine($"| {Skins.All[k].id} | {Skins.All[k].stars} | {(unlockGame[k] > 0 ? unlockGame[k].ToString() : $"not in {n} games")} |");
            return sb.ToString();
        }

        static void Row(StringBuilder sb, string name, IEnumerable<float> values, string fmt = "F0")
        {
            var v = values.OrderBy(x => x).ToList();
            float P(float q) => v[Mathf.Clamp(Mathf.RoundToInt(q * (v.Count - 1)), 0, v.Count - 1)];
            sb.AppendLine($"| {name} | {P(0.1f).ToString(fmt)} | {P(0.5f).ToString(fmt)} | {P(0.9f).ToString(fmt)} | {v.Average().ToString("F1")} |");
        }

        static string Pct(int part, int total) => total == 0 ? "—" : $"{100f * part / total:F0}%";
    }
}
