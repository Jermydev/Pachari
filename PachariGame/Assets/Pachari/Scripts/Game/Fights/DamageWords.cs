using Pachari.Skills;
using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>
    /// The kinds of damage in words. The player is a Knight, a Ranger or a Mage; what an enemy is weak to stays the thing that hits it: blades, arrows or magic.
    /// </summary>
    public static class DamageWords
    {
        /// <summary>"arrows", or nothing for damage without a kind.</summary>
        public static string Of(CombatDamageType type) => type switch
        {
            CombatDamageType.Melee => "blades", CombatDamageType.Ranged => "arrows", CombatDamageType.Magic => "magic",
            CombatDamageType.Fire => "fire", CombatDamageType.Earth => "earth", _ => "",
        };

        /// <summary>The same for the id of a class.</summary>
        public static string Of(string style) => style == "ranged" ? "arrows" : style == "magic" ? "magic" : "blades";

        /// <summary>The class that hits with it, as an id; null for fire, earth and nothing.</summary>
        public static string StyleOf(CombatDamageType type) => type switch
        {
            CombatDamageType.Melee => "melee", CombatDamageType.Ranged => "ranged", CombatDamageType.Magic => "magic", _ => null,
        };

        /// <summary>"Weak to arrows. A Ranger hits it harder." Empty when it is weak to nothing.</summary>
        public static string WeakTo(CombatDamageType type) =>
            Of(type) is { Length: > 0 } word ? $"Weak to {word}." + (StyleOf(type) is { } style ? $" A {ItemDefinition.ClassName(style)} hits it harder." : "") : "";
    }
}
