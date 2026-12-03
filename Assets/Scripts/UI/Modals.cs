using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>Game over, rescue, help, album, sound and restart dialogs. While any is open the game is paused.</summary>
    public class Modals : MonoBehaviour
    {
        public GameController game;
        public Modal over;
        public Modal help;
        public Modal confirm;
        public Modal album;
        public Modal sound;
        public Modal rescue;

        [Header("Game over")]
        public Image overIcon;
        public TMP_Text overDish;
        public TMP_Text overDishSub;
        public TMP_Text overScore;
        public TMP_Text overBest;
        public TMP_Text overDaily;
        public TMP_Text overFact;
        public TMP_Text overToRecord;
        public TMP_Text overStats;
        public GameObject overNearest;
        public TMP_Text overNearestText;
        public RectTransform overNearestFill;
        public GameObject overRecord;

        [Header("Help list (one entry per dish)")]
        public Image[] helpIcons;
        public TMP_Text[] helpTexts;

        [Header("Album")]
        public AlbumView albumView;

        [Header("Sound")]
        public Slider musicSlider;
        public Slider effectsSlider;

        int overLevel, overBestValue, overScoreValue, overPreviousBest;
        bool overIsRecord;
        float lastPreview;

        public bool AnyOpen => over.IsOpen || help.IsOpen || confirm.IsOpen || album.IsOpen || sound.IsOpen || (rescue != null && rescue.IsOpen);

        void OnEnable() => Loc.Changed += RefreshLang;
        void OnDisable() => Loc.Changed -= RefreshLang;

        void Start()
        {
            foreach (var m in new[] { over, help, confirm, album, sound, rescue }) if (m != null) m.Close();
            FillHelp();
            SyncPause();
        }

        void OnDestroy() => Time.timeScale = 1f;

        public void Open(Modal m)
        {
            m.Open();
            SyncPause();
        }

        public void Close(Modal m)
        {
            m.Close();
            SyncPause();
        }

        public void SyncPause() => Time.timeScale = AnyOpen ? 0f : 1f;

        public void ShowOver(int score, int best, bool record, int maxLevel, int previousBest)
        {
            overLevel = maxLevel;
            overBestValue = best;
            overScoreValue = score;
            overPreviousBest = previousBest;
            overIsRecord = record;
            overScore.text = score.ToString();
            overRecord.SetActive(record);
            FillOver();
            Open(over);
        }

        public void OpenHelp()
        {
            FillHelp();
            Open(help);
        }

        public void OpenAlbum()
        {
            albumView.Refresh();
            Open(album);
            Canvas.ForceUpdateCanvases();
            albumView.scroll.verticalNormalizedPosition = 1f;
        }

        public void OpenSound()
        {
            if (Music.I != null) musicSlider.SetValueWithoutNotify(Music.I.Volume);
            if (Sfx.I != null) effectsSlider.SetValueWithoutNotify(Sfx.I.Volume);
            Open(sound);
        }

        public void OpenConfirm() => Open(confirm);

        public void OpenRescue() => Open(rescue);

        public void OnRescueYes()
        {
            Close(rescue);
            game.Rescue();
        }

        public void OnRescueNo()
        {
            Close(rescue);
            game.TriggerEnd();
        }

        // Buttons and sliders
        public void OnAgain()
        {
            Close(over);
            game.NewGame();
        }

        public void OnHelpClose() => Close(help);
        public void OnAlbumClose() => Close(album);
        public void OnSoundClose() => Close(sound);

        public void OnConfirmYes()
        {
            Close(confirm);
            game.NewGame();
        }

        public void OnConfirmNo() => Close(confirm);

        public void OnMusicVolume(float v)
        {
            if (Music.I != null) Music.I.Volume = v;
            game.hud.RefreshSound();
        }

        public void OnEffectsVolume(float v)
        {
            if (Sfx.I == null) return;
            Sfx.I.Volume = v;
            if (Time.unscaledTime - lastPreview > 0.15f)
            {
                lastPreview = Time.unscaledTime;
                Sfx.I.Pluck(Sfx.Note(4), 0f, 0.4f);
            }
            game.hud.RefreshSound();
        }

        void RefreshLang()
        {
            FillHelp();
            FillOver();
            if (album.IsOpen) albumView.Refresh();
        }

        void FillOver()
        {
            var cat = game.catalog;
            var d = cat[overLevel];
            overIcon.sprite = d.sprite;
            overDish.text = d.kz;
            string sub = cat.Translation(overLevel);
            overDishSub.gameObject.SetActive(sub != null);
            if (sub != null) overDishSub.text = sub;
            overFact.text = cat.Fact(overLevel);
            overBest.text = $"{Loc.T("best")}: {overBestValue}";
            int missing = overPreviousBest - overScoreValue;
            overToRecord.gameObject.SetActive(!overIsRecord && missing > 0);
            if (missing > 0) overToRecord.text = Loc.F("toRecord", missing);
            if (game.Profile == null || game.Stats == null) return;

            var s = game.Stats;
            overStats.text = Loc.F("overStats", s.maxCombo, s.guestsServed, s.merges);
            overDaily.text = DailyText(game, cat);

            int n = Achievements.Nearest(s, game.Profile);
            overNearest.SetActive(n >= 0);
            if (n >= 0)
            {
                var a = Achievements.All[n];
                int v = Mathf.Min(a.value(s, game.Profile), a.target);
                overNearestText.text = $"<b>{Loc.T("nearest")}:</b> {Loc.T("ach_" + a.id)} — {v}/{a.target}";
                overNearestFill.anchorMax = new Vector2(Mathf.Clamp01(v / (float)a.target), 1f);
            }
        }

        /// <summary>"Daily challenges:" and one numbered line per challenge, done ones in green.</summary>
        public static string DailyText(GameController game, DishCatalog cat)
        {
            var sb = new System.Text.StringBuilder($"<b>{Loc.T("daily")}:</b>");
            for (int i = 0; i < game.Daily.Length; i++)
            {
                sb.Append('\n').Append(i + 1).Append(". ");
                string text = game.Daily[i].Describe(cat);
                if (game.Profile.DailyDone(GameController.Today, i))
                    sb.Append("<color=#2e8b3a>").Append(text).Append(" — ").Append(Loc.T("dailyDone")).Append("</color>");
                else sb.Append(text).Append("  <color=#b4622d>").Append(RewardText(game.Daily[i].RewardSpoons, game.Daily[i].RewardShakes)).Append("</color>");
            }
            if (!game.DailyCounts && game.Phase == GameController.State.Play && game.Profile.DailyDoneCount(GameController.Today) < game.Daily.Length)
                sb.Append("\n<i>").Append(Loc.T("dailyOldGame")).Append("</i>");
            return sb.ToString();
        }

        /// <summary>"+1 spoon, +1 shake".</summary>
        public static string RewardText(int spoons, int shakes)
        {
            string a = spoons > 0 ? Loc.F("rewardSpoon", spoons) : "", b = shakes > 0 ? Loc.F("rewardShake", shakes) : "";
            return a != "" && b != "" ? $"{a}, {b}" : a + b;
        }

        void FillHelp()
        {
            var cat = game.catalog;
            for (int i = 0; i < helpTexts.Length && i < cat.Count; i++)
            {
                helpIcons[i].sprite = cat[i].sprite;
                helpTexts[i].text = $"<b>{cat.FullName(i)}</b><size=13><alpha=#CC> — {cat.Description(i)}</size>";
            }
        }
    }
}
