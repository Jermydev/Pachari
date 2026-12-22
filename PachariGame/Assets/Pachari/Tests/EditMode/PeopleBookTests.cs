using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The people of the story in the journal: nobody and nothing shows before its act, what is new has a dot, and a save keeps what was read.</summary>
    public class PeopleBookTests
    {
        private static readonly (string, string, string, int, string)[] Table =
        {
            ("anna", "Anna", "wren", 0, "First."), ("anna", "Anna", "wren", 2, "Second."),
            ("old", "The Old Man", PeoplePages.NoPortrait, 1, "He has a lamp."), ("old", "Orm", "ansel", 2, "He has a name."),
        };
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = New();
        }

        private GameSession New() => GameSession.CreateNew(0, "Reader", new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), database);
        private static void Begin(GameSession game) { game.Fire.SawPrologue(); game.Fire.SawBeginning(); } // nobody was met before
        private PeopleBook Book() => new(session.Quests, Table);

        private void Finish(int act) => session.Quests.Restore(session.Quests.Definitions.Where(q => q.ActNumber <= act)
            .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);

        [Test]
        public void APersonComesWithTheirActAndGrows()
        {
            var book = Book();
            Assert.AreEqual("anna", book.Met.Single().Id);
            CollectionAssert.AreEqual(new[] { "First." }, book.Met[0].Texts);
            Finish(1);
            CollectionAssert.AreEqual(new[] { "anna", "old" }, book.Met.Select(p => p.Id));
            Assert.AreEqual(("The Old Man", "T"), (book.Met[1].Name, book.Met[1].FirstLetter));
            Finish(2);
            CollectionAssert.AreEqual(new[] { "First.", "Second." }, book.Met[0].Texts);
            Assert.AreEqual(("Orm", "ansel"), (book.Met[1].Name, book.Met[1].Portrait), "the newest name and face");
        }

        [Test]
        public void WhatIsNewHasADotUntilItIsRead()
        {
            var book = Book();
            Assert.IsTrue(book.HasAnyNews);
            book.Read(book.Met[0]);
            Assert.IsFalse(book.HasAnyNews);
            Finish(1);
            Assert.IsTrue(book.HasAnyNews);
            Assert.IsFalse(book.HasNews(book.Met[0]), "nothing new about her");
            Assert.IsTrue(book.HasNews(book.Met[1]));
            book.Read(book.Met[1]);
            Assert.IsFalse(book.HasAnyNews);
            Finish(2);
            Assert.IsTrue(book.Met.All(book.HasNews), "both have a new paragraph");
        }

        [Test]
        public void ASaveKeepsWhatWasRead()
        {
            Begin(session);
            session.People.Read(session.People.Met[0]);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            Assert.IsNotEmpty(data.peopleRead);
            var again = GameSession.FromSave(0, data, database);
            Assert.IsFalse(again.People.HasNews(again.People.Met[0]));
        }

        [Test]
        public void AnOlderSaveLoadsAndHasReadNothing()
        {
            Begin(session);
            foreach (var missing in new[] { null, new List<string>() })
            {
                var data = session.ToSaveData(DateTime.UtcNow);
                data.peopleRead = missing;
                var again = GameSession.FromSave(0, data, database);
                Assert.IsTrue(again.People.HasAnyNews);
                Assert.AreEqual(session.People.Met.Count, again.People.Met.Count);
            }
        }

        [Test]
        public void WhatWasWrittenAnewIsNewInAnOlderSaveAndTheAchievementStays()
        {
            Finish(12);
            foreach (var person in session.People.Met) session.People.Read(person);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            (data.version, data.achievementsEarned) = (SaveData.NewStoryVersion - 1, new List<string> { "people_all" });
            var again = GameSession.FromSave(0, data, database);
            Assert.IsTrue(again.People.Met.All(again.People.HasNews));
            Assert.IsTrue(again.Achievements.IsEarned("people_all"));
            again.People.Read(again.People.Met[0]);
            var later = GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), database);
            Assert.IsFalse(later.People.HasNews(later.People.Met[0]), "marked only once");
        }

        [Test]
        public void ThePagesOfTheStoryFitTheJournal()
        {
            foreach (var person in PeoplePages.All.GroupBy(p => p.id))
            {
                var acts = person.Select(p => p.afterAct).ToList();
                CollectionAssert.AreEqual(acts.OrderBy(a => a), acts, person.Key + ": in the order they open");
                CollectionAssert.AllItemsAreUnique(acts, person.Key + ": two of one act would be read as one");
            }
            foreach (var page in PeoplePages.All)
            {
                Assert.That(page.afterAct, Is.InRange(0, 12), page.id);
                Assert.IsNotEmpty(page.name, page.id);
                Assert.IsNotEmpty(page.text, page.id);
            }
        }

        [Test]
        public void WhoHasAPictureShowsItAndTheOthersHaveTheirLetter()
        {
            Finish(12);
            foreach (var person in new PeopleBook(session.Quests).Met)
            {
                bool painted = person.Portrait != PeoplePages.NoPortrait;
                Assert.AreEqual(painted, MainScreenController.PersonPortrait(person) != null, $"{person.Id}: the picture {person.Portrait}");
                var letter = MainScreenController.PersonFace(person).Q<Label>();
                Assert.AreEqual(painted ? null : person.Name.Substring(0, 1), letter?.text, person.Id);
            }
        }

        [Test]
        public void PeopleComeIntoTheJournalOneByOne()
        {
            var game = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            string Met() => string.Join(" ", game.People.Met.Select(p => p.Id).OrderBy(id => id));
            game.Quests.TakeNext();
            Assert.AreEqual("", Met(), "the story has not begun");
            Assert.IsFalse(game.People.HasAnyNews);
            Begin(game);
            Assert.AreEqual("ashe bramble town", Met(), "Wren has not said her name yet");
            Assert.IsTrue(game.People.HasAnyNews);
            foreach (var person in game.People.Met) game.People.Read(person);
            Assert.IsFalse(game.People.HasAnyNews);
            TownPeopleTests.ComeTo(game, "quest.mining.first-vein");
            Assert.AreEqual("ashe bramble hale marla town wren", Met());
            Assert.IsTrue(game.People.HasAnyNews, "a new page");
            game.People.Meet("bram");
            StringAssert.Contains("bram ", Met(), "seen on a visit");

            // It stays after a save, also for somebody who was only seen.
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(game.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(Met(), string.Join(" ", back.People.Met.Select(p => p.Id).OrderBy(id => id)));
            var old = game.ToSaveData(DateTime.UtcNow);
            old.version = SaveData.NewStoryVersion - 1;
            old.peopleMet = new List<string>();
            var once = GameSession.FromSave(0, old, database).People.Met.Select(p => p.Id).ToList();
            CollectionAssert.IsSubsetOf(PeoplePages.All.Where(p => p.afterAct == 0).Select(p => p.id).Distinct(), once, "whatever was open stays open");

            TownPeopleTests.ComeTo(game, game.Quests.Definitions.First(q => q.ActNumber == 2).Id);
            CollectionAssert.IsSubsetOf(PeoplePages.All.Where(p => p.afterAct <= 1).Select(p => p.id).Distinct(), game.People.Met.Select(p => p.Id), "by act 2 everybody has turned up");
        }
    }
}
