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
            // The same as adding up GearPerks.Of, which makes garbage: this runs thousands of times a minute.
            double worth = item.RequiredSkillLevel * .001;
            worth += Math.Max(0, item.SkillXpBonusPercent) * Weight(GearPerk.Xp) + Math.Max(0, item.ActionSpeedBonusPercent) * Weight(GearPerk.Speed) + Math.Max(0, item.YieldBonusPercent) * Weight(GearPerk.Yield);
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
        /// The best outfit from the bank, by slot: one better piece after the other until none is left, or a whole set where that is
        /// worth more. A set that pays with its last piece is never found one piece at a time. Nothing is changed yet.
        /// </summary>
        public static ItemDefinition[] BestOutfit(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var worn = Worn(session, database, skill);
            if (skill.Group == SkillGroup.Combat || Mine(session, database, skill) is not { } mine) return worn;
            return WithSet(session, worn, mine, skill) ?? OneByOne(session, worn, mine, skill);
        }

        private static double Total(ItemDefinition[] outfit) => outfit.Sum(Worth) + SetWorth(outfit);

        private static ItemDefinition[] OneByOne(GameSession session, ItemDefinition[] from, List<ItemDefinition> bank, SkillDefinition skill)
        {
            var worn = (ItemDefinition[])from.Clone();
            var mine = new List<ItemDefinition>(bank);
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

        // The best outfit around a set that lies in the bank or is partly worn; null when no set beats the best single pieces.
        private static ItemDefinition[] WithSet(GameSession session, ItemDefinition[] worn, List<ItemDefinition> mine, SkillDefinition skill)
        {
            ItemDefinition[] best = null, single = null;
            double most = 0;
            foreach (var pieces in mine.Where(i => SkillSets.Of(i) != null).GroupBy(i => i.GearSetId))
            {
                var outfit = (ItemDefinition[])worn.Clone();
                foreach (var piece in pieces)
                {
                    int at = Array.FindIndex(Slots, s => piece.Fits(skill.Id, s));
                    if (at >= 0 && MayReplace(worn[at], piece)) outfit[at] = piece;
                }
                if (outfit.Count(p => p?.GearSetId == pieces.Key) < SkillSet.FirstStep) continue;
                outfit = OneByOne(session, outfit, mine, skill);
                single ??= OneByOne(session, worn, mine, skill);
                if (best == null) most = Total(single);
                double worth = Total(outfit);
                if (worth > most + Margin) { most = worth; best = outfit; }
            }
            return best;
        }

        // A tool that closes work the worn one can do is never better, and a special piece never makes way for a plainer one.
        private static bool MayReplace(ItemDefinition worn, ItemDefinition piece) =>
            worn == null || piece.ToolTier >= worn.ToolTier && piece.GearRarity >= worn.GearRarity;

        /// <summary>What to put on now, by slot. The pieces of a whole set come together, also where one alone is no gain.</summary>
        public static List<(EquipmentSlot slot, ItemDefinition item)> Better(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            if (session == null || database == null || skill == null || skill.Group == SkillGroup.Combat || Mine(session, database, skill) is not { } mine)
                return new List<(EquipmentSlot, ItemDefinition)>();
            var worn = Worn(session, database, skill);
            if (WithSet(session, worn, mine, skill) is { } outfit)
                return Slots.Select((s, i) => (s, outfit[i], worn[i])).Where(p => p.Item2 != null && p.Item2 != p.Item3).Select(p => (p.s, p.Item2)).ToList();
            return BetterThan(worn, mine, skill);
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
                    if (!MayReplace(worn[i], item)) continue;
                    double gain = Change(worn, sets, i, item);
                    if (gain > most) { most = gain; best = item; }
                }
                if (best != null) found.Add((Slots[i], best));
            }
            return found;
        }
    }
}
