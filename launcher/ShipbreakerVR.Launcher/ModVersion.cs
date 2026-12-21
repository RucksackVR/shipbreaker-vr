using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShipbreakerVR.Launcher
{
    // A version like 0.34.1 or 0.35.0-test: numbers compare as numbers; a suffix ranks below the same numbers without
    // one (0.35.0-test < 0.35.0).
    internal sealed class ModVersion : IComparable<ModVersion>
    {
        private static readonly Regex Pattern = new Regex(@"(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?(?:[-+]([0-9A-Za-z.\-]+))?");

        public int[] Numbers { get; }
        public string Suffix { get; }
        public string Text { get; }

        private ModVersion(int[] numbers, string suffix, string text)
        {
            Numbers = numbers;
            Suffix = suffix ?? "";
            Text = text;
        }

        // The first version found in a tag, an asset name or a file version ("alpha-v0.33.0", "launcher-v1.2.0",
        // "ShipbreakerVR-0.34.1.zip", "0.34.1.0").
        public static ModVersion Find(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = Pattern.Match(text);
            if (!m.Success) return null;
            var numbers = Enumerable.Range(1, 4).Select(i => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0).ToArray();
            var suffix = m.Groups[5].Success ? m.Groups[5].Value : "";
            if (suffix.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) suffix = suffix.Substring(0, suffix.Length - 4);
            var shown = $"{numbers[0]}.{numbers[1]}.{numbers[2]}" + (numbers[3] != 0 ? "." + numbers[3] : "") + (suffix.Length > 0 ? "-" + suffix : "");
            return new ModVersion(numbers, suffix, shown);
        }

        public int CompareTo(ModVersion other)
        {
            if (other == null) return 1;
            for (var i = 0; i < 4; i++)
            {
                var c = Numbers[i].CompareTo(other.Numbers[i]);
                if (c != 0) return c;
            }
            if (Suffix.Length == 0 && other.Suffix.Length > 0) return 1;
            if (Suffix.Length > 0 && other.Suffix.Length == 0) return -1;
            return string.Compare(Suffix, other.Suffix, StringComparison.OrdinalIgnoreCase);
        }

        public static bool operator >(ModVersion a, ModVersion b) => a != null && a.CompareTo(b) > 0;
        public static bool operator <(ModVersion a, ModVersion b) => b != null && b.CompareTo(a) > 0;

        public bool Same(ModVersion other) => other != null && CompareTo(other) == 0;

        public override string ToString() => Text;
    }
}
