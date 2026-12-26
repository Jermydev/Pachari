using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// A greatsword for every metal from copper on, made from the sword of that metal: worn at the same level, with the same power, twice the bars, work, XP and price.
    /// The stone sword stays alone, so the first evening is as it was. Safe to run again: it only sets its own items and recipes. What both hands do in a fight
    /// is in ClassBalance, and GreatswordTests measures it.
    /// </summary>
    public static class GreatswordGenerator
    {
        private static readonly string[] Metals = { "copper", "iron", "steel", "silver", "obsidian", "bloodstone", "cobalt", "starmetal", "aetherite", "worldheart" };
        internal const string GearFolder = "Assets/Pachari/Data/Equipment/melee", ActionFolder = "Assets/Pachari/Data/Actions/Smithing";
        public const string Category = "Greatswords";

        [MenuItem("Pachari/Refresh Greatswords")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            database.ClearIndex();
            var smithing = database.Get("smithing");
            foreach (string metal in Metals)
            {
                var recipe = database.FindAction($"smithing.{metal}_sword");
                var sword = recipe.Item;
                // The name goes with the metal: it can change, the id never does. The last metal is called Nightfall now.
                string id = $"{metal}_greatsword", name = metal == "worldheart" ? "Nightfall Greatsword" : sword.DisplayName.Replace(" Sword", " Greatsword"), file = $"{char.ToUpperInvariant(metal[0])}{metal.Substring(1)} Greatsword";
                var great = Asset<ItemDefinition>(GearFolder, file);
                great.EditorInitEquipment(id, name, sword.BaseValue * 2, "melee", EquipmentSlot.Tool, sword.SkillXpBonusPercent, sword.ActionSpeedBonusPercent, sword.YieldBonusPercent);
                great.EditorSetRequiredSkillLevel(sword.RequiredSkillLevel);
                great.EditorSetCombatStats(sword.CombatPower, 0);
                PaintedIcons.Assign(great);
                EditorUtility.SetDirty(great);
                AddItem(database, great);
                var forge = Asset<SkillAction>(ActionFolder, $"Forge {file}");
                forge.EditorInit($"smithing.{id}", $"Forge {name}", smithing, recipe.RequiredLevel, recipe.Duration * 2, Written(recipe) * 2, great);
                forge.EditorSetRecipe(recipe.Ingredients.Select(i => new RecipeIngredient(i.item, i.quantity * 2)).ToArray());
                forge.EditorSetCategory(Category);
                EditorUtility.SetDirty(forge);
                AddRecipe(smithing, forge);
            }
            database.ClearIndex();
        }

        // The XP as written in the recipe, before the curve and the pace are applied.
        internal static int Written(SkillAction action) => new SerializedObject(action).FindProperty("xp").intValue;

        internal static T Asset<T>(string folder, string name) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<T>(), path);
            return asset;
        }

        private static void AddItem(SkillDatabase database, ItemDefinition item)
        {
            var items = database.EditorCatalog.Where(i => i != null).ToList();
            if (items.Contains(item)) return;
            items.Add(item);
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
        }

        // Right behind the swords, in the order of their level.
        private static void AddRecipe(SkillDefinition skill, SkillAction recipe)
        {
            var actions = skill.Actions.Where(a => a != null && a != recipe).ToList();
            int at = actions.FindLastIndex(a => a.Category == Category && a.RequiredLevel <= recipe.RequiredLevel);
            if (at < 0) at = actions.FindIndex(a => a.Category == Category) - 1; // before the first of its kind
            if (at < 0) at = actions.FindLastIndex(a => a.Category == "Swords");
            actions.Insert(at + 1, recipe);
            if (actions.SequenceEqual(skill.Actions)) return;
            skill.EditorSetActions(actions);
            EditorUtility.SetDirty(skill);
        }
    }
}
