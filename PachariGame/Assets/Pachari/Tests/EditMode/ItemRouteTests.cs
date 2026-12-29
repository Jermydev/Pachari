using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Where every item comes from and what it is for, with a page behind each line.</summary>
    public class ItemRouteTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Routes", DateTime.UtcNow, database);
        }

        [Test]
        public void EveryItemSaysWhereItComesFrom()
        {
            // The better runes can't be made before it is decided where in Alchemy (RuneTests.NoRecipeMakesRunesYet).
            var silent = database.AllItems.Where(i => i != null && !(i.IsRune && i.AmmoDamagePercent > 0) && ItemRoutes.Sources(session, database, i).Count == 0).Select(i => i.Id).ToList();
            CollectionAssert.IsEmpty(silent, string.Join(", ", silent));
        }

        /// <summary>The peddler's own charm: its window said that nothing gives it now. It names him, his price and from which level on he has it.</summary>
        [Test]
        public void ThePeddlersCharmNamesHim()
        {
            var charm = database.FindItem("gloamward_charm");
            var line = ItemRoutes.Sources(session, database, charm).Single();
            Assert.AreEqual(("The Gloam Peddler, now and then", "375,000 gold, from Combat level 25", false), (line.Text, line.Note, line.Open));
            session.Skills.SetXp("melee", XpTable.XpForLevel(30));
            line = ItemRoutes.Sources(session, database, charm).Single();
            Assert.AreEqual(("375,000 gold", true), (line.Note, line.Open));
        }

        [Test]
        public void NoLineSaysAInFrontOfAVowel()
        {
            // "Open a Abyssal Coffer" stood in the window of everything that chest gives.
            var wrong = new System.Text.RegularExpressions.Regex("\\b[Aa] [AEIOU][a-z]");
            foreach (var item in database.AllItems.Where(i => i != null))
            {
                var said = ItemRoutes.Sources(session, database, item).Concat(ItemRoutes.Uses(session, database, item)).SelectMany(r => new[] { r.Text, r.Note })
                    .Concat(ItemCatalog.GetVisualProvenance(item, database).SelectMany(s => s.Entries).SelectMany(e => e.Details.Append(e.Name)));
                foreach (string line in said) Assert.IsFalse(wrong.IsMatch(line ?? ""), $"{item.Id}: {line}");
            }
            Assert.AreEqual("an Alchemy", ItemCatalog.WithArticle("Alchemy"));
            Assert.AreEqual("a Willow Rod", ItemCatalog.WithArticle("Willow Rod"));
            Assert.AreEqual("Bramble's Moonlit Rod", ItemCatalog.WithArticle("Bramble's Moonlit Rod"), "a thing of somebody needs no article");
            Assert.AreEqual("a Miner's Brew", ItemCatalog.WithArticle("Miner's Brew"));
            Assert.AreEqual("Karn's Ember Staff", ItemCatalog.WithThe("Karn's Ember Staff"));
            Assert.AreEqual("the Copper Helmet", ItemCatalog.WithThe("Copper Helmet"));
            Assert.AreEqual("the Lantern Warden", ItemCatalog.InText("The Lantern Warden"));
            Assert.AreEqual("Galeshriek", ItemCatalog.InText("Galeshriek"));
            foreach (var (name, text) in new[] { ("Sunken Mine", "the Sunken Mine"), ("The Hollow Throne", "the Hollow Throne"), ("Ghelbak's Camp", "Ghelbak's Camp"), ("Spiritwood Hollow", "Spiritwood Hollow"), ("Starfall Summit", "Starfall Summit") })
                Assert.AreEqual(text, ItemCatalog.DungeonInText(name));
        }

        [Test]
        public void EveryLineLeadsSomewhere()
        {
            var search = new EverythingSearch(session, database);
            foreach (var item in database.AllItems.Where(i => i != null))
                foreach (var route in ItemRoutes.Sources(session, database, item).Concat(ItemRoutes.Uses(session, database, item)))
                {
                    string where = $"{item.Id}: {route.Text}";
                    Assert.Greater(route.Text.Length, 2, where);
                    if (route.Link is not { } link) continue;
                    bool known = link.Group switch
                    {
                        SearchGroup.Skills => database.Get(link.Id) != null,
                        SearchGroup.Recipes => database.FindAction(link.Id) != null && database.Get(link.Extra) != null,
                        SearchGroup.Areas => database.CombatAreas.Any(a => a.Id == link.Id),
                        SearchGroup.Dungeons => link.Extra == "tower" || (link.Extra == "raid" ? RaidCatalog.Find(link.Id) != null : database.Dungeons.Any(d => d.Id == link.Id)),
                        SearchGroup.Pages => GamePages.Find(link.Id) != null || link.Id.StartsWith("equipment.") && database.Get(link.Id["equipment.".Length..]) != null,
                        _ => search.All.Any(e => e.Group == link.Group && e.Id == link.Id),
                    };
                    Assert.IsTrue(known, where);
                }
        }

        [Test]
        public void WhatCanBeDoneNowComesFirst()
        {
            var logs = ItemRoutes.Uses(session, database, database.FindItem("pine_logs"));
            Assert.IsTrue(logs[0].Open);
            Assert.IsTrue(logs.Any(r => r.Link?.Id == "woodworking.pine_staff"));
            int firstLocked = logs.FindIndex(r => !r.Open);
            if (firstLocked >= 0) Assert.IsTrue(logs.Skip(firstLocked).All(r => !r.Open));
            var ore = ItemRoutes.Sources(session, database, database.FindItem("iron_ore"));
            Assert.IsTrue(ore.Any(r => r.Link.Group == SearchGroup.Areas && r.Text.StartsWith("Goblin Scout") && r.Note.StartsWith("12%")));
            Assert.AreEqual("mining", ore.First(r => r.Text.Contains("Iron") && r.Note.StartsWith("Mining")).Link.Id, "a locked vein leads to the skill");
        }
    }
}
