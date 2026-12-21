using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>Plain words for where an XP boost comes from, shared by the recipe card and its side panel.</summary>
    public static class XpBonusText
    {
        /// <summary>The parts alone: "Gear +10%, Meal +5%". Empty when there are none.</summary>
        public static string Parts(IReadOnlyList<(string source, int percent)> sources)
        {
            var parts = new List<string>();
            if (sources != null)
                foreach (var (source, percent) in sources)
                    if (percent != 0) parts.Add($"{source} {(percent > 0 ? "+" : "")}{percent}%");
            return string.Join(", ", parts);
        }

        /// <summary>
        /// The sentence for an XP number. Empty when nothing boosts it, so a card without a boost shows no note.
        /// Example: "Base 4 XP. Boosted to 5 XP by: Gear +10%, Meal +5%."
        /// </summary>
        public static string Tooltip(long baseXp, long boostedXp, IReadOnlyList<(string source, int percent)> sources) => TooltipWith(baseXp, boostedXp, Parts(sources));

        /// <summary>The same with the parts already in words.</summary>
        public static string TooltipWith(long baseXp, long boostedXp, string parts)
        {
            return parts.Length == 0 || boostedXp == baseXp ? string.Empty
                : $"Base {baseXp:N0} XP. Boosted to {boostedXp:N0} XP by: {parts}.";
        }
    }
}
