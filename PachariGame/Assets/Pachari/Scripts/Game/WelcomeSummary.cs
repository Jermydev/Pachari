using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The short version of a time away: the best finds, the levels and the gold. The long lists stay in the OfflineReport.</summary>
    public sealed class WelcomeSummary
    {
        /// <summary>How many finds are shown on top. Rare and legendary ones are always all shown.</summary>
        public const int FindsShown = 4;

        public readonly struct Find
        {
            public readonly ItemDefinition Item; public readonly long Count; public readonly bool Golden;
            public Find(ItemDefinition item, long count, bool golden) { Item = item; Count = count; Golden = golden; }
        }

        public readonly struct Gain
        {
            public readonly string SkillId; public readonly long Xp; public readonly int From, To;
            public Gain(string skillId, long xp, int from, int to) { SkillId = skillId; Xp = xp; From = from; To = to; }
        }

        public readonly List<Find> Finds = new();
        public readonly List<Gain> Gains = new();
        public long Gold;
        /// <summary>What the work that ran was for. It comes first, also when rarer things turned up beside it.</summary>
        public ItemDefinition Product;

        public bool HasGold => Finds.Any(f => f.Golden);

        /// <summary>3 for legendary, 2 for rare, 1 for uncommon, 0 for the rest.</summary>
        private const int Rare = 2;
        public static int RankOf(ItemDefinition item) => item == null ? 0 : item.Rarity switch { "Legendary" => 3, "Rare" => Rare, "Uncommon" => 1, _ => 0 };

        public static WelcomeSummary For(OfflineReport report, PlayerSkills skills, Func<string, ItemDefinition> findItem)
        {
            var summary = new WelcomeSummary();
            if (report == null) return summary;

            var found = new Dictionary<ItemDefinition, long>();
            void Add(ItemDefinition item, long count)
            {
                if (item == null || count <= 0) return;
                found[item] = (found.TryGetValue(item, out long had) ? had : 0) + count;
            }
            foreach (var (item, count) in report.Produced) Add(item, count);
            if (report.Fight != null) foreach (var (item, count) in report.Fight.Loot) Add(item, count);
            foreach (var (id, count) in report.Harvests) Add(findItem(id), count);
            summary.Product = ProductOf(report);
            // What the work was for, then rare finds, then what is worth most all together.
            var best = found.OrderByDescending(f => f.Key == summary.Product).ThenByDescending(f => RankOf(f.Key)).ThenByDescending(f => f.Key.BaseValue * (double)f.Value).ThenBy(f => f.Key.Id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < best.Count && (i < FindsShown || RankOf(best[i].Key) >= Rare); i++)
                summary.Finds.Add(new Find(best[i].Key, best[i].Value, RankOf(best[i].Key) >= Rare));

            void Learn(string skillId, long xp)
            {
                if (skillId == null || xp <= 0 || skills == null) return;
                long now = skills.GetXp(skillId);
                summary.Gains.Add(new Gain(skillId, xp, XpTable.LevelForXp(Math.Max(0, now - xp)), XpTable.LevelForXp(now)));
            }
            if (report.Action != null)
            {
                Learn(report.Action.Skill.Id, report.XpGained);
                if (report.Action.SecondaryXpSkill != null) Learn(report.Action.SecondaryXpSkill.Id, report.SecondaryXpGained);
            }
            if (report.Fight != null) { Learn(report.Fight.Style, report.Fight.StyleXp); Learn("defence", report.Fight.DefenceXp); }
            Learn("farming", report.FarmingXpGained);

            summary.Gold = (report.Fight?.Gold ?? 0) + report.WorkGold + report.HarvestGold + report.AutoSoldGold + report.BountyGoldPaid;
            return summary;
        }

        /// <summary>The item the work makes; for fishing, the catch there was most of. Null when nothing of it is in the bank.</summary>
        private static ItemDefinition ProductOf(OfflineReport report)
        {
            if (report.Action == null || report.Produced.Count == 0) return null;
            if (report.Action.CatchesFromTool) return report.Produced.OrderByDescending(p => p.quantity).First().item;
            return report.Produced.Any(p => p.item == report.Action.Item) ? report.Action.Item : null;
        }
    }
}
