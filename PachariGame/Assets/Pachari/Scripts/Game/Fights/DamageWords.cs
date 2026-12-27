using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The kinds of damage in words, everywhere in the game: what an enemy is weak to, the arrow points and the elements.</summary>
    public static class DamageWords
    {
        /// <summary>The points of arrows and bolts, as their buttons call them.</summary>
        public const string PiercingPoints = "Needle", SlashingPoints = "Razor", BluntPoints = "Blunt tips";

        /// <summary>"slashing", or "blades" for the way an enemy hits; nothing for damage without a kind.</summary>
        public static string Of(CombatDamageType type) => type switch
        {
            CombatDamageType.Melee => "blades", CombatDamageType.Ranged => "arrows", CombatDamageType.Magic => "magic",
            CombatDamageType.Neutral => "", _ => type.ToString().ToLowerInvariant(),
        };

        /// <summary>"Slashing", "Fire".</summary>
        public static string Name(CombatDamageType type) => Upper(Of(type));

        /// <summary>"Needle" for points that pierce.</summary>
        public static string Points(CombatDamageType type) =>
            type == CombatDamageType.Slashing ? SlashingPoints : type == CombatDamageType.Blunt ? BluntPoints : PiercingPoints;

        /// <summary>The same in a sentence: "Needle points", "Razor points", but "blunt tips".</summary>
        public static string Tips(CombatDamageType type) => type == CombatDamageType.Blunt ? BluntPoints.ToLowerInvariant() : Points(type) + " points";

        /// <summary>"Steel Arrows with Razor points"</summary>
        public static string WithPoints(ItemDefinition ammo, CombatDamageType points) => $"{ammo.DisplayName} with {Tips(points)}";

        /// <summary>"Weak to slashing, piercing and ice." Empty when it is weak to nothing.</summary>
        public static string WeakTo(IReadOnlyList<CombatDamageType> weakTo) => weakTo.Count == 0 ? "" : $"Weak to {Kinds(weakTo)}.";

        /// <summary>"blunt, fire and earth"; "slashing and any magic", "blunt and any magic but fire" where nearly all elements are right.</summary>
        public static string Kinds(IEnumerable<CombatDamageType> weakTo)
        {
            var all = weakTo.ToList();
            var missing = DamageTypes.Elements.Where(e => !all.Contains(e)).Select(Of).ToList();
            bool anyMagic = missing.Count <= 1;
            if (missing.Count == 0 && DamageTypes.Hits.All(all.Contains)) return "everything";
            var words = all.Where(t => !anyMagic || !DamageTypes.IsElement(t)).Select(Of).ToList();
            if (anyMagic) words.Add(missing.Count == 0 ? "any magic" : $"any magic but {missing[0]}");
            return List(words);
        }

        /// <summary>"a, b and c"</summary>
        public static string List(IReadOnlyList<string> words) =>
            words.Count < 2 ? string.Concat(words) : $"{string.Join(", ", words.Take(words.Count - 1))} and {words[words.Count - 1]}";

        /// <summary>"Your fire is", "Your Razor points are", "Your weapon is": the beginning of a sentence.</summary>
        public static string Mine(string style, CombatDamageType mine) =>
            style == "magic" ? $"Your {Of(mine)} is" : style == "ranged" ? $"Your {Tips(mine)} are" : "Your weapon is";

        /// <summary>"Your fire is wrong for it: you hit less often and do 10% less damage."</summary>
        /// <param name="mine">From <see cref="Mine"/>.</param>
        public static string Matched(string mine, TypeMatch match) => match == TypeMatch.Right
            ? $"{mine} right for it: you hit more often and do {DamageTypes.DamagePercent}% more damage."
            : $"{mine} wrong for it: you hit less often and do {DamageTypes.DamagePercent}% less damage.";

        /// <summary>"Water would be right for it."</summary>
        /// <param name="needed">"arrows" or "bolts" when the player has none, and points would do nothing.</param>
        public static string Better(string style, CombatDamageType better, TypeMatch match, string needed = "")
        {
            string what = style == "magic" ? Name(better) : style == "ranged" ? Upper(Tips(better)) : $"A {Of(better)} weapon";
            return $"{what} would be {(match == TypeMatch.Right ? "right for it" : "better")}{(needed.Length > 0 ? $", but you need {needed} for that" : "")}.";
        }

        internal static string Upper(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
