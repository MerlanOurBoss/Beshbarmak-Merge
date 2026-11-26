using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>
    /// Score (and the feast), next dish (tap to swap), dish chain or the guest card, helpers, hints,
    /// "+N" popups, toasts and the top buttons.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public GameController game;

        [Header("Score")]
        public TMP_Text scoreLabel;
        public TMP_Text scoreValue;
        public TMP_Text bestText;

        [Header("Next dish and chain")]
        public Image nextIcon;
        public TMP_Text swapHint;
        public Image[] chainIcons;
        public CanvasGroup chainGroup;
        public Image chainGlow;
        public TMP_Text hint;
        public TMP_Text spoonHint;

        [Header("Helpers")]
        public CanvasGroup spoonButton;
        public CanvasGroup shakeButton;
        public TMP_Text spoonCount;
        public TMP_Text shakeCount;
        public RectTransform spoonBadge;
        public RectTransform shakeBadge;
        public Image spoonActive;

        [Header("Guest")]
        public RectTransform guestRoot;
        public CanvasGroup guestGroup;
        public Image guestCard;
        public TMP_Text guestTitle;
        public Image guestIcon;
        public TMP_Text guestCount;
        public RectTransform guestTimer;
        public Image guestFace;
        public Sprite guestWaitSprite;
        public Sprite guestHappySprite;
        public Sprite guestSadSprite;

        [Header("Tips (shown once ever)")]
        public RectTransform tipRoot;
        public CanvasGroup tipGroup;
        public TMP_Text tipText;
        public RectTransform tipArrow;
        public Image nextGlow;

        [Header("Score popups")]
        public RectTransform popupRoot;
        public TMP_FontAsset popupFont;

        [Header("Toast")]
        public RectTransform toastRoot;
        public CanvasGroup toastGroup;
        public Image toastIcon;
        public TMP_Text toastTitle;
        public TMP_Text toastName;
        public Sprite starSprite;

        [Header("Buttons")]
        public Image soundIcon;
        public Sprite soundOnSprite;
        public Sprite soundOffSprite;
        public TMP_Text langLabel;

        static readonly Color Silhouette = Hex.Rgba(0, 25, 40, 0.5f);
        static readonly Color LabelColor = Hex.Rgba(255, 236, 180, 0.9f);
        static readonly Color FeastColor = Hex.C("#ff9a3c");
        static readonly Color CardIdle = Hex.Rgba(255, 246, 222, 1f);
        static readonly Color CardReady = Hex.Rgba(255, 214, 90, 1f);
        const float PopupLife = 0.9f;
        const int MaxToasts = 4;

        class PopupItem
        {
            public TMP_Text text;
            public Vector2 posPx;
            public float t;
        }

        class ToastData
        {
            public string title, name;
            public Sprite icon;
            public float t, dur;
            public bool toy;
        }

        readonly List<PopupItem> popups = new();
        readonly Stack<TMP_Text> popupPool = new();
        readonly List<ToastData> toasts = new();
        ToastData shownToast;
        Material popupMaterial;
        int shownScore = -1, shownBest = -1, shownSpoons = -1, shownShakes = -1;
        float badgePulse, swapPop, guestShow, guestPop, guestRefuse;
        bool shownFeast;
        int shownGuestLevel = -1, shownGuestLeft = -1;
        GuestOrder lastGuest;
        float guestJoy, guestExit;
        bool guestExitHappy;

        /// <summary>Where each tip sits (frame pixels), where its arrow points from, and whether it points up.</summary>
        static readonly (Vector2 bubble, Vector2 arrow, bool up, float size, float time)[] TipLayout =
        {
            (new Vector2(260f, 800f), new Vector2(260f, 836f), false, 17f, 12f), // guest: above the guest card
            (new Vector2(300f, 166f), new Vector2(434f, 124f), true, 17f, 7f),   // swap: under the "next" panel
            (new Vector2(260f, 430f), Vector2.zero, false, 22f, 4.5f),          // feast: big, in the kazan
        };
        Tip shownTip;
        float tipT, tipDur;

        void OnEnable() => Loc.Changed += RefreshLang;
        void OnDisable() => Loc.Changed -= RefreshLang;

        void Start()
        {
            RefreshLang();
            RefreshSound();
            toastRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ buttons

        public void OnSoundClick() => game.modals.OpenSound();
        public void OnHelpClick() => game.modals.OpenHelp();
        public void OnAlbumClick() => game.modals.OpenAlbum();
        public void OnLangClick() => Loc.Toggle();
        public void OnRestartClick() => game.RequestRestart();
        public void OnSpoonClick() => game.ToggleSpoon();
        public void OnShakeClick() => game.UseShake();
        public void OnNextClick() => game.Swap();
        public void OnGuestClick() => game.ServeGuest();

        /// <summary>The dish in hand and the next one changed places.</summary>
        public void OnSwap() => swapPop = 1f;

        public void GuestArrived() => guestPop = 1f;

        /// <summary>The guest card was tapped but there is nothing to serve.</summary>
        public void GuestRefused() => guestRefuse = 1f;

        /// <summary>A dish was handed to the guest; <paramref name="done"/> when the whole order is served.</summary>
        public void GuestServed(bool done)
        {
            guestJoy = 0.9f;
            if (done) Leave(true);
        }

        /// <summary>The guest ran out of patience.</summary>
        public void GuestLeft() => Leave(false);

        void Leave(bool happy)
        {
            guestExit = 1.3f;
            guestExitHappy = happy;
        }

        // ------------------------------------------------------------------ tips

        public void ShowTip(Tip tip)
        {
            int i = TipIndex(tip);
            var l = TipLayout[i];
            shownTip = tip;
            tipT = 0f;
            tipDur = l.time;
            tipText.text = Loc.T(tip switch { Tip.Guest => "tipGuest", Tip.Swap => "tipSwap", _ => "tipFeast" });
            tipText.fontSize = l.size;
            // one line if it fits, otherwise wrapped to the width of the kazan
            const float maxWidth = 380f;
            tipText.textWrappingMode = TextWrappingModes.NoWrap;
            bool wide = tipText.GetPreferredValues(tipText.text).x > maxWidth;
            tipText.textWrappingMode = wide ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            var le = tipText.GetComponent<LayoutElement>();
            if (le != null) le.preferredWidth = wide ? maxWidth : -1f;
            tipRoot.anchoredPosition = World.UI(l.bubble.x, l.bubble.y);
            tipArrow.gameObject.SetActive(l.arrow != Vector2.zero);
            tipArrow.anchoredPosition = World.UI(l.arrow.x, l.arrow.y);
            tipArrow.localEulerAngles = new Vector3(0f, 0f, l.up ? 180f : 0f);
            tipGroup.gameObject.SetActive(true);
        }

        /// <summary>Hides the tip if it is the one shown (the player just did what it asked).</summary>
        public void HideTip(Tip tip)
        {
            if (shownTip == tip && tipDur > 0f) tipDur = Mathf.Min(tipDur, tipT + 0.25f);
        }

        static int TipIndex(Tip tip) => tip switch { Tip.Guest => 0, Tip.Swap => 1, _ => 2 };

        void UpdateTip(float dt)
        {
            bool swapTip = shownTip == Tip.Swap && tipDur > 0f;
            nextGlow.enabled = swapTip;
            if (swapTip)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                nextGlow.color = Hex.Rgba(255, 214, 90, 0.08f + 0.17f * k);
                nextGlow.rectTransform.localScale = Vector3.one * (0.9f + 0.15f * k);
            }
            if (tipDur <= 0f) return;
            if (shownTip == Tip.Guest && game.Guest == null) HideTip(Tip.Guest);
            tipT += dt;
            if (tipT >= tipDur)
            {
                tipDur = 0f;
                tipGroup.gameObject.SetActive(false);
                return;
            }
            tipGroup.alpha = Mathf.Clamp01(Mathf.Min(tipT / 0.2f, (tipDur - tipT) / 0.25f));
            float pop = 0.85f + 0.15f * Ease.OutBack(Mathf.Clamp01(tipT / 0.3f));
            tipRoot.localScale = Vector3.one * pop;
            var l = TipLayout[TipIndex(shownTip)];
            float bob = Mathf.Sin(Time.unscaledTime * 7f) * 5f * (l.up ? -1f : 1f);
            tipArrow.anchoredPosition = World.UI(l.arrow.x, l.arrow.y + bob);
        }

        public void RefreshSound()
        {
            bool muted = (Sfx.I == null || Sfx.I.Volume <= 0f) && (Music.I == null || Music.I.Volume <= 0f);
            soundIcon.sprite = muted ? soundOffSprite : soundOnSprite;
        }

        void RefreshLang()
        {
            langLabel.text = Loc.T("langBtn");
            shownBest = -1;
            UpdateFeastLabel(true);
            if (guestTitle != null) guestTitle.text = Loc.T("guest");
            if (swapHint != null) swapHint.text = Loc.T("swapHint");
        }

        /// <summary>A helper charge was earned: make the badges jump.</summary>
        public void HelperGained() => badgePulse = 1f;

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            var cat = game.catalog;
            float t = game.GameTime;
            bool play = game.Phase == GameController.State.Play;

            if (game.Score != shownScore)
            {
                shownScore = game.Score;
                scoreValue.text = shownScore.ToString();
            }
            scoreValue.rectTransform.localScale = Vector3.one * (1f + game.ScorePulse * 0.18f);
            UpdateFeastLabel(false);

            int best = Mathf.Max(game.Best, game.Score);
            if (best != shownBest)
            {
                shownBest = best;
                bestText.text = $"{Loc.T("best")}: {best}";
            }

            nextIcon.enabled = play;
            if (play)
            {
                nextIcon.sprite = cat[game.Next].sprite;
                float d = 2f * (10f + game.Next * 3f) * (1f + 0.25f * Mathf.Sin(swapPop * Mathf.PI));
                nextIcon.rectTransform.sizeDelta = new Vector2(d, d);
            }
            swapPop = Mathf.Max(0f, swapPop - Time.deltaTime * 4f);
            swapHint.enabled = play && game.Dropped > 0;
            swapHint.alpha = game.CanSwap ? 0.55f + 0.2f * Mathf.Sin(t * 3f) : 0.2f;

            var found = game.Discovered;
            if (found != null)
            {
                for (int i = 0; i < chainIcons.Length; i++) chainIcons[i].color = found[i] ? Color.white : Silhouette;
                int top = game.MaxLevel;
                chainGlow.enabled = found[top];
                if (found[top])
                {
                    var icon = chainIcons[top].rectTransform;
                    float d = icon.sizeDelta.x + 8f;
                    chainGlow.rectTransform.anchoredPosition = icon.anchoredPosition;
                    chainGlow.rectTransform.sizeDelta = new Vector2(d, d);
                    chainGlow.color = Hex.Rgba(255, 214, 90, 0.25f + 0.15f * Mathf.Sin(t * 4f));
                }
            }

            bool spoon = game.SpoonMode;
            bool showHint = play && game.Dropped == 0 && !spoon;
            hint.enabled = showHint;
            if (showHint) hint.alpha = 0.55f + 0.35f * Mathf.Sin(t * 4f);
            spoonHint.enabled = spoon;
            if (spoon) spoonHint.alpha = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f);

            UpdateHelpers(play, spoon);

            float dt = Time.deltaTime;
            UpdateGuest(dt, play);
            UpdateTip(dt);
            UpdatePopups(dt);
            UpdateToast(dt);
        }

        void UpdateHelpers(bool play, bool spoon)
        {
            var h = game.Helpers;
            if (h.Spoons != shownSpoons) spoonCount.text = (shownSpoons = h.Spoons).ToString();
            if (h.Shakes != shownShakes) shakeCount.text = (shownShakes = h.Shakes).ToString();
            SetUsable(spoonButton, play && (h.Spoons > 0 || spoon));
            SetUsable(shakeButton, play && h.Shakes > 0);

            spoonActive.enabled = spoon;
            if (spoon) spoonActive.color = Hex.Rgba(255, 214, 90, 0.45f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f));

            badgePulse = Mathf.Max(0f, badgePulse - Time.deltaTime * 2.5f);
            var s = Vector3.one * (1f + 0.5f * Mathf.Sin(badgePulse * Mathf.PI));
            spoonBadge.localScale = s;
            shakeBadge.localScale = s;
        }

        void UpdateFeastLabel(bool force)
        {
            bool feast = game != null && game.FeastActive;
            if (feast != shownFeast || force)
            {
                shownFeast = feast;
                scoreLabel.text = Loc.T(feast ? "feast" : "score");
            }
            scoreLabel.color = feast ? Color.Lerp(FeastColor, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 8f)) : LabelColor;
            scoreLabel.rectTransform.localScale = Vector3.one * (feast ? 1.08f + 0.06f * Mathf.Sin(Time.time * 8f) : 1f);
        }

        // ------------------------------------------------------------------ guest

        void UpdateGuest(float dt, bool play)
        {
            var g = play ? game.Guest : null;
            if (g != null) lastGuest = g;
            guestExit = Mathf.Max(0f, guestExit - dt);
            guestJoy = Mathf.Max(0f, guestJoy - dt);
            bool visible = g != null || guestExit > 0f;
            guestShow = Mathf.MoveTowards(guestShow, visible ? 1f : 0f, dt * 5f);
            chainGroup.alpha = 1f - guestShow;
            guestGroup.alpha = guestShow;
            guestGroup.blocksRaycasts = guestGroup.interactable = g != null;
            guestRoot.gameObject.SetActive(guestShow > 0f); // the card; its parent button stays, hidden by the group
            if (guestShow <= 0f || lastGuest == null) return;

            var shown = lastGuest;
            int left = shown.need - shown.served;
            if (shown.level != shownGuestLevel || left != shownGuestLeft)
            {
                shownGuestLevel = shown.level;
                shownGuestLeft = left;
                guestIcon.sprite = game.catalog[shown.level].sprite;
                guestCount.text = "×" + Mathf.Max(left, 0);
            }
            guestTimer.anchorMax = new Vector2(Mathf.Clamp01(shown.timeLeft / GuestOrder.Patience), 1f);
            guestFace.sprite = g == null ? (guestExitHappy ? guestHappySprite : guestSadSprite)
                : guestJoy > 0f ? guestHappySprite : guestWaitSprite;

            bool ready = g != null && game.FindServable() != null;
            float t = Time.time;
            guestCard.color = ready ? Color.Lerp(CardIdle, CardReady, 0.5f + 0.5f * Mathf.Sin(t * 6f)) : CardIdle;

            guestPop = Mathf.Max(0f, guestPop - dt * 2.5f);
            guestRefuse = Mathf.Max(0f, guestRefuse - dt * 3f);
            float scale = (0.85f + 0.15f * guestShow) * (1f + 0.15f * Mathf.Sin(guestPop * Mathf.PI)) * (ready ? 1f + 0.03f * Mathf.Sin(t * 6f) : 1f);
            guestRoot.localScale = Vector3.one * scale;
            var pos = guestRoot.anchoredPosition;
            pos.x = Mathf.Sin(guestRefuse * 40f) * 8f * guestRefuse; // card is centred in its button
            guestRoot.anchoredPosition = pos;
        }

        static void SetUsable(CanvasGroup g, bool usable)
        {
            g.alpha = usable ? 1f : 0.45f;
            g.interactable = usable;
        }

        // ------------------------------------------------------------------ popups

        /// <summary>Floating text rising from a point on the field (Unity units).</summary>
        public void Popup(string text, Vector2 unityPos, float size, Color color)
        {
            var label = popupPool.Count > 0 ? popupPool.Pop() : NewPopupLabel();
            label.gameObject.SetActive(true);
            label.text = text;
            label.fontSize = size;
            label.color = color;
            var p = new PopupItem { text = label, posPx = new Vector2(World.PX(unityPos.x), World.PY(unityPos.y)) };
            popups.Add(p);
            PlacePopup(p);
        }

        void UpdatePopups(float dt)
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                p.t += dt;
                if (p.t >= PopupLife)
                {
                    ReleasePopup(p.text);
                    popups.RemoveAt(i);
                }
                else PlacePopup(p);
            }
        }

        static void PlacePopup(PopupItem p)
        {
            float k = p.t / PopupLife;
            p.text.alpha = Mathf.Clamp01(1.6f - k * 1.6f);
            p.text.rectTransform.anchoredPosition = World.UI(p.posPx.x, p.posPx.y - k * 50f);
        }

        TMP_Text NewPopupLabel()
        {
            if (popupMaterial == null)
            {
                popupMaterial = new Material(popupFont.material) { name = "Popup Outline" };
                popupMaterial.EnableKeyword("OUTLINE_ON");
                popupMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                popupMaterial.SetColor(ShaderUtilities.ID_OutlineColor, Hex.Rgba(60, 30, 0, 0.6f));
            }
            var go = new GameObject("Popup", typeof(RectTransform));
            go.layer = popupRoot.gameObject.layer;
            go.transform.SetParent(popupRoot, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = popupFont;
            t.fontSharedMaterial = popupMaterial;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(200f, 40f);
            return t;
        }

        void ReleasePopup(TMP_Text t)
        {
            t.gameObject.SetActive(false);
            popupPool.Push(t);
        }

        // ------------------------------------------------------------------ toasts

        public void Toast(string title, string name, Sprite icon, float duration, bool toy)
        {
            toasts.Add(new ToastData { title = title, name = name, icon = icon, dur = duration, toy = toy });
            if (toasts.Count > MaxToasts) toasts.RemoveRange(1, toasts.Count - MaxToasts);
        }

        void UpdateToast(float dt)
        {
            if (toasts.Count > 0)
            {
                toasts[0].t += dt;
                if (toasts[0].t > toasts[0].dur) toasts.RemoveAt(0);
            }
            if (toasts.Count == 0)
            {
                if (shownToast != null) toastRoot.gameObject.SetActive(false);
                shownToast = null;
                return;
            }

            var t = toasts[0];
            if (t != shownToast)
            {
                shownToast = t;
                toastIcon.sprite = t.icon;
                toastTitle.text = t.title;
                toastName.text = t.name;
                toastTitle.fontSize = t.toy ? 26f : 16f;
                toastName.fontSizeMax = t.toy ? 13f : 24f;
                toastTitle.rectTransform.anchoredPosition = new Vector2(-84f, t.toy ? 12f : 13f);
                toastName.rectTransform.anchoredPosition = new Vector2(-84f, t.toy ? -16f : -14f);
                toastRoot.gameObject.SetActive(true);
            }
            toastGroup.alpha = Mathf.Clamp01(Mathf.Min(t.t / 0.25f, (t.dur - t.t) / 0.35f));
            toastRoot.localScale = Vector3.one * (0.85f + 0.15f * Ease.OutBack(Mathf.Clamp01(t.t / 0.3f)));
        }

        /// <summary>Clears popups and toasts (new game).</summary>
        public void ResetTransient()
        {
            foreach (var p in popups) ReleasePopup(p.text);
            popups.Clear();
            toasts.Clear();
            guestShow = 0f;
            guestExit = guestJoy = 0f;
            tipDur = 0f;
            if (tipGroup != null) tipGroup.gameObject.SetActive(false);
            lastGuest = null;
            shownGuestLevel = -1;
        }
    }
}
