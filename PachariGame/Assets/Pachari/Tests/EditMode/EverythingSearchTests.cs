using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The search box finds everything by name and keeps the game's secrets.</summary>
    public class EverythingSearchTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Search", DateTime.UtcNow, database);
        }

        private EverythingSearch Search => new(session, database);

        [Test]
        public void EveryGroupIsFoundByItsOwnNames()
        {
            var search = Search;
            foreach (SearchGroup group in Enum.GetValues(typeof(SearchGroup)))
                Assert.IsTrue(search.All.Any(e => e.Group == group), $"{group} is empty");
            foreach (var entry in search.All)
            {
                var results = search.Find(entry.RealName, new HashSet<SearchGroup> { entry.Group });
                Assert.IsTrue(results.Groups.Any(g => g.entries.Contains(entry)), $"'{entry.RealName}' does not find itself");
            }
        }

        [Test]
        public void BestMatchesComeFirstAndLongGroupsAreShort()
        {
            foreach (var item in database.AllItems) session.Statistics.RecordFound(item.Id);
            var search = Search;
            var results = search.Find("mining");
            Assert.AreEqual(SearchGroup.Skills, results.Groups[0].group);
            Assert.AreEqual("mining", results.Groups[0].entries[0].Id);
            var bars = search.Find("bar").Groups.First(g => g.group == SearchGroup.Items);
            Assert.AreEqual(EverythingSearch.MostPerGroup, bars.entries.Count);
            Assert.Greater(bars.more, 0);
            var whole = search.Find("bar", new[] { SearchGroup.Items }).Groups.First(g => g.group == SearchGroup.Items);
            Assert.AreEqual(0, whole.more);
            Assert.AreEqual(bars.entries.Count + bars.more, whole.entries.Count);
        }

        [Test]
        public void WordsMayComeInAnyOrderAndAnyCase()
        {
            session.Inventory.Add("iron_bar", 1);
            var search = Search;
            string Best(string text) => search.Find(text).Groups.SelectMany(g => g.entries).FirstOrDefault(e => e.Group == SearchGroup.Items)?.Name;
            Assert.AreEqual("Iron Bar", Best("IRON bar"));
            Assert.AreEqual("Iron Bar", Best("bar iron"));
            Assert.AreEqual(0, search.Find("   ").Count);
            Assert.AreEqual(0, search.Find("zzqqzz").Count);
        }

        [Test]
        public void AnItemIsUnknownUntilItIsFoundAndThenKnownForGood()
        {
            var item = database.AllItems.First(i => session.Finds.HintFor(i) == "Won in fights");
            SearchEntry Entry() => Search.All.Single(e => e.Group == SearchGroup.Items && e.Id == item.Id);
            Assert.AreEqual(("???", item.DisplayName), (Entry().Name, Entry().RealName));
            session.Inventory.Add(item.Id, 1);
            Assert.AreEqual(item.DisplayName, Entry().Name);
            session.Inventory.TryRemove(item.Id, 1);
            Assert.AreEqual(item.DisplayName, Entry().Name, "found once is found for good");
        }

        [Test]
        public void WhatIsUnknownStandsAtTheEndOfItsGroup()
        {
            foreach (string known in new[] { "iron_bar", "silver_bar" }) session.Inventory.Add(known, 1);
            var bars = Search.Find("bar", new[] { SearchGroup.Items }).Groups.First(g => g.group == SearchGroup.Items).entries;
            Assert.IsTrue(bars.Any(e => e.IsHidden) && bars.Any(e => !e.IsHidden));
            CollectionAssert.IsOrdered(bars.Select(e => e.IsHidden));
        }

        [Test]
        public void RecipesAboveTheLevelAreNotGivenAway()
        {
            var locked = database.Get("smithing").Actions.OrderByDescending(a => a.RequiredLevel).First();
            Assert.IsFalse(Search.All.Any(e => e.Group == SearchGroup.Recipes && e.Id == locked.Id));
            session.Skills.SetXp("smithing", XpTable.XpForLevel(locked.RequiredLevel));
            Assert.IsTrue(Search.All.Any(e => e.Group == SearchGroup.Recipes && e.Id == locked.Id));
        }
    }
}
