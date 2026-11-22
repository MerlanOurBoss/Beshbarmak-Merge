using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace Beshbarmak
{
    /// <summary>
    /// Game rules: aiming and dropping, merging with combos, helpers, scoring, losing (dishes above
    /// the line for 2.4 s), the "ending" sequence, progress (album, achievements, daily challenge).
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public enum State { Play, Ending, Over }

        public const float GravityPx = 2300f;
        public const float DropCooldown = 0.5f;
        public const float OverDelay = 2.4f;
        const float KeyboardAimSpeed = 430f;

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

        [Header("Field visuals")]
        public SpriteRenderer dangerLine;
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

        public Profile Profile { get; private set; }
        public GameStats Stats { get; private set; }
        public ComboTracker Combo { get; } = new();
        public HelperBank Helpers { get; } = new();
        public DailyChallenge Daily { get; private set; }
        public static DateTime Today => DateTime.Now.Date;

        readonly List<DishBody> bodies = new();
        readonly List<DishBody> endQueue = new();
        readonly List<RaycastResult> uiHits = new();
        float aimX = World.W / 2f;
        float cooldown, overT, endTimer;
        bool danger, pressing;

        static readonly Color PopupColor = Hex.C("#fff3b0");
        static readonly Color ComboColor = Hex.C("#ff9a3c");

        void Awake()
        {
            Physics2D.gravity = new Vector2(0f, -GravityPx / World.PPU);
            Time.fixedDeltaTime = 1f / 120f;
            Application.targetFrameRate = 60;
            Profile = ProfileStore.Load();
            Daily = DailyChallenge.For(Today);
        }

        void Start() => NewGame();

        public void NewGame()
        {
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
            Discovered = new bool[catalog.Count];
            Stats = new GameStats(catalog.Count);
            Combo.Reset();
            Helpers.Reset();
            Daily = DailyChallenge.For(Today);
            Phase = State.Play;
            Current = Random.Range(0, 3);
            Next = RandomLevel();
        }

        /// <summary>Restart button: asks for confirmation if a game is in progress.</summary>
        public void RequestRestart()
        {
            if (Phase == State.Play && Dropped > 0) modals.OpenConfirm();
            else NewGame();
        }

        int RandomLevel() => SpawnPicker.Pick(catalog.spawnWeights, Random.value);

        void Discover(int level)
        {
            bool firstInGame = !Discovered[level];
            Discovered[level] = true;
            bool firstEver = Profile.Discover(level);
            if (firstEver) SaveProfile();
            if (firstInGame && level >= 5)
                hud.Toast(Loc.T(firstEver ? "newInAlbum" : "newDish"), catalog[level].kz, catalog[level].sprite, 2.2f, false);
            if (level > MaxLevel) MaxLevel = level;
            Stats.maxLevel = Mathf.Max(Stats.maxLevel, level);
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
            Current = Next;
            Next = RandomLevel();
            cooldown = DropCooldown;
            Dropped++;
            sfx.Thump(0.16f);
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
                fx.Ring(pos, r, 0.7f);
                hud.Toast(Loc.T("toy"), Loc.T("toySub"), catalog[level].sprite, 2.6f, true);
                sfx.Toy();
                shake.Shake(10f, 0.5f);
            }
            else
            {
                int up = level + 1;
                var nb = Spawn(up, pos, true);
                nb.Rb.linearVelocity = vel;
                nb.Rb.angularVelocity = spin;
                float r = catalog[up].radius;
                Stats.made[up]++;
                AddScore(ComboTracker.Apply(catalog[up].score, combo), pos, up, combo);
                fx.Burst(pos, r, catalog[up].color, 14 + level * 3);
                fx.Ring(pos, r, 0.45f);
                Discover(up);
                sfx.Merge(up);
                if (up >= 7) shake.Shake(2f + (up - 6) * 1.5f, 0.25f);
            }
            CheckProgress();
        }

        void Remove(DishBody b)
        {
            bodies.Remove(b);
            b.gameObject.SetActive(false); // leave the physics world right away, not at the end of the frame
            Destroy(b.gameObject);
        }

        void AddScore(int value, Vector2 pos, int level, int combo)
        {
            Score += value;
            Stats.score = Score;
            ScorePulse = 1f;
            hud.Popup("+" + value, pos, 18f + level * 1.6f, PopupColor);
            if (combo >= 2)
            {
                // above the new dish, so it doesn't cover the "+N"
                float lift = (Mathf.Min(catalog[level].radius, 60f) + 22f) / World.PPU;
                int shown = Mathf.Min(combo, ComboTracker.MaxMultiplier);
                hud.Popup(Loc.F("combo", shown), pos + new Vector2(0f, lift), 15f + shown * 2f, ComboColor);
            }
            if (Helpers.OnScore(Score) > 0)
            {
                hud.HelperGained();
                sfx.HelperGained();
            }
        }

        /// <summary>Unlocks achievements and completes the daily challenge when their goals are reached.</summary>
        void CheckProgress()
        {
            bool changed = false;
            if (!Profile.DailyDone(Today) && Daily.IsDone(Stats))
            {
                Profile.CompleteDaily(Today);
                hud.Toast(Loc.T("dailyToast"), Daily.Describe(catalog), hud.starSprite, 2.6f, false);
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
            b.Dead = true;
            fx.Burst(b.Rb.position, b.TargetRadiusPx, catalog[b.Level].color, 18);
            fx.Ring(b.Rb.position, b.TargetRadiusPx, 0.4f);
            sfx.Spoon();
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

        // ------------------------------------------------------------------ frame

        void Update()
        {
            HandleInput();
            if (!Paused)
            {
                float dt = Time.deltaTime;
                GameTime += dt;
                if (cooldown > 0f) cooldown -= dt;
                if (Phase == State.Play) CheckOver(dt);
                else if (Phase == State.Ending) UpdateEnding(dt);
                ScorePulse = Mathf.Max(0f, ScorePulse - dt * 4f);
            }
            UpdateFieldVisuals();
        }

        void CheckOver(float dt)
        {
            bool over = false;
            danger = false;
            foreach (var b in bodies)
            {
                if (GameTime - b.Born < 1f) continue;
                float top = World.PY(b.Rb.position.y) - b.RadiusPx;
                if (top < World.BoxTop) over = true;
                if (top < World.BoxTop + 60f) danger = true;
            }
            overT = over ? overT + dt : Mathf.Max(0f, overT - dt);
            if (overT > OverDelay) TriggerEnd();
        }

        void TriggerEnd()
        {
            Phase = State.Ending;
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

        void FinishGame()
        {
            Phase = State.Over;
            bool isRecord = Score > Profile.best && Score > 0;
            if (Score > Profile.best) Profile.best = Score;
            Profile.gamesPlayed++;
            CheckProgress();
            SaveProfile();
            modals.ShowOver(Score, Profile.best, isRecord, MaxLevel);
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
            dangerLine.transform.localScale = new Vector3(1f, danger ? 1.5f : 1f, 1f);

            bool aiming = Phase == State.Play && !SpoonMode;
            aimLine.enabled = stringLine.enabled = hand.enabled = aiming;
            held.enabled = false;
            if (!aiming) return;

            float r = catalog[Current].radius;
            float x = AimFor(aimX, Current);
            float k = cooldown > 0f ? Mathf.Clamp01(1f - cooldown / DropCooldown) : 1f;

            float a0 = World.DropY + r, a1 = World.BoxFloor;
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
        internal void SetAimForTest(float x) => aimX = x;
        internal int BodyCount => bodies.Count;
    }
}
