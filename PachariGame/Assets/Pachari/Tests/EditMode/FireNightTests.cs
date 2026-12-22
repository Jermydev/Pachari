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
    /// <summary>The nights at the fire: each waits from the moment its quest is claimed until it is seen, blocks nothing, and is no news in an older save.</summary>
    public class FireNightTests
    {
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = New("Reader");
        }

        private GameSession New(string name) => GameSession.CreateNew(0, name, new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), database);

        // A scene after the first quest of each of the first two acts that is not the last one of its act.
        private (int act, string, string, string, string, string)[] Table() => new[] { 1, 2 }
            .Select(act => (act, "quest:" + After(act).Id, "", $"Night {act}", "wren, bramble,none,ashe,ansel", "“Who is there?” asks Wren.\n\n“{name},” you say.")).ToArray();
        private QuestDefinition After(int act) => Quests.Definitions.First(q => q.ActNumber == act && !q.IsActFinal);

        private static QuestProgressEntry Claimed(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };
        private static QuestProgressEntry Ready(QuestDefinition q) => new() { id = q.Id, accepted = true, progress = q.Goal };

        // Everything before the quest is done, and it can be claimed.
        private void ComeTo(QuestDefinition quest) => Quests.Restore(Quests.Definitions.Where(q => q.Stop < quest.Stop).Select(Claimed).Append(Ready(quest)), 0);

        [Test]
        public void ANightComesWithItsClaimAndWaitsUntilItIsSeen()
        {
            ComeTo(After(1));
            var fire = new FireNights(Quests, Table());
            var came = new List<string>();
            fire.Came += scene => came.Add(scene.Title);
            Assert.IsNull(fire.Waiting);
            Assert.IsTrue(Quests.TryClaim(After(1).Id));
            CollectionAssert.AreEqual(new[] { "Night 1" }, came, "told once, though the board changes more often");
            Assert.AreEqual("Night 1", fire.Waiting.Title);
            fire.Saw(fire.Waiting);
            Assert.IsNull(fire.Waiting);
            Assert.IsTrue(fire.HasCome(fire.All[0]), "it stays in the journal");
        }

        [Test]
        public void NothingWaitsForANightAndTheOldestComesFirst()
        {
            ComeTo(After(2));
            var fire = new FireNights(Quests, Table());
            Assert.AreEqual("Night 1", fire.Waiting.Title);
            Assert.IsTrue(Quests.TryClaim(After(2).Id), "the story goes on with the first night unseen");
            Assert.AreEqual("Night 1", fire.Waiting.Title);
            fire.Saw(fire.Waiting);
            Assert.AreEqual("Night 2", fire.Waiting.Title);
        }

        [Test]
        public void AnActCanHaveTwoNightsAndTheyComeInTheOrderOfTheQuests()
        {
            var quests = Quests.Definitions.Where(q => q.ActNumber == 5 && !q.IsActFinal).ToList();
            QuestDefinition early = quests[0], late = quests[^1];
            Assert.Less(early.Stop, late.Stop);
            ComeTo(late);
            var fire = new FireNights(Quests, new[] { (5, "quest:" + late.Id, "Ashe", "Late", "ashe_helmet", "Text."), (5, "quest:" + early.Id, "", "Early", "", "Text.") });
            CollectionAssert.AreEqual(new[] { "Early", "Late" }, fire.All.Select(s => s.Title));
            CollectionAssert.AllItemsAreUnique(fire.All.Select(s => s.Id));
            Assert.IsTrue(Quests.TryClaim(late.Id));
            Assert.AreEqual("Early", fire.Waiting.Title);
            fire.Saw(fire.Waiting);
            Assert.AreEqual("Late", fire.Waiting.Title, "seeing one does not count for the other of its act");
            fire.Saw(fire.Waiting);
            Assert.IsNull(fire.Waiting);
        }

        [Test]
        public void ThreePortraitsAtMost()
        {
            CollectionAssert.AreEqual(new[] { "wren", "bramble", "ashe" }, new FireNights(Quests, Table()).All[0].Portraits);
            Assert.AreEqual("Veyra", MainScreenController.FaceName("veyra_before"));
            Assert.AreEqual("Wren", MainScreenController.FaceName("wren"));
        }

        [Test]
        public void ASaveKeepsWhatWasSeenAndWhatWaits()
        {
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber <= 2).Select(Claimed), 0);
            var fire = new FireNights(Quests, Table());
            fire.Saw(fire.Waiting);
            var data = new SaveData();
            fire.Save(data);
            data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            var again = new FireNights(Quests, Table());
            Assert.IsFalse(again.Restore(data));
            Assert.AreEqual("Night 2", again.Waiting.Title);
        }

        [Test]
        public void InAnOlderSaveNoNightWaitsAndOneLineTellsOfThem()
        {
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber <= 3).Select(Claimed), 0);
            var data = session.ToSaveData(DateTime.UtcNow);
            (data.version, data.fireSeen) = (SaveData.NewStoryVersion - 1, null);
            var again = GameSession.FromSave(0, data, database);
            Assert.IsNull(again.Fire.Waiting);
            Assert.IsTrue(again.Fire.All.Where(s => s.Act <= 3).All(again.Fire.HasCome));
            Assert.AreEqual(1, again.LoadNotes.Count(n => n.Contains("written anew")));
            var later = GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(0, later.LoadNotes.Count(n => n.Contains("written anew")), "only once");

            data = New("Fresh").ToSaveData(DateTime.UtcNow);
            data.version = SaveData.NewStoryVersion - 1;
            Assert.AreEqual(0, GameSession.FromSave(0, data, database).LoadNotes.Count(n => n.Contains("written anew")), "nothing to read again before the first quest");
        }

        [Test]
        public void WhoeverIsInTheOldStoryKeepsTheirPlaceAndCanReadAllOfItInTheJournal()
        {
            foreach (var step in Quests.Definitions.GroupBy(q => q.Stop).ToList())
            {
                var here = step.First();
                Quests.Restore(Quests.Definitions.Where(q => q.Stop < step.Key).Select(Claimed).Append(new QuestProgressEntry { id = here.Id, accepted = true, progress = here.Goal / 2 }), 0);
                var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
                (data.version, data.fireSeen) = (SaveData.NewStoryVersion - 1, new List<string>());
                var again = GameSession.FromSave(0, data, database);
                Assert.AreEqual(session.Gold, again.Gold);
                Assert.AreEqual(Quests.CurrentStop, again.Quests.CurrentStop, here.Id);
                CollectionAssert.AreEqual(Quests.AllProgress.Select(p => (p.id, p.accepted, p.claimed, p.progress)), again.Quests.AllProgress.Select(p => (p.id, p.accepted, p.claimed, p.progress)), here.Id);
                Assert.IsNull(again.Fire.Waiting, here.Id + ": nothing is in the way");
                Assert.IsFalse(again.Fire.BeginningWaits);
                Assert.AreEqual(step.Key > 1 ? 1 : 0, again.LoadNotes.Count(n => n == "The story has been written anew. You can read it from the beginning in the journal."), here.Id);
                foreach (var page in again.Fire.All) Assert.AreEqual(page.Act < here.ActNumber, page.Act < here.ActNumber && again.Fire.HasCome(page), $"{here.Id}: {page.Title}");
                var later = GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), database);
                Assert.AreEqual(0, later.LoadNotes.Count(n => n.Contains("written anew")), "told once");
            }
        }

        [Test]
        public void AnEndThatWasNotReadYetInAnOldSaveComesWithItsPages()
        {
            Finish(11);
            Quests.RestoreActNews(11);
            var data = session.ToSaveData(DateTime.UtcNow);
            (data.version, data.fireSeen) = (SaveData.NewStoryVersion - 1, null);
            var again = GameSession.FromSave(0, data, database);
            Assert.AreEqual(11, again.Quests.ActNews);
            Assert.IsEmpty(again.Fire.UnreadBeforeEndOf(11));
            var page = again.Fire.AtEndOf(11).Single();
            Assert.IsFalse(again.Fire.IsBehind(page));
        }

        /// <summary>The nights that the update lets an older save go past are not read by that: the achievement comes when they were read in the journal.</summary>
        [Test]
        public void TheAchievementOfTheNightsIsNotGivenByTheUpdate()
        {
            Finish(12);
            var data = session.ToSaveData(DateTime.UtcNow);
            var old = session.Fire.All.First(p => p.IsNight);
            (data.version, data.fireSeen) = (SaveData.NewStoryVersion - 1, new List<string> { old.Id });
            var again = GameSession.FromSave(0, data, database);
            Assert.IsNull(again.Fire.Waiting);
            Assert.AreEqual(1, again.Fire.NightsSeen, "the one that was read then");
            again.Achievements.Check();
            Assert.IsFalse(again.Achievements.IsEarned("nights_all"));
            again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(again.ToSaveData(DateTime.UtcNow))), database);
            Assert.IsNull(again.Fire.Waiting, "also after the next start");
            Assert.AreEqual(1, again.Fire.NightsSeen);
            foreach (var page in again.Fire.All) again.Fire.Saw(page);
            again.Achievements.Check();
            Assert.IsTrue(again.Achievements.IsEarned("nights_all"));

            data.achievementsEarned = new List<string> { "nights_all" };
            Assert.IsTrue(GameSession.FromSave(0, data, database).Achievements.IsEarned("nights_all"), "who has it keeps it");
        }

        [Test]
        public void TheSearchKnowsANightOnlyAfterItCame()
        {
            var scene = session.Fire.All[0];
            bool Finds() => new EverythingSearch(session, database).All.Any(e => e.Id == scene.Id && e.Name == scene.Title && e.Extra == EverythingSearch.FireKey);
            Assert.IsFalse(Finds());
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber <= scene.Act).Select(Claimed), 0);
            Assert.IsTrue(Finds());
            Assert.AreSame(scene, session.Fire.Find(scene.Id));
        }

        // ---- When a page comes ----

        private FireNights Pages(params (int, string, string, string, string, string)[] table) => new(Quests, table);
        private static (int, string, string, string, string, string) Page(int act, string when, string title, string about = "Wren") => (act, when, about, title, "", "Text.");
        private void Finish(int act) => Quests.Restore(Quests.Definitions.Where(q => q.ActNumber <= act).Select(Claimed), 0);

        [Test]
        public void APageOfAStepComesWhenEveryQuestOfTheStepIsDone()
        {
            var step = Quests.Definitions.Where(q => q.ActNumber == 3).GroupBy(q => q.Stop).First().ToList();
            Assert.Greater(step.Count, 1);
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < step[0].Stop).Select(Claimed).Concat(step.Select(Ready)), 0);
            var fire = Pages(Page(3, "step:3.1", "The List"));
            var came = 0;
            fire.Came += _ => came++;
            foreach (var quest in step.AsEnumerable().Reverse())
            {
                Assert.IsNull(fire.Waiting, "not after one of them");
                Assert.IsTrue(Quests.TryClaim(quest.Id));
            }
            Assert.AreEqual((1, "The List"), (came, fire.Waiting?.Title));
            Assert.AreEqual(step[^1].Id, fire.All[0].AfterQuestId, "in the journal it stands behind the whole step");
        }

        [Test]
        public void APageThatFollowsAnotherOneWaitsBehindItAndOpensWithIt()
        {
            ComeTo(After(2));
            var fire = Pages(Page(2, "quest:" + After(2).Id, "First", ""), Page(2, "after:First", "Second"));
            Assert.IsNull(fire.Waiting);
            Assert.IsTrue(Quests.TryClaim(After(2).Id));
            Assert.AreEqual("First", fire.Waiting.Title);
            Assert.AreSame(fire.All[1], fire.Following(fire.All[0]));
            Assert.IsNull(fire.Following(fire.All[1]));
            fire.Saw(fire.Waiting);
            Assert.AreEqual("Second", fire.Waiting.Title, "who closed the game between them finds the second one");
        }

        [Test]
        public void ThePagesOfAnEndAndABeginningComeWithTheWindowOfTheAct()
        {
            var last = Quests.Definitions.First(q => q.ActNumber == 2 && q.IsActFinal);
            ComeTo(last);
            var early = Quests.Definitions.First(q => q.ActNumber == 2);
            var fire = Pages(Page(3, "start:3", "Morning"), Page(2, "end:2", "Late"), Page(2, "after:Late", "Later"), Page(2, "quest:" + early.Id, "Early"));
            CollectionAssert.AreEqual(new[] { "Early", "Late", "Later", "Morning" }, fire.All.Select(p => p.Title), "the order of the story");
            Assert.IsTrue(Quests.TryClaim(last.Id));
            Assert.AreEqual(2, Quests.ActNews);
            Assert.IsNull(fire.Waiting, "the window of the act brings them all");
            CollectionAssert.AreEqual(new[] { "Early" }, fire.UnreadBeforeEndOf(2).Select(p => p.Title), "what was not read comes before the end");
            CollectionAssert.AreEqual(new[] { "Late", "Later" }, fire.AtEndOf(2).Select(p => p.Title));
            CollectionAssert.AreEqual(new[] { "Morning" }, fire.AtBeginningOf(3).Select(p => p.Title));
            Quests.ActSeen();
            Assert.AreEqual("Early", fire.Waiting.Title);
        }

        [Test]
        public void TheBeginningOfTheStoryIsToldOnceAndOnlyInANewGame()
        {
            Assert.IsTrue(session.Fire.BeginningWaits);
            session.Fire.SawBeginning();
            var again = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.IsFalse(again.Fire.BeginningWaits);
            var data = New("Older").ToSaveData(DateTime.UtcNow);
            data.version = SaveData.NewStoryVersion - 1;
            Assert.IsFalse(GameSession.FromSave(0, data, database).Fire.BeginningWaits);
            var third = New("Third");
            third.Quests.Restore(third.Quests.Definitions.Where(q => q.ActNumber <= 1).Select(Claimed), 0);
            Assert.IsFalse(third.Fire.BeginningWaits, "act 1 is over");
        }

        [Test]
        public void ThePrologueComesOnceAndOnlyInANewGame()
        {
            Assert.IsTrue(session.Fire.PrologueWaits);
            Assert.IsTrue(GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database).Fire.PrologueWaits, "closed in the middle of it: from the beginning again");
            session.Fire.SawPrologue();
            var again = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);
            Assert.IsFalse(again.Fire.PrologueWaits);
            Assert.IsTrue(again.Fire.BeginningWaits, "the first act begins at the Quest Board");
            var data = New("Older").ToSaveData(DateTime.UtcNow);
            data.version = SaveData.NewStoryVersion - 1;
            Assert.IsFalse(GameSession.FromSave(0, data, database).Fire.PrologueWaits);
        }

        [Test]
        public void APageSaysWhomItIsAbout()
        {
            var fire = Pages(Page(2, "end:2", "A"), Page(2, "after:A", "B", ""), Page(2, "after:B", "C", FireScenes.Last));
            CollectionAssert.AreEqual(new[] { "A page about Wren", "A night at the fire", "The last page" }, fire.All.Select(p => p.Kind));
            Assert.AreEqual(1, fire.NightCount);
        }

        [Test]
        public void ThePagesOfTheStoryStandInOneOrderAndHaveTheirPictures()
        {
            var fire = session.Fire;
            Assert.AreEqual(FireScenes.All.Count, fire.All.Count);
            CollectionAssert.AreEqual(FireScenes.All.Select(s => s.title), fire.All.Select(s => s.Title), "the table is written in the order in which the story is told");
            CollectionAssert.AllItemsAreUnique(fire.All.Select(s => s.Id));
            CollectionAssert.AllItemsAreUnique(fire.All.Select(s => s.Title));
            foreach (var scene in fire.All)
            {
                if (!scene.IsAtBeginning) Assert.AreEqual(scene.Act, Quests.Definitions.Single(q => q.Id == scene.AfterQuestId).ActNumber, scene.Title);
                Assert.That(scene.Title.Length, Is.InRange(3, 60), scene.Title);
                Assert.IsNotEmpty(BookText.Paragraphs(scene.Text), scene.Title);
                foreach (string portrait in scene.Portraits)
                    Assert.IsNotNull(MainScreenController.PersonPortrait(new PersonPage { Portrait = portrait }), $"{scene.Title}: {portrait}");
            }
            // Read from the first to the last, everything is told once and nothing is left.
            Finish(12);
            var told = new List<string>();
            while (fire.Waiting is { } page) { told.Add(page.Title); fire.Saw(page); }
            CollectionAssert.AreEqual(FireScenes.All.Select(s => s.title), told);
        }

        // ---- The player's name ----

        [Test]
        public void TheNameStandsInTheTextAndNeverInTheSave()
        {
            Assert.AreEqual("“Pace,” she says.", StoryName.Put("“{name},” she says.", "Pace"));
            Assert.AreEqual("No name here.", StoryName.Put("No name here.", "Pace"));
            Assert.IsNull(StoryName.Put(null, "Pace"));
            var data = session.ToSaveData(DateTime.UtcNow);
            data.profileName = "";
            string saved = JsonUtility.ToJson(data);
            StringAssert.DoesNotContain("Reader", saved);
            StringAssert.DoesNotContain(StoryName.Token, saved);
        }

        [Test]
        public void AnyNameIsSafe()
        {
            foreach (string name in new[] { "<b>Bold</b>", "Tom & <color=red>", "</noparse>", "{name}", "a\\nb", "“Quote”" })
            {
                var label = BookText.Page("“{name}?” asks Wren.", "stories__text", name).Q<Label>();
                Assert.IsFalse(label.enableRichText, name);
                Assert.AreEqual($"“{name}?” asks Wren.", label.text);
            }
            Assert.AreEqual("friend", StoryName.Clean("  \n "));
            Assert.AreEqual("friend", StoryName.Clean(null));
            Assert.AreEqual("Two Lines", StoryName.Clean("Two\nLines"));
            Assert.AreEqual(StoryName.Longest, StoryName.Clean(new string('w', 300)).Length);
            string pictures = StoryName.Clean(string.Concat(Enumerable.Repeat("\U0001F525", 40)));
            Assert.LessOrEqual(pictures.Length, StoryName.Longest);
            Assert.IsFalse(char.IsHighSurrogate(pictures[^2]));
        }

        [Test]
        public void AParagraphIsPartedBeforeTheNameIsPutIn()
        {
            var page = BookText.Page("{name} puts a log on the fire.\n\nNobody speaks.", "stories__text", "\"Ace\"");
            Assert.AreEqual(2, page.childCount);
            Assert.AreEqual("\"Ace\" puts a log on the fire.", ((Label)page[0]).text);
        }

        [Test]
        public void ThePageAboutThePlayerHasTheirNameAndLetter()
        {
            var table = new[] { ("you", StoryName.Token, PeoplePages.NoPortrait, 0, "What do they say about {name}?") };
            var you = new PeopleBook(Quests, table, "pace").Met.Single();
            Assert.AreEqual(("pace", "P"), (you.Name, you.FirstLetter));
        }

        [Test]
        public void TheNameIsOnlyWhereItIsReplaced()
        {
            foreach (var quest in Quests.Definitions)
                foreach (string text in new[] { quest.Title, quest.ActTitle }) StringAssert.DoesNotContain(StoryName.Token, text, quest.Id);
            foreach (var page in Stories.All.SelectMany(s => s.Pages)) StringAssert.DoesNotContain(StoryName.Token, page.Text, page.Id);
        }
    }
}
