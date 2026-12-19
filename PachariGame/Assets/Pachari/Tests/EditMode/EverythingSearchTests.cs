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
                var results = search.Find(entry.Name, new HashSet<SearchGroup> { entry.Group });
                Assert.IsTrue(results.Groups.Any(g => g.entries.Contains(entry)), $"'{entry.Name}' does not find itself");
            }
        }

        [Test]
        public void BestMatchesComeFirstAndLongGroupsAreShort()
        {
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
            var search = Search;
            string Best(string text) => search.Find(text).Groups.SelectMany(g => g.entries).FirstOrDefault(e => e.Group == SearchGroup.Items)?.Name;
            Assert.AreEqual("Iron Bar", Best("IRON bar"));
            Assert.AreEqual("Iron Bar", Best("bar iron"));
            Assert.AreEqual(0, search.Find("   ").Count);
            Assert.AreEqual(0, search.Find("zzqqzz").Count);
        }

        [Test]
        public void MonsterDropsStayHiddenUntilFound()
        {
            var secret = EverythingSearch.SecretItems(session, database);
            Assert.Greater(secret.Count, 10, "a new player has found no drops");
            string id = secret.First(s => database.DungeonForChest(s) == null);
            Assert.IsFalse(Search.All.Any(e => e.Group == SearchGroup.Items && secret.Contains(e.Id)));
            Assert.AreEqual(secret.Count, Search.HiddenItems);
            session.Inventory.Add(id, 1);
            Assert.IsTrue(Search.All.Any(e => e.Group == SearchGroup.Items && e.Id == id));
            session.Inventory.TryRemove(id, 1);
            Assert.IsTrue(Search.All.Any(e => e.Group == SearchGroup.Items && e.Id == id), "found once is found for good");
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
