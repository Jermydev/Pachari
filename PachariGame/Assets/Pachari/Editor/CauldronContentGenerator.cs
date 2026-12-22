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
    /// Sand, water, glass, bottles and everything Alchemy brews, from the list in CauldronContent.txt. Safe to run again: it only
    /// touches the goods and recipes in that list. What a brew does stands in Scripts/Game/Alchemy/Brews.cs.
    /// </summary>
    public static partial class ProgressionContentGenerator
    {
        private const string CauldronTable = "Assets/Pachari/Editor/CauldronContent.txt";
        private const string CauldronPictures = "Assets/Pachari/Resources/Pachari/Cauldrons";

        [MenuItem("Pachari/Generate Cauldron Content")]
        public static void GenerateCauldrons()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) { Debug.LogError("Create the default skills first."); return; }
            Debug.Log(ApplyCauldrons(database));
            AssetDatabase.SaveAssets();
            database.ClearIndex();
        }

        internal static string ApplyCauldrons(SkillDatabase database)
        {
            var rows = File.ReadAllLines(Path.GetFullPath(CauldronTable)).Where(l => l.Length > 0 && l[0] != '#')
                .Select(l => l.Split('|').Select(c => c.Trim()).ToArray()).ToList();
            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());

            var goods = rows.Where(r => r[0] == "item").ToList();
            WorkGearGenerator.MakeIcons(goods.Select(r => (r[1], r[1].EndsWith("_bucket") ? "Bucket" : r[1] == "glass" ? "Charm" : "Bottle", GearRarity.None)));
            foreach (var row in goods)
            {
                var item = GetItem(row[1], row[2], int.Parse(row[3]), items);
                item.EditorSetValue(int.Parse(row[3]));
                item.EditorSetDescription(row[4]);
                PaintedIcons.Assign(item);
                EditorUtility.SetDirty(item);
            }

            var made = new List<SkillAction>();
            foreach (var row in rows.Where(r => r[0] == "make"))
            {
                var skill = database.Get(row[1].Substring(0, row[1].IndexOf('.')));
                int level = int.Parse(row[3]), xp = int.Parse(row[4]);
                // A recipe that is there already keeps its file; new ones get one named after them.
                var action = skill.Actions.FirstOrDefault(a => a != null && a.Id == row[1])
                    ?? GetAction(skill, row[1], row[2], level, PachariSetup.ActionSeconds, xp, items[row[5]], quantity: int.Parse(row[6]));
                action.EditorSetRecipe(row[8] == "-" ? null : row[8].Split(',').Select(part => part.Trim().Split(':')).Select(p => new RecipeIngredient(items[p[0]], int.Parse(p[1]))));
                action.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                action.EditorSetCategory(row[7] == "-" ? "" : row[7]);
                EditorUtility.SetDirty(action);
                made.Add(action);
            }
            foreach (var group in made.GroupBy(a => a.Skill))
            {
                var all = group.Key.Actions.Where(a => a != null && !group.Contains(a)).Concat(group);
                // Sand and water stand before the first real vein and herb.
                group.Key.EditorSetActions(group.Key.Group == SkillGroup.Gathering
                    ? all.OrderBy(a => a.RequiredLevel).ThenBy(a => a.Xp).ToList()
                    : all.OrderBy(a => CraftCategoryOrder(group.Key.Id, a.Category)).ThenBy(a => a.RequiredLevel).ToList());
                EditorUtility.SetDirty(group.Key);
            }
            database.EditorSetCombatContent(database.EditorCatalog.Where(i => i != null).Concat(goods.Select(r => items[r[1]])).Distinct().ToList(),
                database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
            EditorUtility.SetDirty(database);
            database.ClearIndex();
            DrawCauldrons();
            return $"{goods.Count} goods and {made.Count} recipes for the cauldrons";
        }

        // TEMP pictures of the page, until the painted ones are put over the files.
        private static void DrawCauldrons()
        {
            EnsureFolder(CauldronPictures);
            foreach (var (name, colour) in new[] { ("cauldron_empty", GearRarity.None), ("cauldron_brewing", GearRarity.Uncommon), ("cauldron_ready", GearRarity.Legendary) })
            {
                string path = $"{CauldronPictures}/{name}.png";
                if (File.Exists(Path.GetFullPath(path))) continue;
                File.WriteAllBytes(Path.GetFullPath(path), WorkGearGenerator.Draw("Cauldron", colour));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path);
                importer.userData = PixelArtImporter.SmoothMarker;
                importer.SaveAndReimport();
            }
        }
    }
}
