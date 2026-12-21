using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Finds gear for a gathering or crafting skill that lies in the bank and is better than what is worn. The whole outfit is
    /// weighed, with its sets, so a piece that would break a set worth more is not called better, and one that completes a
    /// set is. It is only advice: every piece can always be picked in the equipment window.
    /// </summary>
    public static class SkillGear
    {
        public static readonly EquipmentSlot[] Slots =
            { EquipmentSlot.Tool, EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Accessory, EquipmentSlot.Tackle };

        // A change has to be worth this much, so equal pieces never trade places.
        private const double Margin = .0005;

        /// <summary>What one point of an effect is worth beside 1% more XP. Rough, only to compare pieces of one skill.</summary>
        public static double Weight(GearPerk perk) => perk switch
        {
            GearPerk.Xp or GearPerk.Speed or GearPerk.Yield or GearPerk.Double or GearPerk.Save or GearPerk.Insight => 1,
            GearPerk.Again => 2,          // the thing and the XP
            GearPerk.Better => .8,
            GearPerk.Gold => .4,
            GearPerk.Spare => .3,
            GearPerk.Gems => .2,          // in tenths of a percent, and a gem is worth a lot
            GearPerk.BaitSave or GearPerk.LuckyFinds or GearPerk.Treasure => .15,
            GearPerk.RareTwice or GearPerk.LessJunk or GearPerk.BigFish or GearPerk.Meals => .1,
            GearPerk.Seeds or GearPerk.Companion => .05,
            _ => 0,
        };

        /// <summary>The worth of one piece on its own. A higher level only decides between equal pieces.</summary>
        public static double Worth(ItemDefinition item)
        {
            if (item == null) return 0;
            double worth = item.RequiredSkillLevel * .001;
            foreach (var part in GearPerks.Of(item)) worth += part.amount * Weight(part.perk);
            return worth;
        }

        private static double SetWorth(IReadOnlyList<ItemDefinition> worn)
        {
            double worth = 0;
            for (int i = 0; i < worn.Count; i++)
            {
                if (SkillSets.Of(worn[i]) is not { } set) continue;
                int pieces = 0;
                bool counted = false;
                for (int k = 0; k < worn.Count; k++)
                    if (worn[k]?.GearSetId == set.Id) { pieces++; if (k < i) counted = true; }
                if (counted) continue;
                foreach (var (need, bonus) in set.Steps)
                    if (pieces >= need) foreach (var part in bonus) worth += part.amount * Weight(part.perk);
            }
            return worth;
        }

        /// <summary>How much better or worse the outfit gets with this piece in that slot, sets included.</summary>
        public static double Change(GameSession session, SkillDatabase database, string skillId, EquipmentSlot slot, ItemDefinition piece)
        {
            var worn = Slots.Select(s => database.FindItem(session.Equipment.GetItemId(skillId, s))).ToArray();
            return Change(worn, SetWorth(worn), Array.IndexOf(Slots, slot), piece);
        }

        /// <summary>This piece instead of the worn one makes the outfit better, and closes no work the worn one can do.</summary>
        public static bool IsBetter(GameSession session, SkillDatabase database, string skillId, ItemDefinition piece, ItemDefinition worn) =>
            piece.ToolTier >= worn.ToolTier && piece.GearRarity >= worn.GearRarity && Change(session, database, skillId, piece.EquipmentSlot, piece) > Margin;

        private static double Change(ItemDefinition[] worn, double setsNow, int at, ItemDefinition piece)
        {
            if (at < 0) return 0;
            var old = worn[at];
            worn[at] = piece;
            double sets = SetWorth(worn);
            worn[at] = old;
            return Worth(piece) - Worth(old) + sets - setsNow;
        }

        // The gear for this skill that lies in the bank and can be worn at its level.
        private static List<ItemDefinition> Mine(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            int level = session.Skills.GetLevel(skill.Id);
            List<ItemDefinition> mine = null;
            foreach (string id in session.Inventory.Slots)
                if (database.FindItem(id) is { IsEquipment: true } item && item.EquipmentSkillId == skill.Id && item.RequiredSkillLevel <= level && !item.IsBait && session.Inventory.Count(id) > 0)
                    (mine ??= new List<ItemDefinition>()).Add(item);
            return mine;
        }

        private static ItemDefinition[] Worn(GameSession session, SkillDatabase database, SkillDefinition skill) =>
            Slots.Select(s => database.FindItem(session.Equipment.GetItemId(skill.Id, s))).ToArray();

        /// <summary>The outfit after putting on one better piece after the other until none is left, by slot. Nothing is changed yet.</summary>
        public static ItemDefinition[] BestOutfit(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var worn = Worn(session, database, skill);
            if (skill.Group == SkillGroup.Combat || Mine(session, database, skill) is not { } mine) return worn;
            var used = new Dictionary<ItemDefinition, int>();
            for (int changes = 0; changes < Slots.Length * 3; changes++)
            {
                var better = BetterThan(worn, mine, skill);
                if (better.Count == 0) break;
                var (slot, item) = better[0];
                worn[Array.IndexOf(Slots, slot)] = item;
                used[item] = used.GetValueOrDefault(item) + 1;
                if (used[item] >= session.Inventory.Count(item.Id)) mine.Remove(item); // the same ring can lie there twice
            }
            return worn;
        }

        public static List<(EquipmentSlot slot, ItemDefinition item)> Better(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            if (session == null || database == null || skill == null || skill.Group == SkillGroup.Combat || Mine(session, database, skill) is not { } mine)
                return new List<(EquipmentSlot, ItemDefinition)>();
            return BetterThan(Worn(session, database, skill), mine, skill);
        }

        private static List<(EquipmentSlot slot, ItemDefinition item)> BetterThan(ItemDefinition[] worn, List<ItemDefinition> mine, SkillDefinition skill)
        {
            var found = new List<(EquipmentSlot, ItemDefinition)>();
            double sets = SetWorth(worn);
            for (int i = 0; i < Slots.Length; i++)
            {
                ItemDefinition best = null;
                double most = Margin;
                foreach (var item in mine)
                {
                    if (!item.Fits(skill.Id, Slots[i])) continue;
                    // A tool that closes work the worn one can do is never better, and a special piece never makes way for a plainer one.
                    if (worn[i] != null && (item.ToolTier < worn[i].ToolTier || item.GearRarity < worn[i].GearRarity)) continue;
                    double gain = Change(worn, sets, i, item);
                    if (gain > most) { most = gain; best = item; }
                }
                if (best != null) found.Add((Slots[i], best));
            }
            return found;
        }
    }
}
