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
    /// The five animals of December 2026, and the meals, brews and blankets made of their goods, from the list in AnimalContent.txt. Safe to run again: it only
    /// touches what stands in that list, and gives the goods their pictures as soon as those are there. Everything goes into the skills' lists of later animals
    /// (see NewAnimals), not among what the players have.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        private const string AnimalTable = "Assets/Pachari/Editor/AnimalContent.txt";

        public sealed class AnimalRow
        {
            public string Id, Name, Good, GoodName, Text, Meat, MeatName;
            public int Level, Xp, GoodGold, MeatGold;
            public string ActionId => "hunting." + Id;
        }

        /// <summary>A meal, a brew or a blanket. Only a meal helps a skill.</summary>
        public sealed class AnimalCraftRow
        {
            public string Id, Name, Skill, Button, Tab, Text, Helps = "";
            public int Level, Gold, OwnXp, XpOnTop, Xp, Speed, Seconds;
            public List<(string item, int count)> MadeOf;
            public string ActionId => Skill + "." + Id;
        }

        private static IEnumerable<string[]> AnimalLines(string kind) => File.ReadAllLines(Path.GetFullPath(AnimalTable))
            .Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('|').Select(c => c.Trim()).ToArray()).Where(c => c[0] == kind);

        private static List<(string, int)> Parts(string text) => text.Split(',').Select(p => p.Trim().Split(':')).Select(p => (p[0], int.Parse(p[1]))).ToList();

        public static List<AnimalRow> ReadAnimals() => AnimalLines("animal").Select(c => new AnimalRow
        {
            Id = c[1], Name = c[2], Level = int.Parse(c[3]), Xp = int.Parse(c[4]), Good = c[5], GoodName = c[6], GoodGold = int.Parse(c[7]), Text = c[8],
            Meat = c[9], MeatName = c[10], MeatGold = int.Parse(c[11]),
        }).ToList();

        public static List<AnimalCraftRow> ReadAnimalCrafts() => AnimalLines("meal").Select(c => new AnimalCraftRow
        {
            Id = c[1], Name = c[2], Skill = "cooking", Button = "Prepare " + c[2], Level = int.Parse(c[3]), Helps = c[4], Xp = int.Parse(c[5]), Speed = int.Parse(c[6]),
            Seconds = int.Parse(c[7]), Gold = int.Parse(c[8]), OwnXp = int.Parse(c[9]), XpOnTop = int.Parse(c[10]), Tab = "Hearty Recipes", MadeOf = Parts(c[11]), Text = c[12],
        }).Concat(AnimalLines("craft").Select(c => new AnimalCraftRow
        {
            Id = c[1], Name = c[2], Skill = c[3], Button = c[4], Level = int.Parse(c[5]), Gold = int.Parse(c[6]), OwnXp = int.Parse(c[7]), Tab = c[8], MadeOf = Parts(c[9]), Text = c[10],
        })).ToList();

        /// <summary>The recipes that take another good once the animals are there.</summary>
        public static List<(string recipe, string now, string before)> ReadAnimalSwaps() => AnimalLines("instead").Select(c => (c[1], c[2], c[3])).ToList();

        [MenuItem("Pachari/Generate Animal Content")]
        public static void GenerateAnimals()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null || database.Get("hunting") == null) { Debug.LogError("Create the default skills first."); return; }
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>).Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var made = new Dictionary<string, List<SkillAction>>();

            SkillAction Action(string skillId, string id, string button, int level, int xp, ItemDefinition gives)
            {
                var skill = database.Get(skillId);
                // What is there already keeps its file; new ones get one named after them.
                var action = skill.LaterAnimals.FirstOrDefault(a => a != null && a.Id == id) ?? GetAction(skill, id, button, level, PachariSetup.ActionSeconds, xp, gives);
                action.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                EditorUtility.SetDirty(action);
                if (!made.TryGetValue(skillId, out var list)) made[skillId] = list = new List<SkillAction>();
                list.Add(action);
                return action;
            }

            foreach (var row in ReadAnimals())
            {
                var good = HuntItem(row.Good, row.GoodName, row.GoodGold, items);
                var meat = HuntItem(row.Meat, row.MeatName, row.MeatGold, items);
                good.EditorSetDescription(row.Text);
                foreach (var (item, gold) in new[] { (good, row.GoodGold), (meat, row.MeatGold) })
                {
                    item.EditorSetValue(gold);
                    PaintedIcons.Assign(item);
                    EditorUtility.SetDirty(item);
                }
                Action("hunting", row.ActionId, "Hunt " + row.Name, row.Level, row.Xp, good).EditorSetByproducts(new[] { new RecipeIngredient(meat, 1) });
            }
            foreach (var row in ReadAnimalCrafts())
            {
                var item = GetItem(row.Id, row.Name, row.Gold, items);
                item.EditorSetValue(row.Gold);
                item.EditorSetDescription(row.Text);
                if (row.Helps != "") item.EditorSetSkillBuff(row.Helps, row.Xp, row.Speed, row.Seconds);
                PaintedIcons.Assign(item);
                EditorUtility.SetDirty(item);
                var action = Action(row.Skill, row.ActionId, row.Button, row.Level, row.OwnXp, item);
                action.EditorSetRecipe(row.MadeOf.Select(m => new RecipeIngredient(items[m.item], m.count)));
                action.EditorSetXpBonusPercent(row.XpOnTop);
                action.EditorSetCategory(row.Tab);
            }
            foreach (var (recipe, now, before) in ReadAnimalSwaps())
            {
                var action = database.FindAction(recipe);
                action.EditorSetLaterRecipe(action.EditorRecipeBefore.Select(i => i.item.Id == before ? new RecipeIngredient(items[now], i.quantity) : i));
                EditorUtility.SetDirty(action);
            }
            foreach (var (skillId, list) in made)
            {
                var skill = database.Get(skillId);
                skill.EditorSetLaterAnimals(list);
                EditorUtility.SetDirty(skill);
            }
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"{made.Values.Sum(l => l.Count)} animals and recipes of their goods");
        }
    }
}
