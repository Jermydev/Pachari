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
        private (int act, string, string, string, string)[] Table() => new[] { 1, 2 }
            .Select(act => (act, After(act).Id, $"Night {act}", "wren, bramble,none,ashe,ansel", "“Who is there?” asks Wren.\n\n“{name},” you say.")).ToArray();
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
            var fire = new FireNights(Quests, new[] { (5, late.Id, "Late", "ashe_helmet", "Text."), (5, early.Id, "Early", "", "Text.") });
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
            Assert.AreEqual(0, again.Restore(data));
            Assert.AreEqual("Night 2", again.Waiting.Title);
        }

        [Test]
        public void InAnOlderSaveNoNightWaitsAndOneLineTellsOfThem()
        {
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber <= 3).Select(Claimed), 0);
            var data = session.ToSaveData(DateTime.UtcNow);
            (data.version, data.fireSeen) = (SaveData.FireVersion - 1, null);
            var again = GameSession.FromSave(0, data, database);
            Assert.IsNull(again.Fire.Waiting);
            Assert.IsTrue(again.Fire.All.Where(s => s.Act <= 3).All(again.Fire.HasCome));
            Assert.AreEqual(1, again.LoadNotes.Count(n => n.Contains("at the fire")));
            var later = GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual(0, later.LoadNotes.Count(n => n.Contains("at the fire")), "only once");

            data = New("Fresh").ToSaveData(DateTime.UtcNow);
            data.version = SaveData.FireVersion - 1;
            Assert.AreEqual(0, GameSession.FromSave(0, data, database).LoadNotes.Count(n => n.Contains("at the fire")), "nothing to tell before the first night");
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

        [Test]
        public void TheNightsOfTheStoryStandInTheMiddleOfTheirActs()
        {
            CollectionAssert.AllItemsAreUnique(FireScenes.All.Select(s => s.afterQuestId));
            foreach (var act in FireScenes.All.GroupBy(s => s.act)) Assert.LessOrEqual(act.Count(), 2, $"act {act.Key}");
            foreach (var scene in FireScenes.All)
            {
                var quest = Quests.Definitions.SingleOrDefault(q => q.Id == scene.afterQuestId);
                Assert.IsNotNull(quest, scene.title);
                Assert.AreEqual(scene.act, quest.ActNumber, scene.title);
                Assert.IsFalse(quest.IsActFinal, scene.title + ": the end of the act has its own window");
                Assert.That(scene.title.Length, Is.InRange(3, 60), scene.title);
                StringAssert.DoesNotContain(StoryName.Token, scene.title);
                Assert.IsNotEmpty(BookText.Paragraphs(scene.text), scene.title);
                foreach (string portrait in scene.portraits.Split(',').Where(p => p.Length > 0 && p != PeoplePages.NoPortrait))
                    Assert.IsNotNull(MainScreenController.PersonPortrait(new PersonPage { Portrait = portrait.Trim() }), $"{scene.title}: {portrait}");
            }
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
