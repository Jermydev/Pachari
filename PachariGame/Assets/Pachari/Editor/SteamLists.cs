using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Pachari.Game;
using Pachari.Online;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Writes what has to be copied to the Steamworks page into the docs folder: the achievement table inside
    /// steam_setup.md and the file with the friends' texts. Run Pachari > Steam > Write the Steamworks lists after changing
    /// an achievement or a status text; a test says when they are out of date.
    /// </summary>
    public static class SteamLists
    {
        public const string Start = "<!-- achievement list: written by the game, do not edit by hand -->";
        public const string End = "<!-- end of the achievement list -->";
        // Steam shows these without their description until they are earned: later acts, and a small joke.
        private static readonly HashSet<string> Hidden = new() { "act_3", "act_4", "first_fall" };

        private static string Docs => Path.GetFullPath(Path.Combine(Application.dataPath, "../../docs"));
        public static string SetupPath => Path.Combine(Docs, "steam_setup.md");
        public static string TextsPath => Path.Combine(Docs, "steam_rich_presence.txt");

        [MenuItem("Pachari/Steam/Write the Steamworks lists")]
        public static void Write()
        {
            string setup = Plain(File.ReadAllText(SetupPath));
            int start = setup.IndexOf(Start, StringComparison.Ordinal), end = setup.IndexOf(End, StringComparison.Ordinal);
            File.WriteAllText(SetupPath, setup.Substring(0, start) + AchievementTable() + setup.Substring(end + End.Length));
            File.WriteAllText(TextsPath, FriendTexts());
        }

        public static string Plain(string text) => text.Replace("\r\n", "\n");

        public static string AchievementTable()
        {
            var table = new StringBuilder(Start + "\n\n| API name | Display name | Description | Hidden? |\n|---|---|---|---|\n");
            foreach (var a in AchievementCatalog.All)
                table.Append($"| `{a.SteamId}` | {a.Name} | {a.Text} | {(Hidden.Contains(a.Id) ? "Yes" : "No")} |\n");
            return table.Append("\n" + End).ToString();
        }

        /// <summary>The friends' texts in the form the Steamworks page takes.</summary>
        public static string FriendTexts()
        {
            var file = new StringBuilder("\"lang\"\n{\n\t\"english\"\n\t{\n\t\t\"tokens\"\n\t\t{\n");
            foreach (var pair in FriendStatus.Texts) file.Append($"\t\t\t\"{pair.Key}\"\t\"{pair.Value}\"\n");
            return file.Append("\t\t}\n\t}\n}\n").ToString();
        }
    }
}
