using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    public enum Lang { Ru, Kz, En }

    /// <summary>Russian / Kazakh / English strings (tables in LocTables.cs). Choice is saved in PlayerPrefs.</summary>
    public static partial class Loc
    {
        const string PrefKey = "dk_lang";
        static readonly string[] Codes = { "ru", "kz", "en" };
        static Lang? lang;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lang = null;
            Changed = null;
        }

        public static Lang Lang
        {
            get
            {
                if (lang == null)
                {
                    int i = Array.IndexOf(Codes, PlayerPrefs.GetString(PrefKey, ""));
                    lang = i < 0 ? ForSystem(Application.systemLanguage) : (Lang)i;
                }
                return lang.Value;
            }
            set
            {
                lang = value;
                PlayerPrefs.SetString(PrefKey, Codes[(int)value]);
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// Language of the first launch. Unity has no Kazakh in <see cref="SystemLanguage"/> and reports it as
        /// Unknown, so that stays Russian, with the ҚАЗ button in sight.
        /// </summary>
        public static Lang ForSystem(SystemLanguage system) => system switch
        {
            SystemLanguage.Unknown or SystemLanguage.Russian or SystemLanguage.Belarusian or SystemLanguage.Ukrainian => Lang.Ru,
            _ => Lang.En,
        };

        /// <summary>Ru → Kz → En → Ru.</summary>
        public static void Toggle() => Lang = (Lang)(((int)Lang + 1) % Codes.Length);

        public static string T(string key) => T(key, Lang);

        public static string T(string key, Lang l)
        {
            var table = Table(l);
            return table.TryGetValue(key, out var s) ? s : key;
        }

        public static string F(string key, params object[] args) => string.Format(T(key), args);

        public static bool Has(string key, Lang l) => Table(l).ContainsKey(key);

        public static IEnumerable<string> Keys(Lang l) => Table(l).Keys;

        static Dictionary<string, string> Table(Lang l) => l switch
        {
            Lang.Kz => Kz,
            Lang.En => En,
            _ => Ru,
        };

        /// <summary>Every character the UI can show, used to pre-fill the font atlases.</summary>
        public static string AllText()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in new[] { Ru, Kz, En })
                foreach (var s in t.Values) sb.Append(s);
            return sb.ToString();
        }
    }
}
