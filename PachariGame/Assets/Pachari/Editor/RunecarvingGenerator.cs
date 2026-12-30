using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Editor
{
    /// <summary>
    /// Runecarving: one recipe for each of the 36 runes. Their levels, goods and XP all stand here. The staffs come from CraftingProgressionGenerator, the wands from
    /// MageGearGenerator and the work gear from WorkGearGenerator. Safe to run again: it only touches its own recipes.
    /// </summary>
    public static class RunecarvingGenerator
    {
        public const string SkillId = "runecarving";
        public static readonly string[] Elements = { "Fire", "Water", "Ice", "Earth", "Lightning", "Wind" };
        /// <summary>The kinds of recipes in the order of the page.</summary>
        public static readonly string[] Categories = Elements.Select(e => e + " Runes").Concat(new[] { "Staves", "Wands", WorkGearGenerator.RecipeCategory }).ToArray();

        /// <summary>
        /// The Runecarving level of each rune: a grade begins with fire, and every one or two levels the next element follows. Then about ten levels bring no new rune.
        /// A mage can cast with each of them as soon as they can carve it.
        /// </summary>
        public static readonly int[][] Levels =
        {
            new[] { 1, 3, 5, 7, 9, 11 }, new[] { 20, 21, 23, 24, 26, 27 }, new[] { 37, 38, 40, 41, 43, 44 },
            new[] { 54, 55, 57, 58, 60, 61 }, new[] { 71, 72, 74, 75, 77, 78 }, new[] { 88, 89, 91, 92, 94, 95 },
        };

        /// <summary>So many runes come from one craft, which takes so many seconds.</summary>
        public const int Bundle = 150;
        public const float Seconds = 3f;

        /// <summary>The stones of each grade, and the XP of one craft before the curve of the skill. Copper ore is so cheap in the Shop that with three of them the runes would sell for more.</summary>
        private static readonly (string stone, int count, int xp)[] Grades =
            { ("stone", 3, 20), ("copper_ore", 5, 26), ("quartz", 3, 36), ("obsidian", 3, 54), ("bloodstone", 3, 80), ("starmetal_ore", 3, 120) };

        /// <summary>What goes into the stone for each element.</summary>
        private static readonly (string id, int count)[] With =
            { ("pine_logs", 2), ("water_bucket", 6), ("mint", 2), ("sand_bucket", 6), ("nettle", 2), ("chicken_feather", 6) };

        [MenuItem("Pachari/Refresh Runecarving")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            var skill = PachariSetup.AddDefaultSkill(database, SkillId);
            var runes = new List<SkillAction>();
            for (int e = 0; e < Elements.Length; e++)
                for (int g = 0; g < Grades.Length; g++)
                {
                    string id = $"rune_{Elements[e].ToLowerInvariant()}_{g + 1}";
                    var rune = database.FindItem(id);
                    var recipe = GreatswordGenerator.Asset<SkillAction>("Assets/Pachari/Data/Actions/Runecarving", $"Carve Rune {Elements[e]} {g + 1}");
                    recipe.EditorInit($"{SkillId}.{id}", $"Carve {rune.DisplayName}s", skill, Levels[g][e], Seconds, Grades[g].xp, rune, Bundle);
                    recipe.EditorSetRecipe(new[] { new RecipeIngredient(database.FindItem(Grades[g].stone), Grades[g].count), new RecipeIngredient(database.FindItem(With[e].id), With[e].count) });
                    recipe.EditorSetCategory(Categories[e]);
                    EditorUtility.SetDirty(recipe);
                    runes.Add(recipe);
                }
            int Place(string category) => Array.IndexOf(Categories, category) is >= 0 and var place ? place : Categories.Length;
            skill.EditorSetActions(skill.Actions.Where(a => a != null && !runes.Contains(a)).Concat(runes).OrderBy(a => Place(a.Category)).ThenBy(a => a.RequiredLevel).ToList());
            EditorUtility.SetDirty(skill);
            database.ClearIndex();
        }
    }
}
