using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// The gathering and crafting gear in the bank that nobody needs any more. Kept are: the best pieces for every skill and
    /// slot, now and for later levels; one of every rod; the pieces of a set that can be worn together; what is locked or in a
    /// saved gear set; every legendary; one of each piece for a journal set that is not complete; and what a recipe or a quest takes.
    /// </summary>
    public static class SpareGear
    {
        /// <summary>Some pieces of one kind that can go, and what they pay.</summary>
        public sealed class Stack
        {
            public ItemDefinition Item { get; internal set; }
            public long Count { get; internal set; }
            public long Gold { get; internal set; }
        }

        /// <summary>What can be sold, the dearest first.</summary>
        public static List<Stack> Find(GameSession session, SkillDatabase database)
        {
            var spare = new List<Stack>();
            if (session == null || database == null) return spare;
            var one = KeepOne(session, database);
            foreach (string id in session.Inventory.Slots)
            {
                if (!IsWorkGear(database, database.FindItem(id), out var item) || IsKeptWhole(session, database, item)) continue;
                // One that is worn is the one to keep: then all in the bank are spare.
                long count = session.Inventory.Count(id) - (one.Contains(id) && !session.Equipment.Wears(id) ? 1 : 0);
                if (count > 0) spare.Add(new Stack { Item = item, Count = count, Gold = session.SellPrice(count, item.BaseValue) });
            }
            return spare.OrderByDescending(s => s.Gold).ThenBy(s => s.Item.Id, System.StringComparer.Ordinal).ToList();
        }

        /// <summary>Sells these, as far as they are still spare. The dearest go last, so they stay longest in "Sold lately".</summary>
        public static (long pieces, long gold) Sell(GameSession session, SkillDatabase database, IEnumerable<Stack> chosen)
        {
            long pieces = 0, gold = 0;
            var now = Find(session, database).ToDictionary(s => s.Item.Id);
            foreach (var stack in chosen.OrderBy(s => s.Gold))
            {
                if (!now.TryGetValue(stack.Item.Id, out var left)) continue;
                long count = System.Math.Min(stack.Count, left.Count), price = session.SellPrice(count, stack.Item.BaseValue);
                if (!session.SellItem(stack.Item.Id, count, database)) continue;
                pieces += count;
                gold += price;
            }
            return (pieces, gold);
        }

        private static bool IsWorkGear(SkillDatabase database, ItemDefinition found, out ItemDefinition item)
        {
            item = found;
            return item is { IsEquipment: true, IsBait: false, IsForAnySkill: false } && item.BaseValue > 0
                && database.Get(item.EquipmentSkillId) is { } skill && skill.Group != SkillGroup.Combat;
        }

        private static bool IsKeptWhole(GameSession session, SkillDatabase database, ItemDefinition item) =>
            item.GearRarity == GearRarity.Legendary || session.Inventory.IsLocked(item.Id) || CampRequests.IsMaterial(item, database) || session.IsQuestTarget(item.Id);

        /// <summary>The kinds of which one has to stay, worn or in the bank.</summary>
        private static HashSet<string> KeepOne(GameSession session, SkillDatabase database)
        {
            var keep = new HashSet<string>();
            foreach (var set in session.GearSets.All) foreach (var piece in set.Pieces) keep.Add(piece.itemId ?? "");
            foreach (var set in session.ItemSets.All)
                if (set.Kind == SetKind.Items && !session.ItemSets.IsFinished(set.Id)) foreach (string piece in set.Pieces) keep.Add(piece);

            var mine = session.Inventory.Slots.Concat(session.Equipment.All.Select(e => e.itemId)).Distinct().Select(database.FindItem)
                .Where(i => IsWorkGear(database, i, out _)).GroupBy(i => i.EquipmentSkillId);
            foreach (var gear in mine)
            {
                int level = session.Skills.GetLevel(gear.Key);
                foreach (var slot in gear.GroupBy(i => i.EquipmentSlot)) KeepBest(slot, level, keep);
                foreach (var rod in gear.Where(i => i.IsFishingRod)) keep.Add(rod.Id); // each brings up other fish
                foreach (var set in gear.Where(i => SkillSets.Of(i) != null).GroupBy(i => i.GearSetId).Where(s => s.Count() >= SkillSet.FirstStep))
                    foreach (var piece in set) keep.Add(piece.Id);
            }
            return keep;
        }

        private static void KeepBest(IEnumerable<ItemDefinition> slot, int level, HashSet<string> keep)
        {
            var usable = slot.Where(i => i.RequiredSkillLevel <= level).ToList();
            double best = 0;
            if (usable.Count > 0)
            {
                var strongest = usable.OrderByDescending(SkillGear.Worth).First();
                best = SkillGear.Worth(strongest);
                keep.Add(strongest.Id);
                // The game never swaps a special piece or a finer tool for a plainer one, so those count as best, too.
                keep.Add(usable.OrderByDescending(i => i.GearRarity).ThenByDescending(SkillGear.Worth).First().Id);
                keep.Add(usable.OrderByDescending(i => i.ToolTier).ThenByDescending(SkillGear.Worth).First().Id);
            }
            // For later: every piece that will be the best one when its level comes.
            foreach (var later in slot.Where(i => i.RequiredSkillLevel > level).OrderBy(i => i.RequiredSkillLevel).ThenByDescending(SkillGear.Worth))
            {
                if (SkillGear.Worth(later) <= best) continue;
                best = SkillGear.Worth(later);
                keep.Add(later.Id);
            }
        }
    }
}
