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

        // Only the metals the 10-level gear tiers use (see RetiredItems for the ones taken out).
        private static readonly CraftTier[] SmithingBars =
        {
            new("Copper", "copper_ore", "copper_bar", 5),
            new("Iron", "iron_ore", "iron_bar", 20), // sets the worth and the XP; the bar opens where CraftLevels says
            new("Steel", "iron_bar", "steel_bar", 27),
            new("Silver", "silver_ore", "silver_bar", 35),
            new("Obsidian", "obsidian", "obsidian_bar", 42),
            new("Bloodstone", "bloodstone", "bloodstone_bar", 57),
            new("Cobalt", "cobalt_ore", "cobalt_bar", 65),
            new("Starmetal", "starmetal_ore", "starmetal_bar", 80),
            new("Aetherite", "aetherite_ore", "aetherite_bar", 90),
            new("Worldheart", "worldheart_ore", "worldheart_bar", 95),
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
            (90, "Aetherite",  "phoenix", "manticore", null),
            (95, "Worldheart", "thunderbird", null,    null) // as soon as the ore and the hide can be had
        };

        // Swords share the armour milestones (1, 10, 20 ... 90) plus Worldheart at 95. The array
        // order is the armour stat curve, so it stays as it was; the level here is unused.
        private static readonly CraftTier[] GearTiers =
        {
            new("Stone", "stone", "", 1),
            new("Copper", "copper_bar", "copper_bar", 10),
            new("Bronze", "bronze_bar", "bronze_bar", 0),      // retired: keeps the curve's place
            new("Iron", "iron_bar", "iron_bar", 20),
            new("Steel", "steel_bar", "steel_bar", 30),
            new("Silver", "silver_bar", "silver_bar", 40),
            new("Obsidian", "obsidian_bar", "obsidian_bar", 50),
            new("Gold", "gold_bar", "gold_bar", 0),            // retired
            new("Bloodstone", "bloodstone_bar", "bloodstone_bar", 60),
            new("Cobalt", "cobalt_bar", "cobalt_bar", 70),
            new("Voidstone", "voidstone_bar", "voidstone_bar", 0), // retired
            new("Starmetal", "starmetal_bar", "starmetal_bar", 80),
            new("Aetherite", "aetherite_bar", "aetherite_bar", 90),
            new("Starforged", "starforged_bar", "starforged_bar", 0), // retired
            new("Worldheart", "worldheart_bar", "worldheart_bar", 95),
        };

        // Sword attack by unlock level, from the old sword ladder (Stone 1 ... 99), so a
        // sword is as strong as the old ones around its level were. Worldheart, the last, has the top attack.
        /// <summary>A spear takes both hands since December 2026. Its blows are as quick as a sword's, so its power is higher: over time it does as much as the greatsword of the
        /// same level (measured with the fights of the game).</summary>
        private static readonly (int level, int power)[] SpearCurve =
            { (1, 5), (10, 9), (20, 12), (30, 17), (40, 20), (50, 22), (60, 28), (70, 33), (80, 36), (90, 40) };

        private static int SpearPower(int level) => SpearCurve.Last(c => c.level <= Math.Max(1, level)).power;

        /// <summary>
        /// The power of a staff and of the wand of its level (MageGearGenerator). Every step is worth more than the 5% that a staff is ahead of a wand, so a new wand
        /// is better than the staff one step before. ClassBalance.Mage takes away what that makes a mage stronger than the others.
        /// </summary>
        private static int StaffPower(int level) => level >= 95 ? 39 : level >= 90 ? 34 : level >= 80 ? 30 : level >= 70 ? 27 : level >= 60 ? 23 : level >= 50 ? 20
            : level >= 40 ? 17 : level >= 30 ? 12 : level >= 20 ? 10 : level >= 10 ? 6 : 2;

        private static readonly (int level, int power)[] SwordCurve =
        {
            (1, 5), (8, 8), (20, 11), (30, 14), (40, 17), (50, 20), (57, 23), (65, 26),
            (72, 29), (80, 32), (88, 35), (92, 38), (95, 41),
        };

        private static int SwordPower(int level)
        {
            if (level <= SwordCurve[0].level) return SwordCurve[0].power;
            for (int i = 1; i < SwordCurve.Length; i++)
                if (level <= SwordCurve[i].level)
                {
                    var (l0, p0) = SwordCurve[i - 1];
                    var (l1, p1) = SwordCurve[i];
                    return Mathf.RoundToInt(Mathf.Lerp(p0, p1, (level - l0) / (float)(l1 - l0)));
                }
            return SwordCurve[SwordCurve.Length - 1].power;
        }

        // One wood per 10-level tier. The logs keep their Woodcutting level; the weapons made
        // from them unlock at the tier. Stats follow the level (TierPosition), as before.
        private static readonly CraftTier[] WoodTiers =
        {
            new("Pine", "pine_logs", "", 1),
            new("Birch", "birch_logs", "copper_bar", 10),
            new("Oak", "oak_logs", "iron_bar", 20),
            new("Yew", "yew_logs", "steel_bar", 30),
            new("Maple", "maple_logs", "silver_bar", 40),
            new("Ash", "ash_logs", "obsidian_bar", 50),
            new("Redwood", "redwood_logs", "bloodstone_bar", 60),
            new("Cedar", "cedar_logs", "cobalt_bar", 70),
            new("Ironwood", "ironwood_logs", "starmetal_bar", 80),
            new("Elderwood", "elderwood_logs", "aetherite_bar", 90),
            new("Starwood", "starwood_logs", "worldheart_bar", 95),
        };

        // Arrows and bolts: each tier's heads are cast in separate Smithing tabs (from stone, then the tier's bar)
        // and fletched onto sticks from that tier's tree, a different tree for each of the eleven.
        // Cedar's second stick, Silverleaf, goes into the Frontier's Sunflare Arrows.
        private static readonly (int level, string head, string source, string sourceName, string stick, string arrowId, string boltId)[] ArrowTiers =
        {
            ( 1, "Stone",      "stone",          "Stone",          "Hazel",      "wood_arrow", "pine_bolts"),
            (10, "Copper",     "copper_bar",     "Copper Bar",     "Juniper",    "birch_arrows", "birch_bolts"),
            (20, "Iron",       "iron_bar",       "Iron Bar",       "Holly",      "oak_arrows", "oak_bolts"),
            (30, "Steel",      "steel_bar",      "Steel Bar",      "Hawthorn",   "yew_arrows", "yew_bolts"),
            (40, "Silver",     "silver_bar",     "Silver Bar",     "Briar",      "maple_arrows", "maple_bolts"),
            (50, "Obsidian",   "obsidian_bar",   "Obsidian Bar",   "Boxwood",    "ash_arrows", "ash_bolts"),
            (60, "Bloodstone", "bloodstone_bar", "Bloodstone Bar", "Sumac",      "redwood_arrows", "redwood_bolts"),
            (70, "Cobalt",     "cobalt_bar",     "Cobalt Bar",     "Duskthorn",  "cedar_arrows", "cedar_bolts"),
            (80, "Starmetal",  "starmetal_bar",  "Starmetal Bar",  "Emberbriar", "ironwood_arrows", "ironwood_bolts"),
            (90, "Aetherite",  "aetherite_bar",  "Aetherite Bar",  "Starthorn",  "elderwood_arrows", "elderwood_bolts"),
            (95, "Worldheart", "worldheart_bar", "Worldheart Bar", "Starwood",   "worldheart_arrows", "worldheart_bolts"),
        };

        private static readonly int[] CraftXp = { 10, 12, 15, 19, 24, 30, 38, 48, 62, 80, 104, 136, 178, 234, 310 };

        private static void GenerateCraftingContent(Dictionary<string, SkillDefinition> skills,
            Dictionary<string, ItemDefinition> itemIndex)
        {
            if (!skills.TryGetValue("smithing", out var smith) ||
                !skills.TryGetValue("woodworking", out var woodworking) ||
                !skills.TryGetValue("runecarving", out var runecarving) ||
                !skills.TryGetValue("cooking", out var cooking)) return;

            var crafted = new Dictionary<string, List<SkillAction>>
            {
                [smith.Id] = new(), [woodworking.Id] = new(), [runecarving.Id] = new(), [cooking.Id] = new(),
            };
            skills.TryGetValue("hunting", out var hunting);
            skills.TryGetValue("leatherworking", out var leatherworking);
            skills.TryGetValue("weaving", out var weaving);
            skills.TryGetValue("fishing", out var fishing);
            if (leatherworking != null) crafted[leatherworking.Id] = new();
            if (weaving != null) crafted[weaving.Id] = new();
            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, itemIndex);
            var Gear = LevelledGear(itemIndex);
            SkillAction Action(SkillDefinition owner, string id, string name, int level, int xp, ItemDefinition output,
                string category, int quantity = 1, params RecipeIngredient[] ingredients)
            {
                // The level given here is the one a weapon is held at: it picks the string. The recipe itself opens where CraftLevels says.
                ingredients = WithString(owner.Id, category, level, ingredients, Need);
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
            BuildHeads(smith, Item, Action, Need);
            BuildSmithingGear(smith, Gear, Item, Action, Need);
            Action(smith, "smithing.bulwark_shield", "Forge Bulwark Shield", CraftLevels.Of("smithing.bulwark_shield"), 19,
                itemIndex["defence_tool_kit"], "Shields", 1, Need("iron_bar", "Iron Bar", 4));
            BuildJewellery(smith, itemIndex, Action, Need);
            BuildWoodworking(woodworking, runecarving, Gear, Item, Action, Need);
            BuildArrowsAndBolts(woodworking, Item, Action, Need, hunting != null);
            BuildCooking(cooking, Item, Action, Need);
            if (hunting != null && leatherworking != null) BuildLeatherworking(leatherworking, itemIndex, Item, Action, Need);
            if (weaving != null) BuildWeaving(weaving, itemIndex, Item, Action, Need);
            BuildFishingRods(woodworking, fishing, itemIndex, Action, Need);

            foreach (var skill in new[] { smith, woodworking, runecarving, cooking, leatherworking, weaving }.Where(s => s != null))
            {
                // Replace our generated armour recipes so retired sets cannot
                // reappear on regeneration.
                // Retired materials and gear go too, with every recipe that made or used them.
                var previous = skill.Actions.Where(a => a != null && !IsGeneratedArmour(skill.Id, a) && !UsesRetiredItem(a));
                var ordered = previous.Concat(crafted[skill.Id])
                    .GroupBy(a => a.Id).Select(g => g.First())
                    .OrderBy(a => CraftCategoryOrder(skill.Id, a.Category))
                    .ThenBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList();
                skill.EditorSetActions(ordered);
                EditorUtility.SetDirty(skill);
            }
        }

        /// <summary>Makes gear whose bonuses follow its level.</summary>
        private static GearFactory LevelledGear(Dictionary<string, ItemDefinition> itemIndex) =>
            (id, name, owner, slot, level, power, guard, value) =>
            {
                var gear = GetGear(id, name, owner, slot, 1 + level / 25, 1 + level / 35,
                    level >= 50 ? 1 : 0, value, itemIndex);
                gear.EditorSetRequiredSkillLevel(level);
                gear.EditorSetCombatStats(power, guard);
                EditorUtility.SetDirty(gear);
                return gear;
            };

        private static void BuildBars(SkillDefinition smith,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var tier in SmithingBars)
            {
                var bar = item(tier.barId, $"{tier.name} Bar", 6 + tier.level / 3);
                RecipeIngredient[] recipe;
                if (tier.name == "Steel")
                    recipe = new[] { need("iron_bar", "Iron Bar"), need("coal", "Coal", 2) };
                else
                {
                    string oreName = tier.name switch
                    {
                        "Obsidian" => "Obsidian", "Bloodstone" => "Bloodstone",
                        "Starmetal" => "Starmetal Ore", "Aetherite" => "Aetherite Ore", _ => $"{tier.name} Ore",
                    };
                    recipe = new[] { need(tier.itemId, oreName, 2), need("coal", "Coal") };
                }
                int tierIndex = Array.IndexOf(SmithingBars, tier);
                action(smith, $"smithing.{tier.barId}", $"Smelt {tier.name} Bar", tier.level,
                    CraftXp[Math.Min(13, tierIndex)] + 8, bar, "Smelting", 1, recipe);
            }
        }

        /// <summary>Arrowheads and crossbow bolt heads for every tier: one bar casts a whole batch's worth.</summary>
        private static void BuildHeads(SkillDefinition smith, ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var tier in ArrowTiers)
            foreach (bool bolt in new[] { false, true })
            {
                bool top = tier.head == "Worldheart";
                int i = Mathf.RoundToInt(PachariSetup.TierPosition(tier.level));
                string id = $"{tier.head.ToLowerInvariant()}_{(bolt ? "bolt_heads" : "arrowheads")}";
                string name = $"{tier.head} {(bolt ? "Bolt Heads" : "Arrowheads")}";
                var heads = item(id, name, top ? 4 : 1 + i / 6); // a Worldheart bar bought from the merchant must not pay back in heads
                action(smith, $"smithing.{id}", $"Cast {name}", CraftLevels.Of($"smithing.{id}"),
                    top ? 180 : (CraftXp[i] + 1) / 2, heads, bolt ? "Bolt Heads" : "Arrowheads", top ? 25 : 15,
                    need(tier.source, tier.sourceName, tier.source == "stone" ? 5 : 1)); // 5 stone: a merchant-bought stone must not pay back in heads
            }
        }

        /// <summary>The first bolts come with the first crossbow.</summary>
        private static int BoltLevel(int tierLevel) => Math.Max(5, tierLevel);

        /// <summary>
        /// Arrows and crossbow bolts: the tier's sticks for the shafts, its arrowheads or bolt heads, and the
        /// best feather hunted by that level.
        /// </summary>
        private static void BuildArrowsAndBolts(SkillDefinition woodworking, ItemFactory item, CraftAction action,
            IngredientFactory need, bool feathered)
        {
            foreach (var tier in ArrowTiers)
            foreach (bool bolt in new[] { false, true })
            {
                bool top = tier.head == "Worldheart";
                int i = Mathf.RoundToInt(PachariSetup.TierPosition(tier.level));
                int heads = top ? 25 : 15, batch = heads * 10; // one arrow is one shot, so a craft makes a whole bundle
                string id = bolt ? tier.boltId : tier.arrowId;
                string name = $"{tier.head} {(bolt ? "Bolts" : "Arrows")}";
                var ammo = item(id, name, top ? (bolt ? 38 : 35) : 1 + i);
                // Real ammo goes in the ranger's Ammo slot. Stone is what a bow does, each kind after it 2 percent more: 20 at the last.
                ammo.EditorSetAmmo(tier.level, 2 * i);
                EditorUtility.SetDirty(ammo);
                var recipe = new List<RecipeIngredient>
                {
                    need($"{tier.stick.ToLowerInvariant()}_sticks", $"{tier.stick} Sticks", top ? 4 : 2),
                    bolt ? need($"{tier.head.ToLowerInvariant()}_bolt_heads", $"{tier.head} Bolt Heads", heads)
                        : need($"{tier.head.ToLowerInvariant()}_arrowheads", $"{tier.head} Arrowheads", heads),
                };
                if (feathered)
                {
                    var bird = FeatherForLevel(tier.level);
                    recipe.Add(need(bird.FeatherId, bird.Feather, top ? 3 : 2));
                }
                action(woodworking, $"woodworking.{id}", $"Fletch {name}", bolt ? BoltLevel(tier.level) : tier.level,
                    top ? CraftXp[14] + (bolt ? 55 : 50) : CraftXp[i], ammo, bolt ? "Bolts" : "Arrows", batch, recipe.ToArray());
            }
        }

        internal static bool UsesRetiredItem(SkillAction action) =>
            (action.Item != null && IsRetired(action.Item.Id)) ||
            action.Ingredients.Any(i => i.item != null && IsRetired(i.item.Id)) ||
            action.Byproducts.Any(i => i.item != null && IsRetired(i.item.Id));

        /// <summary>Taken out of the game: sold, or swapped for what replaced it, when an old save loads.</summary>
        internal static bool IsRetired(string itemId) =>
            Pachari.Game.RetiredItems.Contains(itemId) || Pachari.Game.ReplacedItems.Contains(itemId);

        private static bool IsGeneratedArmour(string skill, SkillAction action)
        {
            if (action.Item == null || action.Item.EquipmentSkillId != "defence") return false;
            if (skill == "leatherworking") return action.Item.Id.Contains("_leather_");
            if (skill == "weaving") return action.Item.Id.Contains("_cloth_");
            if (skill != "smithing") return false;
            return action.Category == "Armor" || action.Category.EndsWith(" Gear", StringComparison.Ordinal);
        }

        /// <summary>The guard of every piece of metal armour, by the metal's place in GearTiers.</summary>
        private static int PlateGuard(int index) => PlateGuards[index];
        // An even rise from iron up: each set is a step a player feels. The retired metals only keep their places.
        private static readonly int[] PlateGuards = { 1, 5, 9, 13, 18, 24, 30, 32, 35, 40, 43, 46, 51, 54, 57 };

        /// <summary>Stone and copper get more than the line above gives: a knight has the most guard from the first set on.</summary>
        private static int PlateGuard(int index, EquipmentSlot slot) =>
            index == 0 ? (slot == EquipmentSlot.Chest ? 3 : 2) : index == 1 ? 8 : PlateGuard(index);

        // Leather and cloth guard per piece, as a share of the metal armour of the same level. Cloth is a little below
        // leather: a mage has no chance to block or dodge, only the magic barrier.
        private const float LeatherGuardShare = .7f, ClothGuardShare = .65f;

        /// <summary>
        /// The guard of a leather or cloth piece: its share of the metal piece of that level, but never less than
        /// <paramref name="early"/>, the old slow curve that still sets the first two sets. The chest piece has one more.
        /// </summary>
        private static int LightGuard(int level, float share, int early, EquipmentSlot slot)
        {
            string metal = ArmourTiers.First(t => t.level == level).metal;
            int plate = PlateGuard(Array.FindIndex(GearTiers, t => t.name == metal));
            return Mathf.Max(early, Mathf.RoundToInt(plate * share)) + (slot == EquipmentSlot.Chest ? 1 : 0);
        }

        private static void BuildSmithingGear(SkillDefinition smith,
            GearFactory gear, ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var tier in GearTiers)
            {
                int index = Array.IndexOf(GearTiers, tier);
                int power = 2 + index * 3;
                string material = tier.name.ToLowerInvariant();
                string barId = tier.barId;
                int armourLevel = ArmourTiers.FirstOrDefault(t => t.metal == tier.name).level;
                string[] pieces = { "Helmet", "Chestplate", "Leggings", "Boots", "Sword" };
                EquipmentSlot[] slots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool };
                if (tier.level == 0) continue; // retired metal
                for (int p = 0; p < pieces.Length; p++)
                {
                    if (p != 4 && armourLevel == 0) continue;
                    int unlock = p == 4 ? tier.level : armourLevel;
                    if (p == 4) power = SwordPower(unlock) - 3;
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
                        p == 4 ? power + 3 : 0, p == 4 ? 0 : PlateGuard(index, slots[p]), 8 + index * 12);
                    output.EditorSetValue(8 + index * 12);
                    int cost = p switch { 1 => 8, 2 => 6, 4 => 5, _ => 4 };
                    RecipeIngredient[] recipe = tier.name == "Stone"
                        ? new[] { need("stone", "Stone", cost) }
                        : new[] { need(barId, $"{tier.name} Bar", cost) };
                    string actionId = $"smithing.{id}";
                    string actionName = p == 4 ? $"Forge {tier.name} Sword" : $"Forge {display}";
                    int xp = CraftXp[Math.Min(index, CraftXp.Length - 1)] * (p == 1 ? 3 : p == 4 ? 2 : 1);
                    action(smith, actionId, actionName, CraftLevels.Of(actionId), xp, output, p == 4 ? "Swords" : "Armor", 1, recipe);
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
                action(smith, $"smithing.{tool.Item1}", $"Forge {tool.Item2}", tool.Item1 switch { "iron_pickaxe" => 25, "iron_hatchet" => 26, _ => 24 }, 48, output, "Tools", 1,
                    need(tool.Item6, "Iron Bar", tool.Item7));
            }
        }

        private static void BuildWoodworking(SkillDefinition woodworking, SkillDefinition runecarving,
            GearFactory gear, ItemFactory item, CraftAction action, IngredientFactory need)
        {
            for (int w = 0; w < WoodTiers.Length - 1; w++)
            {
                var tier = WoodTiers[w];
                string logsName = $"{tier.name} Logs";
                string logsId = tier.itemId;
                int level = tier.level;
                // Stat step from the level, so the curve is the same as the old 14-wood ladder.
                int i = Mathf.RoundToInt(PachariSetup.TierPosition(level));
                string materialBar = tier.barId;

                string bowId = i == 0 ? "rough_bow" : i == 4 ? "oak_bow" : $"{tier.name.ToLowerInvariant()}_bow";
                string bowName = i == 0 ? "Roughwood Bow" : i == 4 ? "Oak Longbow" : $"{tier.name} Bow";
                var bow = gear(bowId, bowName, "ranged", EquipmentSlot.Tool, level, 2 + i * 2, 0, 12 + i * 9);
                action(woodworking, i == 0 ? "woodworking.rough_bow" : i == 4 ? "woodworking.oak_bow" : $"woodworking.{bowId}",
                    i == 0 ? "Shape Roughwood Bow" : i == 4 ? "Carve Oak Longbow" : $"Carve {bowName}", level,
                    CraftXp[i], bow, "Bows", 1, need(logsId, logsName, 5 + i / 2));

                string spearId = $"{tier.name.ToLowerInvariant()}_spear";
                var spear = gear(spearId, $"{tier.name} Spear", "melee", EquipmentSlot.Tool, level, SpearPower(level), 0, 10 + i * 8);
                RecipeIngredient[] spearRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 3), need("stone", "Stone") }
                    : new[] { need(logsId, logsName, 3 + i / 3), need(materialBar, materialBar == "stone" ? "Stone" : $"{tier.name} Bar") };
                action(woodworking, $"woodworking.{spearId}", $"Carve {tier.name} Spear", level,
                    CraftXp[i], spear, "Spears", 1, spearRecipe);

                // Runecarving makes the staffs. Their recipes keep the ids they had in Woodworking, for the saves.
                // The Birch recipe keeps its old action id (woodworking.ashen_staff) so saves that hold
                // it still work, but it now makes its own Birch Staff. Before, it made the Ash Staff,
                // which needs Magic 50.
                string staffId = $"{tier.name.ToLowerInvariant()}_staff";
                string staffName = tier.name == "Ash" ? "Ashen Staff" : $"{tier.name} Staff";
                var staff = gear(staffId, staffName, "magic", EquipmentSlot.Tool, level, StaffPower(level), 0, 12 + i * 9);
                action(runecarving, tier.name == "Birch" ? "woodworking.ashen_staff" : $"woodworking.{staffId}",
                    tier.name == "Ash" ? "Carve Ash Staff" : $"Carve {staffName}", level, CraftXp[i], staff, "Staves", 1,
                    need(logsId, logsName, 6 + i / 2));

                string crossbowId = $"{tier.name.ToLowerInvariant()}_crossbow";
                var crossbow = gear(crossbowId, $"{tier.name} Crossbow", "ranged", EquipmentSlot.Tool, level,
                    3 + i * 2, 0, 14 + i * 10);
                RecipeIngredient[] crossbowRecipe = string.IsNullOrEmpty(materialBar)
                    ? new[] { need(logsId, logsName, 5), need("stone", "Stone", 2) }
                    : new[] { need(logsId, logsName, 4 + i / 3), need(materialBar, materialBar == "stone" ? "Stone" : $"{tier.name} Bar", 2) };
                action(woodworking, $"woodworking.{crossbowId}", $"Assemble {tier.name} Crossbow", Math.Max(5, level),
                    CraftXp[i] + 3, crossbow, "Crossbows", 1, crossbowRecipe);

            }

            foreach (string kind in new[] { "bow", "spear", "staff", "crossbow" })
            {
                string owner = kind == "spear" ? "melee" : kind == "staff" ? "magic" : "ranged";
                string display = kind == "bow" ? "Starwood Longbow" : kind == "spear" ? "Starwood Spear" :
                    kind == "staff" ? "Starwood Staff" : "Starwood Crossbow";
                string id = $"starwood_{kind}";
                // The spear takes both hands: over time it does as much as the Worldheart greatsword.
                var weapon = gear(id, display, owner, EquipmentSlot.Tool, 95, kind == "spear" ? 45 : kind == "staff" ? StaffPower(95) : 32, 0, 300);
                string category = kind == "spear" ? "Spears" : kind == "staff" ? "Staves" : kind == "bow" ? "Bows" : "Crossbows";
                action(kind == "staff" ? runecarving : woodworking, $"woodworking.{id}", $"Shape {display}", 95, CraftXp[14] + 80,
                    weapon, category, 1, need("starwood_logs", "Starwood Logs", 12), need("worldheart_bar", "Worldheart Bar"));
            }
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

            AddMeal("fishermans_chowder", "Fish Soup for Eighteen", 10, 38, "fishing", 4, 2, 360,
                need("cooked_trout", "Cooked Trout"), need("potato", "Potato", 2));
            AddMeal("miners_handpie", "Miner's Handpie", 20, 72, "mining", 5, 2, 420,
                need("cooked_bass", "Cooked Bass"), need("wheat", "Wheat", 2), need("carrot", "Carrot"));
            AddMeal("forgefire_pie", "Forgefire Pie", 30, 118, "smithing", 5, 3, 480,
                need("cooked_bass", "Cooked Bass"), need("wheat", "Wheat", 2), need("potato", "Potato"));
            AddMeal("fletchers_pasty", "Fletcher's Pasty", 40, 176, "woodworking", 6, 2, 480,
                need("cooked_salmon", "Cooked Salmon"), need("carrot", "Carrot", 2), need("wheat", "Wheat"));
            AddMeal("moonpetal_roast", "Moonpetal Roast", 55, 270, "herbalism", 6, 3, 540,
                need("cooked_pike", "Cooked Pike"), need("corn", "Corn"), need("lavender", "Lavender"));
            AddMeal("wayfarers_stew", "Wayfarer's Stew", 70, 420, "woodcutting", 7, 3, 600,
                need("cooked_tuna", "Cooked Tuna"), need("cabbage", "Cabbage", 2), need("rosemary", "Rosemary"));
            AddMeal("harvest_medley", "Harvest Medley", 15, 58, "farming", 6, 0, 360,
                need("cooked_minnow", "Cooked Minnow"), need("wheat", "Wheat"), need("potato", "Potato"));
            AddMeal("starfall_banquet", "Banquet of the Free Sky", 99, 1550, "melee", 8, 3, 600,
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
                "smithing" => new[] { "Smelting", SkillAction.GlasswareCategory, "Arrowheads", "Bolt Heads", "Armor", "Swords", "Greatswords", MaceGenerator.Category, "Shields", "Necklaces", "Rings", "Tools" },
                "woodworking" => new[] { "Bows", "Crossbows", "Arrows", "Bolts", "Spears", FishingRodsCategory },
                "runecarving" => RunecarvingGenerator.Categories,
                "leatherworking" => new[] { "Armor", "Charms" },
                "alchemy" => new[] { HealthPotionsCategory, "Batch Brewing", "Fight Brews", "Work Brews", PotionsCategory },
                "weaving" => new[] { ThreadCategory, StringsCategory, ClothCategory, "Armor" },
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
            EconomyPricing.Apply(database); // sell-price rules: sticks and finished gear
            ItemTexts.Apply(database); // the story's texts, which no generator writes itself
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            database.ClearIndex();
            Debug.Log("Crafting progression is ready: tiered smithing, woodworking, runecarving and cooking recipes through level 99.");
        }
    }
}
