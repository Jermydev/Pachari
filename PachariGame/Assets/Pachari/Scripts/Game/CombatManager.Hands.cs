using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a fighter holds in their hands: staffs, bows, greatswords and spears need both. Beside a sword or a mace there is room for a shield.</summary>
    public sealed partial class CombatManager
    {
        // What is worn is asked for many times with every blow, and 48 hours away are a hundred thousand of them. So it is kept until the gear changes.
        private readonly ItemDefinition[] wornNow = new ItemDefinition[OwnersKept * SlotsKept];
        private readonly bool[] wornKnown = new bool[OwnersKept * SlotsKept];
        private int wornVersion = -1;
        private const int OwnersKept = 5, SlotsKept = 32;

        /// <summary>The item in this slot of this style, or null.</summary>
        private ItemDefinition WornNow(string owner, EquipmentSlot slot)
        {
            if (equipment == null || database == null) return null;
            int row = owner switch { "melee" => 0, "ranged" => 1, "magic" => 2, "defence" => 3, "combat" => 4, _ => -1 };
            if (row < 0 || (int)slot < 0 || (int)slot >= SlotsKept) return database.FindItem(equipment.GetItemId(owner, slot));
            if (wornVersion != equipment.Version) { Array.Clear(wornKnown, 0, wornKnown.Length); wornVersion = equipment.Version; }
            int at = row * SlotsKept + (int)slot;
            if (wornKnown[at]) return wornNow[at];
            wornKnown[at] = true;
            return wornNow[at] = database.FindItem(equipment.GetItemId(owner, slot));
        }

        private ItemDefinition EquippedFocus => WornNow("magic", EquipmentSlot.Tool);
        private ItemDefinition EquippedBlade => WornNow("melee", EquipmentSlot.Tool);
        private bool UsingWand => ActiveSkillId == "magic" && EquippedFocus.IsWand();
        private bool UsingHeavyWeapon => ActiveSkillId == "melee" && EquippedBlade.IsHeavy();

        /// <summary>The weapon of this style needs both hands. For a knight that takes the slot of the shield.</summary>
        public bool BothHandsTaken(string style) => WornNow(ValidStyle(style), EquipmentSlot.Tool).IsTwoHanded() == true;

        // ---- One weapon for the whole fight ----

        public const string StopToChangeText = "Run away first to change your weapon.", ChangeAfterText = "You can change your weapon after this fight.";
        /// <summary>Why the weapon stays in the hands now. A raid, a dungeon together and the tower are left on their own pages.</summary>
        public string WeaponStaysText => FightsElsewhere?.Invoke() == true ? ChangeAfterText : StopToChangeText;
        /// <summary>The player is in a raid, a dungeon together or the tower.</summary>
        internal Func<bool> FightsElsewhere;

        /// <summary>
        /// Weapon and shield stay in the hands through a fight. Alone that is those of the class that fights, so the bow of a knight can be changed.
        /// In a raid, a dungeon together or the tower the class can change on the way, so there it is all of them.
        /// </summary>
        public bool IsInTheFight(string owner, EquipmentSlot slot)
        {
            if (slot != EquipmentSlot.Tool || owner is not ("melee" or "ranged" or "magic" or "defence")) return false;
            return FightsElsewhere?.Invoke() == true || IsActive && (owner == ActiveSkillId || owner == "defence" && ActiveSkillId == "melee");
        }

        internal static string HandsFull(ItemDefinition worn) => $"{InBothHands(worn)} needs both hands. Put on a sword first.";
        internal static string NoRoomBeside(ItemDefinition weapon, ItemDefinition held) => $"{InBothHands(weapon)} needs both hands, and your bank has no room for your {held.DisplayName}.";
        private static string InBothHands(ItemDefinition weapon) => weapon.IsSpear() ? "A spear" : weapon.IsMaul() ? "A maul" : "A greatsword";

        // A shield beside a greatsword or a spear cannot be held: say so. Taking up one for both hands puts the shield back in the bank first.
        // Returns false when the piece can't be put on; the message says why.
        private bool MakeRoomInHands(ItemDefinition item, out ItemDefinition putAway)
        {
            putAway = null;
            if (item.IsShield && BothHandsTaken("melee"))
            {
                LastMessage = HandsFull(EquippedBlade);
                return false;
            }
            if (!item.IsHeavy() && !item.IsSpear() || EquippedShield is not { } held) return true;
            if (inventory.Count(item.Id) < 1 || EquipLevel("melee", item) < item.RequiredSkillLevel) return true; // it will be refused anyway
            if (!equipment.Unequip("defence", EquipmentSlot.Tool, inventory))
            {
                LastMessage = NoRoomBeside(item, held);
                return false;
            }
            putAway = held;
            return true;
        }

        // The weapon could not be put on after all: the shield goes back into the other hand.
        private void TakeBack(ItemDefinition shield) => equipment.TryEquip("defence", EquipmentSlot.Tool, shield, inventory, XpTable.MaxLevel);

        // From a greatsword or a spear back to one hand: the best shield in the bank comes along, so the way back is one click. Returns it, or null.
        private ItemDefinition TakeShield()
        {
            if (EquippedShield != null) return null;
            var best = inventory.Slots.Select(id => database?.FindItem(id)).Where(i => i is { IsShield: true } && EquipLevel("defence", i) >= i.RequiredSkillLevel)
                .OrderByDescending(Shields.WorthOf).ThenByDescending(i => i.GearLevel).FirstOrDefault();
            return best != null && equipment.TryEquip("defence", EquipmentSlot.Tool, best, inventory, EquipLevel("defence", best)) ? best : null;
        }

        /// <summary>After loading: a shield held beside a greatsword or a spear goes back to the bank, so nothing is lost. One line for it.</summary>
        internal List<string> TidyHands()
        {
            var notes = new List<string>();
            if (!BothHandsTaken("melee") || EquippedShield is not { } held) return notes;
            equipment.DestroyEquipped("defence", EquipmentSlot.Tool);
            inventory.Set(held.Id, inventory.Count(held.Id) + 1); // also when the bank is full
            notes.Add($"{InBothHands(EquippedBlade)} needs both hands, so your {held.DisplayName} is in your bank now.");
            return notes;
        }
    }
}
