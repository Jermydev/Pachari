using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>Names for a new profile whose player does not type one. None of them belongs to somebody in the story.</summary>
    public static class HeroNames
    {
        public static readonly string[] All = { "Rowan", "Hazel", "Lorcan", "Odette", "Alder", "Maeve", "Finn", "Sorrel", "Tamsin", "Corin", "Linnet", "Ivo" };

        /// <summary>A name as it is shown on the screens: without "&lt;" and "&gt;", which the text there would read as formatting ("&lt;b&gt;" makes bold).
        /// Nothing is left of an empty one, so it gets the first name of the list.</summary>
        public static string Plain(string name)
        {
            string plain = string.Join(" ", (name ?? "").Replace('<', ' ').Replace('>', ' ').Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            return plain.Length == 0 ? All[0] : plain;
        }

        /// <summary>The name at this place of the list, or the next one that no other profile has.</summary>
        public static string Pick(int roll, ICollection<string> taken = null) =>
            Enumerable.Range(0, All.Length).Select(step => All[((roll + step) % All.Length + All.Length) % All.Length])
                .FirstOrDefault(name => taken == null || !taken.Contains(name)) ?? All[0];
    }
}
