using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What a fighter holds in their hands: staffs, bows, greatswords and spears need both. Beside a wand there is room for a spell book, beside a sword for a shield.</summary>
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
        private bool UsingGreatsword => ActiveSkillId == "melee" && EquippedBlade.IsGreatsword();

        /// <summary>The spell book that counts for this style: a mage's, and only beside a wand.</summary>
        private ItemDefinition BookFor(string style)
        {
            if (ValidStyle(style) != "magic" || !EquippedFocus.IsWand()) return null;
            var book = WornNow("magic", EquipmentSlot.Book);
            return book.IsSpellBook() ? book : null;
        }

        /// <summary>The weapon of this style needs both hands, so the other hand's slot is taken.</summary>
        public bool BothHandsTaken(string style) => WornNow(ValidStyle(style), EquipmentSlot.Tool).IsTwoHanded() == true;

        // ---- One weapon for the whole fight ----

        public const string StopToChangeText = "Stop the fight to change your weapon.", ChangeAfterText = "You can change your weapon after this fight.";
        /// <summary>Why the weapon stays in the hands now. A raid, a dungeon together and the tower can not be stopped and gone on with.</summary>
        public string WeaponStaysText => FightsElsewhere?.Invoke() == true ? ChangeAfterText : StopToChangeText;
        /// <summary>The player is in a raid, a dungeon together or the tower.</summary>
        internal Func<bool> FightsElsewhere;
        // What was in the hands when the fight stopped (see Resume).
        private (string, string) heldAtStop;
        private (string, string) Held => (equipment?.GetItemId(ActiveSkillId, EquipmentSlot.Tool), OtherHand(ActiveSkillId) is var (owner, slot) ? equipment?.GetItemId(owner, slot) : null);

        /// <summary>
        /// Weapon, shield and spell book stay in the hands through a fight. Alone that is those of the class that fights, so the bow of a knight can be changed.
        /// In a raid, a dungeon together or the tower the class can change on the way, so there it is all of them.
        /// </summary>
        public bool IsInTheFight(string owner, EquipmentSlot slot)
        {
            if (slot != EquipmentSlot.Tool && slot != EquipmentSlot.Book || owner is not ("melee" or "ranged" or "magic" or "defence")) return false;
            return FightsElsewhere?.Invoke() == true || IsActive && (owner == ActiveSkillId || owner == "defence" && ActiveSkillId == "melee");
        }

        // The fight is stopped and could go on: with another weapon it begins anew, so a stop is no way to change in the middle of it.
        private string AnewText => IsActive || IsDead || CurrentEnemy == null || Held == heldAtStop ? ""
            : activeDungeon != null ? $" {activeDungeon.DisplayName} begins again at the first wave." : enemyHealth > 0 && enemyHealth < CurrentEnemy.MaximumHealth ? $" {CurrentEnemy.DisplayName} will be whole again." : "";

        private void BeginAnew()
        {
            if (activeDungeon is { } dungeon) { EnterDungeon(dungeon, ActiveSkillId); Haul = NewHaul(dungeon); return; }
            if (IsGolden) goldenNext = CurrentEnemy.Id;
            Meet(CurrentEnemy, TakeHealthAlong());
        }

        // Where the piece for the other hand is worn: a mage's book in their own gear, a knight's shield in that of Defence.
        private static (string owner, EquipmentSlot slot) OtherHand(string style) => style == "magic" ? ("magic", EquipmentSlot.Book) : ("defence", EquipmentSlot.Tool);
        private ItemDefinition InOtherHand(string style) => OtherHand(style) is var (owner, slot) ? WornNow(owner, slot) : null;
        private static string InBothHands(ItemDefinition weapon) => weapon.IsStaff() ? "A staff" : weapon.IsSpear() ? "A spear" : "A greatsword";

        // A book beside a staff or a shield beside a greatsword or a spear cannot be held: say so. Taking up one for both hands puts the other piece back in the bank first.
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
                LastMessage = $"{InBothHands(EquippedBlade)} needs both hands. Put on a sword first.";
                return false;
            }
            string style = item.IsStaff() ? "magic" : item.IsGreatsword() || item.IsSpear() ? "melee" : null;
            if (style == null || InOtherHand(style) is not { } held) return true;
            if (inventory.Count(item.Id) < 1 || EquipLevel(style, item) < item.RequiredSkillLevel) return true; // it will be refused anyway
            var (owner, slot) = OtherHand(style);
            if (!equipment.Unequip(owner, slot, inventory))
            {
                LastMessage = $"{InBothHands(item)} needs both hands, and your bank has no room for your {held.DisplayName}.";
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

        // From a greatsword or a spear back to one hand: the best shield in the bank comes along, so the way back is one click. Returns it, or null.
        private ItemDefinition TakeShield()
        {
            if (EquippedShield != null) return null;
            var best = inventory.Slots.Select(id => database?.FindItem(id)).Where(i => i is { IsShield: true } && EquipLevel("defence", i) >= i.RequiredSkillLevel)
                .OrderByDescending(i => ClassDefence.BlockOf(i) + i.CombatGuard).ThenByDescending(i => i.RequiredSkillLevel).FirstOrDefault();
            return best != null && equipment.TryEquip("defence", EquipmentSlot.Tool, best, inventory, EquipLevel("defence", best)) ? best : null;
        }

        /// <summary>After loading: a book held beside a staff or a shield beside a greatsword or a spear goes back to the bank, so nothing is lost. One line for each.</summary>
        internal List<string> TidyHands()
        {
            var notes = new List<string>();
            foreach (string style in new[] { "melee", "magic" })
            {
                if (!BothHandsTaken(style) || InOtherHand(style) is not { } held) continue;
                var (owner, slot) = OtherHand(style);
                equipment.DestroyEquipped(owner, slot);
                inventory.Set(held.Id, inventory.Count(held.Id) + 1); // also when the bank is full
                notes.Add($"{InBothHands(WornNow(style, EquipmentSlot.Tool))} needs both hands, so your {held.DisplayName} is in your bank now.");
            }
            return notes;
        }
    }
}
