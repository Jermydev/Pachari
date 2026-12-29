using System;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The best spot for a fish: one the player can fish now, with the rod in the hand or in the bank.</summary>
    public static partial class ItemPlaces
    {
        /// <summary>The place for what a recipe asks for. For "any fine fish" the spot where most of the fish are fine ones.</summary>
        public static ItemPlace Find(GameSession session, SkillDatabase database, RecipeIngredient need)
        {
            if (session == null || database == null || need.item == null) return null;
            if (!need.IsAnyFish) return Find(session, database, need.item.Id);
            ItemPlace best = null;
            double bestWorth = double.MinValue;
            foreach (var water in database.Get("fishing").Actions.Where(a => a != null && a.CatchesFromTool))
                ConsiderWater(session, database, water, need.Accepts, (place, worth) =>
                {
                    if (place.Open) worth += 1e6;
                    if (worth > bestWorth) (best, bestWorth) = (place, worth);
                });
            return best;
        }

        /// <summary>
        /// The place for dozens of an item, as a quest wants them. A chest, or a gem among the fish, has one now and then: that is no
        /// way there. Then it is the work that makes it, also before the player has its level.
        /// </summary>
        public static ItemPlace FindMany(GameSession session, SkillDatabase database, string itemId)
        {
            var place = Find(session, database, itemId);
            if (place == null || place.Link.Group != SearchGroup.Dungeons && place.Link.Extra != "fishing") return place;
            if (QuestGoods.MakerOf(database, itemId) is not { } maker || maker.skill.Id == "fishing") return place;
            string skill = maker.skill.DisplayName;
            return new ItemPlace { Text = $"{skill}, level {maker.level}", Link = new SearchEntry { Group = SearchGroup.Skills, Id = maker.skill.Id, Extra = maker.skill.Id, Name = skill } };
        }

        private static void ConsiderWater(GameSession session, SkillDatabase database, SkillAction water, Func<ItemDefinition, bool> wanted, Action<ItemPlace, double> consider)
        {
            if (!water.RodTables.Any(t => t?.catches != null && t.catches.Any(c => c.item != null && wanted(c.item)))) return;
            string skill = water.Skill.DisplayName;
            if (!water.IsUnlocked(session.Skills))
            {
                // What comes up beside the fish, such as a gem, has its own work somewhere else.
                bool fish = water.RodTables.Any(t => t?.catches != null && t.catches.Any(c => c.item != null && c.item.FilletTier > 0 && wanted(c.item)));
                consider(new ItemPlace { Text = $"{skill}, level {water.RequiredLevel}", Link = new SearchEntry { Group = SearchGroup.Skills, Id = water.Skill.Id, Extra = water.Skill.Id, Name = skill } }, (fish ? 5000 : 1000) - water.RequiredLevel);
                return;
            }
            var link = new SearchEntry { Group = SearchGroup.Recipes, Id = water.Id, Extra = water.Skill.Id, Name = water.DisplayName };
            int rod = BestRodTier(session, database, water.Skill.Id);
            double share = rod < water.RequiredToolTier ? 0 : Share(water, rod, wanted);
            if (share > 0) { consider(new ItemPlace { Open = true, Text = $"{water.DisplayName} in {skill}", Link = link }, 4800 + share); return; }
            // The page of the spot helps to the rod it needs. A better rod than the spot's own leaves some small fish alone.
            string with = rod < water.RequiredToolTier && database.ToolForTier(water.Skill.Id, water.RequiredToolTier) is { } needed ? $", with {ItemCatalog.WithArticle(needed.DisplayName)}" : "";
            consider(new ItemPlace { Open = true, Text = $"{water.DisplayName} in {skill}{with}", Link = link }, -water.RequiredLevel);
        }

        // How much of 100 catches is wanted.
        private static double Share(SkillAction water, int rodTier, Func<ItemDefinition, bool> wanted)
        {
            var table = water.CatchTableFor(rodTier);
            double all = table.Sum(c => c.weight);
            return all <= 0 ? 0 : 100 * table.Where(c => c.item != null && wanted(c.item)).Sum(c => c.weight) / all;
        }

        /// <summary>The best rod the player can fish with: the one in the hand, or one that lies in the bank.</summary>
        private static int BestRodTier(GameSession session, SkillDatabase database, string skillId)
        {
            string worn = session.Equipment.GetItemId(skillId, EquipmentSlot.Tool);
            int level = session.Skills.GetLevel(skillId);
            return database.EquipmentFor(skillId).Where(i => i != null && i.IsFishingRod && (i.Id == worn || i.RequiredSkillLevel <= level && session.Inventory.Count(i.Id) > 0))
                .Select(i => i.ToolTier).DefaultIfEmpty(0).Max();
        }
    }
}
