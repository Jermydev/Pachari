using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Puts the story's texts from ItemTexts.txt on goods and areas whose own generator writes none. The generators that make
    /// those goods call <see cref="Apply"/> at their end, so building the content again keeps the texts.
    /// </summary>
    public static class ItemTexts
    {
        private const string TablePath = "Assets/Pachari/Editor/ItemTexts.txt", AreaMark = "area:";

        /// <summary>The lines whose thing is in the game: not yet those of the weapons that wait for their picture.</summary>
        public static List<(string Id, bool IsArea, string Text)> Read() => ReadAll().Where(t => !WaitingGear.Contains(t.Id)).ToList();

        /// <summary>Every line of the list; an area is told apart from an item by IsArea.</summary>
        public static List<(string Id, bool IsArea, string Text)> ReadAll() =>
            File.ReadAllLines(Path.GetFullPath(TablePath)).Where(line => line.Contains(" | ") && !line.StartsWith("#")).Select(line =>
            {
                int cut = line.IndexOf(" | ", System.StringComparison.Ordinal);
                string id = line.Substring(0, cut).Trim(), text = line.Substring(cut + 3).Trim();
                return id.StartsWith(AreaMark) ? (id.Substring(AreaMark.Length), true, text) : (id, false, text);
            }).ToList();

        [MenuItem("Pachari/Refresh Item Texts")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            database.ClearIndex();
            foreach (var (id, isArea, text) in Read())
            {
                if (isArea)
                {
                    database.CombatAreas.FirstOrDefault(a => a.Id == id)?.EditorSetDescription(text);
                    continue;
                }
                var item = database.FindItem(id);
                if (item == null) { Debug.LogWarning($"ItemTexts.txt names {id}, and there is no such item."); continue; }
                item.EditorSetDescription(text);
                EditorUtility.SetDirty(item);
            }
            EditorUtility.SetDirty(database);
        }
    }
}
