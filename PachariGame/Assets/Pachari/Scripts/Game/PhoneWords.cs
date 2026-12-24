using System.Text.RegularExpressions;

namespace Pachari.Game
{
    /// <summary>
    /// The game's texts are written for a mouse. On a phone nobody clicks, points or drags, so the few words about that are
    /// exchanged here, in one place, just before they are shown. On a computer nothing is touched.
    /// </summary>
    public static class PhoneWords
    {
        /// <summary>Set by the phone layout.</summary>
        public static bool On { get; set; }

        // Whole sentences first: what a finger does differently. After them the single words.
        private static readonly (string from, string to)[] Sentences =
        {
            ("Drag items onto it, or right click an item and pick this tab.", "Tap an item in the bank, then \"Move to a tab\"."),
            ("drag it onto the tab, or right click it in the bank.", "tap it in the bank, then \"Move to a tab\"."),
            ("then drag items there or right click them.", "then tap an item and \"Move to a tab\"."),
            (" You can also drag it there.", ""),
            ("Hover for odds.", "Hold your finger on it for the odds."),
            ("Right click a piece to see its places.", "Tap a piece in your bank and then \"Where from, what for\" to see its places."),
            ("Point at ", "Hold your finger on "),
            ("or right click an item, to", "or tap an item in the bank, to"),
            ("Soft tick when pointing at a button", "Soft tick at a button"),
        };
        private static readonly Regex Click = new(@"\b([Cc])lick(s|ed)?\b", RegexOptions.CultureInvariant);

        // Asked for every text that changes on the screen, and nearly all of them have none of these.
        private static bool IsAboutMouse(string text) =>
            text.Contains("lick") || text.Contains("Hover") || text.Contains("oint") || text.Contains("drag") || text.Contains("Drag");

        public static string For(string text)
        {
            if (!On || string.IsNullOrEmpty(text) || !IsAboutMouse(text)) return text;
            foreach (var (from, to) in Sentences)
                if (text.Contains(from)) text = text.Replace(from, to);
            return Click.Replace(text, m => (m.Groups[1].Value == "C" ? "T" : "t") + (m.Groups[2].Value == "ed" ? "apped" : "ap" + m.Groups[2].Value));
        }
    }
}
