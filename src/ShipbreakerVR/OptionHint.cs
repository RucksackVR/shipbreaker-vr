namespace ShipbreakerVR
{
    // The hint of a list setting tells of every choice in one text ("Simple: ... Realistic: ..."). The options show only
    // the choice that is set (Raik, 2026-12-05: "do not write all the options into the first text, only the active
    // one and what it does, in a somewhat larger type"). Without the engine (tested).
    internal static class OptionHint
    {
        // The part of the hint that tells of the choice set: from its name and a colon up to the next choice's, with
        // the name in front. The whole hint when the choice has no such part.
        public static string Active(string hint, string[] names, int active)
        {
            if (string.IsNullOrEmpty(hint) || names == null || active < 0 || active >= names.Length) return hint;
            var from = Mark(hint, names[active]);
            if (from < 0) return hint;
            var to = hint.Length;
            for (var i = 0; i < names.Length; i++)
            {
                if (i == active) continue;
                var other = Mark(hint, names[i]);
                if (other > from && other < to) to = other;
            }
            return hint.Substring(from, to - from).Trim();
        }

        // Where a choice's part begins: its name and a colon, at the start or after a blank (in Chinese a full-width colon
        // after a full stop or another mark). A name with an addition in brackets ("VTOL (trigger)") is told of by its
        // first part ("VTOL:").
        private static int Mark(string hint, string name)
        {
            // French sets a space before the colon.
            foreach (var colon in new[] { ":", " :", "\u00A0:", "\uFF1A" })
            {
                var at = Mark(hint, name, colon);
                if (at >= 0) return at;
            }
            return -1;
        }

        private static int Mark(string hint, string name, string colon)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            foreach (var bracket in new[] { " (", "（", "(" })
            {
                var cut = name.IndexOf(bracket, System.StringComparison.Ordinal);
                if (cut > 0 && hint.IndexOf(name + colon, System.StringComparison.Ordinal) < 0) { name = name.Substring(0, cut); break; }
            }
            var mark = name + colon;
            var at = hint.IndexOf(mark, System.StringComparison.Ordinal);
            while (at > 0 && char.IsLetterOrDigit(hint[at - 1])) at = hint.IndexOf(mark, at + 1, System.StringComparison.Ordinal);
            return at;
        }
    }
}