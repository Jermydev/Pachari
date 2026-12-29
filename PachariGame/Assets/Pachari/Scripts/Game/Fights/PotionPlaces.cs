using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Where a health potion comes from, for the cards that say a stronger one, or more of one, is needed.</summary>
    internal static class PotionPlaces
    {
        /// <summary>The Alchemy level that brews this health potion; 0 for everything else.</summary>
        public static int BrewLevel(SkillDatabase database, ItemDefinition potion) =>
            database != null && potion != null && potion.Id.EndsWith("_health_potion") && QuestGoods.MakerOf(database, potion.Id) is { } maker && maker.skill.Id == "alchemy" ? maker.level : 0;

        /// <summary>"brew them at Alchemy 88, or trade marks with Garrick". Empty when there is no such way.</summary>
        public static string Ways(GameSession session, SkillDatabase database, ItemDefinition potion)
        {
            if (potion == null || database == null) return "";
            var ways = new List<string>();
            if (QuestGoods.MakerOf(database, potion.Id) is { } maker) ways.Add($"brew them at {maker.skill.DisplayName} {maker.level}");
            if (IsSold(session, database, potion)) ways.Add("buy them in the shop");
            if (IsAtGarricks(session, potion)) ways.Add($"trade marks with {Contracts.HunterName.Split(' ').First()}");
            return ways.Count < 2 ? string.Concat(ways) : $"{string.Join(", ", ways.Take(ways.Count - 1))}, or {ways[^1]}";
        }

        /// <summary>The player can brew this health potion now, or somebody sells it to them.</summary>
        public static bool IsInReach(GameSession session, SkillDatabase database, ItemDefinition potion) =>
            session.Skills.GetLevel("alchemy") >= BrewLevel(database, potion) || IsSold(session, database, potion) || IsAtGarricks(session, potion);

        private static bool IsSold(GameSession session, SkillDatabase database, ItemDefinition potion) => ShopCatalog.PotionPrice(database, potion) != null && session.WhyNotSold(potion).Length == 0;
        private static bool IsAtGarricks(GameSession session, ItemDefinition potion) => session.Contracts is { IsOpen: true } contracts && contracts.Potion == potion;
    }
}
