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
        private readonly Dictionary<string, string> equipped = new();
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

        public bool TryEquip(string skillId, EquipmentSlot slot, ItemDefinition item, Inventory inventory)
        {
            if (item == null || !item.Fits(skillId, slot) || inventory == null || inventory.Count(item.Id) < 1) return false;
            string key = Key(skillId, slot);
            string old = GetItemId(skillId, slot);
            if (old == item.Id) return true;
            // Removing the replacement frees its slot before the previous item returns to the bank.
            if (!inventory.TryRemove(item.Id, 1)) return false;
            if (!string.IsNullOrEmpty(old) && !inventory.Add(old, 1))
            {
                inventory.Add(item.Id, 1);
                return false;
            }
            equipped[key] = item.Id;
            Changed?.Invoke(skillId);
            return true;
        }

        public bool Unequip(string skillId, EquipmentSlot slot, Inventory inventory)
        {
            string key = Key(skillId, slot);
            if (!equipped.TryGetValue(key, out var old)) return true;
            if (!inventory.Add(old, 1)) return false;
            equipped.Remove(key);
            Changed?.Invoke(skillId);
            return true;
        }

        public int SkillXpBonusPercent(string skillId, SkillDatabase database) => Sum(skillId, database, i => i.SkillXpBonusPercent);
        public int ActionSpeedBonusPercent(string skillId, SkillDatabase database) => Sum(skillId, database, i => i.ActionSpeedBonusPercent);
        public int YieldBonusPercent(string skillId, SkillDatabase database) => Sum(skillId, database, i => i.YieldBonusPercent);

        private int Sum(string skillId, SkillDatabase database, Func<ItemDefinition, int> value)
        {
            int total = 0;
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var item = database != null ? database.FindItem(GetItemId(skillId, slot)) : null;
                if (item != null && item.Fits(skillId, slot)) total += value(item);
            }
            return total;
        }

        /// <summary>Restores a save entry. Data is validated against the current catalog.</summary>
        public bool Restore(string skillId, EquipmentSlot slot, string itemId, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || !item.Fits(skillId, slot)) return false;
            equipped[Key(skillId, slot)] = itemId;
            return true;
        }
    }
}
