using System;
using Pachari.Skills;

namespace Pachari.Items
{
    /// <summary>
    /// Which weapons need both hands, and what a mage's staff, wand and spell book do. A staff takes both hands and its
    /// spells come slowly and hit hard. A wand takes one hand: quick, weaker spells, and a spell book in the other hand.
    /// Wand and book of a level are together as good as the staff of that level (MageWeaponTests measures it).
    /// Bows and crossbows take both hands as well. A knight's greatsword, his maul and his spear do too: they leave no hand for the shield (what that does is in ClassBalance).
    /// The one place for these numbers: fights, estimates and texts read them here.
    /// </summary>
    public static class MageWeapons
    {
        /// <summary>A wand's spell needs this share of a staff's time, and does this share of its damage (before its own lower power).</summary>
        public const float WandInterval = .72f, WandDamage = .69f;

        public static bool IsWand(this ItemDefinition item) =>
            IsMageWeapon(item) && item.Id != null && item.Id.EndsWith("_wand", StringComparison.Ordinal);

        public static bool IsStaff(this ItemDefinition item) => IsMageWeapon(item) && !item.IsWand();

        public static bool IsSpellBook(this ItemDefinition item) =>
            item != null && item.EquipmentSlot == EquipmentSlot.Book && item.EquipmentSkillId == "magic";

        /// <summary>A sword for both hands: slower, much harder blows, and no shield.</summary>
        public static bool IsGreatsword(this ItemDefinition item) =>
            item != null && item.EquipmentSlot == EquipmentSlot.Tool && item.EquipmentSkillId == "melee" && item.Id != null && item.Id.EndsWith("_greatsword", StringComparison.Ordinal);

        /// <summary>A long weapon for both hands: blows as quick as a sword's, but harder, and no shield. A lance, a trident and a very long fork count.</summary>
        public static bool IsSpear(this ItemDefinition item) =>
            item != null && item.EquipmentSlot == EquipmentSlot.Tool && item.EquipmentSkillId == "melee" && item.Id != null
            && (item.Id.EndsWith("_spear", StringComparison.Ordinal) || item.Id.EndsWith("_lance", StringComparison.Ordinal)
                || item.Id.EndsWith("_trident", StringComparison.Ordinal) || item.Id.EndsWith("_fork", StringComparison.Ordinal));

        /// <summary>A blunt weapon for one hand: as quick as a sword, and it leaves a hand for the shield.</summary>
        public static bool IsMace(this ItemDefinition item) => item.IsKnightsWeapon() && item.Id != null && EndsWith(item, "_mace");

        /// <summary>A blunt weapon for both hands: it fights like a greatsword.</summary>
        public static bool IsMaul(this ItemDefinition item) => item.IsKnightsWeapon() && item.Id != null && EndsWith(item, "_maul");

        /// <summary>Slow, much harder blows with both hands, and no shield: a greatsword or a maul. Whoever asks how a weapon fights asks this, not what it is.</summary>
        public static bool IsHeavy(this ItemDefinition item) => item.IsGreatsword() || item.IsMaul();

        /// <summary>
        /// The kind of damage of a knight's weapon: swords slash, long weapons pierce, maces and mauls are blunt, and so are fists. The one place for it.
        /// </summary>
        public static CombatDamageType HitType(this ItemDefinition item) =>
            item == null || item.Id == null || EndsWith(item, "_mace") || EndsWith(item, "_maul") ? CombatDamageType.Blunt
            : item.IsSpear() ? CombatDamageType.Piercing : CombatDamageType.Slashing;
        private static bool EndsWith(ItemDefinition item, string end) => item.Id.EndsWith(end, StringComparison.Ordinal);

        /// <summary>A weapon of a knight: only those have a kind of damage of their own.</summary>
        public static bool IsKnightsWeapon(this ItemDefinition item) => item != null && item.EquipmentSlot == EquipmentSlot.Tool && item.EquipmentSkillId == "melee";

        /// <summary>No hand is left for a shield or a book.</summary>
        public static bool IsTwoHanded(this ItemDefinition item) =>
            item.IsStaff() || item.IsHeavy() || item.IsSpear() || item != null && item.EquipmentSlot == EquipmentSlot.Tool && item.EquipmentSkillId == "ranged";

        private static bool IsMageWeapon(ItemDefinition item) =>
            item != null && item.EquipmentSlot == EquipmentSlot.Tool && item.EquipmentSkillId == "magic";

        // The barrier of the ten books, by the level they need: 1, 10, 20 ... 70, 85 and 95. In percent of full health.
        public static int BarrierOfBook(int level) => level >= 95 ? 4 : level >= 85 ? 3 : level >= 20 ? 2 : 1;

        /// <summary>How the weapon fights, in a few words, or "".</summary>
        public static string ShortText(ItemDefinition item) =>
            item.IsWand() ? "one hand, quick spells" : item.IsStaff() ? "both hands, slow hard spells" : item.IsHeavy() ? "both hands, slow hard blows"
            : item.IsSpear() ? "both hands, long reach"
            : item.IsSpellBook() ? "goes with a wand" : item.IsTwoHanded() ? "both hands" : "";

        /// <summary>One sentence for the item's own text, or "".</summary>
        public static string LongText(ItemDefinition item) =>
            item.IsWand() ? "Wand: one hand. Quick spells that hit less hard. Hold a spell book in your other hand."
            : item.IsStaff() ? "Staff: both hands. Slow spells that hit hard. There is no hand free for a spell book."
            : item.IsGreatsword() ? "Greatsword: both hands. Slow blows that hit much harder. There is no hand free for a shield, so you block less."
            : item.IsSpear() ? "Spear: both hands. A long reach, and blows as quick as a sword's. There is no hand free for a shield, so you block less."
            : item.IsMace() ? "Mace: one hand, as quick as a sword. It is blunt: good against shells, stone and metal."
            : item.IsMaul() ? "Maul: both hands. Slow blows that hit much harder. It is blunt: good against shells, stone and metal. There is no hand free for a shield, so you block less."
            : item.IsSpellBook() ? "Spell book: hold it beside a wand. It makes your spells and your magic barrier stronger." : "";
    }
}
