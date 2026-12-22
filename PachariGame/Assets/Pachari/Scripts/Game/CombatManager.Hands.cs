using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a fighter holds in their hands: staffs, bows and greatswords need both. Beside a wand there is room for a spell book, beside a sword or a spear for a shield.</summary>
    public sealed partial class CombatManager
    {
        private ItemDefinition EquippedFocus => database?.FindItem(equipment?.GetItemId("magic", EquipmentSlot.Tool));
        private ItemDefinition EquippedBlade => database?.FindItem(equipment?.GetItemId("melee", EquipmentSlot.Tool));
        private bool UsingWand => ActiveSkillId == "magic" && EquippedFocus.IsWand();
        private bool UsingGreatsword => ActiveSkillId == "melee" && EquippedBlade.IsGreatsword();

        /// <summary>The spell book that counts for this style: a mage's, and only beside a wand.</summary>
        private ItemDefinition BookFor(string style)
        {
            if (ValidStyle(style) != "magic" || !EquippedFocus.IsWand()) return null;
            var book = database.FindItem(equipment.GetItemId("magic", EquipmentSlot.Book));
            return book.IsSpellBook() ? book : null;
        }

        /// <summary>The weapon of this style needs both hands, so the other hand's slot is taken.</summary>
        public bool BothHandsTaken(string style) => database?.FindItem(equipment?.GetItemId(ValidStyle(style), EquipmentSlot.Tool)).IsTwoHanded() == true;

        // Where the piece for the other hand is worn: a mage's book in their own gear, a knight's shield in that of Defence.
        private static (string owner, EquipmentSlot slot) OtherHand(string style) => style == "magic" ? ("magic", EquipmentSlot.Book) : ("defence", EquipmentSlot.Tool);
        private ItemDefinition InOtherHand(string style) => OtherHand(style) is var (owner, slot) ? database?.FindItem(equipment?.GetItemId(owner, slot)) : null;
        private static string InBothHands(string style) => style == "magic" ? "A staff" : "A greatsword";

        // A book beside a staff or a shield beside a greatsword cannot be held: say so. Taking up one for both hands puts the other piece back in the bank first.
        // Returns false when the piece can't be put on; the message says why.
        private bool MakeRoomInHands(ItemDefinition item, out ItemDefinition putAway)
        {
            putAway = null;
            if (item.IsSpellBook() && BothHandsTaken("magic"))
            {
                LastMessage = "A staff needs both hands. Put on a wand first.";
                return false;
            }
            if (item.IsShield && BothHandsTaken("melee"))
            {
                LastMessage = "A greatsword needs both hands. Put on a sword or a spear first.";
                return false;
            }
            string style = item.IsStaff() ? "magic" : item.IsGreatsword() ? "melee" : null;
            if (style == null || InOtherHand(style) is not { } held) return true;
            if (inventory.Count(item.Id) < 1 || EquipLevel(style, item) < item.RequiredSkillLevel) return true; // it will be refused anyway
            var (owner, slot) = OtherHand(style);
            if (!equipment.Unequip(owner, slot, inventory))
            {
                LastMessage = $"{InBothHands(style)} needs both hands, and your bank has no room for your {held.DisplayName}.";
                return false;
            }
            putAway = held;
            return true;
        }

        // The weapon could not be put on after all: the piece goes back into the other hand.
        private void TakeBack(ItemDefinition piece)
        {
            var (owner, slot) = OtherHand(piece.IsShield ? "melee" : "magic");
            equipment.TryEquip(owner, slot, piece, inventory, XpTable.MaxLevel);
        }

        // From the greatsword back to one hand: the best shield in the bank comes along, so the way back is one click. Returns it, or null.
        private ItemDefinition TakeShield()
        {
            if (EquippedShield != null) return null;
            var best = inventory.Slots.Select(id => database?.FindItem(id)).Where(i => i is { IsShield: true } && EquipLevel("defence", i) >= i.RequiredSkillLevel)
                .OrderByDescending(i => ClassDefence.BlockOf(i) + i.CombatGuard).ThenByDescending(i => i.RequiredSkillLevel).FirstOrDefault();
            return best != null && equipment.TryEquip("defence", EquipmentSlot.Tool, best, inventory, EquipLevel("defence", best)) ? best : null;
        }

        /// <summary>After loading: a book held beside a staff or a shield beside a greatsword goes back to the bank, so nothing is lost. One line for each.</summary>
        internal List<string> TidyHands()
        {
            var notes = new List<string>();
            foreach (string style in new[] { "melee", "magic" })
            {
                if (!BothHandsTaken(style) || InOtherHand(style) is not { } held) continue;
                var (owner, slot) = OtherHand(style);
                equipment.DestroyEquipped(owner, slot);
                inventory.Set(held.Id, inventory.Count(held.Id) + 1); // also when the bank is full
                notes.Add($"{InBothHands(style)} needs both hands, so your {held.DisplayName} is in your bank now.");
            }
            return notes;
        }
    }
}
