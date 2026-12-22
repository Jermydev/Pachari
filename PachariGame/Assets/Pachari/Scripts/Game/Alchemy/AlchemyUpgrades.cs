using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What the shop sells for Alchemy in place of tools: the second to the fifth cauldron, bigger ones and a better fire, each
    /// strictly one step after the other. They count for every cauldron.
    /// </summary>
    public static class AlchemyUpgrades
    {
        private const string CauldronKey = "up.alchemy.cauldron.", SizeKey = "up.alchemy.size.", FireKey = "up.alchemy.fire.";

        private static readonly (int level, long gold, string item, int count, string name)[] MoreCauldrons =
        {
            (15, 8_000, "iron_bar", 40, "Second Cauldron"), (35, 90_000, "silver_bar", 60, "Third Cauldron"),
            (55, 600_000, "obsidian_bar", 80, "Fourth Cauldron"), (75, 3_000_000, "cobalt_bar", 120, "Fifth Cauldron"),
        };
        private static readonly (int level, long gold, string item, int count, int potions)[] Bigger =
        {
            (1, 150, "glass", 5, 30), (20, 12_000, "iron_bar", 30, 40), (40, 100_000, "silver_bar", 50, 50),
            (57, 500_000, "bloodstone_bar", 60, 70), (72, 1_600_000, "cobalt_bar", 80, 90), (90, 4_000_000, "aetherite_bar", 100, 100),
        };
        private static readonly (int level, long gold, int coal, int percent, int byHand)[] Fire =
        {
            (8, 1_500, 40, 6, 2), (28, 35_000, 150, 7, 2), (45, 160_000, 300, 8, 2),
            (62, 700_000, 500, 9, 2), (78, 2_200_000, 800, 10, 3), (93, 5_000_000, 1_200, 10, 3),
        };
        private const long DearFrom = 1_500_000;

        internal static IEnumerable<ToolUpgrade> Steps(SkillDefinition skill)
        {
            ToolUpgrade Step(string key, int rank, string name, int level, long gold, string item, int count, params (UpgradeKind, int)[] does) =>
                new(key + rank, skill.Id, skill.DisplayName, rank, name, level, gold, new[] { new ToolUpgradeCost(item, count) }, does) { IsDear = gold >= DearFrom };
            for (int i = 0; i < MoreCauldrons.Length; i++)
                yield return Step(CauldronKey, i + 1, MoreCauldrons[i].name, MoreCauldrons[i].level, MoreCauldrons[i].gold, MoreCauldrons[i].item, MoreCauldrons[i].count, (UpgradeKind.Cauldrons, 1));
            for (int i = 0; i < Bigger.Length; i++)
                yield return Step(SizeKey, i + 1, $"Bigger Cauldrons {ToolUpgrade.Roman(i + 1)}", Bigger[i].level, Bigger[i].gold, Bigger[i].item, Bigger[i].count, (UpgradeKind.CauldronSize, Bigger[i].potions));
            for (int i = 0; i < Fire.Length; i++)
                yield return Step(FireKey, i + 1, $"Better Fire {ToolUpgrade.Roman(i + 1)}", Fire[i].level, Fire[i].gold, "coal", Fire[i].coal, (UpgradeKind.CauldronSpeed, Fire[i].percent), (UpgradeKind.Speed, Fire[i].byHand));
        }

        // ---- The steps of older saves ----

        // Alchemy's tools and its three old lines, with what each step cost. They are gone from the shop.
        private static readonly Dictionary<string, long> Old = new(StringComparer.Ordinal)
        {
            ["tools.alchemy.1"] = 36_000, ["tools.alchemy.2"] = 240_000, ["tools.alchemy.3"] = 720_000, ["tools.alchemy.4"] = 2_000_000,
            ["up.alchemy.speed.1"] = 170, ["up.alchemy.speed.2"] = 10_000, ["up.alchemy.speed.3"] = 3_200_000, ["up.alchemy.speed.4"] = 4_800_000,
            ["up.alchemy.double.1"] = 1_000, ["up.alchemy.double.2"] = 66_000, ["up.alchemy.double.3"] = 800_000, ["up.alchemy.double.4"] = 1_600_000, ["up.alchemy.double.5"] = 2_800_000,
            ["up.alchemy.third.1"] = 2_800, ["up.alchemy.third.2"] = 260_000, ["up.alchemy.third.3"] = 1_600_000, ["up.alchemy.third.4"] = 8_000_000,
        };

        internal static bool IsOld(string id) => id != null && Old.ContainsKey(id);

        /// <summary>
        /// Puts a new step in the place of every old one: the fire first, then the size, then more cauldrons. Whatever the old ones
        /// had cost more than the new ones is paid back, so nobody loses anything. Null when there was no old one.
        /// </summary>
        internal static (List<string> ids, int given, long gold)? Exchange(IEnumerable<string> owned)
        {
            var had = (owned ?? Enumerable.Empty<string>()).Where(id => id != null).Distinct().ToList();
            var old = had.Where(IsOld).ToList();
            if (old.Count == 0) return null;
            var ids = had.Where(id => !IsOld(id)).ToList();
            long worth = old.Sum(id => Old[id]);
            var next = Fire.Select((s, i) => (id: FireKey + (i + 1), s.gold)).Concat(Bigger.Select((s, i) => (id: SizeKey + (i + 1), s.gold)))
                .Concat(MoreCauldrons.Select((s, i) => (id: CauldronKey + (i + 1), s.gold))).Where(s => !ids.Contains(s.id)).Take(old.Count).ToList();
            ids.AddRange(next.Select(s => s.id));
            return (ids, next.Count, Math.Max(0, worth - next.Sum(s => s.gold)));
        }
    }
}
