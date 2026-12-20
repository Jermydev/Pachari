using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a fighter holds in their hands: staffs and bows need both, beside a wand there is room for a spell book.</summary>
    public sealed partial class CombatManager
    {
        private ItemDefinition EquippedFocus => database?.FindItem(equipment?.GetItemId("magic", EquipmentSlot.Tool));
        private bool UsingWand => ActiveSkillId == "magic" && EquippedFocus.IsWand();

        /// <summary>The spell book that counts for this style: a mage's, and only beside a wand.</summary>
        private ItemDefinition BookFor(string style)
        {
            if (ValidStyle(style) != "magic" || !EquippedFocus.IsWand()) return null;
            var book = database.FindItem(equipment.GetItemId("magic", EquipmentSlot.Book));
            return book.IsSpellBook() ? book : null;
        }

        /// <summary>The weapon of this style needs both hands, so the other hand's slot is taken.</summary>
        public bool BothHandsTaken(string style) => database?.FindItem(equipment?.GetItemId(ValidStyle(style), EquipmentSlot.Tool)).IsTwoHanded() == true;

        // A book beside a staff cannot be held: say so. Taking up a staff puts the book back in the bank first.
        // Returns false when the piece can't be put on; the message says why.
        private bool MakeRoomInHands(ItemDefinition item, out ItemDefinition putAway)
        {
            putAway = null;
            if (item.IsSpellBook() && BothHandsTaken("magic"))
            {
                LastMessage = "A staff needs both hands. Put on a wand first.";
                return false;
            }
            if (!item.IsStaff()) return true;
            var book = database?.FindItem(equipment.GetItemId("magic", EquipmentSlot.Book));
            if (book == null) return true;
            if (inventory.Count(item.Id) < 1 || EquipLevel("magic", item) < item.RequiredSkillLevel) return true; // it will be refused anyway
            if (!equipment.Unequip("magic", EquipmentSlot.Book, inventory))
            {
                LastMessage = $"A staff needs both hands, and your bank has no room for your {book.DisplayName}.";
                return false;
            }
            putAway = book;
            return true;
        }

        /// <summary>After loading: a book held beside a staff goes back to the bank, so nothing is lost. Returns it, or null.</summary>
        internal ItemDefinition TidyHands()
        {
            if (!BothHandsTaken("magic")) return null;
            var book = database?.FindItem(equipment.GetItemId("magic", EquipmentSlot.Book));
            if (book == null) return null;
            equipment.DestroyEquipped("magic", EquipmentSlot.Book);
            inventory.Set(book.Id, inventory.Count(book.Id) + 1); // also when the bank is full
            return book;
        }
    }
}
