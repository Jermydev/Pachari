using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What each town building gives, by level (0 to 5). Skill buildings stay near +5 to 6% at the top, since
    /// they stack with gear, tools and mastery. Only buildings that help gathering and crafting are shared with
    /// campmates (see <see cref="TownState.SetShared"/>); everything else is the player's own, and farming and
    /// combat never get a shared bonus.
    /// </summary>
    public static class TownBonuses
    {
        // Two numbers per level (the second is 0 when a building only gives one thing).
        private static readonly Dictionary<string, (int a, int b)[]> Table = new()
        {
            // Meals last this much longer.
            ["inn"] = new[] { (0, 0), (0, 0), (10, 0), (20, 0), (30, 0), (40, 0) },
            // Gold from quests (and bounties).
            ["town_hall"] = new[] { (0, 0), (2, 0), (4, 0), (6, 0), (8, 0), (10, 0) },
            // XP in every gathering and crafting skill except farming.
            ["library"] = new[] { (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0) },
            // Smithing and Mining XP.
            ["blacksmith"] = new[] { (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0) },
            // Skill surges last this much longer.
            ["tavern"] = new[] { (0, 0), (3, 0), (6, 0), (9, 0), (12, 0), (15, 0) },
            // Alchemy and Herbalism XP, and more potions from each brew.
            ["apothecary"] = new[] { (0, 0), (1, 1), (2, 2), (3, 3), (4, 4), (5, 5) },
            // Cooking XP, and potions heal more in a fight.
            ["bakery"] = new[] { (0, 0), (1, 2), (2, 4), (3, 6), (4, 8), (5, 10) },
            // Items sell for more, and the shop charges less.
            ["market"] = new[] { (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0) },
            // Dying costs this many points less of your progress to the next level (25 points normally).
            ["chapel"] = new[] { (0, 0), (2, 0), (4, 0), (6, 0), (8, 0), (10, 0) },
            // Chance of one extra of each item an enemy drops.
            ["watchtower"] = new[] { (0, 0), (2, 0), (4, 0), (6, 0), (8, 0), (10, 0) },
        };

        public const int DeathLossBasePercent = 25;

        private static (int a, int b) At(string id, int level)
        {
            if (id == null || !Table.TryGetValue(id, out var levels)) return (0, 0);
            return levels[System.Math.Max(0, System.Math.Min(TownCatalog.MaxLevel, level))];
        }

        // ---- Bonuses for one player's town ----

        public static int MealLengthPercent(TownState town) => At("inn", Own(town, "inn")).a;
        public static int QuestGoldPercent(TownState town) => At("town_hall", Own(town, "town_hall")).a;
        public static int SurgeLengthPercent(TownState town) => At("tavern", Own(town, "tavern")).a;
        public static int SellPercent(TownState town) => At("market", Own(town, "market")).a;
        public static int ShopDiscountPercent(TownState town) => At("market", Own(town, "market")).a;
        public static int DeathLossPercent(TownState town) => DeathLossBasePercent - At("chapel", Own(town, "chapel")).a;
        public static int HealPercent(TownState town) => At("bakery", Own(town, "bakery")).b;
        public static int LootPercent(TownState town) => At("watchtower", Own(town, "watchtower")).a;

        /// <summary>The town's XP bonus in a skill. Counts the host's town too while in their camp. Never for farming or combat.</summary>
        public static int SkillXpPercent(TownState town, string skillId)
        {
            if (town == null || !CampTraining.IsShared(skillId)) return 0;
            int percent = At("library", town.EffectiveLevel("library")).a;
            if (skillId == "smithing" || skillId == "mining") percent += At("blacksmith", town.EffectiveLevel("blacksmith")).a;
            if (skillId == "alchemy" || skillId == "herbalism") percent += At("apothecary", town.EffectiveLevel("apothecary")).a;
            if (skillId == "cooking") percent += At("bakery", town.EffectiveLevel("bakery")).a;
            return percent;
        }

        /// <summary>True when the host's level of a building that helps this skill is higher than the player's own, so it is the one in use.</summary>
        public static bool SharedHelps(TownState town, string skillId)
        {
            if (town == null || !CampTraining.IsShared(skillId)) return false;
            bool Higher(string id) => town.SharedLevel(id) > town.GetLevel(id);
            if (Higher("library")) return true;
            if (skillId == "smithing" || skillId == "mining") return Higher("blacksmith");
            if (skillId == "alchemy" || skillId == "herbalism") return Higher("apothecary");
            return skillId == "cooking" && Higher("bakery");
        }

        /// <summary>Extra potions from brewing, in percent of a brew.</summary>
        public static int YieldPercent(TownState town, string skillId) =>
            town != null && skillId == "alchemy" ? At("apothecary", town.EffectiveLevel("apothecary")).b : 0;

        private static int Own(TownState town, string id) => town?.GetLevel(id) ?? 0;

        // ---- Texts for the building cards ----

        /// <summary>What the building gives at this level, in plain words, for its card.</summary>
        public static string Describe(string id, int level)
        {
            var (a, b) = At(id, level);
            return id switch
            {
                "inn" => a > 0 ? $"Meals last {a}% longer" : "Meals last their usual time",
                "town_hall" => a > 0 ? $"+{a}% gold from quests" : "No extra gold from quests",
                "library" => a > 0 ? $"+{a}% XP in gathering and crafting skills (not Farming)" : "No extra XP yet",
                "blacksmith" => a > 0 ? $"+{a}% Smithing and Mining XP" : "No extra XP yet",
                "tavern" => a > 0 ? $"Skill surges last {a}% longer" : "Skill surges last their usual time",
                "apothecary" => a > 0 ? $"+{a}% Alchemy and Herbalism XP, +{b}% potions from each brew" : "No extra XP or potions yet",
                "bakery" => a > 0 ? $"+{a}% Cooking XP, potions heal {b}% more" : "No extra XP or healing yet",
                "market" => a > 0 ? $"Items sell for {a}% more and shop goods cost {a}% less" : "Normal prices",
                "chapel" => a > 0 ? $"A fall costs up to {DeathLossBasePercent - a}% of your level progress, not {DeathLossBasePercent}%" : $"A fall costs up to {DeathLossBasePercent}% of your level progress",
                "watchtower" => a > 0 ? $"{a}% chance of an extra drop from each enemy" : "No extra drops yet",
                _ => "",
            };
        }

        /// <summary>Whether campmates get this building's skill bonus from the host while in the camp.</summary>
        public static bool IsShared(string id) => id == "library" || id == "blacksmith" || id == "apothecary" || id == "bakery";
    }
}
