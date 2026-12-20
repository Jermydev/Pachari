using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// Bank space: everybody starts with 120 slots, and each gathering and crafting skill (not farming) sells four steps of
    /// 20 more in the shop, at level 20, 40, 60 and 80. All of them together make 1,000. The steps are ordinary shop upgrades.
    /// </summary>
    public static class BankSpace
    {
        public const int StartSlots = Inventory.DefaultCapacity;
        public const int SlotsPerStep = 20;
        /// <summary>From this share of used slots on, the game points at more space.</summary>
        public const double NearlyFull = .85;

        private static readonly string[] Skills =
        {
            "woodcutting", "mining", "fishing", "herbalism", "hunting",
            "smithing", "woodworking", "cooking", "alchemy", "leatherworking", "weaving",
        };
        private static readonly (int level, long gold)[] Steps = { (20, 5_000), (40, 25_000), (60, 100_000), (80, 500_000) };

        public static int StepCount => Steps.Length;
        public static int MostSlots => StartSlots + Skills.Length * Steps.Length * SlotsPerStep;
        public static bool Sells(string skillId) => Array.IndexOf(Skills, skillId) >= 0;

        /// <summary>The four steps of one skill, lowest first; empty for farming and the combat skills.</summary>
        internal static IEnumerable<ToolUpgrade> StepsOf(SkillDefinition skill)
        {
            if (skill == null || !Sells(skill.Id)) yield break;
            for (int i = 0; i < Steps.Length; i++)
                yield return new ToolUpgrade($"up.{skill.Id}.bank.{i + 1}", skill.Id, skill.DisplayName, i + 1, $"Bank Space {ToolUpgrade.Roman(i + 1)}",
                    Steps[i].level, Steps[i].gold, null, (UpgradeKind.BankSlots, SlotsPerStep));
        }

        public static bool IsNearlyFull(Inventory bank) => bank.UsedSlots >= bank.Capacity * NearlyFull;

        /// <summary>The cheapest step that can be bought right now, or null.</summary>
        public static ToolUpgrade CheapestFor(GameSession session, SkillDatabase database) =>
            ToolUpgrades.All(database).Where(u => u.IsBankSpace && GoldUses.CanBuy(session, u)).OrderBy(u => u.GoldCost).FirstOrDefault();

        // ---- Older saves ----

        // Slots used to be sold one by one for gold (up to 140, from 500 to 4 million each), and a Bank Clerk made them cheaper.
        private const int OldMostExtra = 140;
        private static readonly (string id, long gold)[] OldClerk = { ("up.all.bank.1", 2_000), ("up.all.bank.2", 200_000), ("up.all.bank.3", 5_000_000) };

        private static long OldPriceOfSlot(int extraOwned)
        {
            double price = 500 * Math.Pow(4_000_000 / 500.0, extraOwned / (double)(OldMostExtra - 1));
            double step = Math.Pow(10, Math.Max(1, Math.Floor(Math.Log10(price) + 1e-9) - 2));
            return (long)(Math.Round(price / step) * step);
        }

        /// <summary>
        /// What an older save paid for the old slots and the Bank Clerk, at the full price. The next save knows neither any
        /// more, so this is above zero only the first time.
        /// </summary>
        public static long OldGoldSpent(int oldSlots, IReadOnlyCollection<string> upgradeIds)
        {
            long gold = 0;
            for (int i = 0; i < Math.Clamp(oldSlots, 0, OldMostExtra); i++) gold += OldPriceOfSlot(i);
            foreach (var (id, paid) in OldClerk) if (upgradeIds != null && upgradeIds.Contains(id)) gold += paid;
            return gold;
        }
    }
}
