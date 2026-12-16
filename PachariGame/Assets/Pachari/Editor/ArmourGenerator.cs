using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    public static partial class ProgressionContentGenerator
    {
        /// <summary>Re-applies the ores, bars, smithed gear and leather armour without regenerating everything else.</summary>
        [MenuItem("Pachari/Generate Ores and Armour")]
        public static void GenerateArmour()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) { Debug.LogError("Create the default skills first."); return; }
            PachariSetup.CreateGatheringActions("mining");

            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(item => item != null).GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());
            var made = new List<SkillAction>();

            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, items);
            RecipeIngredient Need(string id, string name, int count = 1) => new(Item(id, name), count);
            SkillAction Action(SkillDefinition owner, string id, string name, int level, int xp, ItemDefinition output,
                string category, int quantity = 1, params RecipeIngredient[] ingredients)
            {
                var result = GetAction(owner, id, name, level, PachariSetup.ActionSeconds, xp, output, ingredients, null, 0, quantity);
                result.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                result.EditorSetCategory(category);
                made.Add(result);
                return result;
            }

            var smithing = database.Skills.Single(s => s != null && s.Id == "smithing");
            var leatherworking = database.Skills.Single(s => s != null && s.Id == "leatherworking");
            BuildBars(smithing, Item, Action, Need);
            BuildSmithingGear(smithing, LevelledGear(items), Item, Action, Need);
            BuildLeatherworking(leatherworking, items, Item, Action, Need);
            foreach (var skill in new[] { smithing, leatherworking })
            {
                skill.EditorSetActions(skill.Actions.Where(a => a != null).Concat(made.Where(a => a.Skill == skill)).Distinct()
                    .OrderBy(a => CraftCategoryOrder(skill.Id, a.Category))
                    .ThenBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList());
                EditorUtility.SetDirty(skill);
            }

            var outputs = made.Select(a => a.Item)
                .Concat(database.Skills.Single(s => s != null && s.Id == "mining").Actions.Select(a => a.Item)).Distinct().ToList();
            foreach (var item in outputs) EnsureItemIcon(item);
            database.EditorSetCombatContent(database.EditorCatalog.Where(i => i != null).Concat(outputs).Distinct().ToList(),
                database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"Ores and armour are ready: {made.Count} recipes.");
        }
    }
}
