using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>
    /// The album: today's challenge, every dish ever cooked (tap one to read about it) and achievements.
    /// Locked dishes are shown as silhouettes.
    /// </summary>
    public class AlbumView : MonoBehaviour
    {
        public GameController game;
        public TMP_Text title;
        public ScrollRect scroll;

        [Header("Daily challenge")]
        public TMP_Text dailyLabel;
        public TMP_Text dailyText;
        public TMP_Text dailyStatus;

        [Header("Dishes")]
        public Image[] cells;
        public Image[] cellIcons;
        public TMP_Text[] cellNames;

        [Header("Selected dish")]
        public Image detailIcon;
        public TMP_Text detailName;
        public TMP_Text detailDesc;
        public TMP_Text detailFact;

        [Header("Achievements")]
        public TMP_Text achievementsTitle;
        public Image[] achStars;
        public TMP_Text[] achTitles;
        public TMP_Text[] achDescs;
        public Sprite starOn;
        public Sprite starOff;

        static readonly Color Silhouette = Hex.Rgba(0, 25, 40, 0.45f);
        static readonly Color CellNormal = Color.white;
        static readonly Color CellSelected = Hex.Rgba(242, 196, 72, 1f);
        static readonly Color Ink = Hex.C("#4a2a12");

        int selected = -1;

        public void Select(int level)
        {
            if (!game.Profile.IsDiscovered(level)) return;
            selected = level;
            Refresh();
        }

        public void Refresh()
        {
            var cat = game.catalog;
            var p = game.Profile;
            var today = GameController.Today;

            title.text = $"{Loc.T("albumTitle")}  {p.DiscoveredCount}/{cat.Count}";

            dailyLabel.text = Loc.T("daily");
            dailyText.text = game.Daily.Describe(cat);
            string status = p.DailyDone(today) ? $"<color=#2e8b3a>{Loc.T("dailyDone")}</color>" : Loc.T("dailyNotDone");
            dailyStatus.text = $"{status}  ·  {Loc.F("dailyStreak", p.CurrentStreak(today))}";

            if (selected < 0 || !p.IsDiscovered(selected))
            {
                selected = -1;
                for (int i = cat.Count - 1; i >= 0; i--)
                    if (p.IsDiscovered(i)) { selected = i; break; }
            }

            for (int i = 0; i < cells.Length && i < cat.Count; i++)
            {
                bool open = p.IsDiscovered(i);
                cellIcons[i].sprite = cat[i].sprite;
                cellIcons[i].color = open ? Color.white : Silhouette;
                cellNames[i].text = open ? cat[i].kz : "???";
                cells[i].color = i == selected ? CellSelected : CellNormal;
            }

            if (selected >= 0)
            {
                detailIcon.enabled = true;
                detailIcon.sprite = cat[selected].sprite;
                detailName.text = cat.FullName(selected);
                detailDesc.text = cat.Description(selected);
                detailFact.text = cat.Fact(selected);
            }
            else
            {
                detailIcon.enabled = false;
                detailName.text = Loc.T("locked");
                detailDesc.text = "";
                detailFact.text = "";
            }

            int got = 0;
            for (int i = 0; i < achTitles.Length && i < Achievements.All.Length; i++)
            {
                string id = Achievements.All[i].id;
                bool has = p.Has(id);
                if (has) got++;
                achStars[i].sprite = has ? starOn : starOff;
                achTitles[i].text = Loc.T("ach_" + id);
                achTitles[i].color = has ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.55f);
                achDescs[i].text = Loc.T("ach_" + id + "_d");
            }
            achievementsTitle.text = $"{Loc.T("achievements")}  {got}/{Achievements.All.Length}";
        }
    }
}
