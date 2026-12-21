using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Cooking for players without farmed crops, and food that heals.
    /// Fish with no recipe of their own are sorted into three fillet tiers by their Fishing level, and one Cooking
    /// action per tier takes any fish of that tier (RecipeIngredient.fishTier). Five dishes of fillets with herbs or
    /// hunted meat, no crops, fill the gaps between the crop dishes. Cooked fish and the new dishes heal in combat
    /// a bit less than the health potion for their level. Dishes that need a crop pay extra XP, as the farming reward.
    /// Safe to run again: it updates what exists and only creates what is missing.
    /// </summary>
    public static class CookingFilletsContent
    {
        private const string ItemsFolder = "Assets/Pachari/Data/Items/Crafted";
        private const string ActionsFolder = "Assets/Pachari/Data/Actions";
        private const float ActionSeconds = 3f;
        private const int FilletsPerFish = 2;

        /// <summary>Fish up to this Fishing level are common, up to FineMax fine, above that prized.</summary>
        public const int CommonMax = 34, FineMax = 69;

        /// <summary>The share of a health potion's healing that food gives: a bit less, as food costs no brewing.</summary>
        public const double FoodHealShare = 0.85;
        /// <summary>The extra XP percent for a cooking dish that needs a farmed crop.</summary>
        public const int CropDishXpBonusPercent = 20;

        private static readonly (string id, string name, int value, int tier)[] Fillets =
        {
            ("common_fillet", "Common Fillet", 10, 1),
            ("fine_fillet", "Fine Fillet", 25, 2),
            ("prized_fillet", "Prized Fillet", 45, 3),
        };

        // One cooking action per tier: the Cooking level, the action's own XP before the curve.
        private static readonly (int tier, int level, int xp)[] FilletActions = { (1, 5, 16), (2, 38, 70), (3, 70, 160) };

        private static readonly (string id, string name, int level, string buffSkill, int xpBuff, int speedBuff, int seconds,
            (string item, int count)[] recipe)[] Dishes =
        {
            ("herbed_fillet_parcel", "Herbed Fillet Parcel", 30, "fishing", 5, 2, 480, new[] { ("common_fillet", 1), ("sage", 1) }),
            ("smoked_fillet_platter", "Sea Court Fish Platter", 47, "woodcutting", 6, 2, 480, new[] { ("fine_fillet", 1), ("rosemary", 1) }),
            ("hunters_fillet_skewers", "Hunter's Fillet Skewers", 64, "hunting", 6, 3, 540, new[] { ("fine_fillet", 1), ("raw_elk_meat", 1) }),
            ("coral_fillet_stew", "Drowned Bells Fish Stew", 85, "fishing", 7, 3, 540, new[] { ("prized_fillet", 1), ("ghostcap", 1) }),
            ("royal_fillet_banquet", "Long Table Fish Banquet", 95, "melee", 8, 3, 600, new[] { ("prized_fillet", 1), ("raw_phoenix_meat", 1) }),
        };

        // Health potions by the level they unlock at, and how much each heals (ProgressionContentGenerator.HealthPotions).
        public static int PotionHealAt(int level)
        {
            int heal = 0;
            foreach (var potion in ProgressionContentGenerator.HealthPotions)
                if (potion.level <= level) heal = potion.heal;
            return heal;
        }

        /// <summary>A dish's own XP: the same rule as the hunting dishes it sits beside (the curve adds the rest above level 30).</summary>
        public static int DishXp(int level) => 10 + level + level * level / 55;

        public static int FoodHealAt(int level) => (int)(PotionHealAt(level) * FoodHealShare);

        // The fish of the Sunlit Coast's shallows. Chum was their one use, and it takes few of them.
        private static readonly HashSet<string> AlsoFilleted = new() { "raw_sardine", "raw_herring", "raw_mackerel" };

        public static int TierOf(int fishingLevel) => fishingLevel <= CommonMax ? 1 : fishingLevel <= FineMax ? 2 : 3;

        public static void Apply(SkillDatabase db)
        {
            var cooking = db.Get("cooking");
            var items = db.AllItems.Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var added = new List<ItemDefinition>();

            ItemDefinition Make(string id, string name, int value)
            {
                if (!items.TryGetValue(id, out var item))
                {
                    item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{ItemsFolder}/{name}.asset");
                    if (item == null)
                    {
                        item = ScriptableObject.CreateInstance<ItemDefinition>();
                        AssetDatabase.CreateAsset(item, $"{ItemsFolder}/{name}.asset");
                    }
                    items[id] = item;
                }
                item.EditorInit(id, name, value);
                EditorUtility.SetDirty(item);
                added.Add(item);
                return item;
            }
            ItemDefinition Get(string id) => items.TryGetValue(id, out var item) ? item : throw new InvalidOperationException($"Cooking content needs the item '{id}'.");

            var filletItems = Fillets.Select(f => Make(f.id, f.name, f.value)).ToArray();
            foreach (var fillet in filletItems) PaintedIcons.Assign(fillet);

            // Raw fish with no recipe of their own get a tier. The fillet actions themselves don't count as a recipe.
            var ownRecipe = new HashSet<string>(cooking.Actions.Where(a => a != null).SelectMany(a => a.Ingredients)
                .Where(i => !i.IsAnyFish && i.item != null).Select(i => i.item.Id));
            // Other skills' recipes may use fish too (bait is cooked, but check them all).
            foreach (var skill in db.Skills.Where(s => s != null && s != cooking))
                foreach (var action in skill.Actions.Where(a => a != null))
                    foreach (var input in action.Ingredients.Where(i => !i.IsAnyFish && i.item != null)) ownRecipe.Add(input.item.Id);
            var byTier = new Dictionary<int, List<ItemDefinition>>();
            foreach (var item in db.AllItems.Where(i => i != null && i.Id.StartsWith("raw_", StringComparison.Ordinal)).ToList())
            {
                int level = FishingContentGenerator.FishLevelOf(item.Id);
                int tier = level > 0 && (!ownRecipe.Contains(item.Id) || AlsoFilleted.Contains(item.Id)) ? TierOf(level) : 0;
                item.EditorSetFilletTier(tier);
                EditorUtility.SetDirty(item);
                if (tier > 0)
                {
                    if (!byTier.TryGetValue(tier, out var list)) byTier[tier] = list = new List<ItemDefinition>();
                    list.Add(item);
                }
            }

            var actions = cooking.Actions.Where(a => a != null).ToList();
            SkillAction Action(string id, string name, int level, int xp, ItemDefinition product, string category, params RecipeIngredient[] recipe) => ActionOf(id, name, level, xp, product, 1, category, recipe);
            SkillAction ActionOf(string id, string name, int level, int xp, ItemDefinition product, int quantity, string category, params RecipeIngredient[] recipe)
            {
                var action = actions.FirstOrDefault(a => a.Id == id);
                if (action == null)
                {
                    action = AssetDatabase.LoadAssetAtPath<SkillAction>($"{ActionsFolder}/{id}.asset");
                    if (action == null)
                    {
                        action = ScriptableObject.CreateInstance<SkillAction>();
                        AssetDatabase.CreateAsset(action, $"{ActionsFolder}/{id}.asset");
                    }
                    actions.Add(action);
                }
                action.EditorInit(id, name, cooking, level, ActionSeconds, xp, product, quantity);
                action.EditorSetRecipe(recipe);
                action.EditorSetCategory(category);
                EditorUtility.SetDirty(action);
                return action;
            }

            foreach (var (tier, level, xp) in FilletActions)
            {
                var cheapest = byTier[tier].OrderBy(i => i.BaseValue).ThenBy(i => i.Id, StringComparer.Ordinal).First();
                // A fish gives two fillets, one from each side.
                ActionOf($"cooking.fillet_{RecipeIngredient.TierName(tier)}", $"Fillet {char.ToUpper(RecipeIngredient.TierName(tier)[0])}{RecipeIngredient.TierName(tier).Substring(1)} Fish",
                    level, xp, filletItems[tier - 1], FilletsPerFish, "Simple Meals", new RecipeIngredient(cheapest, 1, tier));
            }

            foreach (var dish in Dishes)
            {
                var meal = Make(dish.id, dish.name, 12 + dish.level * 2);
                meal.EditorSetSkillBuff(dish.buffSkill, dish.xpBuff, dish.speedBuff, dish.seconds);
                PaintedIcons.Assign(meal);
                EditorUtility.SetDirty(meal);
                // A dish of fillets takes the fillet item itself, not raw fish.
                var recipe = dish.recipe.Select(r => new RecipeIngredient(Get(r.item), r.count)).ToArray();
                Action($"cooking.{dish.id}", $"Prepare {dish.name}", dish.level, DishXp(dish.level), meal, "Hearty Recipes", recipe);
            }

            // Food heals: cooked fish and the new dishes, a bit less than the potion for their level.
            var healing = new Dictionary<string, int>();
            foreach (var action in actions.Where(a => a.Item != null && (a.Item.Id.StartsWith("cooked_", StringComparison.Ordinal) ||
                                                                      Dishes.Any(d => d.id == a.Item.Id))))
                healing[action.Item.Id] = FoodHealAt(action.RequiredLevel);
            foreach (var (id, heal) in healing)
            {
                items[id].EditorSetHealingAmount(heal);
                EditorUtility.SetDirty(items[id]);
            }

            // A dish that needs a farmed crop pays extra XP: the reward for growing it.
            var cropIds = new HashSet<string>(db.Get("farming").Crops.Where(c => c?.ProduceItem != null).Select(c => c.ProduceItem.Id));
            foreach (var action in actions)
            {
                action.EditorSetXpBonusPercent(action.Ingredients.Any(i => i.item != null && cropIds.Contains(i.item.Id)) ? CropDishXpBonusPercent : 0);
                EditorUtility.SetDirty(action);
            }

            cooking.EditorSetActions(actions);
            db.EditorSetCombatContent(db.EditorCatalog.Concat(added).Distinct(), db.CombatAreas, db.Dungeons, db.CombatBackdrop, db.DungeonBackdrop);
            EditorUtility.SetDirty(cooking);
            EditorUtility.SetDirty(db);
            ItemTexts.Apply(db); // the story's texts, which no generator writes itself
            AssetDatabase.SaveAssets();
            db.ClearIndex();
        }
    }
}
