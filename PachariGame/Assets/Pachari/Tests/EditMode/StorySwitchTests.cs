using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>With the story switched off every act and quest is still there and can be played, but none of its texts, people and pictures is.</summary>
    public class StorySwitchTests : PageTests
    {
        private static readonly Regex People = new(@"\b(Wren|Ashe|Bramble|Ansel|Marla|Tobin|Ysolde|Hale|Pell|Perrin|Oakes|Idda|Hild|Joren)\b(?!'s )"); // "Wren's Geode Pick" is the name of a thing, and Kester that of a boss

        [SetUp] public void Off() => StorySwitch.IsOn = false;
        [TearDown] public void On() => StorySwitch.IsOn = true;

        private VisualElement Window => root.Q("act-ending");
        private static QuestProgressEntry Done(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };

        private static void AssertPlain(VisualElement place, string where)
        {
            foreach (var label in place.Query<TextElement>().Where(l => !l.ClassListContains("quest-card__title")).ToList()) // the quests keep their names
                Assert.IsFalse(People.IsMatch(label.text ?? "") || label.text.Contains("“"), $"{where}: {label.text}");
            foreach (var picture in place.Query<Image>().ToList())
                Assert.IsFalse(picture.image != null && picture.image.name.StartsWith("portrait_"), $"{where}: {picture.image?.name}");
        }

        [Test]
        public void EveryQuestKeepsItsCardAndSaysWhatToDo()
        {
            var session = Play(99, false);
            foreach (var quest in session.Quests.Definitions)
            {
                Assert.AreEqual(("", "", ""), (quest.Description, quest.GivenBy, quest.ActOpening + quest.ActEnding), quest.Id);
                session.Quests.Restore(session.Quests.Definitions.Where(q => q.Stop < quest.Stop && q != quest).Select(Done), 0);
                session.Quests.TakeNext();
                var card = ((ValueTuple<VisualElement, Action>)Call("QuestCard", quest)).Item1;
                AssertPlain(card, quest.Id);
                Assert.IsNull(card.Q(className: "quest-card__giver"), quest.Id);
                Assert.AreEqual(quest.Title, card.Q<Label>(className: "quest-card__title").text);
                string task = card.Q<Label>(className: "quest-card__description")?.text ?? "";
                if (quest.Parts.Count == 0) StringAssert.IsMatch(@"^(Work in|Beat|Win) .+\.$", task, quest.Id);
                else Assert.AreEqual(quest.Parts.Count, card.Query(className: "quest-part").ToList().Count, quest.Id);
            }
        }

        [Test]
        public void ANewGameBeginsWithoutAPage()
        {
            var session = Play(1, false);
            Call("ShowPrologue"); Call("ShowQuests"); Call("ShowBeginning");
            Assert.IsNull(Window);
            Assert.AreEqual(DisplayStyle.None, root.Q("quest-act-read").style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q("quest-fire").style.display.value);
            Assert.IsNotEmpty(session.Quests.GetActiveOrAvailable());
            AssertPlain(root.Q("quest-list"), "the board");
        }

        [Test]
        public void EveryActEndsWithOnePlainWindowAndTheNextOneOpens()
        {
            var session = Play(99, false);
            Set("bankRow", null); // nothing is laid out, see EveryPageTests
            var quests = session.Quests;
            foreach (var boss in quests.Definitions.Where(q => q.IsActFinal).ToList())
            {
                quests.Restore(quests.Definitions.Where(q => q.Stop <= boss.Stop && q != boss).Select(Done)
                    .Append(new QuestProgressEntry { id = boss.Id, accepted = true, progress = boss.Goal, parts = boss.Parts.Select(p => new QuestPartEntry { key = p.Key, count = p.Count }).ToList() }), 0);
                Assert.IsTrue(quests.TryClaim(boss.Id), $"{boss.Id}: {quests.LastMessage}");
                Assert.AreEqual(boss.ActNumber, quests.ActNews, boss.Id);
                Call("ShowQuests"); Call("ShowActEnding");
                Assert.AreEqual(boss.ActTitle, Window.Q<Label>(className: "modal__title").text);
                AssertPlain(Window, boss.Id);
                Call("CloseActEnding");
                bool last = boss.ActNumber == QuestJournal.LastActNumber;
                Assert.AreEqual(last, Window != null, boss.Id);
                if (last) { AssertPlain(Window, "the end"); Call("CloseActEnding"); }
                Assert.IsNull(Window, boss.Id);
                Assert.AreEqual(0, quests.ActNews, boss.Id);
                Assert.IsNull(session.Fire.Waiting, boss.Id);
                if (quests.LastActWaits) { Call("OpenFireSign"); Assert.IsNull(Window); Assert.IsFalse(quests.LastActWaits); }
                if (!last) Assert.IsTrue(quests.GetActiveOrAvailable().Any(q => q.ActNumber == boss.ActNumber + 1), boss.Id);
            }
        }

        [Test]
        public void TheJournalHasNoPeopleAndNoStory()
        {
            var session = Play(99, false);
            session.Quests.Restore(session.Quests.Definitions.Select(Done), 0);
            foreach (var page in Stories.All.SelectMany(s => s.Pages)) session.Stories.Find(page);
            Set("storyShown", "main-story");
            Call("OnQuestJournalChanged");
            foreach (string tab in new[] { "Stories", "People" })
            {
                var type = screen.GetType().GetNestedType("JournalTab", Hidden);
                Call("ShowJournal", Enum.Parse(type, tab));
                var body = (VisualElement)Get("journalBody");
                Assert.IsNull(body.Q("journal-people"), tab);
                Assert.IsNull(body.Q("story-main-story"), tab);
                AssertPlain(body, tab);
                foreach (var page in Stories.All.SelectMany(s => s.Pages))
                    Assert.IsFalse(body.Query<Label>().ToList().Any(l => l.text == page.Text), page.Id);
            }
            Assert.IsFalse(session.People.HasAnyNews);
        }

        [Test]
        public void NobodyIsInTheTown()
        {
            var session = Play(99, false);
            foreach (var building in TownCatalog.Buildings)
            {
                Assert.IsEmpty(TownPeople.At(building.Id, session.Quests), building.Id);
                Assert.AreEqual(QuestMark.None, session.Quests.MarkAt(building.Id), building.Id);
            }
        }

        [Test]
        public void TheHelpAndTheAchievementsLeaveItOut()
        {
            var session = Play(1, false);
            foreach (var page in HelpBook.Pages) foreach (var card in page.Cards) Assert.IsFalse(Regex.IsMatch(card.Title + card.Text, "People tells|somebody there"), card.Title);
            Assert.AreEqual(AchievementCatalog.All.Count - 2, AchievementCatalog.ShownTo(session.Achievements).Count);
            session.Quests.Restore(session.Quests.Definitions.Select(Done), 0);
            var found = new EverythingSearch(session, database).Find("a");
            Assert.Greater(found.Count, 0);
            foreach (var word in new[] { "people", "The Best Evening", "At Least Now" })
                Assert.IsFalse(new EverythingSearch(session, database).Find(word).Groups.SelectMany(g => g.entries).Any(e => e.Extra == EverythingSearch.FireKey || e.Id == GamePages.People), word);
        }

        [Test]
        public void ASaveKeepsWhatWasReadForTheDayItComesBack()
        {
            StorySwitch.IsOn = true;
            var session = Play(99, false);
            session.Quests.Restore(session.Quests.Definitions.Where(q => q.ActNumber < 4).Select(Done), 0);
            session.Fire.SawPrologue(); session.Fire.SawBeginning();
            var first = session.Fire.Waiting;
            session.Fire.Saw(first);
            var second = session.Fire.Waiting;
            session.People.Meet("wren");
            session.People.Read(session.People.Met.First(p => p.Id == "wren"));
            string before = Told(session.ToSaveData(DateTime.UtcNow));

            StorySwitch.IsOn = false;
            var off = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Assert.IsNull(off.Fire.Waiting);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(off.ToSaveData(DateTime.UtcNow)));
            Assert.AreEqual(before, Told(data));

            StorySwitch.IsOn = true;
            var back = GameSession.FromSave(0, data, database);
            Assert.IsTrue(back.Fire.WasSeen(back.Fire.Find(first.Id)));
            Assert.AreEqual(second.Id, back.Fire.Waiting.Id);
        }

        private static string Told(SaveData data) => string.Join("|", data.fireSeen.Concat(data.firePassed).Concat(data.peopleRead));
    }
}
