using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ShipbreakerVR
{
    // The mod's texts in more languages than English and German (Raik, 2026-12-21: French, Italian, Spanish and Simplified
    // Chinese, then Brazilian Portuguese as the game has it, in the game by its own language setting; more later). The texts stay written in the code as English and
    // German (VrOptions.L); for every other language a file Lang/<code>.txt in the DLL holds one line per English text:
    // the English text, a tab, its translation, with line breaks as \n. The code is the game's own language code
    // (LynxGameUserOptions.Language: de, en, es, fr, it, pt, ru, tw, zh). A language without a file, or a text without
    // a line, stays English. Texts with values in them ({0} in the file) are matched as patterns, the values taken over.
    // A new language is a new file and its code in Codes; tools/lang-texts.py lists the texts to translate.
    // The translations are machine-made: to be read through by native speakers.
    internal static class Lang
    {
        static Lang() => VrSession.OnUnload("languages", Clear);

        public static readonly string[] Codes = { "fr", "it", "es", "zh", "pt" };

        private sealed class Table
        {
            public readonly Dictionary<string, string> Exact = new Dictionary<string, string>();
            public readonly List<(Regex Pattern, string Text)> Patterns = new List<(Regex, string)>();
        }

        private static readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>();
        private static readonly Dictionary<string, string> Found = new Dictionary<string, string>();
        private static string foundFor;

        // The translation of an English text into that language, or null.
        public static string Of(string english, string code)
        {
            if (string.IsNullOrEmpty(english) || string.IsNullOrEmpty(code)) return null;
            var table = TableOf(code);
            if (table == null) return null;
            if (table.Exact.TryGetValue(english, out var text)) return text;
            if (foundFor != code) { Found.Clear(); foundFor = code; }
            if (Found.TryGetValue(english, out text)) return text;
            text = null;
            foreach (var (pattern, translation) in table.Patterns)
            {
                var m = pattern.Match(english);
                if (!m.Success) continue;
                text = translation;
                for (var i = 1; i < m.Groups.Count; i++) text = text.Replace("{" + (i - 1) + "}", m.Groups[i].Value);
                break;
            }
            if (Found.Count < 500) Found[english] = text;
            return text;
        }

        private static Table TableOf(string code)
        {
            if (Tables.TryGetValue(code, out var table)) return table;
            table = null;
            if (Array.IndexOf(Codes, code) >= 0)
            {
                try
                {
                    using (var stream = typeof(Lang).Assembly.GetManifestResourceStream("Lang/" + code + ".txt"))
                        if (stream != null) table = Parse(new StreamReader(stream, Encoding.UTF8).ReadToEnd());
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogWarning($"Languages: '{code}' did not load: {e.Message}");
                }
                Plugin.Log?.LogInfo($"Languages: '{code}' {(table != null ? $"with {table.Exact.Count + table.Patterns.Count} texts" : "missing, English instead")}");
            }
            Tables[code] = table;
            return table;
        }

        // The lines of a language's file (tested).
        internal static Dictionary<string, string> Lines(string file)
        {
            var lines = new Dictionary<string, string>();
            foreach (var raw in file.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                lines[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
            }
            return lines;
        }

        private static Table Parse(string file)
        {
            var table = new Table();
            foreach (var pair in Lines(file))
            {
                if (pair.Key.Contains("{0}")) table.Patterns.Add((Pattern(pair.Key), pair.Value));
                else table.Exact[pair.Key] = pair.Value;
            }
            return table;
        }

        // An English text with {0}, {1}... as a pattern that takes any value in their place.
        internal static Regex Pattern(string english)
        {
            var parts = Regex.Split(english, @"\{\d+\}");
            var text = new StringBuilder("^");
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0) text.Append("(.*?)");
                text.Append(Regex.Escape(parts[i]));
            }
            return new Regex(text.Append("$").ToString(), RegexOptions.Singleline);
        }

        private static string Unescape(string text) => text.Replace("\\n", "\n").Replace("\\t", "\t");

        // Unloading: the next instance reads them anew.
        public static void Clear()
        {
            Tables.Clear();
            Found.Clear();
            foundFor = null;
        }
    }
}
