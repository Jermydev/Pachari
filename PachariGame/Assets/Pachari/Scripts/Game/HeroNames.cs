using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>Names for a new profile whose player does not type one.</summary>
    public static class HeroNames
    {
        public static readonly string[] All = { "Rowan", "Hazel", "Bram", "Wren", "Alder", "Maeve", "Finn", "Sorrel", "Tamsin", "Corin", "Linnet", "Ash" };

        /// <summary>The name at this place of the list, or the next one that no other profile has.</summary>
        public static string Pick(int roll, ICollection<string> taken = null) =>
            Enumerable.Range(0, All.Length).Select(step => All[((roll + step) % All.Length + All.Length) % All.Length])
                .FirstOrDefault(name => taken == null || !taken.Contains(name)) ?? All[0];
    }
}
