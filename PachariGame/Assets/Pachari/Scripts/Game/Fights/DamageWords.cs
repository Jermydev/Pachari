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

        /// <summary>
        /// "Weak to slashing. A little weak to piercing and ice." With enemies that dodge nothing is only a little right: "Weak to slashing, piercing and ice."
        /// Empty when it is weak to nothing.
        /// </summary>
        public static string WeakTo(WeakSpot spot)
        {
            bool IsStrong(CombatDamageType type) => EnemiesDodge.IsOn || spot.Bonus(type) >= WeakSpots.Strong;
            string strong = List(spot.Right.Where(IsStrong)), small = List(spot.Right.Where(t => !IsStrong(t)));
            return strong.Length == 0 ? small.Length == 0 ? "" : $"A little weak to {small}." : $"Weak to {strong}.{(small.Length == 0 ? "" : $" A little weak to {small}.")}";

            static string List(IEnumerable<CombatDamageType> types) => types.Any() ? Kinds(types) : "";
        }

        /// <summary>"Dodges 15%. Wrong here: blunt and fire." Empty while enemies do not dodge.</summary>
        public static string DodgeAndWrong(WeakSpot spot) =>
            !spot.CanBeMissed ? "" : $"Dodges {spot.Dodge}%.{(spot.Wrong.Count == 0 ? "" : $" Wrong here: {Kinds(spot.Wrong)}.")}";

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

        /// <summary>"right for it: hit chance 100%, 10% more damage" and "wrong for it: hit chance 70%, 10% less damage".</summary>
        /// <param name="chance">Of a hundred hits so many hit.</param>
        /// <param name="where">"for it", or "for this part" in a raid.</param>
        public static string Matched(TypeMatch match, int chance, string where = "for it") => match == TypeMatch.Plain ? $"hit chance {chance}%"
            : $"{(match == TypeMatch.Right ? "right" : "wrong")} {where}: hit chance {chance}%, {DamageTypes.DamagePercent}% {(match == TypeMatch.Right ? "more" : "less")} damage";

        /// <summary>While nothing misses: "Your fire is right for it: 20% more damage."</summary>
        public static string Right(string style, CombatDamageType mine, WeakSpot spot) =>
            $"{(style == "magic" && DamageTypes.Elements.All(spot.Right.Contains) ? "Any element is right here" : $"{Mine(style, mine)} right for it")}: {spot.Bonus(mine)}% more damage.";

        /// <summary>"Water would be right for it." While nothing misses: "Nothing is lost. Water would do 20% more."</summary>
        /// <param name="needed">"arrows" or "bolts" when the player has none, and points would do nothing.</param>
        public static string Better(string style, CombatDamageType better, WeakSpot spot, string needed = "")
        {
            string what = style == "magic" ? Name(better) : style == "ranged" ? Upper(Tips(better)) : $"A {Of(better)} weapon";
            string but = needed.Length > 0 ? $", but you need {needed} for that" : "";
            return !EnemiesDodge.IsOn ? $"{(needed.Length > 0 ? "" : "Nothing is lost. ")}{what} would do {spot.Bonus(better)}% more{but}."
                : $"{what} would be {(spot.MatchOf(better) == TypeMatch.Right ? "right for it" : "better")}{but}.";
        }

        internal static string Upper(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
