using System;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The 36 runes of a mage: six elements in six grades. All numbers of them stand here, and the names in AmmoWords. Safe to run again: it only sets its own items, and gives them
    /// their pictures as soon as those are there. How they are made is written down too, but no recipe is in the game yet (see <see cref="MakeRecipes"/>).
    /// </summary>
    public static class RuneGenerator
    {
        /// <summary>
        /// For each grade the Magic level at which it can be cast with, and the Alchemy level that will make it. The elements open their grades one after the other, so there is
        /// something new every few levels, and none is ever more than one grade ahead of the last. And what goes into the stone for this element.
        /// </summary>
        private static readonly (CombatDamageType element, int[] magic, int[] alchemy, string with, int count)[] Elements =
        {
            (CombatDamageType.Fire,      new[] { 1, 11, 29, 47, 64, 82 }, new[] { 1, 12, 29, 47, 65, 83 }, "pine_logs", 2),
            (CombatDamageType.Water,     new[] { 1, 14, 32, 49, 67, 86 }, new[] { 1, 14, 32, 49, 67, 86 }, "water_bucket", 6),
            (CombatDamageType.Ice,       new[] { 1, 17, 34, 53, 71, 89 }, new[] { 1, 17, 34, 53, 72, 89 }, "mint", 2),
            (CombatDamageType.Earth,     new[] { 1, 21, 38, 56, 73, 91 }, new[] { 1, 21, 39, 56, 73, 92 }, "sand_bucket", 6),
            (CombatDamageType.Lightning, new[] { 1, 23, 41, 58, 76, 94 }, new[] { 1, 23, 41, 59, 76, 94 }, "nettle", 2),
            (CombatDamageType.Wind,      new[] { 1, 26, 44, 61, 79, 97 }, new[] { 1, 26, 44, 62, 79, 97 }, "chicken_feather", 6),
        };

        /// <summary>The stone of each grade, the damage it adds in percent and the gold for ten.</summary>
        private static readonly (string stone, int damage, int value)[] Grades =
            { ("stone", 0, 1), ("copper_ore", 4, 2), ("quartz", 8, 4), ("obsidian", 12, 6), ("bloodstone", 16, 10), ("starmetal_ore", 20, 20) };

        private const string Folder = "Assets/Pachari/Data/Equipment/magic", RecipeFolder = "Assets/Pachari/Data/Actions/Alchemy";

        public static string IdOf(CombatDamageType element, int grade) => $"rune_{element.ToString().ToLowerInvariant()}_{grade}";

        [MenuItem("Pachari/Refresh Runes")]
        public static void Refresh()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var runes = Elements.SelectMany(e => Enumerable.Range(1, Grades.Length).Select(grade => Rune(e.element, e.magic[grade - 1], grade))).ToList();
            database.EditorSetCombatContent(database.EditorCatalog.Where(i => i != null).Concat(runes).Distinct().ToList(), database.CombatAreas, database.Dungeons,
                database.CombatBackdrop, database.DungeonBackdrop);
            AssetDatabase.SaveAssets();
        }

        private static ItemDefinition Rune(CombatDamageType element, int level, int grade)
        {
            var rune = GreatswordGenerator.Asset<ItemDefinition>(Folder, $"Rune {element} {grade}");
            rune.EditorInit(IdOf(element, grade), AmmoWords.RuneName(element, grade), Grades[grade - 1].value);
            rune.EditorSetAmmo(level, Grades[grade - 1].damage, "magic");
            // Until every stone is painted, the fire stone of the same grade stands in for the others.
            if (!PaintedIcons.Assign(rune)) rune.EditorSetIcon(AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Pachari/Art/Icons/item_{IdOf(CombatDamageType.Fire, grade)}.png"));
            EditorUtility.SetDirty(rune);
            return rune;
        }

        // ---- How they are made: nothing calls this yet. It waits for the decision where runes belong in Alchemy and how much XP they give. ----

        /// <summary>So many runes come from one craft, which takes so many seconds and so many stones.</summary>
        public const int Bundle = 150, Stones = 3;
        public const float Seconds = 3f;

        /// <summary>One recipe for every rune, for a list of its own.</summary>
        /// <param name="xpOf">The XP of one craft at this Alchemy level.</param>
        public static SkillAction[] MakeRecipes(SkillDatabase database, SkillDefinition alchemy, string category, Func<int, int> xpOf) =>
            Elements.SelectMany(e => Grades.Select((grade, i) =>
            {
                string id = IdOf(e.element, i + 1);
                var rune = database.FindItem(id);
                var recipe = GreatswordGenerator.Asset<SkillAction>(RecipeFolder, $"Make Rune {e.element} {i + 1}");
                recipe.EditorInit($"alchemy.{id}", $"Make {rune.DisplayName}s", alchemy, e.alchemy[i], Seconds, xpOf(e.alchemy[i]), rune, Bundle);
                recipe.EditorSetRecipe(new[] { new RecipeIngredient(database.FindItem(grade.stone), Stones), new RecipeIngredient(database.FindItem(e.with), e.count) });
                recipe.EditorSetCategory(category);
                EditorUtility.SetDirty(recipe);
                return recipe;
            })).ToArray();
    }
}
