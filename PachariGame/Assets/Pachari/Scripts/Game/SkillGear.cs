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
            GearPerk.Seeds => .05,
            _ => 0,
        };

        /// <summary>The worth of one piece on its own. A higher level only decides between equal pieces.</summary>
        public static double Worth(ItemDefinition item)
        {
            if (item == null) return 0;
            // The same as adding up GearPerks.Of, which makes garbage: this runs thousands of times a minute.
            double worth = item.RequiredSkillLevel * .001;
            worth += Math.Max(0, item.SkillXpBonusPercent) * Weight(GearPerk.Xp) + Math.Max(0, item.ActionSpeedBonusPercent) * Weight(GearPerk.Speed) + Math.Max(0, GearPerks.YieldShown(item)) * Weight(GearPerk.Yield);
            var perks = item.GearPerks;
            for (int i = 0; i < perks.Count; i++) worth += perks[i].amount * Weight(perks[i].perk);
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
                    // A set of finds never speeds up the work, so it takes no piece off that does.
                    if (pieces >= need) foreach (var part in bonus) worth += part.amount * Weight(part.perk) * (set.IsOfFinds ? .3 : 1);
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

        /// <summary>
        /// The best outfit there is from the bank and what is worn, by slot, with a set also where it pays only with its last piece. Every
        /// choice is weighed, so it stays the same while it is put on: one piece after the other leads there and never turns around.
        /// Nothing is changed yet.
        /// </summary>
        public static ItemDefinition[] BestOutfit(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var worn = Worn(session, database, skill);
            if (skill.Group == SkillGroup.Combat || Mine(session, database, skill) is not { } mine) return worn;
            var choices = Choices(worn, mine, skill);
            var outfit = new ItemDefinition[Slots.Length];
            var best = worn;
            double most = worn.Sum(Worth) + SetWorth(worn);
            Fill(0, 0);
            return best;

            void Fill(int slot, double pieces)
            {
                if (slot < Slots.Length)
                {
                    foreach (var piece in choices[slot])
                    {
                        outfit[slot] = piece;
                        Fill(slot + 1, pieces + Worth(piece));
                    }
                    return;
                }
                double worth = pieces + SetWorth(outfit);
                if (worth > most + Margin) (most, best) = (worth, (ItemDefinition[])outfit.Clone());
            }
        }

        // What can be part of the best outfit, by slot: the best piece, and the best one of every set that has enough pieces in reach.
        // What is worn comes first, so equal pieces never trade places.
        private static List<ItemDefinition>[] Choices(ItemDefinition[] worn, List<ItemDefinition> mine, SkillDefinition skill)
        {
            mine.Sort((one, other) => string.CompareOrdinal(one.Id, other.Id));
            var fits = new List<ItemDefinition>[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                fits[i] = new List<ItemDefinition>();
                if (worn[i] != null) fits[i].Add(worn[i]);
                foreach (var item in mine) if (item.Fits(skill.Id, Slots[i]) && MayReplace(worn[i], item)) fits[i].Add(item);
            }
            var sets = SkillSets.All.Where(s => s.SkillId == skill.Id && fits.Count(f => f.Exists(p => p.GearSetId == s.Id)) >= SkillSet.FirstStep).ToList();
            var choices = new List<ItemDefinition>[Slots.Length];
            for (int i = 0; i < Slots.Length; i++)
            {
                choices[i] = new List<ItemDefinition> { Best(fits[i]) };
                foreach (var set in sets)
                    if (Best(fits[i], set.Id) is { } piece && !choices[i].Contains(piece)) choices[i].Insert(piece == worn[i] ? 0 : choices[i].Count, piece);
            }
            return choices;
        }

        // The piece that is worth the most, of all or of one set; the first of equal ones. Null when there is none.
        private static ItemDefinition Best(List<ItemDefinition> pieces, string setId = null)
        {
            ItemDefinition best = null;
            foreach (var piece in pieces)
                if ((setId == null || piece.GearSetId == setId) && (best == null || Worth(piece) > Worth(best) + Margin)) best = piece;
            return best;
        }

        // A tool that closes work the worn one can do is never better, and a special piece never makes way for a plainer one.
        private static bool MayReplace(ItemDefinition worn, ItemDefinition piece) =>
            worn == null || piece.ToolTier >= worn.ToolTier && piece.GearRarity >= worn.GearRarity;

        /// <summary>What to put on now, by slot. The pieces of a whole set come together, also where one alone is no gain.</summary>
        public static List<(EquipmentSlot slot, ItemDefinition item)> Better(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var found = new List<(EquipmentSlot, ItemDefinition)>();
            if (session == null || database == null || skill == null) return found;
            var (worn, best) = (Worn(session, database, skill), BestOutfit(session, database, skill));
            for (int i = 0; i < Slots.Length; i++) if (best[i] != null && best[i] != worn[i]) found.Add((Slots[i], best[i]));
            return found;
        }
    }
}
