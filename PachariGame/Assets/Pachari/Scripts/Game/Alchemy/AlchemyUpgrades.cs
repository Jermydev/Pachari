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

        // What each step costs, in gold. All prices of this page stand here and nowhere else.
        private static readonly long[] CauldronGold = { 20_000, 150_000, 900_000, 5_000_000 };
        private static readonly long[] SizeGold = { 5_000, 25_000, 160_000, 650_000, 2_500_000, 7_000_000 };
        private static readonly long[] FireGold = { 12_000, 60_000, 220_000, 850_000, 3_500_000, 9_000_000 };
        private const long DearFrom = 1_500_000;

        private static readonly (int level, string item, int count, string name)[] MoreCauldrons =
        {
            (15, "copper_bar", 60, "Second Cauldron"), (35, "silver_bar", 60, "Third Cauldron"),
            (55, "obsidian_bar", 80, "Fourth Cauldron"), (75, "cobalt_bar", 120, "Fifth Cauldron"),
        };
        private static readonly (int level, string item, int count, int potions)[] Bigger =
        {
            (1, null, 0, 30), (20, "iron_bar", 30, 40), (40, "silver_bar", 50, 50),
            (57, "bloodstone_bar", 60, 70), (72, "cobalt_bar", 80, 90), (90, "aetherite_bar", 100, 100),
        };
        private static readonly (int level, int coal, int percent, int byHand)[] Fire =
            { (10, 40, 6, 2), (28, 150, 7, 2), (45, 300, 8, 2), (62, 500, 9, 2), (78, 800, 10, 3), (93, 1_200, 10, 3) };

        internal static IEnumerable<ToolUpgrade> Steps(SkillDefinition skill)
        {
            ToolUpgrade Step(string key, int rank, string name, int level, long gold, string item, int count, params (UpgradeKind, int)[] does) =>
                new(key + rank, skill.Id, skill.DisplayName, rank, name, level, gold, item == null ? null : new[] { new ToolUpgradeCost(item, count) }, does) { IsDear = gold >= DearFrom };
            for (int i = 0; i < MoreCauldrons.Length; i++)
                yield return Step(CauldronKey, i + 1, MoreCauldrons[i].name, MoreCauldrons[i].level, CauldronGold[i], MoreCauldrons[i].item, MoreCauldrons[i].count, (UpgradeKind.Cauldrons, 1));
            for (int i = 0; i < Bigger.Length; i++)
                yield return Step(SizeKey, i + 1, $"Bigger Cauldrons {ToolUpgrade.Roman(i + 1)}", Bigger[i].level, SizeGold[i], Bigger[i].item, Bigger[i].count, (UpgradeKind.CauldronSize, Bigger[i].potions));
            for (int i = 0; i < Fire.Length; i++)
                yield return Step(FireKey, i + 1, $"Better Fire {ToolUpgrade.Roman(i + 1)}", Fire[i].level, FireGold[i], "coal", Fire[i].coal, (UpgradeKind.CauldronSpeed, Fire[i].percent), (UpgradeKind.Speed, Fire[i].byHand));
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
            var next = FireGold.Select((gold, i) => (id: FireKey + (i + 1), gold)).Concat(SizeGold.Select((gold, i) => (id: SizeKey + (i + 1), gold)))
                .Concat(CauldronGold.Select((gold, i) => (id: CauldronKey + (i + 1), gold))).Where(s => !ids.Contains(s.id)).Take(old.Count).ToList();
            ids.AddRange(next.Select(s => s.id));
            return (ids, next.Count, Math.Max(0, worth - next.Sum(s => s.gold)));
        }
    }
}
