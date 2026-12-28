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

        /// <summary>"Weak to slashing. A little weak to piercing and ice." Empty when it is weak to nothing.</summary>
        public static string WeakTo(IReadOnlyList<DamageWeakness> weakTo)
        {
            string strong = Kinds(weakTo.Where(w => w.Percent >= DamageTypes.Strong)), small = Kinds(weakTo.Where(w => w.Percent < DamageTypes.Strong));
            return strong.Length == 0 ? small.Length == 0 ? "" : $"A little weak to {small}." : $"Weak to {strong}.{(small.Length == 0 ? "" : $" A little weak to {small}.")}";
        }

        /// <summary>"blunt, fire and earth": all of it alike, where there is no room for more.</summary>
        public static string Kinds(IEnumerable<DamageWeakness> weakTo)
        {
            var all = weakTo.ToList();
            bool anyMagic = DamageTypes.IsAnyMagic(all);
            if (anyMagic && DamageTypes.Hits.All(h => DamageTypes.Bonus(all, h) > 0)) return "everything";
            var words = all.Where(w => !anyMagic || !DamageTypes.IsElement(w.Type)).Select(w => Of(w.Type)).ToList();
            if (anyMagic) words.Add("any magic");
            return List(words);
        }

        /// <summary>"a, b and c"</summary>
        public static string List(IReadOnlyList<string> words) =>
            words.Count < 2 ? string.Concat(words) : $"{string.Join(", ", words.Take(words.Count - 1))} and {words[words.Count - 1]}";

        /// <summary>"Your fire is right for it: 20% more damage."</summary>
        public static string Right(string style, CombatDamageType mine, IReadOnlyList<DamageWeakness> weakTo)
        {
            string what = style == "magic" ? DamageTypes.IsAnyMagic(weakTo) ? "Any element is right here" : $"Your {Of(mine)} is right for it"
                : style == "ranged" ? $"Your {Tips(mine)} are right for it" : "Your weapon is right for it";
            return $"{what}: {DamageTypes.Bonus(weakTo, mine)}% more damage.";
        }

        /// <summary>"Nothing is lost. Water would do 20% more."</summary>
        /// <param name="needed">"arrows" or "bolts" when the player has none, and points would do nothing.</param>
        public static string Better(string style, DamageWeakness better, string needed = "")
        {
            string what = style == "magic" ? Name(better.Type) : style == "ranged" ? Upper(Tips(better.Type)) : $"A {Of(better.Type)} weapon";
            return needed.Length > 0 ? $"{what} would do {better.Percent}% more, but you need {needed} for that." : $"Nothing is lost. {what} would do {better.Percent}% more.";
        }

        internal static string Upper(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
