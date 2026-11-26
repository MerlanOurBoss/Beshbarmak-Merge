using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>
    /// The album: today's challenges, every dish ever cooked with its stars (tap one to read about it),
    /// kazans unlocked by stars, and achievements. Locked dishes are shown as silhouettes.
    /// </summary>
    public class AlbumView : MonoBehaviour
    {
        public GameController game;
        public TMP_Text title;
        public TMP_Text starsText;
        public ScrollRect scroll;

        [Header("Daily challenges")]
        public TMP_Text dailyText;
        public TMP_Text dailyStatus;

        [Header("Dishes")]
        public Image[] cells;
        public Image[] cellIcons;
        public TMP_Text[] cellNames;
        [Tooltip("Three per dish: cell i uses entries 3i..3i+2.")]
        public Image[] cellStars;

        [Header("Selected dish")]
        public Image detailIcon;
        public TMP_Text detailName;
        public TMP_Text detailDesc;
        public TMP_Text detailCooked;
        public TMP_Text detailFact;

        [Header("Kazans")]
        public TMP_Text skinsTitle;
        public Image[] skinCells;
        public Image[] skinSwatches;
        public TMP_Text[] skinNames;
        public TMP_Text[] skinStatus;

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

        public void SelectSkin(int index)
        {
            game.ChooseSkin(index);
            Refresh();
        }

        public void Refresh()
        {
            var cat = game.catalog;
            var p = game.Profile;
            var today = GameController.Today;

            title.text = $"{Loc.T("albumTitle")}  {p.DiscoveredCount}/{cat.Count}";
            starsText.text = Loc.F("starsTotal", p.TotalStars, cat.Count * 3);

            dailyText.text = Modals.DailyText(game, cat);
            dailyStatus.text = $"{Loc.F("dailyStreak", p.CurrentStreak(today))}  ·  {Loc.F("dailyFreeze", p.streakFreezes)}";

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
                int stars = p.Stars(i);
                for (int k = 0; k < 3 && i * 3 + k < cellStars.Length; k++)
                {
                    var s = cellStars[i * 3 + k];
                    s.sprite = k < stars ? starOn : starOff;
                    s.color = k < stars ? Color.white : new Color(1f, 1f, 1f, 0.5f);
                }
            }

            if (selected >= 0)
            {
                detailIcon.enabled = true;
                detailIcon.sprite = cat[selected].sprite;
                detailName.text = cat.FullName(selected);
                detailDesc.text = cat.Description(selected);
                detailFact.text = cat.Fact(selected);
                int times = p.Cooked(selected);
                string cooked = Loc.F("cookedTimes", times);
                foreach (int step in Profile.StarSteps(selected))
                    if (times < step)
                    {
                        cooked += $"  ·  {Loc.F("nextStar", step)}";
                        break;
                    }
                detailCooked.text = cooked;
            }
            else
            {
                detailIcon.enabled = false;
                detailName.text = Loc.T("locked");
                detailDesc.text = "";
                detailFact.text = "";
                detailCooked.text = "";
            }

            skinsTitle.text = Loc.T("kazans");
            for (int i = 0; i < skinCells.Length && i < Skins.All.Length; i++)
            {
                var def = Skins.All[i];
                bool open = Skins.Unlocked(i, p);
                skinSwatches[i].color = open ? def.Swatch : Color.Lerp(def.Swatch, Color.gray, 0.6f);
                skinNames[i].text = Loc.T("skin_" + def.id);
                skinStatus[i].text = i == p.skin ? Loc.T("skinChosen") : open ? "" : Loc.F("skinLocked", def.stars);
                skinCells[i].color = i == p.skin ? CellSelected : open ? CellNormal : new Color(1f, 1f, 1f, 0.6f);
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
