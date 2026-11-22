using TMPro;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Puts a localized string into the TextMeshPro text on this object and follows language changes.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocText : MonoBehaviour
    {
        public string key;
        TMP_Text text;

        void OnEnable()
        {
            text = GetComponent<TMP_Text>();
            Loc.Changed += Apply;
            Apply();
        }

        void OnDisable() => Loc.Changed -= Apply;

        public void Apply()
        {
            if (text != null && !string.IsNullOrEmpty(key)) text.text = Loc.T(key);
        }
    }
}
