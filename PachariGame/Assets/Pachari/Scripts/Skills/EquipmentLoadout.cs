using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;

namespace Pachari.Skills
{
    /// <summary>One independent loadout per skill. Equipped items are removed from the bank.</summary>
    [Serializable]
    public class EquipmentLoadout
    {
        private static readonly EquipmentSlot[] Slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
        private readonly Dictionary<string, string> equipped = new();
        // Bonus totals per skill, read every frame by the action progress bar. Cleared when gear changes.
        private readonly Dictionary<string, (int xp, int speed, int yield)> bonusCache = new();
        public event Action<string> Changed;

        private static string Key(string skillId, EquipmentSlot slot) => $"{skillId}:{(int)slot}";
        public string GetItemId(string skillId, EquipmentSlot slot) =>
            equipped.TryGetValue(Key(skillId, slot), out var id) ? id : null;

        public IEnumerable<EquipmentEntry> All
        {
            get
            {
                foreach (var pair in equipped)
                {
                    int split = pair.Key.LastIndexOf(':');
                    if (split <= 0 || !int.TryParse(pair.Key.Substring(split + 1), out int slot)) continue;
                    yield return new EquipmentEntry { skillId = pair.Key.Substring(0, split), slot = (EquipmentSlot)slot, itemId = pair.Value };
                }
            }
        }

        public bool TryEquip(string skillId, EquipmentSlot slot, ItemDefinition item, Inventory inventory, int skillLevel = 1)
        {
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool isStackSelection = isPotionSelection || slot == EquipmentSlot.Bait;
            bool fits = item != null && (isPotionSelection ? item.HealingAmount > 0 : item.Fits(skillId, slot));
            if (!fits || skillLevel < item.RequiredSkillLevel || inventory == null || inventory.Count(item.Id) < 1) return false;
            string key = Key(skillId, slot);
            string old = GetItemId(skillId, slot);
            if (old == item.Id) return true;
            // A potion or bait slot selects which stack to use; it doesn't take one from that stack.
            if (isStackSelection)
            {
                equipped[key] = item.Id;
                bonusCache.Clear();
                Changed?.Invoke(skillId);
                return true;
            }
            // Removing the replacement frees its slot before the previous item returns to the bank.
            if (!inventory.TryRemove(item.Id, 1)) return false;
            if (!string.IsNullOrEmpty(old) && !inventory.AddSilently(old, 1))
            {
                inventory.AddSilently(item.Id, 1);
                return false;
            }
            equipped[key] = item.Id;
            bonusCache.Clear();
            Changed?.Invoke(skillId);
            return true;
        }

        public bool Unequip(string skillId, EquipmentSlot slot, Inventory inventory)
        {
            string key = Key(skillId, slot);
            if (!equipped.TryGetValue(key, out var old)) return true;
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool isStackSelection = isPotionSelection || slot == EquipmentSlot.Bait;
            if (!isStackSelection && !inventory.AddSilently(old, 1)) return false;
            equipped.Remove(key);
            bonusCache.Clear();
            Changed?.Invoke(skillId);
            return true;
        }

        public int SkillXpBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).xp;
        public int ActionSpeedBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).speed;
        public int YieldBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).yield;

        private (int xp, int speed, int yield) Bonuses(string skillId, SkillDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(skillId)) return default;
            if (bonusCache.TryGetValue(skillId, out var cached)) return cached;
            (int xp, int speed, int yield) total = default;
            foreach (var slot in Slots)
            {
                var item = database.FindItem(GetItemId(skillId, slot));
                if (item == null || !item.Fits(skillId, slot)) continue;
                total.xp += item.SkillXpBonusPercent;
                total.speed += item.ActionSpeedBonusPercent;
                total.yield += item.YieldBonusPercent;
            }
            bonusCache[skillId] = total;
            return total;
        }

        /// <summary>Restores a save entry. Data is validated against the current catalog.</summary>
        public bool Restore(string skillId, EquipmentSlot slot, string itemId, SkillDatabase database, int skillLevel = 1)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool fits = item != null && (isPotionSelection ? item.HealingAmount > 0 : item.Fits(skillId, slot));
            if (!fits || skillLevel < item.RequiredSkillLevel) return false;
            equipped[Key(skillId, slot)] = itemId;
            bonusCache.Clear();
            return true;
        }
    }
}
