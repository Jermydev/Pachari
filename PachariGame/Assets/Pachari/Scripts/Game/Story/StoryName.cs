using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The player's name in the texts of the story. It is put in at the last moment, where a text is shown: no save and no text keeps it.
    /// A name can hold anything, so whoever shows such a text must switch rich text off.
    /// </summary>
    public static class StoryName
    {
        public const string Token = "{name}";
        public const int Longest = 24;
        private const string Nobody = "friend";

        public static string Put(string text, string name) => string.IsNullOrEmpty(text) || !text.Contains(Token) ? text : text.Replace(Token, Clean(name));

        /// <summary>In one line, and short enough for a line of the smallest window.</summary>
        public static string Clean(string name)
        {
            string clean = string.Join(" ", new string((name ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            if (clean.Length == 0) return Nobody;
            if (clean.Length <= Longest) return clean;
            int end = Longest - 1;
            if (char.IsHighSurrogate(clean[end - 1])) end--; // never half a picture letter
            return clean.Substring(0, end).TrimEnd() + "\u2026";
        }
    }
}
