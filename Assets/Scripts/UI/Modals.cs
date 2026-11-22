using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>Game over, help, album, sound and restart dialogs. While any is open the game is paused.</summary>
    public class Modals : MonoBehaviour
    {
        public GameController game;
        public Modal over;
        public Modal help;
        public Modal confirm;
        public Modal album;
        public Modal sound;

        [Header("Game over")]
        public Image overIcon;
        public TMP_Text overDish;
        public TMP_Text overDishSub;
        public TMP_Text overScore;
        public TMP_Text overBest;
        public TMP_Text overDaily;
        public GameObject overRecord;

        [Header("Help list (one entry per dish)")]
        public Image[] helpIcons;
        public TMP_Text[] helpTexts;

        [Header("Album")]
        public AlbumView albumView;

        [Header("Sound")]
        public Slider musicSlider;
        public Slider effectsSlider;

        int overLevel, overBestValue;
        float lastPreview;

        public bool AnyOpen => over.IsOpen || help.IsOpen || confirm.IsOpen || album.IsOpen || sound.IsOpen;

        void OnEnable() => Loc.Changed += RefreshLang;
        void OnDisable() => Loc.Changed -= RefreshLang;

        void Start()
        {
            foreach (var m in new[] { over, help, confirm, album, sound }) m.Close();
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

        public void ShowOver(int score, int best, bool record, int maxLevel)
        {
            overLevel = maxLevel;
            overBestValue = best;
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
            overBest.text = $"{Loc.T("best")}: {overBestValue}";
            if (game.Profile != null)
            {
                bool done = game.Profile.DailyDone(GameController.Today);
                string status = done ? $"<color=#2e8b3a>{Loc.T("dailyDone")}</color>" : Loc.T("dailyNotDone");
                overDaily.text = $"<b>{Loc.T("daily")}:</b> {game.Daily.Describe(cat)}\n{status}";
            }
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
