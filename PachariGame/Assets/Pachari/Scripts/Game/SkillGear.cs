using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Finds gear for a gathering or crafting skill that lies in the bank and is better than what is worn.</summary>
    public static class SkillGear
    {
        public static readonly EquipmentSlot[] Slots =
            { EquipmentSlot.Tool, EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Accessory };

        /// <summary>A rough worth, only to compare two pieces for the same place: percent of XP, time and yield added up.</summary>
        public static double Worth(ItemDefinition item) =>
            item == null ? 0 : item.SkillXpBonusPercent + item.ActionSpeedBonusPercent + item.YieldBonusPercent + item.RequiredSkillLevel * .001;

        public static List<(EquipmentSlot slot, ItemDefinition item)> Better(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var found = new List<(EquipmentSlot, ItemDefinition)>();
            if (session == null || database == null || skill == null || skill.Group == SkillGroup.Combat) return found;
            int level = session.Skills.GetLevel(skill.Id);
            foreach (var slot in Slots)
            {
                var worn = database.FindItem(session.Equipment.GetItemId(skill.Id, slot));
                var best = session.Inventory.Slots.Where(id => session.Inventory.Count(id) > 0).Select(database.FindItem)
                    .Where(i => i != null && i.IsEquipment && i.RequiredSkillLevel <= level && i.Fits(skill.Id, slot)).OrderByDescending(Worth).FirstOrDefault();
                if (best != null && Worth(best) > Worth(worn)) found.Add((slot, best));
            }
            return found;
        }
    }
}
