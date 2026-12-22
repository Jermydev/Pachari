using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the twelve secret recipes and what they make, on top of what is already there. Safe to run again, and nothing else
    /// is rebuilt. They go into each skill's own list of secret recipes, which is also how the database knows their items.
    /// Where each one is found stands in SecretRecipes.
    /// </summary>
    public static class SecretRecipeGenerator
    {
        private const string ItemsRoot = "Assets/Pachari/Data/Items", ActionsRoot = "Assets/Pachari/Data/Actions/Secret";

        private static SkillDatabase db;
        private static Dictionary<string, ItemDefinition> items;
        private static Dictionary<string, List<SkillAction>> made;

        [MenuItem("Pachari/Generate Secret Recipes")]
        public static void Generate()
        {
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            db.ClearIndex();
            items = db.AllItems.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            made = new Dictionary<string, List<SkillAction>>();
            Directory.CreateDirectory(ActionsRoot);
            AssetDatabase.Refresh();

            // Meals and drinks: for skills that had none of their own, as strong as the dishes of their level.
            Meal("weavers_honey_cakes", "Weaver's Honey Cakes", "cooking", 25, 44, "weaving", 5, 2, 420, "Sweet, sticky, and kept far away from the silk. Idda pretends that she can still see how many are left.", ("wheat", 2), ("chamomile", 1));
            Meal("night_watch_pie", "Night Watch Pie", "cooking", 58, 126, "ranged", 6, 2, 525, "Keeps hands steady and eyes open until morning.", ("raw_elk_meat", 1), ("wheat", 1), ("potato", 1));
            Meal("stargazer_tea", "Stargazer Tea", "alchemy", 42, 26, "magic", 6, 2, 480, "Best at midnight, with the window open.", ("moonpetal", 1), ("lavender", 1), ("mint", 1), ("water_bucket", 1), ("empty_bottle", 1));
            Meal("everbloom_tonic", "Everbloom Tonic", "alchemy", 62, 100, "farming", 7, 2, 540, "It wakes up tired soil, and tired farmers.", ("foxglove", 1), ("moonpetal", 1), ("cabbage", 1), ("water_bucket", 1), ("large_empty_bottle", 1));

            // Work gear, made once for hours of materials: between the uncommon and the rare pieces that can be found.
            Gear("ashkeepers_tongs", "Ashkeeper's Tongs", "smithing", 35, "smithing", EquipmentSlot.Accessory, 4, 1, 3, GearPerk.Save, 3, "Karn made them for the hot work. By now he no longer needs them.", ("silver_bar", 500), ("coal", 500));
            Gear("drowned_bell", "Drowned Bell", "smithing", 60, "fishing", EquipmentSlot.Accessory, 4, 1, 3, GearPerk.BigFish, 10, "Ring it under water and something always comes to look. The name inside is Maris.", ("bloodstone_bar", 450), ("stormweave_string", 90));
            Gear("wayfarers_stick", "Wayfarer's Stick", "woodworking", 25, "herbalism", EquipmentSlot.Accessory, 3, 1, 4, GearPerk.Seeds, 10, "It has walked further than you have.", ("oak_logs", 1200), ("hazel_sticks", 650));
            Gear("hollow_hart_flute", "Hollow Hart Flute", "woodworking", 62, "hunting", EquipmentSlot.Accessory, 4, 1, 3, GearPerk.Spare, 8, "The forest goes quiet and listens.", ("redwood_logs", 900), ("eagle_feather", 400));
            Gear("old_road_boots", "Old Road Boots", "leatherworking", 30, "woodcutting", EquipmentSlot.Boots, 3, 2, 1, GearPerk.Treasure, 20, "Nine carts went ahead of them.", ("deer_leather", 1200), ("silk_string", 180));
            Gear("ash_drake_gloves", "Ash Drake Gloves", "leatherworking", 50, "mining", EquipmentSlot.Accessory, 4, 1, 3, GearPerk.Gems, 5, "Hot rock feels like warm bread in these.", ("bear_leather", 570), ("obsidian_bar", 350));
            Gear("lantern_shawl", "Lantern Shawl", "weaving", 30, "cooking", EquipmentSlot.Chest, 3, 1, 0, GearPerk.Save, 3, "Warm light over the pots, even at midnight. Idda made the first one, with one end longer than the other.", ("silk_cloth", 350), ("deer_leather", 580));
            Gear("eclipse_coat", "Eclipse Coat", "weaving", 75, "alchemy", EquipmentSlot.Chest, 4, 1, 0, GearPerk.Double, 6, "Some brews only work in the dark. Bring your own.", ("spidersilk_cloth", 410), ("moose_leather", 370));

            foreach (var skill in db.Skills.Where(s => s != null && made.ContainsKey(s.Id)))
            {
                skill.EditorSetSecretActions(made[skill.Id].OrderBy(a => a.RequiredLevel));
                EditorUtility.SetDirty(skill);
            }
            db.ClearIndex();
            AssetDatabase.SaveAssets();
            Debug.Log("Secret recipes generated.");
        }

        private static void Meal(string id, string name, string skill, int level, int xp, string buffs, int xpPercent, int speed, int seconds, string words, params (string id, int count)[] needs) =>
            Make(id, name, skill, level, xp, words, i =>
            {
                i.EditorInit(id, name, skill == "alchemy" ? 2 + level * 7 / 4 : 4 + level * 2); // a tea is worth no more for its herbs than a potion
                i.EditorSetSkillBuff(buffs, xpPercent, speed, seconds);
            }, needs);

        private static void Gear(string id, string name, string skill, int level, string wornFor, EquipmentSlot slot, int xp, int speed, int yield, GearPerk perk, int amount, string words, params (string id, int count)[] needs) =>
            Make(id, name, skill, level, 40, words, i =>
            {
                i.EditorInitEquipment(id, name, 6000, wornFor, slot, xp, speed, yield);
                i.EditorSetGear(GearRarity.None, "", new[] { new GearPerkAmount(perk, amount) });
                i.EditorSetRequiredSkillLevel(level);
            }, needs);

        private static void Make(string id, string name, string skillId, int level, int xp, string words, Action<ItemDefinition> fill, (string id, int count)[] needs)
        {
            var item = Asset<ItemDefinition>($"{ItemsRoot}/{id}.asset");
            fill(item);
            item.EditorSetDescription(words);
            if (!PaintedIcons.Assign(item)) throw new InvalidOperationException("No icon for " + id);
            EditorUtility.SetDirty(item);

            var action = Asset<SkillAction>($"{ActionsRoot}/{id}.asset");
            action.EditorInit("secret." + id, "Make " + name, db.Get(skillId), level, 3f, xp, item);
            action.EditorSetRecipe(needs.Select(n => new RecipeIngredient(items.TryGetValue(n.id, out var need) ? need : throw new InvalidOperationException($"{id} needs {n.id}"), n.count)));
            action.EditorSetCategory(SkillAction.SecretCategory);
            EditorUtility.SetDirty(action);
            if (!made.TryGetValue(skillId, out var list)) made[skillId] = list = new List<SkillAction>();
            list.Add(action);
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); }
            return asset;
        }
    }
}
