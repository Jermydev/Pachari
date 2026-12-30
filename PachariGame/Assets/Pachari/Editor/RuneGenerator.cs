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
    /// their pictures. How they are carved stands in RunecarvingGenerator.
    /// </summary>
    public static class RuneGenerator
    {
        /// <summary>
        /// For each grade the Magic level at which it can be cast with. One element after the other opens, a level or two apart, and about ten levels after the
        /// last of them the first one opens its next grade. Runecarving makes each of them at the same level: a test holds that nobody carves what they can't cast yet.
        /// </summary>
        private static readonly (CombatDamageType element, int[] magic)[] Elements =
        {
            (CombatDamageType.Fire,      new[] { 1, 20, 37, 54, 71, 88 }),
            (CombatDamageType.Water,     new[] { 3, 21, 38, 55, 72, 89 }),
            (CombatDamageType.Ice,       new[] { 5, 23, 40, 57, 74, 91 }),
            (CombatDamageType.Earth,     new[] { 7, 24, 41, 58, 75, 92 }),
            (CombatDamageType.Lightning, new[] { 9, 26, 43, 60, 77, 94 }),
            (CombatDamageType.Wind,      new[] { 11, 27, 44, 61, 78, 95 }),
        };

        /// <summary>The damage each grade adds in percent, and the gold for ten.</summary>
        private static readonly (int damage, int value)[] Grades = { (0, 1), (4, 2), (8, 4), (12, 6), (16, 10), (20, 20) };

        private const string Folder = "Assets/Pachari/Data/Equipment/magic";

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
            PaintedIcons.Assign(rune);
            EditorUtility.SetDirty(rune);
            return rune;
        }
    }
}
