using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Arrows, bolts and runes in words: the names of the runes and every sentence about what a class shoots or casts with. The names and sentences about the runes are first
    /// proposals. They all stand here, so that they can be changed in one place; RuneGenerator writes the names into the items.
    /// </summary>
    public static class AmmoWords
    {
        // ---- Names of the runes ----

        /// <summary>What stands before "Fire Rune" for each grade, from the weakest on. The third has nothing.</summary>
        public static readonly string[] Grades = { "Weak", "Lesser", "", "Strong", "Greater", "Ancient" };

        /// <summary>"Weak Fire Rune", "Fire Rune".</summary>
        public static string RuneName(CombatDamageType element, int grade) => $"{Grades[grade - 1]} {DamageWords.Name(element)} Rune".TrimStart();

        /// <summary>What a mage casts without runes.</summary>
        public const string WeakSpell = "Weak spell";

        // ---- What it is ----

        /// <summary>"fire runes", in a sentence.</summary>
        public static string Runes(CombatDamageType element) => $"{DamageWords.Of(element)} runes";

        /// <summary>"arrows", "bolts" or "fire runes".</summary>
        public static string Of(ItemDefinition ammo) => ammo == null ? "arrows" : ammo.IsRune ? Runes(ammo.RuneElement) : ammo.IsBoltAmmo ? "bolts" : "arrows";

        /// <summary>What a kind does, in a few words: the damage it adds, what it goes with and how many a hit takes.</summary>
        public static string Effect(ItemDefinition ammo)
        {
            string damage = ammo.AmmoDamagePercent > 0 ? $"+{ammo.AmmoDamagePercent}% damage" : "Normal damage";
            return ammo.IsRune ? $"{damage} · {EverySpell}" : $"{damage} with {(ammo.IsBoltAmmo ? "a crossbow" : "a bow")} · {EveryShot}";
        }

        /// <summary>How it is used up.</summary>
        public static string TakesOne(ItemDefinition ammo) => ammo.IsRune ? EverySpell : EveryShot;
        private const string EveryShot = "every shot takes one", EverySpell = "a wand uses 1 for each spell, a staff 2";

        /// <summary>For the window and the card of the item.</summary>
        public static string Use(ItemDefinition ammo)
        {
            string adds = ammo.AmmoDamagePercent > 0 ? $" These add {ammo.AmmoDamagePercent}%." : "";
            return ammo.IsRune ? $"Runes: a Mage's spells need them. Without any you do half the damage.{adds} A wand uses 1 for each spell, a staff 2."
                : $"Ammo: put it in the Ammo slot of a Ranger. {(ammo.IsBoltAmmo ? "Crossbows need bolts" : "Bows need arrows")}: without any you do half the damage.{adds} Every shot takes one.";
        }

        /// <summary>In the window of a rune: what it is for, and the line of its bonus.</summary>
        public const string CastWith = "Cast spells with it as a Mage", RuneDamage = "Spell damage";

        /// <summary>On the slot: "Lesser Fire Runes · 1,240 left, then 300 weaker ones · +4% damage · a wand uses 1 for each spell, a staff 2".</summary>
        public static string RuneTip(ItemDefinition rune, long count, long weaker) =>
            $"{rune.DisplayName}s · {count:N0} left{(weaker > 0 ? $", then {weaker:N0} weaker ones" : "")} · {Effect(rune)}";

        /// <summary>On the slot while there are none.</summary>
        public const string WeakSpellsText = "Weak spells do half the damage and have no element. Make runes with Runecarving. The Shop sells the first ones.";

        // ---- The element ----

        public const string ElementHelp = "A wand uses 1 rune of it for each spell, a staff 2.";
        /// <summary>On the button of an element without runes.</summary>
        public static string NoRunes(CombatDamageType element) => $"You have no {Runes(element)}.";
        /// <summary>An element above the player's level: on its button, in the shop, and when it is chosen all the same.</summary>
        public static string OpensAt(CombatDamageType element, int level) => $"{DamageWords.Name(element)} opens at Mage level {level}.";

        // ---- News ----

        /// <summary>Told once, with the first staff or wand and no runes: a message with a title, or one line after loading.</summary>
        public const string FirstRunesTitle = "Spells need runes", FirstRunesFrom = "Carve your first fire runes with Runecarving, or buy some in the Shop.", FirstRunesHint = FirstRunesTitle + ". " + FirstRunesFrom;

        /// <summary>Told once to every mage from before the update.</summary>
        public const string RunesNote = "New: spells need runes now. Without them you do only half the damage and can lose fights you used to win. Make them with Runecarving or buy the first ones in the Shop. A wand uses 1 for each spell, a staff 2. The element you choose decides which.";

        /// <summary>The help book. One card for all three, in place of the one about arrows and bolts.</summary>
        public const string HelpTitle = "Arrows, bolts and runes",
            Help = "Bows need arrows, crossbows need bolts, and a Mage's spells need runes of the chosen element. Better ones add damage, and when you run out, you do half the damage.";

        /// <summary>The group of the shop.</summary>
        public const string ShopCategory = "Runes";
    }
}
