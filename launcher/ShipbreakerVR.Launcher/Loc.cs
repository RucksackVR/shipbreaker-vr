using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ShipbreakerVR.Launcher
{
    internal enum Language { English, German, Spanish, French, Italian, Portuguese, Chinese }

    // The launcher speaks English unless another language is chosen (the flag in the header, saved as Language=<code>
    // in settings.ini). The code holds each text in German and English; Spanish, French, Italian, Portuguese (Brazil, as
    // in the game) and Chinese come from
    // Translations, looked up by the English text. A text missing there stays English (a test checks that none is).
    internal static class Loc
    {
        public sealed class Info
        {
            public Language Language;
            public string Code, Name;
        }

        // In the order of the language menu; Name is the language's own name, as the menu shows it.
        public static readonly Info[] All =
        {
            new Info { Language = Language.English, Code = "en", Name = "English" },
            new Info { Language = Language.German, Code = "de", Name = "Deutsch" },
            new Info { Language = Language.Spanish, Code = "es", Name = "Español" },
            new Info { Language = Language.French, Code = "fr", Name = "Français" },
            new Info { Language = Language.Italian, Code = "it", Name = "Italiano" },
            new Info { Language = Language.Portuguese, Code = "pt", Name = "Português (Brasil)" },
            new Info { Language = Language.Chinese, Code = "zh", Name = "简体中文" },
        };

        public static Language Current { get; set; }

        public static bool German => Current == Language.German;

        public static Info Of(Language language) => All.First(i => i.Language == language);

        public static Language FromCode(string code) =>
            All.FirstOrDefault(i => string.Equals(i.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase))?.Language ?? Language.English;

        public static string T(string de, string en)
        {
            if (Current == Language.German) return de;
            return Translated(en) ?? en;
        }

        // For texts with values in them: Loc.F($"{n} Versionen gefunden.", $"Found {n} versions."). The translation is
        // looked up by the English text with the values as {0}, {1}, … and the values are put into it.
        public static string F(FormattableString de, FormattableString en)
        {
            if (Current == Language.German) return de.ToString();
            var translated = Translated(en.Format);
            return translated == null ? en.ToString() : string.Format(CultureInfo.CurrentCulture, translated, en.GetArguments());
        }

        private static string Translated(string en)
        {
            var column = Column(Current);
            if (column < 0 || en == null) return null;
            return Translations.Table.TryGetValue(en, out var row) && column < row.Length && !string.IsNullOrEmpty(row[column]) ? row[column] : null;
        }

        // The column of a language in Translations.Table: French, Italian, Chinese, Spanish, Portuguese; -1 for the languages
        // in the code.
        internal static int Column(Language language)
        {
            switch (language)
            {
                case Language.French: return 0;
                case Language.Italian: return 1;
                case Language.Chinese: return 2;
                case Language.Spanish: return 3;
                case Language.Portuguese: return 4;
                default: return -1;
            }
        }
    }
}
