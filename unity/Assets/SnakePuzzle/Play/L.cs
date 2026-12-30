using System.Collections.Generic;
using UnityEngine;

namespace SnakePuzzle.Play
{
    /// <summary>
    /// Alle Texte des Spiels, aus Resources/Sprachen/&lt;kürzel&gt;.txt (Verfahren aus KnuffiSports). Eine weitere
    /// Sprache braucht nur eine solche Datei und ihr Kürzel in <see cref="Codes"/>.
    /// </summary>
    public static class L
    {
        public static readonly string[] Codes = { "de", "en" };
        private const string Key = "sprache";

        private static Dictionary<string, string> _table;
        public static string Code { get; private set; }

        /// <summary>Gespeicherte Wahl, sonst die Sprache des Systems (alles außer Deutsch: Englisch).</summary>
        /// <param name="force">Für Testläufe: feste Sprache ohne Blick in die gespeicherte Wahl.</param>
        public static void Init(string force = null)
        {
            var saved = force ?? PlayerPrefs.GetString(Key, "");
            Load(saved.Length > 0 ? saved : Application.systemLanguage == SystemLanguage.German ? "de" : "en");
        }

        /// <summary>Zur nächsten Sprache wechseln; <paramref name="remember"/> merkt die Wahl.</summary>
        public static void Step(int step, bool remember)
        {
            int i = System.Array.IndexOf(Codes, Code);
            Load(Codes[(i + step + Codes.Length) % Codes.Length]);
            if (remember) PlayerPrefs.SetString(Key, Code);
        }

        private static void Load(string code)
        {
            if (System.Array.IndexOf(Codes, code) < 0) code = "en";
            Code = code;
            _table = new Dictionary<string, string>();
            foreach (var raw in Resources.Load<TextAsset>("Sprachen/" + code).text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                int at = line.IndexOf('=');
                if (at > 0 && line[0] != '#') _table[line.Substring(0, at)] = line.Substring(at + 1);
            }
        }

        public static string T(string key)
        {
            if (_table == null) Init();
            return _table.TryGetValue(key, out var text) ? text : key;
        }

        public static string T(string key, params object[] values) => string.Format(T(key), values);
    }
}
