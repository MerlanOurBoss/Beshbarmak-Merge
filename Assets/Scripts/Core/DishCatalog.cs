using System;
using UnityEngine;

namespace Beshbarmak
{
    [Serializable]
    public class DishInfo
    {
        [Tooltip("Kazakh name, shown in every language.")]
        public string kz;
        public string ru;
        public string en;
        [TextArea] public string descRu;
        [TextArea] public string descKz;
        [TextArea] public string descEn;
        [TextArea] public string factRu;
        [TextArea] public string factKz;
        [TextArea] public string factEn;
        public Color color = Color.white;
        [Tooltip("Radius in world pixels (520x940 field).")]
        public float radius;
        [Tooltip("Points for creating this dish by merging.")]
        public int score;
        public Sprite sprite;
        [Tooltip("Same picture with closed eyes; leave empty for dishes that never blink.")]
        public Sprite blinkSprite;
        [Tooltip("Scared face: the kazan is almost full.")]
        public Sprite scaredSprite;
        [Tooltip("Squinting face: a hard hit.")]
        public Sprite squintSprite;
        [Tooltip("Happy face: the dish was just made by a merge.")]
        public Sprite happySprite;
    }

    [CreateAssetMenu(menuName = "Beshbarmak/Dish Catalog", fileName = "DishCatalog")]
    public class DishCatalog : ScriptableObject
    {
        public DishInfo[] dishes;

        [Tooltip("Relative chance of each of the first levels appearing in the hand.")]
        public int[] spawnWeights = { 26, 25, 21, 16, 12 };

        [Tooltip("Points for merging two dishes of the last level.")]
        public int finalMergeScore = 2500;

        public int Count => dishes.Length;
        public int MaxLevel => dishes.Length - 1;
        public DishInfo this[int level] => dishes[level];

        /// <summary>Name in the current language: Kazakh, Russian or English.</summary>
        public string LocalName(int level) => Loc.Lang switch
        {
            Lang.Ru => dishes[level].ru,
            Lang.En => dishes[level].en,
            _ => dishes[level].kz,
        };

        /// <summary>Translation shown next to the Kazakh name, or null in Kazakh mode.</summary>
        public string Translation(int level)
        {
            var d = dishes[level];
            string t = Loc.Lang == Lang.Ru ? d.ru : Loc.Lang == Lang.En ? d.en : null;
            return string.IsNullOrEmpty(t) || t == d.kz ? null : t;
        }

        /// <summary>"Құрт (Курт)" / "Құрт (Kurt)" / "Құрт".</summary>
        public string FullName(int level)
        {
            string t = Translation(level);
            return t == null ? dishes[level].kz : $"{dishes[level].kz} ({t})";
        }

        public string Description(int level) => Loc.Lang switch
        {
            Lang.Kz => dishes[level].descKz,
            Lang.En => dishes[level].descEn,
            _ => dishes[level].descRu,
        };

        public string Fact(int level) => Loc.Lang switch
        {
            Lang.Kz => dishes[level].factKz,
            Lang.En => dishes[level].factEn,
            _ => dishes[level].factRu,
        };
    }
}
