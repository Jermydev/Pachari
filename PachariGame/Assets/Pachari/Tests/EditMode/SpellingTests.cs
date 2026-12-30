using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// The game is written in American English, and its skill is called Defense. In the code and in the saves it stays "defence": these names are never
    /// shown, and an older save or a friend with an older version knows no others.
    /// </summary>
    public class SpellingTests : PageTests
    {
        private static readonly Regex British = new(@"(?i)\b(defence|armour|colour|grey|honour|favour|labour|neighbour|harbour|travell(?:ed|er|ing)|centre|theatre|licence|jewell(?:er|ery)|plough\w*"
            + @"|mould|catalogue|cancell(?:ed|ing)|realis\w+|recognis\w+|organis\w+|apologis\w+|towards|afterwards|whilst|learnt|practis\w+|humour|rumour|vapour|valour|sabre|spectre|cosy)s?\b");
        private static string Root => Path.Combine(Application.dataPath, "Pachari");

        /// <summary>The words of a text in the code, without what is put into it.</summary>
        private static IEnumerable<string> Literals(string line)
        {
            line = Regex.Replace(line, @"\s//.*$", "");
            foreach (Match text in Regex.Matches(line, "\"((?:[^\"\\\\]|\\\\.)*)\""))
            {
                string words = text.Groups[1].Value;
                for (string before = null; before != words;) words = Regex.Replace(before = words, @"\{[^{}]*\}", "");
                yield return Regex.Replace(words, @"[{}].*?(?=\s|$)", "");
            }
        }

        // An id, a path or a list of words to search by; everything with a space or a capital at its beginning can be read.
        private static bool CanBeRead(string text) => (text.Contains(' ') || text.Length > 0 && char.IsUpper(text[0])) && !text.Contains('/') && !text.Contains('=');

        [Test]
        public void NoTextInTheCodeIsBritish()
        {
            var bad = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Root, "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) is "GamePages.cs" or "EverythingSearch.cs") continue; // words that a player may type
                int number = 0;
                foreach (string line in File.ReadLines(file))
                {
                    number++;
                    if (line.TrimStart().StartsWith("//") || line.Contains("[Tooltip")) continue;
                    foreach (string text in Literals(line).Where(CanBeRead)) if (British.IsMatch(text)) bad.Add($"{Path.GetFileName(file)}:{number}: {text}");
                    // Two texts in one: the inner one ends the outer for a simple reader, but the skill is always written with a capital.
                    if (Regex.IsMatch(line, "\"") && Regex.IsMatch(line, @"\bDefence\b")) bad.Add($"{Path.GetFileName(file)}:{number}: Defence");
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void NoNameOrDescriptionIsBritish()
        {
            var texts = database.AllItems.SelectMany(i => new[] { i.DisplayName, i.Description }).Concat(database.Skills.SelectMany(s => new[] { s.DisplayName, s.Description }))
                .Concat(database.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Select(a => a.DisplayName))
                .Concat(database.CombatAreas.SelectMany(a => a.Enemies.Select(e => e.DisplayName).Append(a.DisplayName).Append(a.Description)))
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy.DisplayName).Append(d.DisplayName).Append(d.Description)))
                .Concat(StoryPlaces.All().Select(t => t.text));
            Assert.IsEmpty(texts.Where(t => t != null && British.IsMatch(t)).ToList());
            foreach (string file in Directory.GetFiles(Path.Combine(Root, "UI"), "*.uxml", SearchOption.AllDirectories))
                foreach (Match text in Regex.Matches(File.ReadAllText(file), "(?:text|tooltip|label)=\"([^\"]*)\"")) StringAssert.DoesNotMatch(British.ToString(), text.Groups[1].Value, file);
            string docs = Path.Combine(Application.dataPath, "..", "..", "docs");
            foreach (string file in new[] { "steam_rich_presence.txt", "steam_store/page_text.md" }.Select(f => Path.Combine(docs, f)).Where(File.Exists))
                foreach (string line in File.ReadLines(file)) StringAssert.DoesNotMatch(British.ToString(), Regex.Replace(line, "\"#[^\"]*\"", ""), file);
        }

        [Test]
        public void TheSkillIsCalledDefenseAndKeepsItsId()
        {
            Assert.AreEqual("Defense", database.Get("defence").DisplayName);
            Assert.AreEqual("Defense", PachariLocalization.Get("skill.defence", "?"));
            var session = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database);
            session.Skills.SetXp("defence", XpTable.XpForLevel(42));
            string saved = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            StringAssert.Contains("\"defence\"", saved, "as in every save until now");
            Assert.AreEqual(42, GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(saved), database).Skills.GetLevel("defence"));
        }

        [Test]
        public void BothSpellingsAreFound()
        {
            var search = new EverythingSearch(Play(50, true), database);
            string[] Names(string typed) => search.Find(typed).Groups.SelectMany(g => g.Item2).Select(e => e.Name).ToArray();
            CollectionAssert.Contains(Names("Defense"), "Defense");
            CollectionAssert.AreEqual(Names("defense"), Names("Defence"));
            CollectionAssert.AreEqual(Names("saber"), Names("sabre"));
            Assert.IsNotEmpty(Names("saber"));
        }

        [Test]
        public void AChestFromADungeonShowsWhichOneItIsWhenItOpens([Values(1, 5)] int count)
        {
            Call("Bind", Play(99, false));
            var session = (GameSession)Get("currentSession");
            var journal = Resources.Load<Texture2D>("Pachari/Journal/treasure");
            Assert.IsNotNull(journal);
            bool effects = GameSettings.ScreenEffects;
            try
            {
                GameSettings.ScreenEffects = false; // open at once
                foreach (var chest in database.Dungeons.Select(d => d.Chest))
                {
                    session.Inventory.Add(chest.Id, count);
                    Call("OpenFromBank", chest.Id, count);
                    var window = root.Q("chest-window");
                    Assert.AreEqual((count > 1 ? $"{count} × " : "") + chest.DisplayName, window.Q<Label>(className: "chest-got__name").text);
                    if (!ChestPictures.HasOwn(chest.Id)) Assert.AreSame(chest.Icon, window.Q<Image>(className: "chest-got__chest").image, chest.Id);
                    Assert.IsNotEmpty(window.Query(className: "chest-got__find").ToList(), chest.Id);
                    Assert.IsFalse(window.Query<Image>().ToList().Any(i => i.image == journal));
                }
            }
            finally { GameSettings.ScreenEffects = effects; }
        }
    }
}
