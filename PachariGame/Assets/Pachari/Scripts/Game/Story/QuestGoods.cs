using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Which work brings the goods a quest asks for, and what else that work needs: the goods it is made from, and the rod for a fish.</summary>
    public static class QuestGoods
    {
        private const int DeepestRecipe = 8; // ore, bar, ring: no recipe goes further down than this

        /// <summary>The job or the crop an item comes from. A fish has the simplest rod that brings it up.</summary>
        private readonly struct Work
        {
            public readonly SkillDefinition Skill;
            public readonly int Level, Rod;
            public readonly SkillAction Recipe;
            public Work(SkillDefinition skill, int level, SkillAction recipe = null, int rod = 0) { Skill = skill; Level = level; Recipe = recipe; Rod = rod; }
        }

        private static SkillDatabase known;
        private static Dictionary<string, Work> works;

        /// <summary>The skill an item comes from and the level it needs there: made, gathered, caught, grown or found beside a hunt. Null when no work brings it.</summary>
        public static (SkillDefinition skill, int level)? MakerOf(SkillDatabase database, string itemId) =>
            WorkFor(database, itemId) is { } work ? (work.Skill, work.Level) : null;

        /// <summary>What so many of an item are made from, by its simplest recipe. Empty when nobody makes it.</summary>
        public static List<(ItemDefinition item, long count)> MadeFrom(SkillDatabase database, string itemId, long count)
        {
            if (WorkFor(database, itemId)?.Recipe is not { } recipe) return new List<(ItemDefinition, long)>();
            long rounds = (count + recipe.Quantity - 1) / Math.Max(1, recipe.Quantity);
            return recipe.Ingredients.Where(i => i.item != null).Select(i => (i.item, rounds * i.quantity)).ToList();
        }

        /// <summary>Every skill behind an item and the level it needs there: its own, those of all it is made from and of the rod for a fish.</summary>
        public static Dictionary<string, int> LevelsBehind(SkillDatabase database, string itemId)
        {
            var levels = new Dictionary<string, (int level, string itemId)>();
            Walk(database, itemId, 1, levels, null, (_, _) => false, _ => false, 0);
            return levels.ToDictionary(l => l.Key, l => l.Value.level);
        }

        /// <summary>
        /// What the player still lacks for so many of an item, beside its own level: the levels of what it is made from with the material
        /// that needs each, the highest first, and rods. What lies in the bank or in the shop needs no level any more.
        /// </summary>
        public static (List<(ItemDefinition item, SkillDefinition skill, int level)> levels, List<ItemDefinition> rods) AlsoMissing(GameSession session, SkillDatabase database, string itemId, long count)
        {
            var (levels, rods) = Missing(session, database, itemId, count);
            levels.RemoveAll(l => l.item.Id == itemId);
            return (levels, rods);
        }

        /// <summary>The same for a material of a recipe, with its own level. Nothing for what the shop sells.</summary>
        public static List<(ItemDefinition item, SkillDefinition skill, int level)> MissingFor(GameSession session, SkillDatabase database, RecipeIngredient need)
        {
            long count = need.item == null ? 0 : need.quantity - InBank(session, database, need);
            if (count <= 0 || IsSold(session, database, need)) return new List<(ItemDefinition, SkillDefinition, int)>();
            return Missing(session, database, need.IsAnyFish ? EasiestFish(database, need.fishTier) : need.item.Id, count).levels;
        }

        private static (List<(ItemDefinition item, SkillDefinition skill, int level)> levels, List<ItemDefinition> rods) Missing(GameSession session, SkillDatabase database, string itemId, long count)
        {
            var levels = new Dictionary<string, (int level, string itemId)>();
            var rods = new List<ItemDefinition>();
            if (count <= 0) return (new List<(ItemDefinition, SkillDefinition, int)>(), rods);
            int best = BestRod(session, database);
            Walk(database, itemId, count, levels, rods, (need, wanted) => InBank(session, database, need) >= wanted || IsSold(session, database, need), tier => best >= tier, 0, recipe => recipe != null && session.Skills.KeepsRecipe(recipe.Id));
            return (levels.Where(l => session.Skills.GetLevel(l.Key) < l.Value.level).OrderByDescending(l => l.Value.level)
                .Select(l => (database.FindItem(l.Value.itemId), database.Get(l.Key), l.Value.level)).ToList(), rods);
        }

        private static bool IsSold(GameSession session, SkillDatabase database, RecipeIngredient need) =>
            !need.IsAnyFish && ShopCatalog.FindOffer(need.item.Id, database) is { } offer && session.WhyNotSold(offer.Item).Length == 0;

        // Where any fish of a kind will do, all of them count, but for the locked ones, which stay.
        private static long InBank(GameSession session, SkillDatabase database, RecipeIngredient need) => !need.IsAnyFish ? session.Inventory.Count(need.item.Id)
            : session.Inventory.All.Where(p => need.Accepts(database.FindItem(p.Key)) && !session.Inventory.IsLocked(p.Key)).Sum(p => p.Value);

        // Notes for each skill the highest level and what needs it.
        private static void Walk(SkillDatabase database, string itemId, long count, Dictionary<string, (int level, string itemId)> levels, List<ItemDefinition> rods,
            Func<RecipeIngredient, long, bool> has, Func<int, bool> hasRod, int depth, Func<SkillAction, bool> staysOpen = null)
        {
            if (depth > DeepestRecipe || WorkFor(database, itemId) is not { } work) return;
            if (work.Level > levels.GetValueOrDefault(work.Skill.Id).level && staysOpen?.Invoke(work.Recipe) != true) levels[work.Skill.Id] = (work.Level, itemId);
            void Behind(RecipeIngredient need, long wanted)
            {
                if (need.item != null && !has(need, wanted))
                    Walk(database, need.IsAnyFish ? EasiestFish(database, need.fishTier) : need.item.Id, wanted, levels, rods, has, hasRod, depth + 1, staysOpen);
            }
            if (work.Rod > 0 && !hasRod(work.Rod) && RodFor(database, work.Rod) is { } rod)
            {
                if (rods?.Contains(rod) == false) rods.Add(rod);
                Behind(new RecipeIngredient(rod, 1), 1);
            }
            if (work.Recipe == null) return;
            long rounds = (count + work.Recipe.Quantity - 1) / Math.Max(1, work.Recipe.Quantity);
            foreach (var need in work.Recipe.Ingredients) Behind(need, rounds * need.quantity);
        }

        private static Work? WorkFor(SkillDatabase database, string itemId) => itemId != null && WorksOf(database).TryGetValue(itemId, out var work) ? work : null;

        // Made at the first question, whichever that is.
        private static Dictionary<string, Work> WorksOf(SkillDatabase database)
        {
            if (known != database || works == null) { works = AllWork(database); known = database; }
            return works;
        }

        // The lowest level counts. What a job is for goes before what it brings now and then: rubies are dug, although a net can hold one.
        private static Dictionary<string, Work> AllWork(SkillDatabase database)
        {
            var main = new Dictionary<string, Work>();
            var beside = new Dictionary<string, Work>();
            void Note(Dictionary<string, Work> list, ItemDefinition item, Work work)
            {
                if (item != null && (!list.TryGetValue(item.Id, out var other) || work.Level < other.Level)) list[item.Id] = work;
            }
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    Note(main, action.Item, new Work(skill, action.RequiredLevel, action));
                    foreach (var other in action.Byproducts) Note(beside, other.item, new Work(skill, action.RequiredLevel));
                    foreach (var table in action.RodTables.Where(t => t.catches != null).OrderBy(t => t.rodTier))
                        foreach (var fish in table.catches) Note(beside, fish.item, new Work(skill, action.RequiredLevel, null, table.rodTier));
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) Note(main, crop.ProduceItem, new Work(skill, crop.RequiredLevel));
            }
            foreach (var other in beside) main.TryAdd(other.Key, other.Value);
            return main;
        }

        private static string EasiestFish(SkillDatabase database, int tier) =>
            WorksOf(database).Where(w => database.FindItem(w.Key)?.FilletTier == tier).OrderBy(w => w.Value.Level).Select(w => w.Key).FirstOrDefault();

        // The rod that is made with the lowest level, not a tool kit from another skill.
        private static ItemDefinition RodFor(SkillDatabase database, int tier) =>
            database.EquipmentFor("fishing").Where(i => i != null && i.IsFishingRod && i.ToolTier >= tier && WorkFor(database, i.Id) != null)
                .OrderBy(i => i.ToolTier).ThenBy(i => WorkFor(database, i.Id).Value.Level).FirstOrDefault();

        // The rod in the hand, or a better one in the bank.
        private static int BestRod(GameSession session, SkillDatabase database)
        {
            string worn = session.Equipment.GetItemId("fishing", EquipmentSlot.Tool);
            return database.EquipmentFor("fishing").Where(i => i != null && i.IsFishingRod && (i.Id == worn || session.Inventory.Count(i.Id) > 0)).Select(i => i.ToolTier).DefaultIfEmpty(0).Max();
        }
    }
}
