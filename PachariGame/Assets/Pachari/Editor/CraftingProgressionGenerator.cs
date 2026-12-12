using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>Creates tiered recipes for Smithing, Woodworking and Cooking.</summary>
    public static partial class ProgressionContentGenerator
    {
        private delegate ItemDefinition ItemFactory(string id, string name, int value = 1);
        private delegate ItemDefinition GearFactory(string id, string name, string owner, EquipmentSlot slot,
            int level, int power, int guard, int value);
        private delegate RecipeIngredient IngredientFactory(string id, string name, int count = 1);
        private delegate SkillAction CraftAction(SkillDefinition owner, string id, string name, int level, int xp,
            ItemDefinition output, string category, int quantity = 1, params RecipeIngredient[] ingredients);

        private readonly struct CraftTier
        {
            public readonly string name;
            public readonly string itemId;
            public readonly string barId;
            public readonly int level;

            public CraftTier(string name, string itemId, string barId, int level)
            { this.name = name; this.itemId = itemId; this.barId = barId; this.level = level; }
        }

        private static readonly CraftTier[] SmithingBars =
        {
            new("Copper", "copper_ore", "copper_bar", 5),
            new("Tin", "tin_ore", "tin_bar", 15),
            new("Bronze", "", "bronze_bar", 20),
            new("Iron", "iron_ore", "iron_bar", 20),
            new("Steel", "iron_bar", "steel_bar", 27),
            new("Silver", "silver_ore", "silver_bar", 35),
            new("Obsidian", "obsidian", "obsidian_bar", 42),
            new("Gold", "gold_ore", "gold_bar", 50),
            new("Bloodstone", "bloodstone", "bloodstone_bar", 57),
            new("Cobalt", "cobalt_ore", "cobalt_bar", 65),
            new("Voidstone", "voidstone", "voidstone_bar", 72),
            new("Starmetal", "starmetal_ore", "starmetal_bar", 80),
            new("Aetherite", "aetherite_ore", "aetherite_bar", 90),
        };

        // Both crafting stations use the same milestones. Secondary hides become
        // linings for bodies and boots instead of adding a set for every hide.
        private static readonly (int level, string metal, string leather, string lining, string soles)[] ArmourTiers =
        {
            ( 1, "Stone",      "chicken", null,        null),
            (10, "Copper",     "pig",     "rabbit",    "duck"),
            (20, "Iron",       "cow",     "turkey",    null),
            (30, "Steel",      "deer",    "goat",      null),
            (40, "Silver",     "fox",     "boar",      "goose"),
            (50, "Obsidian",   "bear",    "owl",       "hawk"),
            (60, "Bloodstone", "eagle",   "elk",       null),
            (70, "Cobalt",     "moose",   "direwolf",  "lynx"),
            (80, "Starmetal",  "wyvern",  "griffin",   "basilisk"),
            (90, "Aetherite",  "phoenix", "manticore", null)
        };

        // Preserve sword unlocks and the original material stat curve.
        private static readonly CraftTier[] GearTiers =
        {
            new("Stone", "stone", "", 1),
            new("Copper", "copper_bar", "copper_bar", 8),
            new("Bronze", "bronze_bar", "bronze_bar", 20),
            new("Iron", "iron_bar", "iron_bar", 30),
            new("Steel", "steel_bar", "steel_bar", 40),
            new("Silver", "silver_bar", "silver_bar", 50),
            new("Obsidian", "obsidian_bar", "obsidian_bar", 57),
            new("Gold", "gold_bar", "gold_bar", 65),
            new("Bloodstone", "bloodstone_bar", "bloodstone_bar", 72),
            new("Cobalt", "cobalt_bar", "cobalt_bar", 80),
            new("Voidstone", "voidstone_bar", "voidstone_bar", 88),
            new("Starmetal", "starmetal_bar", "starmetal_bar", 92),
            new("Aetherite", "aetherite_bar", "aetherite_bar", 96),
            new("Starforged", "aetherite_bar", "starforged_bar", 99),
        };

        private static readonly CraftTier[] WoodTiers =
        {
            new("Pine", "pine_logs", "", 1), new("Willow", "willow_logs", "stone", 5),
            new("Birch", "birch_logs", "copper_bar", 10), new("Elm", "elm_logs", "bronze_bar", 15),
            new("Oak", "oak_logs", "iron_bar", 20), new("Yew", "yew_logs", "steel_bar", 27),
            new("Maple", "maple_logs", "silver_bar", 35), new("Blackthorn", "blackthorn_logs", "obsidian_bar", 42),
            new("Ash", "ash_logs", "gold_bar", 50), new("Redwood", "redwood_logs", "bloodstone_bar", 57),
            new("Cedar", "cedar_logs", "cobalt_bar", 65), new("Ghostwood", "ghostwood_logs", "voidstone_bar", 72),
            new("Ironwood", "ironwood_logs", "starmetal_bar", 80), new("Elderwood", "elderwood_logs", "aetherite_bar", 90),
            new("Starwood", "elderwood_logs", "starforged_bar", 99),
        };

        private static readonly int[] CraftXp = { 10, 12, 15, 19, 24, 30, 38, 48, 62, 80, 104, 136, 178, 234, 310 };

        private static void GenerateCraftingContent(Dictionary<string, SkillDefinition> skills,
            Dictionary<string, ItemDefinition> itemIndex)
        {
            if (!skills.TryGetValue("smithing", out var smith) ||
                !skills.TryGetValue("woodworking", out var woodworking) ||
                !skills.TryGetValue("cooking", out var cooking)) return;

            var crafted = new Dictionary<string, List<SkillAction>>
            {
                [smith.Id] = new(), [woodworking.Id] = new(), [cooking.Id] = new(),
            };
            skills.TryGetValue("hunting", out var hunting);
            skills.TryGetValue("leatherworking", out var leatherworking);
            skills.TryGetValue("fishing", out var fishing);
            if (leatherworking != null) crafted[leatherworking.Id] = new();
            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, itemIndex);
            ItemDefinition Gear(string id, string name, string owner, EquipmentSlot slot, int level, int power, int guard, int value)
            {
                var gear = GetGear(id, name, owner, slot, 1 + level / 25, 1 + level / 35,
                    level >= 50 ? 1 : 0, value, itemIndex);
                gear.EditorSetRequiredSkillLevel(level);
                gear.EditorSetCombatStats(power, guard);
                EditorUtility.SetDirty(gear);
                return gear;
            }
            SkillAction Action(SkillDefinition owner, string id, string name, int level, int xp, ItemDefinition output,
                string category, int quantity = 1, params RecipeIngredient[] ingredients)
            {
                ingredients = WithTwine(owner.Id, category, level, ingredients, Need);
                var result = GetAction(owner, id, name, level, PachariSetup.ActionSeconds, xp, output, ingredients, null, 0, quantity);
                result.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                result.EditorSetCategory(category);
                EditorUtility.SetDirty(result);
                crafted[owner.Id].Add(result);
                return result;
            }
            RecipeIngredient Need(string id, string name, int count = 1) => new(Item(id, name), count);

            // Hunting first: its feathers go into Woodworking's arrows.
            if (hunting != null) BuildHunting(hunting, itemIndex);
            BuildBars(smith, Item, Action, Need);
            BuildSmithingGear(smith, Gear, Item, Action, Need);
            BuildNewMetals(smith, Gear, Item, Action, Need);
            BuildJewellery(smith, itemIndex, Action, Need);
            BuildWoodworking(woodworking, Gear, Item, Action, Need, hunting != null);
            BuildStickBows(woodworking, Gear, Action, Need);
            BuildCooking(cooking, Item, Action, Need);
            if (hunting != null && leatherworking != null) BuildLeatherworking(leatherworking, itemIndex, Item, Action, Need);
            if (leatherworking != null) BuildTwine(leatherworking, Item, Action, Need);
            BuildFishingRods(woodworking, fishing, itemIndex, Action, Need);

            foreach (var skill in new[] { smith, woodworking, cooking, leatherworking }.Where(s => s != null))
            {
                // Replace our generated armour recipes so retired sets cannot
                // reappear on regeneration. Keep item assets in the saved-game catalog.
                var previous = skill.Actions.Where(a => a != null && !IsGeneratedArmour(skill.Id, a));
                var ordered = previous.Concat(crafted[skill.Id])
                    .GroupBy(a => a.Id).Select(g => g.First())
                    .OrderBy(a => CraftCategoryOrder(skill.Id, a.Category))
                    .ThenBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList();
                skill.EditorSetActions(ordered);
                EditorUtility.SetDirty(skill);
            }
        }

        private static void BuildBars(SkillDefinition smith,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var tier in SmithingBars)
            {
                var bar = item(tier.barId, $"{tier.name} Bar", 6 + tier.level / 3);
                RecipeIngredient[] recipe;
                if (tier.name == "Bronze")
                    recipe = new[] { need("copper_bar", "Copper Bar"), need("tin_bar", "Tin Bar") };
                else if (tier.name == "Steel")
                    recipe = new[] { need("iron_bar", "Iron Bar"), need("coal", "Coal", 2) };
                else
                {
                    string oreName = tier.name switch
                    {
                        "Obsidian" => "Obsidian", "Bloodstone" => "Bloodstone", "Voidstone" => "Voidstone",
                        "Starmetal" => "Starmetal Ore", "Aetherite" => "Aetherite Ore", _ => $"{tier.name} Ore",
                    };
                    recipe = new[] { need(tier.itemId, oreName, 2), need("coal", "Coal") };
                }
                int tierIndex = Array.IndexOf(SmithingBars, tier);
                action(smith, $"smithing.{tier.barId}", $"Smelt {tier.name} Bar", tier.level,
                    CraftXp[Math.Min(13, tierIndex)] + 8, bar, "Smelting", 1, recipe);
            }

            var starBar = item("starforged_bar", "Starforged Bar", 220);
            action(smith, "smithing.starforged_bar", "Forge Starforged Bar", 99, CraftXp[14] + 100,
                starBar, "Smelting", 1, need("aetherite_bar", "Aetherite Bar", 2), need("starfall_core", "Starfall Core"));
        }

        private static bool IsGeneratedArmour(string skill, SkillAction action)
        {
            if (action.Item == null || action.Item.EquipmentSkillId != "defence") return false;
            if (skill == "leatherworking") return action.Item.Id.Contains("_leather_");
            if (skill != "smithing") return false;
            return action.Category == "Armor" || action.Category.EndsWith(" Gear", StringComparison.Ordinal);
        }

        private static void BuildSmithingGear(SkillDefinition smith,
            GearFactory gear, ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var tier in GearTiers)
            {
                int index = Array.IndexOf(GearTiers, tier);
                int power = 2 + index * 3;
                int guard = 1 + index * 4;
                string material = tier.name.ToLowerInvariant();
                string barId = tier.barId;
                int armourLevel = ArmourTiers.FirstOrDefault(t => t.metal == tier.name).level;
                string[] pieces = { "Helmet", "Chestplate", "Leggings", "Boots", "Sword" };
                EquipmentSlot[] slots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool };
                for (int p = 0; p < pieces.Length; p++)
                {
                    if (p != 4 && armourLevel == 0) continue;
                    int unlock = p == 4 ? tier.level : armourLevel;
                    string id;
                    if (tier.name == "Iron") id = pieces[p] switch
                    {
                        "Helmet" => "iron_helmet", "Chestplate" => "iron_chestplate", "Leggings" => "iron_leggings",
                        "Boots" => "iron_boots", _ => "iron_sword"
                    };
                    else id = $"{material}_{pieces[p].ToLowerInvariant()}";
                    string display = $"{tier.name} {pieces[p]}";
                    string owner = p == 4 ? "melee" : "defence";
                    var output = gear(id, display, owner, slots[p], unlock,
                        p == 4 ? power + 3 : 0, p == 4 ? 0 : guard, 8 + index * 12);
                    output.EditorSetValue(8 + index * 12);
                    int cost = p switch { 1 => 8, 2 => 6, 4 => 5, _ => 4 };
                    RecipeIngredient[] recipe = tier.name == "Stone"
                        ? new[] { need("stone", "Stone", cost) }
                        : new[] { need(barId, $"{tier.name} Bar", cost) };
                    string actionId = $"smithing.{id}";
                    string actionName = p == 4 ? $"Forge {tier.name} Sword" : $"Forge {display}";
                    int xp = CraftXp[Math.Min(index, CraftXp.Length - 1)] * (p == 1 ? 3 : p == 4 ? 2 : 1);
                    action(smith, actionId, actionName, unlock, xp, output, p == 4 ? "Swords" : "Armor", 1, recipe);
                }
            }

            var tools = new[]
            {
                ("iron_frying_pan", "Iron Frying Pan", "cooking", EquipmentSlot.Tool, 8, "iron_bar", 3),
                ("iron_pickaxe", "Iron Pickaxe", "mining", EquipmentSlot.Tool, 8, "iron_bar", 3),
                ("iron_hatchet", "Iron Hatchet", "woodcutting", EquipmentSlot.Tool, 8, "iron_bar", 3),
            };
            foreach (var tool in tools)
            {
                var output = gear(tool.Item1, tool.Item2, tool.Item3, tool.Item4, tool.Item5, 0, 0, 32);
                action(smith, $"smithing.{tool.Item1}", $"Forge {tool.Item2}", tool.Item5, 48, output, "Tools", 1,
                    need(tool.Item6, "Iron Bar", tool.Item7));
            }
        }

        private static void BuildWoodworking(SkillDefinition woodworking,
            GearFactory gear, ItemFactory item, CraftAction action, IngredientFactory need, bool feathered = false)
        {
            // Arrows are fletched with the best feather hunted by their level (two per batch).
            RecipeIngredient[] Fletch(int level, int count, RecipeIngredient[] recipe)
            {
                if (!feathered) return recipe;
                var bird = FeatherForLevel(level);
                return recipe.Append(need(bird.FeatherId, bird.Feather, count)).ToArray();
            }
            for (int i = 0; i < WoodTiers.Length - 1; i++)
            {
                var tier = WoodTiers[i];
                string logsName = $"{tier.name} Logs";
                string logsId = tier.itemId;
                int level = tier.level;
                string materialBar = tier.barId;

                string bowId = i == 0 ? "rough_bow" : i == 4 ? "oak_bow" : $"{tier.name.ToLowerInvariant()}_bow";
                string bowName = i == 0 ? "Roughwood Bow" : i == 4 ? "Oak Longbow" : $"{tier.name} Bow";
                var bow = gear(bowId, bowName, "ranged", EquipmentSlot.Tool, level, 2 + i * 2, 0, 12 + i * 9);
                action(woodworking, i == 0 ? "woodworking.rough_bow" : i == 4 ? "woodworking.oak_bow" : $"woodworking.{bowId}",
                    i == 0 ? "Shape Roughwood Bow" : i == 4 ? "Carve Oak Longbow" : $"Carve {bowName}", level,
                    CraftXp[i], bow, "Bows", 1, need(logsId, logsName, 5 + i / 2));

                string spearId = $"{tier.name.ToLowerInvariant()}_spear";
                var spear = gear(spearId, $"{tier.name} Spear", "melee", EquipmentSlot.Tool, level, 3 + i * 2, 0, 10 + i * 8);
                RecipeIngredient[] spearRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 3), need("stone", "Stone") }
                    : new[] { need(logsId, logsName, 3 + i / 3), need(materialBar, materialBar == "stone" ? "Stone" : $"{tier.name} Bar") };
                action(woodworking, $"woodworking.{spearId}", $"Carve {tier.name} Spear", level,
                    CraftXp[i], spear, "Spears", 1, spearRecipe);

                string staffId = i == 2 ? "ash_staff" : $"{tier.name.ToLowerInvariant()}_staff";
                string staffName = i == 2 ? "Ashen Staff" : $"{tier.name} Staff";
                var staff = gear(staffId, staffName, "magic", EquipmentSlot.Tool, level, 2 + i * 2, 0, 12 + i * 9);
                action(woodworking, i == 2 ? "woodworking.ashen_staff" : $"woodworking.{staffId}",
                    i == 2 ? "Carve Ashen Staff" : $"Carve {staffName}", level, CraftXp[i], staff, "Staves", 1,
                    need(logsId, logsName, 6 + i / 2));

                string crossbowId = $"{tier.name.ToLowerInvariant()}_crossbow";
                var crossbow = gear(crossbowId, $"{tier.name} Crossbow", "ranged", EquipmentSlot.Tool, level,
                    3 + i * 2, 0, 14 + i * 10);
                RecipeIngredient[] crossbowRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 5), need("stone", "Stone", 2) }
                    : new[] { need(logsId, logsName, 4 + i / 3), need(materialBar, materialBar == "stone" ? "Stone" : $"{tier.name} Bar", 2) };
                action(woodworking, $"woodworking.{crossbowId}", $"Assemble {tier.name} Crossbow", Math.Max(5, level),
                    CraftXp[i] + 3, crossbow, "Crossbows", 1, crossbowRecipe);

                string arrowId = i == 0 ? "wood_arrow" : $"{tier.name.ToLowerInvariant()}_arrows";
                string arrowName = i == 0 ? "Wooden Arrows" : $"{tier.name}-tipped Arrows";
                var arrows = item(arrowId, arrowName, 1 + i);
                RecipeIngredient[] arrowRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 1) }
                    : materialBar == "stone"
                        ? new[] { need(logsId, logsName, 1), need("stone", "Stone") }
                        : new[] { need(logsId, logsName, 1), need(materialBar, $"{tier.name} Bar") };
                action(woodworking, $"woodworking.{arrowId}", $"Fletch {arrowName}", level, CraftXp[i],
                    arrows, "Arrows", 15, Fletch(level, 2, arrowRecipe));

                string boltId = $"{tier.name.ToLowerInvariant()}_bolts";
                var bolts = item(boltId, $"{tier.name} Bolts", 1 + i);
                RecipeIngredient[] boltRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 1), need("stone", "Stone") }
                    : materialBar == "stone"
                        ? new[] { need(logsId, logsName, 1), need("stone", "Stone") }
                        : new[] { need(logsId, logsName, 1), need(materialBar, $"{tier.name} Bar") };
                action(woodworking, $"woodworking.{boltId}", $"Fletch {tier.name} Bolts", Math.Max(5, level),
                    CraftXp[i], bolts, "Bolts", 12, boltRecipe);
            }

            foreach (string kind in new[] { "bow", "spear", "staff", "crossbow" })
            {
                string owner = kind == "spear" ? "melee" : kind == "staff" ? "magic" : "ranged";
                string display = kind == "bow" ? "Starwood Longbow" : kind == "spear" ? "Starwood Spear" :
                    kind == "staff" ? "Starwood Staff" : "Starwood Crossbow";
                string id = $"starwood_{kind}";
                var weapon = gear(id, display, owner, EquipmentSlot.Tool, 99, 32, 0, 300);
                string category = kind == "spear" ? "Spears" : kind == "staff" ? "Staves" : kind == "bow" ? "Bows" : "Crossbows";
                action(woodworking, $"woodworking.{id}", $"Shape {display}", 99, CraftXp[14] + 80,
                    weapon, category, 1, need("elderwood_logs", "Elderwood Logs", 12), need("starforged_bar", "Starforged Bar"));
            }
            var starArrows = item("starforged_arrows", "Starforged Arrows", 35);
            action(woodworking, "woodworking.starforged_arrows", "Fletch Starforged Arrows", 99, CraftXp[14] + 50,
                starArrows, "Arrows", 25, Fletch(99, 3, new[] { need("elderwood_logs", "Elderwood Logs", 2), need("starforged_bar", "Starforged Bar") }));
            var starBolts = item("starforged_bolts", "Starforged Bolts", 38);
            action(woodworking, "woodworking.starforged_bolts", "Fletch Starforged Bolts", 99, CraftXp[14] + 55,
                starBolts, "Bolts", 20, need("elderwood_logs", "Elderwood Logs", 2), need("starforged_bar", "Starforged Bar"));
        }

        private static void BuildCooking(SkillDefinition cooking,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            string[] fish = { "Minnow", "Trout", "Bass", "Salmon", "Pike", "Tuna", "Swordfish" };
            string[] buffs = { "fishing", "woodcutting", "mining", "smithing", "woodworking", "herbalism", "melee" };
            int[] levels = { 1, 10, 20, 35, 50, 65, 80 };
            for (int i = 0; i < fish.Length; i++)
            {
                string fishId = fish[i].ToLowerInvariant();
                var cooked = item($"cooked_{fishId}", $"Cooked {fish[i]}", 3 + i * 2);
                cooked.EditorSetSkillBuff(buffs[i], 3 + Math.Min(4, i), i > 2 ? 2 : 1, 300 + i * 30);
                EditorUtility.SetDirty(cooked);
                action(cooking, $"cooking.cook_{fishId}", $"Cook {fish[i]}", levels[i], 14 + i * 6,
                    cooked, "Simple Meals", 1, need($"raw_{fishId}", $"Raw {fish[i]}"));
            }

            AddMeal("fishermans_chowder", "Fisherman's Chowder", 10, 38, "fishing", 4, 2, 360,
                need("cooked_trout", "Cooked Trout"), need("potato", "Potato", 2));
            AddMeal("miners_handpie", "Miner's Handpie", 20, 72, "mining", 5, 2, 420,
                need("cooked_bass", "Cooked Bass"), need("wheat", "Wheat", 2), need("carrot", "Carrot"));
            AddMeal("forgefire_pie", "Forgefire Pie", 30, 118, "smithing", 5, 3, 480,
                need("cooked_salmon", "Cooked Salmon"), need("wheat", "Wheat", 2), need("potato", "Potato"));
            AddMeal("fletchers_pasty", "Fletcher's Pasty", 40, 176, "woodworking", 6, 2, 480,
                need("cooked_pike", "Cooked Pike"), need("carrot", "Carrot", 2), need("wheat", "Wheat"));
            AddMeal("moonpetal_roast", "Moonpetal Roast", 55, 270, "herbalism", 6, 3, 540,
                need("cooked_tuna", "Cooked Tuna"), need("corn", "Corn"), need("lavender", "Lavender"));
            AddMeal("wayfarers_stew", "Wayfarer's Stew", 70, 420, "woodcutting", 7, 3, 600,
                need("cooked_swordfish", "Cooked Swordfish"), need("cabbage", "Cabbage", 2), need("rosemary", "Rosemary"));
            AddMeal("harvest_medley", "Harvest Medley", 15, 58, "farming", 4, 2, 360,
                need("cooked_minnow", "Cooked Minnow"), need("wheat", "Wheat"), need("potato", "Potato"));
            AddMeal("starfall_banquet", "Starfall Banquet", 99, 1550, "melee", 8, 3, 600,
                need("cooked_swordfish", "Cooked Swordfish", 2), need("pumpkin", "Pumpkin"), need("starbloom", "Starbloom"));

            void AddMeal(string id, string name, int level, int xp, string buffSkill, int xpBuff, int speedBuff, int duration,
                params RecipeIngredient[] recipe)
            {
                var meal = item(id, name, 12 + level * 2);
                meal.EditorSetSkillBuff(buffSkill, xpBuff, speedBuff, duration);
                EditorUtility.SetDirty(meal);
                action(cooking, $"cooking.{id}", $"Prepare {name}", level, xp, meal, "Hearty Recipes", 1, recipe);
            }
        }

        private static int CraftCategoryOrder(string skillId, string category)
        {
            string[] order = skillId switch
            {
                "smithing" => new[] { "Smelting", "Armor", "Swords", "Rings", "Necklaces", "Tools" },
                "woodworking" => new[] { "Bows", "Crossbows", "Arrows", "Bolts", "Spears", "Staves", FishingRodsCategory },
                "leatherworking" => new[] { TwineCategory, "Armor", "Charms" },
                _ => new[] { "Simple Meals", "Hearty Recipes" },
            };
            int index = Array.IndexOf(order, category);
            return index < 0 ? order.Length : index;
        }

        [MenuItem("Pachari/Generate Crafting Progression")]
        public static void GenerateCraftingOnly()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) { Debug.LogError("Create the default skills first."); return; }

            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(item => item != null).GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());
            var skills = database.Skills.Where(skill => skill != null).ToDictionary(skill => skill.Id);
            GenerateCraftingContent(skills, items);

            foreach (var item in items.Values) EnsureItemIcon(item);
            database.EditorSetCombatContent(items.Values, database.CombatAreas, database.Dungeons,
                database.CombatBackdrop, database.DungeonBackdrop);
            BuildFrontier(database);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            database.ClearIndex();
            Debug.Log("Crafting progression is ready: tiered smithing, woodworking and cooking recipes through level 99.");
        }
    }
}
