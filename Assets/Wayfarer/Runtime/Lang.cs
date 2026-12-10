using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer
{
    /// The game's language: Ukrainian, English or Russian, chosen in the menu and kept between runs.
    /// The interface's own words live in Resources/Lang/ui.json, one line per phrase with all three
    /// languages side by side (a new language is a new column there, not new code); the world's and
    /// the battles' texts come from Python with a field per language and are picked by Pick.
    public static class Lang
    {
        public static readonly string[] Codes = { "uk", "en", "ru" };
        public static readonly string[] Names = { "Українська", "English", "Русский" };

        const string PrefKey = "wayfarer.lang";
        static string current;

        /// "uk", "en" or "ru".
        public static string Current
        {
            get
            {
                if (current == null)
                {
                    current = PlayerPrefs.GetString(PrefKey, "uk");
                    if (Array.IndexOf(Codes, current) < 0) current = "uk";
                }
                return current;
            }
        }

        /// Fired after the language changed: screens put their words anew.
        public static event Action Changed;

        public static void Set(string code)
        {
            if (Array.IndexOf(Codes, code) < 0 || code == Current) return;
            current = code;
            PlayerPrefs.SetString(PrefKey, code);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// The next language in the list (the menu's button goes round them).
        public static void Next() => Set(Codes[(Array.IndexOf(Codes, Current) + 1) % Codes.Length]);

        public static string Name => Names[Array.IndexOf(Codes, Current)];

        /// Of a text given in each language, the one in use; a missing one falls back to Ukrainian,
        /// then English (Python does not write Russian everywhere yet).
        public static string Pick(string uk, string en, string ru = null) => Pick(Current, uk, en, ru);

        public static string Pick(string lang, string uk, string en, string ru)
        {
            string want = lang == "en" ? en : lang == "ru" ? ru : uk;
            if (!string.IsNullOrEmpty(want)) return want;
            return !string.IsNullOrEmpty(uk) ? uk : !string.IsNullOrEmpty(en) ? en : ru ?? "";
        }

        // ---------- the interface's words ----------

        [Serializable] sealed class Line { public string key, uk, en, ru; }
        [Serializable] sealed class Table { public Line[] lines; }

        static Dictionary<string, Line> table;

        /// An interface phrase by its key, in the language in use ({0}, {1}... filled from args).
        /// An unknown key shows itself, so a missing phrase is easy to spot.
        public static string T(string key, params object[] args)
        {
            if (table == null) Load();
            string s = table.TryGetValue(key, out var l) ? Pick(l.uk, l.en, l.ru) : key;
            return args != null && args.Length > 0 ? string.Format(s, args) : s;
        }

        static void Load()
        {
            table = new Dictionary<string, Line>();
            var asset = Resources.Load<TextAsset>("Lang/ui");
            if (asset == null) { Debug.LogWarning("[Wayfarer] Resources/Lang/ui.json is missing: the interface shows its keys"); return; }
            var t = JsonUtility.FromJson<Table>(asset.text);
            if (t?.lines == null) return;
            foreach (var l in t.lines)
                if (!string.IsNullOrEmpty(l.key)) table[l.key] = l;
        }

#if UNITY_EDITOR
        /// The table read anew (after ui.json was edited) and the language from the saved choice.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            table = null;
            current = null;
            Changed = null;
        }
#endif
    }
}
