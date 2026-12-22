using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The story pages: every one can be found by a player alone, the texts fit the game, and a save keeps them.</summary>
    public class StoryTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New() { var s = GameSession.CreateNew(0, "Reader", DateTime.UtcNow, database); s.Stories.Dice = new System.Random(5); return s; }
        private static StoryPage[] Pages => Stories.All.SelectMany(s => s.Pages).ToArray();

        [Test]
        public void FiveStoriesOfFivePagesInPlainWords()
        {
            Assert.AreEqual(5, Stories.All.Count);
            Assert.AreEqual(25, Stories.PageCount);
            foreach (var story in Stories.All)
            {
                Assert.AreEqual(5, story.Pages.Count, story.Id);
                var picture = Resources.Load<Texture2D>("Pachari/Stories/" + story.Id);
                Assert.IsNotNull(picture, story.Id);
                Assert.AreEqual((1024, 576), (picture.width, picture.height), story.Id);
            }
            foreach (var page in Pages)
            {
                int sentences = Regex.Matches(page.Text, @"[.?!](\s|$)").Count;
                Assert.That(sentences, Is.InRange(3, 10), page.Id);
                Assert.That(page.Text.Length, Is.InRange(120, 420), page.Id);
                Assert.That(page.Hint.Length, Is.InRange(15, 90), page.Id);
                foreach (string text in new[] { page.Text, page.Hint })
                    Assert.IsFalse(text.Any(c => c is '\u2013' or '\u2014' or ';'), page.Id);
            }
        }

        [Test]
        public void EveryPlaceOfAPageExistsAndItsHintNamesIt()
        {
            foreach (var page in Pages)
            {
                var place = Stories.PlaceOf(page);
                if (place.Group == SearchGroup.Pages) Assert.IsTrue(GamePages.All.Any(p => p.Id == place.Id), page.Id);
            }
            foreach (var page in Pages)
                switch (page.Source)
                {
                    case PageSource.Skill: Assert.IsNotNull(database.Get(page.Target), page.Id); break;
                    case PageSource.Area:
                        StringAssert.Contains(database.CombatAreas.First(a => a.Id == page.Target).DisplayName, page.Hint); break;
                    case PageSource.Dungeon:
                        StringAssert.Contains(database.Dungeons.First(d => d.Id == page.Target).DisplayName.Replace("The ", ""), page.Hint); break;
                    case PageSource.Raid:
                        Assert.IsNotNull(page.Target == RaidCatalog.Giant.Id ? RaidCatalog.Giant : RaidCatalog.Find(page.Target), page.Id);
                        Assert.That(page.Amount, Is.InRange(1, 25), "without a party there are the contracts: " + page.Id);
                        StringAssert.Contains($"{page.Amount} contracts", page.Hint); break;
                }
            CollectionAssert.AllItemsAreUnique(Pages.Select(p => (p.Source, p.Target)));
        }

        [Test]
        public void EveryPageCanBeFoundByAPlayerAlone()
        {
            var session = New();
            foreach (var page in Pages.Where(p => p.Source is PageSource.Skill or PageSource.Area))
                session.Stories.Work(page.Source == PageSource.Skill ? page.Target : "melee", page.Source == PageSource.Area ? page.Target : "x", 60 * 3600);
            foreach (var page in Pages.Where(p => p.Source == PageSource.Dungeon)) session.Stories.DungeonCleared(page.Target);
            for (int i = 0; i < 4; i++) session.Maps.AddPiece();
            session.Maps.Dig(session.Maps.Place.Id);
            StringAssert.Contains("The Old Road", session.Maps.LastFound.Extra);
            session.Stats.Add(GameStats.Contracts, 20);
            session.Stats.Add(GameStats.TownUpgrades, 5);
            typeof(EndlessTower).GetProperty(nameof(EndlessTower.BestFloor)).SetValue(session.Tower, 10);
            session.Stories.Check();
            Assert.AreEqual(Stories.PageCount, session.Stories.FoundCount, string.Join(", ", Pages.Where(p => !session.Stories.Has(p)).Select(p => p.Id)));
            session.Titles.Check();
            foreach (var story in Stories.All) Assert.IsTrue(session.Titles.IsEarned("story." + story.Id), story.Id);
        }

        [Test]
        public void ARealDungeonClearGivesItsPage()
        {
            var session = RaidSimulation.Crafted(database, 60);
            var dungeon = database.Dungeons.First(d => d.Id == "hobgoblin_camp");
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"), session.Combat.LastMessage);
            for (int i = 0; i < 40000 && session.Combat.DefeatedCount(dungeon.Id) == 0; i++) session.Combat.Tick(.25f);
            Assert.Greater(session.Combat.DefeatedCount(dungeon.Id), 0);
            Assert.IsTrue(session.Stories.Has(Stories.FindPage("old_road.1")));
        }

        [Test]
        public void ThePageOfASkillTakesAboutAnHourOpenOrAway()
        {
            double hours = 0;
            for (int i = 0; i < 400; i++)
            {
                var stories = New().Stories;
                stories.Dice = new System.Random(i);
                var page = Stories.FindPage("fall_of_pachari.2");
                while (!stories.Has(page)) { stories.Work("mining", "", 30); hours += 30 / 3600.0; }
            }
            Assert.AreEqual(Stories.HoursPerPage, hours / 400, .15);
            var away = New();
            Assert.IsTrue(away.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            var notes = new AwayNotes(away);
            var report = away.ApplyOfflineProgress(now, now.AddHours(40));
            notes.Finish(report);
            CollectionAssert.AreEqual(new[] { "fall_of_pachari.1" }, report.StoryPages);
        }

        [Test]
        public void ASaveKeepsThePagesAndAnOldProfileGetsWhatItHasEarnedInOneQuietLine()
        {
            var session = New();
            session.Stories.DungeonCleared("tidal_court");
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            Assert.IsTrue(back.Stories.Has(Stories.FindPage("five_keepers.2")));
            Assert.AreEqual(1, back.Stories.FoundCount);
            Assert.IsEmpty(back.LoadNotes);

            session.Stats.Add(GameStats.Contracts, 6);
            data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.storyPages.Clear();
            var old = GameSession.FromSave(0, data, database);
            int told = 0;
            old.Stories.Found += _ => told++;
            old.TickContent(1.1f);
            Assert.AreEqual((3, 0, 1), (old.Stories.FoundCount, told, old.LoadNotes.Count));
            data.storyPages.Add("nonsense.9");
            Assert.AreEqual(3, GameSession.FromSave(0, data, database).Stories.FoundCount);
        }
    }
}
