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
    /// The mage's one handed side: a wand at every step where there is a staff, made with Runecarving from the same logs. Safe to run again: it only sets
    /// its own items and recipes. What a wand does in a fight is in MageWeapons, and MageWeaponTests measures it beside the staff.
    /// </summary>
    public static class MageGearGenerator
    {
        // All numbers of a wand (power, logs, level, price, small bonuses) come from the staff of the same wood.
        private static readonly (string wood, string staffRecipe)[] Wands =
        {
            ("Pine", "woodworking.pine_staff"), ("Birch", "woodworking.ashen_staff"), ("Oak", "woodworking.oak_staff"),
            ("Yew", "woodworking.yew_staff"), ("Maple", "woodworking.maple_staff"), ("Ash", "woodworking.ash_staff"),
            ("Redwood", "woodworking.redwood_staff"), ("Cedar", "woodworking.cedar_staff"), ("Ironwood", "woodworking.ironwood_staff"),
            ("Elderwood", "woodworking.elderwood_staff"), ("Starwood", "woodworking.starwood_staff"),
        };

        private const string GearFolder = "Assets/Pachari/Data/Equipment/magic", ActionFolder = "Assets/Pachari/Data/Actions";

        [MenuItem("Pachari/Refresh Wands")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            database.ClearIndex();
            var runecarving = PachariSetup.AddDefaultSkill(database, RunecarvingGenerator.SkillId);
            foreach (var (wood, staffRecipe) in Wands)
            {
                var recipe = database.FindAction(staffRecipe);
                var staff = recipe.Item;
                string id = $"{wood.ToLowerInvariant()}_wand", name = wood == "Ash" ? "Ashen Wand" : $"{wood} Wand";
                var wand = Asset<ItemDefinition>(GearFolder, name);
                wand.EditorInitEquipment(id, Pachari.Game.ShownNames.Of(name), staff.BaseValue, "magic", EquipmentSlot.Tool, staff.SkillXpBonusPercent, staff.ActionSpeedBonusPercent, 0);
                wand.EditorSetRequiredSkillLevel(staff.RequiredSkillLevel);
                wand.EditorSetCombatStats(staff.CombatPower, 0);
                Finish(database, wand);
                var carve = Asset<SkillAction>(ActionFolder + "/Runecarving", $"Carve {wood} Wand");
                carve.EditorInit($"woodworking.{id}", $"Carve {Pachari.Game.ShownNames.Of(name)}", runecarving, recipe.RequiredLevel, recipe.Duration, Written(recipe), wand);
                carve.EditorSetRecipe(recipe.Ingredients);
                carve.EditorSetCategory("Wands");
                EditorUtility.SetDirty(carve);
                AddRecipe(runecarving, carve);
            }
            database.ClearIndex();
        }

        // The XP as written in the recipe, before the curve and the pace are applied.
        private static int Written(SkillAction action) => new SerializedObject(action).FindProperty("xp").intValue;

        private static T Asset<T>(string folder, string name) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<T>(), path);
            return asset;
        }

        private static void Finish(SkillDatabase database, ItemDefinition item)
        {
            PaintedIcons.Assign(item);
            EditorUtility.SetDirty(item);
            var items = database.EditorCatalog.Where(i => i != null).ToList();
            if (items.Contains(item)) return;
            items.Add(item);
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
        }

        // Beside the others of its kind, in the order of their level.
        private static void AddRecipe(SkillDefinition skill, SkillAction recipe)
        {
            var actions = skill.Actions.Where(a => a != null && a != recipe).ToList();
            int at = actions.FindLastIndex(a => a.Category == recipe.Category && a.RequiredLevel <= recipe.RequiredLevel);
            if (at < 0) at = actions.FindIndex(a => a.Category == recipe.Category) is >= 0 and var first ? first - 1 : actions.Count - 1;
            actions.Insert(at + 1, recipe);
            if (actions.SequenceEqual(skill.Actions)) return;
            skill.EditorSetActions(actions);
            EditorUtility.SetDirty(skill);
        }
    }
}
