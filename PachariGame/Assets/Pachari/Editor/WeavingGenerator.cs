using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Weaving: fibre plants (Herbalism) are spun into thread. Thread is twisted into strings for
    /// Woodworking's bows, crossbows and fishing rods, or woven into cloth, and cloth is sewn into the
    /// Mage's armour. Cloth armour shares the forged and leather lines' ten milestones up to 90.
    /// Icons are Art/Icons/item_&lt;id&gt;.png.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        // Fibre plant, the fabric made from it, the Weaving level of its thread, string and cloth, and the
        // level of its armour set. Each plant's Herbalism level is in PachariSetup.ExtraGathering: the same
        // as the Weaving level, except Cotton, which is picked from level 3.
        internal static readonly (string plant, string fabric, int level, int armourLevel)[] Fibres =
        {
            ("Cotton",      "Cotton",      1,  1),
            ("Flax",        "Linen",       8, 10),
            ("Hemp",        "Hemp",       20, 20),
            ("Silk Cocoon", "Silk",       27, 30),
            ("Frostlace",   "Frostlace",  38, 40),
            ("Moonreed",    "Moonweave",  46, 50),
            ("Stormvine",   "Stormweave", 53, 60),
            ("Spidervine",  "Spidersilk", 68, 70),
            ("Voidlotus",   "Voidweave",  76, 80),
            ("Starsilk",    "Starsilk",   85, 90),
        };

        // Cloth per piece and its XP, as for leather (LeatherPieces).
        private static readonly (string piece, EquipmentSlot slot, int cloth, int xpHalves)[] ClothPieces =
        {
            ("Hood", EquipmentSlot.Helmet, 2, 2),
            ("Shoes", EquipmentSlot.Boots, 2, 2),
            ("Leggings", EquipmentSlot.Legs, 3, 3),
            ("Robe", EquipmentSlot.Chest, 4, 4),
        };

        public const string ThreadCategory = "Thread";
        public const string StringsCategory = "Strings";
        public const string ClothCategory = "Cloth";

        internal static string ThreadId(string fabric) => $"{PachariSetup.SlugId(fabric)}_thread";
        internal static string StringId(string fabric) => $"{PachariSetup.SlugId(fabric)}_string";
        internal static string ClothId(string fabric) => $"{PachariSetup.SlugId(fabric)}_cloth";
        /// <summary>"_cloth_" in the id is what makes a piece the Mage's (ItemDefinition.ArmourStyle).</summary>
        internal static string ClothArmourId(string fabric, string piece) => $"{ClothId(fabric)}_{piece.ToLowerInvariant()}";

        /// <summary>The fabric of the best string at or below a level; null below Linen. Cotton is too weak for a string.</summary>
        internal static string StringFabricFor(int level)
        {
            string best = null;
            foreach (var fibre in Fibres)
                if (fibre.level <= level && fibre.plant != "Cotton") best = fibre.fabric;
            return best;
        }

        /// <summary>Bows and crossbows from Linen's level up take one string of their level.</summary>
        private static RecipeIngredient[] WithString(string skillId, string category, int level, RecipeIngredient[] recipe,
            IngredientFactory need)
        {
            if (skillId != "woodworking" || (category != "Bows" && category != "Crossbows")) return recipe;
            string fabric = StringFabricFor(level);
            if (fabric == null || recipe.Any(r => r.item != null && r.item.Id == StringId(fabric))) return recipe;
            return recipe.Append(need(StringId(fabric), $"{fabric} String")).ToArray();
        }

        private static void BuildWeaving(SkillDefinition weaving, Dictionary<string, ItemDefinition> itemIndex,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            foreach (var (plant, fabric, level, armourLevel) in Fibres)
            {
                int craftXp = Mathf.RoundToInt(CraftXpAt(PachariSetup.TierPosition(level)));
                int plantValue = PachariSetup.GatheringValueAt(level);

                ItemDefinition Material(string id, string name, int value)
                {
                    var made = item(id, name, value);
                    made.EditorSetValue(value);
                    EditorUtility.SetDirty(made);
                    return made;
                }

                // Two plants make two threads, and two threads one string or one cloth.
                string threadName = $"{fabric} Thread";
                action(weaving, $"weaving.{ThreadId(fabric)}", $"Spin {threadName}", level, craftXp,
                    Material(ThreadId(fabric), threadName, plantValue * 3 / 2 + 1), ThreadCategory, 2,
                    need(PachariSetup.SlugId(plant), plant, 2));
                if (StringFabricFor(level) == fabric)
                    action(weaving, $"weaving.{StringId(fabric)}", $"Twist {fabric} String", level, craftXp,
                        Material(StringId(fabric), $"{fabric} String", plantValue * 4), StringsCategory, 1,
                        need(ThreadId(fabric), threadName, 2));
                action(weaving, $"weaving.{ClothId(fabric)}", $"Weave {fabric} Cloth", level, craftXp,
                    Material(ClothId(fabric), $"{fabric} Cloth", plantValue * 4), ClothCategory, 1,
                    need(ThreadId(fabric), threadName, 2));

                SewClothSet(weaving, itemIndex, action, need, fabric, armourLevel);
            }
            BuildWorldweave(weaving, itemIndex, item, action, need);
        }

        /// <summary>The four pieces of a cloth set: hood, shoes, leggings and robe, sewn from the fabric's cloth.</summary>
        private static void SewClothSet(SkillDefinition weaving, Dictionary<string, ItemDefinition> itemIndex,
            CraftAction action, IngredientFactory need, string fabric, int armourLevel)
        {
            float tier = ClothTier(armourLevel);
            foreach (var (piece, slot, cloth, xpHalves) in ClothPieces)
            {
                string id = ClothArmourId(fabric, piece), name = $"{fabric} {piece}";
                bool robe = slot == EquipmentSlot.Chest;
                // The lightest armour: less guard than leather, but its power strengthens spells.
                int guard = LightGuard(armourLevel, ClothGuardShare, 1 + Mathf.RoundToInt(tier * 1.4f), slot);
                int power = 1 + Mathf.RoundToInt(tier * .9f) + (robe ? 1 : 0);
                int value = 6 + Mathf.RoundToInt(tier * 8) + cloth * 2;
                var armour = GetGear(id, name, "defence", slot, 2 + armourLevel / 20, 1 + armourLevel / 30, 0, value, itemIndex);
                armour.EditorSetRequiredSkillLevel(armourLevel);
                armour.EditorSetCombatStats(power, guard);
                armour.EditorSetValue(value);
                EditorUtility.SetDirty(armour);
                var materials = new List<RecipeIngredient> { need(ClothId(fabric), $"{fabric} Cloth", cloth) };
                // The finest robes are trimmed with silk from the Abyss Weaver.
                if (robe && (fabric == "Starsilk" || fabric == WorldweaveFabric) && itemIndex.TryGetValue("rift_silk", out var riftSilk))
                    materials.Add(new RecipeIngredient(riftSilk, 2));
                action(weaving, $"weaving.{id}", $"Sew {name}", OutfitLevel(armourLevel, armour.EquipmentSlot),
                    Mathf.RoundToInt(CraftXpAt(PachariSetup.TierPosition(armourLevel)) * xpHalves / 2f), armour, "Armor", 1, materials.ToArray());
            }
        }

        public const string WorldweaveFabric = "Worldweave";
        public const int WorldweaveLevel = 95;

        /// <summary>How far up the stat curve (not the XP curve) a set sits. Level 95 is one step above the last tier (90), as Worldheart is above Aetherite.</summary>
        private static float ClothTier(int armourLevel) => PachariSetup.TierPosition(armourLevel) + (armourLevel >= WorldweaveLevel ? 1f : 0f);

        /// <summary>
        /// The Mage's level 95 set, to match the Knight's Worldheart and the Ranger's Thunderbird. It has no plant
        /// of its own: its cloth is woven from the top thread (Starsilk) and a Worldheart bar.
        /// </summary>
        private static void BuildWorldweave(SkillDefinition weaving, Dictionary<string, ItemDefinition> itemIndex,
            ItemFactory item, CraftAction action, IngredientFactory need)
        {
            int craftXp = Mathf.RoundToInt(CraftXpAt(PachariSetup.TierPosition(WorldweaveLevel)));
            var cloth = item(ClothId(WorldweaveFabric), $"{WorldweaveFabric} Cloth", PachariSetup.GatheringValueAt(WorldweaveLevel) * 4);
            cloth.EditorSetValue(PachariSetup.GatheringValueAt(WorldweaveLevel) * 4);
            EditorUtility.SetDirty(cloth);
            action(weaving, $"weaving.{ClothId(WorldweaveFabric)}", $"Weave {WorldweaveFabric} Cloth", WorldweaveLevel, craftXp,
                cloth, ClothCategory, 1, need(ThreadId("Starsilk"), "Starsilk Thread", 2), need("worldheart_bar", "Worldheart Bar"));
            SewClothSet(weaving, itemIndex, action, need, WorldweaveFabric, WorldweaveLevel);
        }

        /// <summary>
        /// Adds only the Worldweave cloth and set to Weaving, leaving every other recipe and item as it is
        /// (the full generator below would rebuild everything).
        /// </summary>
        [MenuItem("Pachari/Generate Worldweave Set")]
        public static void GenerateWorldweave()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var weaving = database != null ? database.Skills.SingleOrDefault(s => s != null && s.Id == "weaving") : null;
            if (weaving == null) { Debug.LogError("Generate Weaving first."); return; }
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var known = new HashSet<string>(items.Keys);
            var recipes = new List<SkillAction>();
            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, items);
            RecipeIngredient Need(string id, string name, int count = 1) => new(Item(id, name), count);
            SkillAction Action(SkillDefinition owner, string id, string name, int level, int xp, ItemDefinition output,
                string category, int quantity = 1, params RecipeIngredient[] ingredients)
            {
                var result = GetAction(owner, id, name, level, PachariSetup.ActionSeconds, xp, output, ingredients, null, 0, quantity);
                result.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                result.EditorSetCategory(category);
                recipes.Add(result);
                return result;
            }
            BuildWorldweave(weaving, items, Item, Action, Need);
            var ids = new HashSet<string>(recipes.Select(r => r.Id));
            weaving.EditorSetActions(weaving.Actions.Where(a => a != null && !ids.Contains(a.Id)).Concat(recipes)
                .OrderBy(a => CraftCategoryOrder(weaving.Id, a.Category)).ThenBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList());
            EditorUtility.SetDirty(weaving);
            foreach (var made in items.Values.Where(i => !known.Contains(i.Id))) EnsureItemIcon(made);
            database.EditorSetCombatContent(database.EditorCatalog.Where(i => i != null)
                .Concat(recipes.Select(a => a.Item)).Distinct().ToList(), database.CombatAreas, database.Dungeons,
                database.CombatBackdrop, database.DungeonBackdrop);
            EditorUtility.SetDirty(database);
            Pachari.Editor.EconomyPricing.Apply(database);
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"The Worldweave set is ready: {recipes.Count} recipes.");
        }

        /// <summary>
        /// Adds Weaving and its plants, gives bows and rods strings in place of twine, and removes what it
        /// replaced (ReplacedItems, RetiredItems), leaving every other recipe and item as it is.
        /// </summary>
        [MenuItem("Pachari/Generate Weaving")]
        public static void GenerateWeaving()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) { Debug.LogError("Create the default skills first."); return; }
            var weaving = PachariSetup.AddDefaultSkill(database, "weaving");
            PachariSetup.CreateGatheringActions("herbalism");

            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(item => item != null).GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());
            FishingContentGenerator.SetWormDrops(database.Skills.Single(s => s != null && s.Id == "herbalism"), id => items[id]);
            var known = new HashSet<string>(items.Keys);
            var recipes = new List<SkillAction>();

            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, items);
            RecipeIngredient Need(string id, string name, int count = 1) => new(Item(id, name), count);
            SkillAction Action(SkillDefinition owner, string id, string name, int level, int xp, ItemDefinition output,
                string category, int quantity = 1, params RecipeIngredient[] ingredients)
            {
                var result = GetAction(owner, id, name, level, PachariSetup.ActionSeconds, xp, output, ingredients, null, 0, quantity);
                result.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                result.EditorSetCategory(category);
                recipes.Add(result);
                return result;
            }

            weaving.EditorSetEquipment(BuildKit(weaving, items));
            BuildWeaving(weaving, items, Item, Action, Need);
            weaving.EditorSetActions(recipes.OrderBy(a => CraftCategoryOrder(weaving.Id, a.Category))
                .ThenBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList());
            EditorUtility.SetDirty(weaving);

            var woodworking = database.Skills.Single(s => s != null && s.Id == "woodworking");
            foreach (var recipe in woodworking.Actions.Where(a => a != null))
            {
                if (!recipe.Ingredients.Any(i => i.item != null && i.item.Id.EndsWith("_twine", StringComparison.Ordinal))) continue;
                string fabric = StringFabricFor(recipe.Item.IsEquipment ? recipe.Item.RequiredSkillLevel : recipe.RequiredLevel); // a rod is made at the level it is used at
                recipe.EditorSetRecipe(recipe.Ingredients.Select(i => i.item.Id.EndsWith("_twine", StringComparison.Ordinal)
                    ? Need(StringId(fabric), $"{fabric} String", i.quantity) : i).ToArray());
                EditorUtility.SetDirty(recipe);
            }
            foreach (var skill in database.Skills.Where(s => s != null && s.Actions.Any(a => a != null && UsesRetiredItem(a))))
            {
                skill.EditorSetActions(skill.Actions.Where(a => a != null && !UsesRetiredItem(a)).ToList());
                EditorUtility.SetDirty(skill);
            }

            foreach (var item in items.Values.Where(i => !known.Contains(i.Id)).ToList()) EnsureItemIcon(item);
            var made = recipes.Select(a => a.Item).Concat(weaving.EquipmentItems)
                .Concat(Fibres.Select(f => items[PachariSetup.SlugId(f.plant)]));
            database.EditorSetCombatContent(
                database.EditorCatalog.Where(i => i != null && !IsRetired(i.Id)).Concat(made).Distinct().ToList(),
                database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
            EditorUtility.SetDirty(database);
            Pachari.Editor.EconomyPricing.Apply(database); // sell-price rules: sticks and finished gear
            AssetDatabase.SaveAssets();

            // Nothing points at the old plants and twine any more.
            foreach (string path in AssetDatabase.FindAssets("t:SkillAction", new[] { ActionsRoot }).Select(AssetDatabase.GUIDToAssetPath)
                         .Where(p => UsesRetiredItem(AssetDatabase.LoadAssetAtPath<SkillAction>(p))).ToList())
                AssetDatabase.DeleteAsset(path);
            foreach (var old in items.Values.Where(i => IsRetired(i.Id)).ToList())
                AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(old));
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"Weaving is ready: {recipes.Count} recipes from {Fibres.Length} fibre plants.");
        }
    }
}
