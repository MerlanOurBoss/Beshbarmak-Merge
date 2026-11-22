using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>Score, next dish, dish chain, helpers, hints, "+N" popups, toasts and the top buttons.</summary>
    public class Hud : MonoBehaviour
    {
        public GameController game;

        [Header("Score")]
        public TMP_Text scoreValue;
        public TMP_Text bestText;

        [Header("Next dish and chain")]
        public Image nextIcon;
        public Image[] chainIcons;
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
        float badgePulse;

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

        public void RefreshSound()
        {
            bool muted = (Sfx.I == null || Sfx.I.Volume <= 0f) && (Music.I == null || Music.I.Volume <= 0f);
            soundIcon.sprite = muted ? soundOffSprite : soundOnSprite;
        }

        void RefreshLang()
        {
            langLabel.text = Loc.T("langBtn");
            shownBest = -1;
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
                float d = 2f * (12f + game.Next * 3.5f);
                nextIcon.rectTransform.sizeDelta = new Vector2(d, d);
            }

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
        }
    }
}
