using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace Beshbarmak
{
    /// <summary>
    /// Game rules: aiming, swapping and dropping, merging with combos, helpers, guests and feasts, scoring,
    /// losing (dishes above the line for 2.4 s, with one rescue per game), the "ending" sequence,
    /// progress (album stars, achievements, daily challenges).
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public enum State { Play, Ending, Over }

        public const float GravityPx = 2300f;
        public const float DropCooldown = 0.5f;
        public const float OverDelay = 2.4f;
        public const int RescueRemoves = 3;
        /// <summary>A toy (two beshbarmaks) also clears every dish up to this level from the kazan.</summary>
        public const int ToyClearsUpTo = 4;
        const float KeyboardAimSpeed = 430f;
        /// <summary>Where served dishes fly to: the guest card in the bottom panel (world pixels).</summary>
        static readonly Vector2 GuestCardPx = new(260f, 887f);

        [Header("Data")]
        public DishCatalog catalog;
        public DishBody dishPrefab;
        public Transform bodiesRoot;

        [Header("Systems")]
        public Camera cam;
        public CameraShake shake;
        public Fx fx;
        public Sfx sfx;
        public Hud hud;
        public Modals modals;
        public KazanSkin kazanSkin;

        [Header("Field visuals")]
        public SpriteRenderer dangerLine;
        [Tooltip("Red glow under the overflow line, shown while dishes are near the top.")]
        public SpriteRenderer dangerGlow;
        public SpriteRenderer aimLine;
        public SpriteRenderer stringLine;
        public SpriteRenderer hand;
        public SpriteRenderer held;

        public State Phase { get; private set; }
        public int Score { get; private set; }
        public int Best => Profile.best;
        public int Current { get; private set; }
        public int Next { get; private set; }
        public int Dropped { get; private set; }
        public int MaxLevel { get; private set; }
        public float GameTime { get; private set; }
        public float ScorePulse { get; private set; }
        public bool[] Discovered { get; private set; }
        public bool SpoonMode { get; private set; }
        public bool Paused => modals != null && modals.AnyOpen;
        /// <summary>Some dish is close to the overflow line: the line blinks and faces get scared.</summary>
        public bool Danger => danger && Phase == State.Play;
        public const float DangerZone = 90f;

        /// <summary>The guest waiting at the table, or null.</summary>
        public GuestOrder Guest { get; private set; }
        /// <summary>Seconds of feast left (points ×2).</summary>
        public float FeastLeft { get; private set; }
        public bool FeastActive => FeastLeft > 0f && Phase == State.Play;
        public bool RescueUsed { get; private set; }
        /// <summary>The dish in hand was already swapped with the next one since the last drop.</summary>
        public bool Swapped { get; private set; }
        public bool CanSwap => Phase == State.Play && !Paused && !SpoonMode && !Swapped && Current != Next;

        public Profile Profile { get; private set; }
        public GameStats Stats { get; private set; }
        public ComboTracker Combo { get; } = new();
        public HelperBank Helpers { get; } = new();
        /// <summary>Today's challenges (also right after midnight).</summary>
        public DailyChallenge[] Daily
        {
            get
            {
                if (daily == null || dailyDate != Today) daily = DailyChallenge.For(dailyDate = Today);
                return daily;
            }
        }
        /// <summary>A game started on another day doesn't count for today's challenges.</summary>
        public bool DailyCounts => gameDay == Profile.DayKey(Today);
        public static DateTime Today => DateTime.Now.Date;

        readonly List<DishBody> bodies = new();
        readonly List<DishBody> endQueue = new();
        readonly List<RaycastResult> uiHits = new();
        System.Random guestRng = new();
        float aimX = World.W / 2f;
        float cooldown, overT, endTimer;
        bool danger, pressing;
        int lastDropped = -1, guestDropsLeft;
        bool resultSaved, isRecord;
        int previousBest;
        DailyChallenge[] daily;
        DateTime dailyDate;
        string gameDay = "";
        float nextAutoSave;

        static readonly Color PopupColor = Hex.C("#fff3b0");
        static readonly Color ComboColor = Hex.C("#ff9a3c");
        static readonly Color GuestColor = Hex.C("#9ff0c0");

        void Awake()
        {
            Physics2D.gravity = new Vector2(0f, -GravityPx / World.PPU);
            Time.fixedDeltaTime = 1f / 120f;
            Application.targetFrameRate = 60;
            Profile = ProfileStore.Load();
        }

        void Start()
        {
            if (kazanSkin != null) kazanSkin.Apply(Profile.skin);
            NewGame();
            var saved = SavedGame.Load(catalog.Count);
            if (saved != null) Continue(saved);
        }

        // ------------------------------------------------------------------ saving an unfinished game

        /// <summary>Tests switch this off, so closing play mode doesn't overwrite the player's progress.</summary>
        internal bool SaveOnExit { get; set; } = true;

        void OnApplicationPause(bool paused)
        {
            if (paused && SaveOnExit) SaveAll();
        }

        void OnApplicationQuit()
        {
            if (SaveOnExit) SaveAll();
        }

        /// <summary>A browser closes the tab without telling the game, so there it is saved every few seconds.</summary>
        void AutoSave()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || !SaveOnExit || Time.unscaledTime < nextAutoSave) return;
            nextAutoSave = Time.unscaledTime + 5f;
            SaveAll();
        }

        internal void SaveAll()
        {
            if (Profile == null) return;
            if (Phase == State.Play && Dropped > 0) Snapshot().Save();
            SaveProfile(); // also flushes PlayerPrefs
        }

        SavedGame Snapshot()
        {
            var dishes = new List<SavedGame.Dish>();
            foreach (var b in bodies)
                if (!b.Dead)
                    dishes.Add(new SavedGame.Dish
                    {
                        level = b.Level, pos = b.Rb.position, rot = b.Rb.rotation,
                        vel = b.Rb.linearVelocity, spin = b.Rb.angularVelocity,
                    });
            return new SavedGame
            {
                day = gameDay,
                score = Score, current = Current, next = Next, lastDropped = lastDropped, dropped = Dropped,
                maxLevel = MaxLevel, guestDropsLeft = guestDropsLeft,
                spoons = Helpers.Spoons, shakes = Helpers.Shakes, rewardsGiven = Helpers.RewardsGiven,
                gameTime = GameTime, feastLeft = FeastLeft, overT = overT, swapped = Swapped,
                rescueUsed = RescueUsed && !modals.rescue.IsOpen, // not answered yet: it will be offered again
                hasGuest = Guest != null, guest = Guest,
                discovered = Discovered, stats = Stats, dishes = dishes.ToArray(),
            };
        }

        void Continue(SavedGame s)
        {
            hud.ResetTransient(); // the gift toast belongs to the next new game
            gameDay = s.day;
            Score = s.score;
            GameTime = s.gameTime;
            overT = s.overT;
            Dropped = s.dropped;
            MaxLevel = s.maxLevel;
            Swapped = s.swapped;
            RescueUsed = s.rescueUsed;
            FeastLeft = s.feastLeft;
            Guest = s.hasGuest ? s.guest : null;
            guestDropsLeft = s.guestDropsLeft;
            Discovered = s.discovered;
            Stats = s.stats;
            Helpers.Restore(s.spoons, s.shakes, s.rewardsGiven);
            Current = s.current;
            Next = s.next;
            lastDropped = s.lastDropped;
            foreach (var d in s.dishes)
            {
                var b = Spawn(d.level, d.pos, false);
                b.transform.rotation = Quaternion.Euler(0f, 0f, d.rot);
                b.Rb.rotation = d.rot;
                b.Rb.linearVelocity = d.vel;
                b.Rb.angularVelocity = d.spin;
            }
        }

        public void NewGame()
        {
            if (Dropped > 0) SaveResult(); // restarted in the middle: the score still counts
            resultSaved = false;

            foreach (var b in bodies) if (b != null) Destroy(b.gameObject);
            bodies.Clear();
            endQueue.Clear();
            fx.Clear();
            hud.ResetTransient();

            Score = 0;
            GameTime = 0f;
            overT = 0f;
            cooldown = 0.25f;
            Dropped = 0;
            MaxLevel = 0;
            danger = false;
            pressing = false;
            SpoonMode = false;
            Swapped = false;
            RescueUsed = false;
            FeastLeft = 0f;
            Guest = null;
            guestDropsLeft = GuestOrder.FirstAfterDrops;
            guestRng = new System.Random();
            Discovered = new bool[catalog.Count];
            Stats = new GameStats(catalog.Count);
            Combo.Reset();
            gameDay = Profile.DayKey(Today);
            Helpers.Reset();
            if (Profile.bonusSpoons + Profile.bonusShakes > 0)
            {
                Helpers.Restore(HelperBank.StartCharges + Profile.bonusSpoons, HelperBank.StartCharges + Profile.bonusShakes, 0);
                hud.Toast(Loc.T("giftToast"), Modals.RewardText(Profile.bonusSpoons, Profile.bonusShakes), hud.starSprite, 2.4f, false);
            }
            Phase = State.Play;
            Current = Random.Range(0, 3);
            lastDropped = -1;
            Next = RandomLevel();
        }

        /// <summary>Restart button: asks for confirmation if a game is in progress.</summary>
        public void RequestRestart()
        {
            if (Phase == State.Play && Dropped > 0) modals.OpenConfirm();
            else NewGame();
        }

        /// <summary>Next dish for the queue: never a third one in a row, only small ones while in danger.</summary>
        int RandomLevel() => SpawnPicker.Pick(catalog.spawnWeights, Random.value, Current, lastDropped, Danger);

        void Discover(int level)
        {
            bool firstInGame = !Discovered[level];
            Discovered[level] = true;
            bool firstEver = Profile.Discover(level);
            if (firstInGame && level >= 5)
                hud.Toast(Loc.T(firstEver ? "newInAlbum" : "newDish"), catalog[level].kz, catalog[level].sprite, 2.2f, false);
            if (level > MaxLevel) MaxLevel = level;
            Stats.maxLevel = Mathf.Max(Stats.maxLevel, level);

            int starsBefore = Profile.TotalStars;
            int star = Profile.Cook(level);
            if (star >= 2) hud.Toast(Loc.T("starToast"), $"{catalog[level].kz}  {star}/3", hud.starSprite, 2.2f, false);
            foreach (int s in Skins.NewlyUnlocked(starsBefore, Profile.TotalStars))
            {
                hud.Toast(Loc.T("skinToast"), Loc.T("skin_" + Skins.All[s].id), hud.starSprite, 2.4f, false);
                sfx.Achievement();
            }
            if (firstEver || star > 0) SaveProfile();
        }

        float AimFor(float x, int level)
        {
            float r = catalog[level].radius;
            return Mathf.Clamp(x, World.BoxL + r + 1f, World.BoxR - r - 1f);
        }

        DishBody Spawn(int level, Vector2 pos, bool growing)
        {
            var b = Instantiate(dishPrefab, pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), bodiesRoot);
            b.Init(this, level, catalog[level], GameTime, growing);
            bodies.Add(b);
            return b;
        }

        public void Drop()
        {
            if (Phase != State.Play || Paused || SpoonMode || cooldown > 0f) return;
            var b = Spawn(Current, World.U(AimFor(aimX, Current), World.DropY), false);
            b.Rb.linearVelocity = new Vector2(0f, -40f / World.PPU);
            Discover(Current);
            lastDropped = Current;
            Current = Next;
            Next = RandomLevel();
            cooldown = DropCooldown;
            Dropped++;
            if (Dropped == 1 && Profile.bonusSpoons + Profile.bonusShakes > 0)
            {
                Profile.bonusSpoons = Profile.bonusShakes = 0; // spent only once the game has really begun
                SaveProfile();
            }
            Swapped = false;
            sfx.Thump(0.16f);
            if (GuestsEnabled && Guest == null && --guestDropsLeft <= 0) CallGuest();
            if (Dropped >= SwapTipAfterDrops && Current != Next) TryTip(Tip.Swap);
        }

        /// <summary>The swap tip appears from this drop on (once there is something worth swapping).</summary>
        public const int SwapTipAfterDrops = 3;

        /// <summary>Shows a tutorial tip the first time ever; remembered in the profile.</summary>
        void TryTip(Tip tip)
        {
            if (!Profile.SeeTip(tip)) return;
            hud.ShowTip(tip);
            SaveProfile();
        }

        /// <summary>Swaps the dish in hand with the next one; once per drop.</summary>
        public void Swap()
        {
            if (!CanSwap) return;
            (Current, Next) = (Next, Current);
            Swapped = true;
            sfx.Pluck(Sfx.Note(Current), 0f, 0.3f);
            hud.OnSwap();
            hud.HideTip(Tip.Swap);
        }

        /// <summary>Called by a dish when it touches another dish of the same level.</summary>
        public void Merge(DishBody a, DishBody b)
        {
            if (Phase != State.Play || a.Dead || b.Dead) return;
            a.Dead = b.Dead = true;
            int level = a.Level;
            Vector2 pos = (a.Rb.position + b.Rb.position) * 0.5f;
            Vector2 vel = (a.Rb.linearVelocity + b.Rb.linearVelocity) * 0.5f;
            float spin = (a.Rb.angularVelocity + b.Rb.angularVelocity) * 0.5f;
            fx.Converge(a.visual, pos);
            fx.Converge(b.visual, pos);
            Remove(a);
            Remove(b);

            int combo = Combo.Register(GameTime);
            Stats.maxCombo = Mathf.Max(Stats.maxCombo, combo);
            Stats.merges++;

            if (level == catalog.MaxLevel)
            {
                float r = catalog[level].radius;
                Stats.toys++;
                AddScore(ComboTracker.Apply(catalog.finalMergeScore, combo), pos, level, combo);
                fx.Burst(pos, r * 1.3f, null, 90);
                fx.Crumbs(pos, r, 60);
                fx.Ring(pos, r, 0.7f);
                hud.Toast(Loc.T("toy"), Loc.T("toySub"), catalog[level].sprite, 2.6f, true);
                sfx.Toy();
                shake.Shake(10f, 0.5f);
                foreach (var d in bodies.ToArray())
                    if (!d.Dead && d.Level <= ToyClearsUpTo) Discard(d);
            }
            else
            {
                int up = level + 1;
                var nb = Spawn(up, pos, true);
                nb.Rb.linearVelocity = vel;
                nb.Rb.angularVelocity = spin;
                float r = catalog[up].radius;
                Stats.made[up]++;
                StartFeast(up); // before scoring, so the dish that starts the feast already counts double
                AddScore(ComboTracker.Apply(catalog[up].score, combo), pos, up, combo);
                fx.Burst(pos, r, catalog[up].color, 14 + level * 3);
                fx.Crumbs(pos, r, 10 + up * 3);
                fx.Ring(pos, r, 0.45f);
                Discover(up);
                sfx.Merge(up);
                if (up >= 5) shake.Shake(1.5f + (up - 4) * 1.3f, 0.2f + up * 0.015f);
                // neighbours flinch from a big merge
                if (up >= 6) SquintAround(pos, r * 2.2f, nb);
            }
            CheckProgress();
        }

        void SquintAround(Vector2 pos, float radiusPx, DishBody except)
        {
            float rr = radiusPx / World.PPU;
            foreach (var d in bodies)
                if (d != except && !d.Dead && (d.Rb.position - pos).sqrMagnitude < rr * rr) d.Squint();
        }

        void Remove(DishBody b)
        {
            bodies.Remove(b);
            b.gameObject.SetActive(false); // leave the physics world right away, not at the end of the frame
            Destroy(b.gameObject);
        }

        void AddScore(int value, Vector2 pos, int level, int combo, Color? color = null)
        {
            if (FeastActive) value *= Feast.Multiplier;
            Score += value;
            Stats.score = Score;
            ScorePulse = 1f;
            hud.Popup("+" + value, pos, 18f + level * 1.6f, color ?? PopupColor);
            if (combo >= 2)
            {
                // above the new dish, so it doesn't cover the "+N"
                float lift = (Mathf.Min(catalog[level].radius, 60f) + 22f) / World.PPU;
                int shown = Mathf.Min(combo, ComboTracker.MaxMultiplier);
                hud.Popup(Loc.F("combo", combo), pos + new Vector2(0f, lift), 15f + shown * 2f, ComboColor);
            }
            if (Helpers.OnScore(Score) > 0)
            {
                hud.HelperGained();
                sfx.HelperGained();
            }
        }

        /// <summary>Unlocks achievements and completes daily challenges when their goals are reached.</summary>
        void CheckProgress()
        {
            bool changed = false;
            for (int i = 0; DailyCounts && i < Daily.Length; i++)
            {
                if (Profile.DailyDone(Today, i) || !Daily[i].IsDone(Stats)) continue;
                Profile.CompleteDaily(Today, i);
                Profile.bonusSpoons += Daily[i].RewardSpoons;
                Profile.bonusShakes += Daily[i].RewardShakes;
                hud.Toast(Loc.T("dailyToast"), Loc.F("dailyGift", Modals.RewardText(Daily[i].RewardSpoons, Daily[i].RewardShakes)), hud.starSprite, 2.6f, false);
                sfx.Achievement();
                changed = true;
            }
            foreach (string id in Achievements.Check(Stats, Profile))
            {
                hud.Toast(Loc.T("achToast"), Loc.T("ach_" + id), hud.starSprite, 2.4f, false);
                sfx.Achievement();
                changed = true;
            }
            if (changed) SaveProfile();
        }

        void SaveProfile() => ProfileStore.Save(Profile);

        /// <summary>Hard landing of some dish (called from <see cref="DishBody"/>).</summary>
        public void OnImpact(float speed) => sfx.Impact(speed);

        /// <summary>Album: puts on one of the unlocked kazans.</summary>
        public void ChooseSkin(int index)
        {
            if (!Skins.Unlocked(index, Profile)) return;
            Profile.skin = index;
            SaveProfile();
            if (kazanSkin != null) kazanSkin.Apply(index);
        }

        // ------------------------------------------------------------------ feast

        void StartFeast(int level)
        {
            float d = Feast.Duration(level);
            if (d <= 0f) return;
            if (FeastLeft <= 0f)
            {
                Stats.feasts++;
                hud.Toast(Loc.T("feast"), Loc.T("feastSub"), catalog[level].sprite, 2.2f, true);
                sfx.Achievement();
                TryTip(Tip.Feast);
            }
            FeastLeft = Mathf.Max(FeastLeft, d);
        }

        // ------------------------------------------------------------------ guests

        void CallGuest()
        {
            Guest = GuestOrder.Make(MaxLevel, guestRng);
            Stats.guestsCome++;
            hud.GuestArrived();
            TryTip(Tip.Guest);
            sfx.Pluck(Sfx.Note(7), 0f, 0.35f);
            sfx.Pluck(Sfx.Note(9), 0.09f, 0.35f);
        }

        void GuestGone()
        {
            Guest = null;
            guestDropsLeft = GuestOrder.GapDrops;
        }

        /// <summary>A dish in the kazan the guest asked for (the highest one), or null.</summary>
        public DishBody FindServable()
        {
            if (Guest == null) return null;
            DishBody best = null;
            foreach (var b in bodies)
                if (!b.Dead && b.Level == Guest.level && GameTime - b.Born > 0.3f && (best == null || b.Rb.position.y > best.Rb.position.y))
                    best = b;
            return best;
        }

        /// <summary>Guest card tapped: hands over a matching dish from the kazan.</summary>
        public void ServeGuest()
        {
            if (Phase != State.Play || Paused || SpoonMode) return;
            var b = FindServable();
            if (b == null)
            {
                hud.GuestRefused();
                return;
            }
            int level = b.Level;
            Vector2 pos = b.Rb.position;
            b.Dead = true;
            fx.Converge(b.visual, World.U(GuestCardPx.x, GuestCardPx.y));
            fx.Burst(pos, b.TargetRadiusPx, catalog[level].color, 12);
            Remove(b);
            AddScore(GuestOrder.Reward(catalog[level].score), pos, level, 1, GuestColor);
            sfx.Merge(level);
            Guest.served++;
            hud.GuestServed(Guest.Done);
            hud.HideTip(Tip.Guest);
            if (Guest.Done)
            {
                Stats.guestsServed++;
                Profile.guestsTotal++;
                sfx.Achievement();
                hud.Toast(Loc.T("guestThanks"), Loc.T("guestPleased"), catalog[level].sprite, 2f, false);
                GuestGone();
                CheckProgress();
            }
        }

        // ------------------------------------------------------------------ helpers

        public void ToggleSpoon()
        {
            if (Phase != State.Play || Paused) return;
            if (SpoonMode) SpoonMode = false;
            else if (Helpers.Spoons > 0)
            {
                SpoonMode = true;
                pressing = false;
            }
        }

        internal void UseSpoonOn(DishBody b)
        {
            if (!Helpers.TryUse(Helper.Spoon)) return;
            Stats.helpersUsed++;
            SpoonMode = false;
            Discard(b);
            sfx.Spoon();
        }

        /// <summary>Takes a dish out of the kazan with a burst and no points.</summary>
        void Discard(DishBody b)
        {
            b.Dead = true;
            fx.Burst(b.Rb.position, b.TargetRadiusPx, catalog[b.Level].color, 18);
            fx.Ring(b.Rb.position, b.TargetRadiusPx, 0.4f);
            Remove(b);
        }

        /// <summary>Throws every dish up a little: helps when big dishes are stuck apart.</summary>
        public void UseShake()
        {
            if (Phase != State.Play || Paused || !Helpers.TryUse(Helper.Shake)) return;
            Stats.helpersUsed++;
            SpoonMode = false;
            foreach (var b in bodies)
            {
                b.Rb.WakeUp();
                b.Rb.linearVelocity += new Vector2(Random.Range(-2.5f, 2.5f), Random.Range(3.5f, 6.5f));
                b.Rb.angularVelocity += Random.Range(-300f, 300f);
            }
            shake.Shake(9f, 0.45f);
            sfx.Shake();
        }

        /// <summary>The rescue offered once per game: removes the <see cref="RescueRemoves"/> highest dishes.</summary>
        public void Rescue()
        {
            if (Phase != State.Play) return;
            var sorted = new List<DishBody>(bodies);
            sorted.Sort((a, b) => TopPx(a).CompareTo(TopPx(b)));
            for (int i = 0; i < RescueRemoves && i < sorted.Count; i++) Discard(sorted[i]);
            Stats.helpersUsed++;
            overT = 0f;
            danger = false;
            sfx.Spoon();
            shake.Shake(4f, 0.3f);
        }

        static float TopPx(DishBody b) => b.TopPx;

        // ------------------------------------------------------------------ frame

        /// <summary>Set by the balance bot: the game is stepped by <see cref="SimStep"/> instead of frames.</summary>
        internal bool SimDriven { get; set; }

        void Update()
        {
            if (SimDriven) return;
            HandleInput();
            if (!Paused) Tick(Time.deltaTime);
            AutoSave();
            UpdateFieldVisuals();
        }

        /// <summary>One headless step for the balance bot: grow new dishes, run physics, then the rules.</summary>
        internal void SimStep(float dt)
        {
            if (Paused) return;
            foreach (var b in bodies) b.Grow(dt);
            Physics2D.Simulate(dt);
            Tick(dt);
        }

        internal void SetProfileForSim(Profile p) => Profile = p;

        /// <summary>The balance bot can switch guests off to measure what they change.</summary>
        internal bool GuestsEnabled { get; set; } = true;

        void Tick(float dt)
        {
            {
                GameTime += dt;
                if (cooldown > 0f) cooldown -= dt;
                if (Phase == State.Play)
                {
                    FeastLeft = Mathf.Max(0f, FeastLeft - dt);
                    UpdateGuest(dt);
                    CheckOver(dt);
                }
                else if (Phase == State.Ending) UpdateEnding(dt);
                ScorePulse = Mathf.Max(0f, ScorePulse - dt * 4f);
            }
        }

        void UpdateGuest(float dt)
        {
            if (Guest == null) return;
            Guest.timeLeft -= dt;
            if (Guest.timeLeft > 0f) return;
            hud.Toast(Loc.T("guestLeft"), catalog[Guest.level].kz, catalog[Guest.level].sprite, 1.6f, false);
            hud.GuestLeft();
            Stats.guestsLeft++;
            GuestGone();
        }

        void CheckOver(float dt)
        {
            bool over = false;
            danger = false;
            foreach (var b in bodies)
            {
                if (GameTime - b.Born < 1f) continue;
                float top = TopPx(b);
                if (top < World.BoxTop) over = true;
                if (top < World.BoxTop + DangerZone) danger = true;
            }
            overT = over ? overT + dt : Mathf.Max(0f, overT - dt);
            if (overT <= OverDelay) return;
            if (!RescueUsed)
            {
                RescueUsed = true;
                overT = 0f;
                pressing = false;
                SpoonMode = false;
                modals.OpenRescue();
            }
            else TriggerEnd();
        }

        /// <summary>Ends the game (also when the rescue is declined).</summary>
        public void TriggerEnd()
        {
            if (Phase != State.Play) return;
            Phase = State.Ending;
            SaveResult(); // now, not after the animation: the app may be closed during it
            SpoonMode = false;
            endTimer = 0.7f;
            endQueue.Clear();
            endQueue.AddRange(bodies);
            endQueue.Sort((a, b) => b.Rb.position.y.CompareTo(a.Rb.position.y)); // top first
            foreach (var b in bodies) b.Rb.simulated = false;
            sfx.Over();
            shake.Shake(5f, 0.35f);
        }

        void UpdateEnding(float dt)
        {
            endTimer -= dt;
            if (endTimer > 0f) return;
            if (endQueue.Count > 0)
            {
                var b = endQueue[0];
                endQueue.RemoveAt(0);
                if (b != null)
                {
                    fx.Burst(b.Rb.position, b.TargetRadiusPx, catalog[b.Level].color, 10);
                    sfx.Pluck(Sfx.Note(b.Level), 0f, 0.12f);
                    Remove(b);
                }
                endTimer = 0.05f;
            }
            else FinishGame();
        }

        /// <summary>Writes the record and the game count, once per game, and drops the unfinished-game save.</summary>
        void SaveResult()
        {
            if (resultSaved) return;
            resultSaved = true;
            previousBest = Profile.best;
            isRecord = Score > previousBest;
            if (isRecord) Profile.best = Score;
            Profile.gamesPlayed++;
            CheckProgress();
            SavedGame.Clear();
            SaveProfile();
        }

        void FinishGame()
        {
            Phase = State.Over;
            modals.ShowOver(Score, Profile.best, isRecord, MaxLevel, previousBest);
        }

        // ------------------------------------------------------------------ input

        void HandleInput()
        {
            if (Paused)
            {
                pressing = false;
                return;
            }

            var kb = Keyboard.current;
            var p = Pointer.current;

            if (SpoonMode)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) SpoonMode = false;
                if (p != null && p.press.wasPressedThisFrame)
                {
                    Vector2 sp = p.position.ReadValue();
                    if (!PointerOverUI(sp))
                    {
                        var hit = Physics2D.OverlapPoint(cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 0f)));
                        var b = hit != null ? hit.GetComponent<DishBody>() : null;
                        if (b != null && !b.Dead) UseSpoonOn(b);
                    }
                }
                return;
            }

            if (kb != null)
            {
                float dt = Time.deltaTime;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) aimX -= KeyboardAimSpeed * dt;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) aimX += KeyboardAimSpeed * dt;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Swap();
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame
                    || kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                    Drop();
            }

            if (p != null)
            {
                Vector2 sp = p.position.ReadValue();
                if (p.press.wasPressedThisFrame)
                {
                    if (!PointerOverUI(sp))
                    {
                        pressing = true;
                        aimX = ScreenToFieldX(sp);
                    }
                }
                else if (pressing || (p is Mouse m && m.delta.ReadValue().sqrMagnitude > 0f))
                {
                    aimX = ScreenToFieldX(sp);
                }

                if (pressing && p.press.wasReleasedThisFrame)
                {
                    pressing = false;
                    aimX = ScreenToFieldX(sp);
                    Drop();
                }
            }

            aimX = Mathf.Clamp(aimX, World.BoxL, World.BoxR);
        }

        float ScreenToFieldX(Vector2 screen) => World.PX(cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f)).x);

        bool PointerOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screen }, uiHits);
            return uiHits.Count > 0;
        }

        // ------------------------------------------------------------------ visuals on the field

        void UpdateFieldVisuals()
        {
            float hot = Mathf.Clamp01(overT / OverDelay);
            dangerLine.color = danger || hot > 0f
                ? Hex.Rgba(255, 70, 70, 0.45f + 0.5f * Mathf.Abs(Mathf.Sin(GameTime * (6f + hot * 10f))))
                : new Color(1f, 1f, 1f, 0.22f);
            float pulse = Mathf.Abs(Mathf.Sin(GameTime * (6f + hot * 10f)));
            dangerLine.transform.localScale = new Vector3(1f, danger ? 1.6f + 0.8f * pulse : 1f, 1f);
            if (dangerGlow != null)
            {
                float target = danger || hot > 0f ? (0.25f + 0.35f * hot) * (0.5f + 0.5f * pulse) : 0f;
                var gc = dangerGlow.color;
                gc.a = Mathf.MoveTowards(gc.a, target, Time.deltaTime * 3f);
                dangerGlow.color = gc;
            }

            bool aiming = Phase == State.Play && !SpoonMode;
            aimLine.enabled = stringLine.enabled = hand.enabled = aiming;
            held.enabled = false;
            if (!aiming) return;

            float r = catalog[Current].radius;
            float x = AimFor(aimX, Current);
            float k = cooldown > 0f ? Mathf.Clamp01(1f - cooldown / DropCooldown) : 1f;

            float a0 = World.DropY + r, a1 = World.FloorAt(x);
            aimLine.transform.position = World.U(x, (a0 + a1) * 0.5f);
            aimLine.size = new Vector2(aimLine.size.x, (a1 - a0) / World.PPU);

            float s0 = World.RailY, s1 = World.DropY - r * k;
            stringLine.transform.position = World.U(x, (s0 + s1) * 0.5f);
            stringLine.transform.localScale = new Vector3(1f, Mathf.Max(0f, s1 - s0) / World.PPU / stringLine.sprite.bounds.size.y, 1f);

            hand.transform.position = World.U(x, World.RailY);

            if (k > 0.02f)
            {
                var info = catalog[Current];
                held.enabled = true;
                held.sprite = info.sprite;
                float vr = r * Ease.OutBack(k) / World.PPU;
                held.transform.position = World.U(x, World.DropY);
                held.transform.localScale = Vector3.one * (2f * vr / info.sprite.bounds.size.x);
                held.color = new Color(1f, 1f, 1f, Mathf.Min(1f, k * 1.5f));
            }
        }

        // ------------------------------------------------------------------ test hooks

        internal DishBody SpawnForTest(int level, Vector2 pos) => Spawn(level, pos, false);
        internal IReadOnlyList<DishBody> Bodies => bodies;
        internal void CallGuestForTest() => CallGuest();
        internal bool CanDrop => Phase == State.Play && !Paused && !SpoonMode && cooldown <= 0f;
        internal void SetAimForTest(float x) => aimX = x;
        internal int BodyCount => bodies.Count;
        internal void SetGuestForTest(int level, int need) => Guest = new GuestOrder { level = level, need = need, timeLeft = GuestOrder.Patience };
        internal void SetQueueForTest(int current, int next)
        {
            Current = current;
            Next = next;
        }
    }
}
