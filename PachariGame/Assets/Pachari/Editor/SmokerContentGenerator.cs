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
    /// The Smoker's food and the new meals, from the list in SmokerContent.txt. Safe to run again: it only touches what stands in that list.
    /// The recipes go into Cooking's waiting list (see NewTrees), not among those the players have.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        private const string SmokerTable = "Assets/Pachari/Editor/SmokerContent.txt";

        /// <summary>One line of the list. The wood is marked with "~".</summary>
        public sealed class SmokerRow
        {
            public string Id, Name, Helps, Tab, Text;
            public int Level, Xp, Speed, Seconds, Gold, OwnXp, XpOnTop;
            public List<(string item, int count, bool burns)> MadeOf;
            public string ActionId => "cooking." + Id;
            public string ActionName => Tab == SkillAction.SmokerCategory ? "Smoke " + Name.Replace("Smoked ", "") : "Prepare " + Name;
        }

        public static List<SmokerRow> ReadSmoker() => File.ReadAllLines(Path.GetFullPath(SmokerTable)).Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split('|').Select(c => c.Trim()).ToArray()).Select(c => new SmokerRow
            {
                Id = c[0], Name = c[1], Level = int.Parse(c[2]), Helps = c[3], Xp = int.Parse(c[4]), Speed = int.Parse(c[5]), Seconds = int.Parse(c[6]),
                Gold = int.Parse(c[7]), OwnXp = int.Parse(c[8]), XpOnTop = int.Parse(c[9]), Tab = c[10], Text = c[12],
                MadeOf = c[11].Split(',').Select(p => p.Trim().Split(':')).Select(p => (p[0].TrimStart('~'), int.Parse(p[1]), p[0][0] == '~')).ToList(),
            }).ToList();

        [MenuItem("Pachari/Generate Smoker Content")]
        public static void GenerateSmoker()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var cooking = database != null ? database.Get("cooking") : null;
            if (cooking == null) { Debug.LogError("Create the default skills first."); return; }
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>).Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var rows = ReadSmoker();
            foreach (var row in rows)
            {
                var food = GetItem(row.Id, row.Name, row.Gold, items);
                food.EditorSetValue(row.Gold);
                food.EditorSetSkillBuff(row.Helps, row.Xp, row.Speed, row.Seconds);
                food.EditorSetDescription(row.Text);
                EditorUtility.SetDirty(food);
            }
            var made = new List<SkillAction>();
            foreach (var row in rows)
            {
                // A recipe that is there already keeps its file; new ones get one named after them.
                var action = cooking.LaterActions.FirstOrDefault(a => a != null && a.Id == row.ActionId)
                    ?? GetAction(cooking, row.ActionId, row.ActionName, row.Level, PachariSetup.ActionSeconds, row.OwnXp, items[row.Id]);
                action.EditorSetRecipe(row.MadeOf.Select(m => m.burns ? RecipeIngredient.Fuel(items[m.item], m.count) : new RecipeIngredient(items[m.item], m.count)));
                action.EditorSetBalance(row.Level, PachariSetup.ActionSeconds, row.OwnXp);
                action.EditorSetXpBonusPercent(row.XpOnTop);
                action.EditorSetCategory(row.Tab);
                EditorUtility.SetDirty(action);
                made.Add(action);
            }
            cooking.EditorSetLaterActions(cooking.LaterActions.Where(a => a != null && !made.Contains(a)).Concat(made));
            EditorUtility.SetDirty(cooking);
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"{made.Count} recipes for the Smoker and the new meals");
        }
    }
}
