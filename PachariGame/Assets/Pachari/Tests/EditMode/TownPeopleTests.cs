using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The people in the buildings of the town: who is there in which act, the marks, and the quests that are taken and handed in there.</summary>
    public class TownPeopleTests : PageTests
    {
        private GameSession session;
        private TownView Town => (TownView)Get("town");
        private VisualElement Window => root.Q("town-rebuild");
        private List<string> Cards => Window.Query<Label>(className: "quest-card__title").ToList().Select(l => l.text).ToList();
        private List<string> Faces => Window.Query<Label>(className: "town-person__name").ToList().Select(l => l.text).ToList();

        /// <summary>A player who has done everything before this quest, and has read every page.</summary>
        internal static void ComeTo(GameSession session, string questId)
        {
            var quests = session.Quests;
            var until = questId == null ? null : quests.Definitions.Single(q => q.Id == questId);
            quests.Restore(quests.Definitions.Where(q => until == null || q.ActNumber < until.ActNumber || q.ActNumber == until.ActNumber && q.Step < until.Step)
                .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList(), -1);
            quests.TakeNext();
            session.Fire.SawPrologue();
            for (int act = 1; act <= 12; act++) session.Fire.SawBeginning();
            foreach (var page in session.Fire.All) session.Fire.Saw(page);
        }

        private void Visit(string questId, string building)
        {
            if (session == null || Get("currentSession") != session) { session = GameSession.CreateNew(0, "Town", DateTime.UtcNow, database).WithoutPetLuck(); Call("Bind", session); }
            ComeTo(session, questId);
            Call("ShowTown");
            Town.Select(null);
            Town.Select(building);
        }

        private static void Click(Button button)
        {
            Assert.IsNotNull(button);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [Test]
        public void EverybodyIsInOnePlaceAndHasAFaceAndWords()
        {
            var game = GameSession.CreateNew(0, "All", DateTime.UtcNow, database);
            var stops = game.Quests.Definitions.GroupBy(q => (q.ActNumber, q.Step)).Select(g => g.First().Id).Append(null).ToList();
            foreach (string stop in stops)
            {
                ComeTo(game, stop);
                var everybody = new HashSet<string>();
                foreach (var building in TownCatalog.Buildings)
                {
                    var people = TownPeople.At(building.Id, game.Quests);
                    Assert.LessOrEqual(people.Count, 2, $"{stop}: {building.Id}");
                    foreach (var person in people)
                    {
                        Assert.IsTrue(everybody.Add(person.Name), $"{stop}: {person.Name} is in two buildings");
                        Assert.IsNotEmpty(person.About, $"{stop}: {person.Name} has no page");
                        if (person.Portrait != PeoplePages.NoPortrait) Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Faces/portrait_" + person.Portrait), person.Name + ": " + person.Portrait);
                        Assert.AreEqual(person.Quests.Count > 0, person.Mark != QuestMark.None);
                    }
                    CollectionAssert.AreEquivalent(game.Quests.At(building.Id), people.SelectMany(p => p.Quests), $"{stop}: a quest without anybody at the {building.Name}");
                }
            }
            Assert.IsNotEmpty(TownPeople.At("bakery", game.Quests), "after the end the brother bakes");
            string At(string stop, string building) { ComeTo(game, stop); return string.Join(", ", TownPeople.At(building, game.Quests).Select(p => p.Name)); }
            Assert.AreEqual("Idda", At("quest.act3.silk-road", "market"), "Oakes builds boats at the bay");
            Assert.AreEqual("Bram Oakes, Idda", At("quest.act9.cold-stove", "market"));
            Assert.AreEqual("", At("quest.act4.ridge-packs", "market"), "Idda keeps your fire burning, and Oakes builds ladders in the tower");
            Assert.AreEqual("", At("quest.act2.deep-veins", "blacksmith"), "Marla stands at the mine, and her quest is there");
            Assert.AreEqual("", At("quest.act10.wells", "library"));
            Assert.AreEqual("Pell", At("quest.act10.map", "library"), "he has come home with you");
            foreach (var building in TownCatalog.Buildings) Assert.AreEqual("", At("quest.act11.weavers", building.Id), "the queen has fetched them all");
        }

        [Test]
        public void EveryLineIsASentenceOfTheirPagesAndNeverTooEarly()
        {
            foreach (var (person, fromAct, line) in TownPeople.Lines)
            {
                string who = person == "perrin" ? "tobin" : person; // the brother has no page of his own after the end
                var from = PeoplePages.All.Where(p => p.id == who && p.text.Contains(line)).ToList();
                Assert.IsNotEmpty(from, $"{person}: {line}");
                Assert.Less(from.Min(p => p.afterAct), fromAct, line);
                Assert.LessOrEqual(line.Length, 100, line);
            }
            foreach (var group in TownPeople.Lines.GroupBy(l => l.person)) CollectionAssert.IsOrdered(group.Select(l => l.fromAct).ToList(), group.Key);
            var game = GameSession.CreateNew(0, "All", DateTime.UtcNow, database);
            foreach (string stop in game.Quests.Definitions.GroupBy(q => q.ActNumber).Select(g => g.First().Id).Append(null).ToList())
            {
                ComeTo(game, stop);
                foreach (var person in TownCatalog.Buildings.SelectMany(b => TownPeople.At(b.Id, game.Quests))) Assert.IsNotNull(person.Line, $"{stop}: {person.Name}");
            }
        }

        [Test]
        public void MostQuestsOfTheFirstActAreFetchedInTheTown()
        {
            var first = StoryQuests.Build().Where(q => q.ActNumber == 1).ToList();
            Assert.Greater(first.Count(q => q.Building != null), first.Count / 2);
            foreach (var quest in StoryQuests.Build().Where(q => q.Building != null)) Assert.AreEqual($"{quest.Giver}, {quest.Building.Name}", quest.GivenBy);
        }

        [Test]
        public void AQuestIsHandedInWhereItWasGiven()
        {
            Visit("quest.mining.first-vein", "blacksmith");
            var quest = session.Quests.Definitions.Single(q => q.Id == "quest.mining.first-vein");
            CollectionAssert.AreEqual(new[] { "Marla Flint" }, Faces);
            CollectionAssert.AreEqual(new[] { quest.Title }, Cards);
            Assert.IsTrue(Window.ClassListContains("town-rebuild--wide"));

            foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) session.Inventory.Add(part.TargetId, part.Count);
            Assert.AreEqual(QuestMark.Ready, session.Quests.MarkAt("blacksmith"));
            session.Quests.HandOver(quest.Id);
            Call("RefreshTownRebuild");
            Click(Window.Query<Button>().ToList().Single(b => b.text.StartsWith("Claim")));
            Assert.IsTrue(session.Quests.GetProgress(quest.Id).claimed);
            Call("RefreshTownRebuild");
            Assert.IsEmpty(Cards);
            CollectionAssert.AreEqual(new[] { "Marla Flint" }, Faces, "she stays, also without a quest");
            Assert.IsFalse(Window.ClassListContains("town-rebuild--wide"));
            Assert.IsNotEmpty(Window.Q<Label>(className: "town-people__news").text, "what it paid");
        }

        [Test]
        public void ThePagesOfTheStoryAlsoComeOnAVisit()
        {
            bool AtBoard() => (bool)typeof(MainScreenController).GetProperty("IsAtQuestBoard", Hidden).GetValue(screen);
            Visit("quest.cooking.first-supper", "inn");
            Assert.IsTrue(AtBoard());
            foreach (var quest in session.Quests.At("inn").ToList())
                session.Quests.Restore(new[] { new QuestProgressEntry { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal } }, -1);
            Call("RefreshTownRebuild");
            Assert.IsTrue(AtBoard(), "the last quest there is paid, and the night at the fire follows on it");
            Town.Select("chapel");
            Assert.IsFalse(AtBoard(), "nobody is there");
        }

        [Test]
        public void ABuildingWithoutAnybodyIsAsItWas()
        {
            Visit("quest.mining.first-vein", "chapel");
            TownConditionTests.Opened(session);
            Call("RefreshTownRebuild");
            Assert.IsEmpty(Faces);
            Assert.AreEqual(DisplayStyle.None, Window.Q(className: "town-people").style.display.value);
            Assert.Greater(Window.Query(className: "town-need").ToList().Count, 0);
        }

        [Test]
        public void TwoPeopleStandSideBySideAndTheOneWithAQuestIsFirst()
        {
            Visit("quest.act1.bows-for-the-wall", "market");
            CollectionAssert.AreEqual(new[] { "Idda", "Bram Oakes" }, Faces);
            Assert.AreEqual(1, Cards.Count);
            Click(Window.Q<Button>("town-person-Bram Oakes"));
            Assert.IsEmpty(Cards);
            Assert.IsTrue(Window.ClassListContains("town-rebuild--wide"), "two people need the room, also without a quest");
            Assert.IsTrue(Window.Q("town-person-Bram Oakes").ClassListContains("town-person--shown"));
            Click(Window.Q<Button>("town-person-Idda"));
            Assert.AreEqual(1, Cards.Count);
        }

        [Test]
        public void TheNameOnTheBoardLeadsToTheBuilding()
        {
            Visit("quest.act1.bows-for-the-wall", null);
            Call("ShowQuests");
            Call("RefreshQuestView");
            Click(root.Q("quest-view").Query<Button>(className: "quest-card__giver").ToList().Single(b => b.text == "Idda, Market"));
            Assert.IsTrue(Town.Visible);
            Assert.AreEqual("market", Town.SelectedId);
            Assert.AreEqual(1, Cards.Count);
        }

        [Test]
        public void TheMarksAreOnTheNamesAndOnTheButtonsAtTheTop()
        {
            Visit("quest.woodcutting.first-chips", null);
            QuestMark On(VisualElement place) => place.Q<QuestBadge>()?.Mark ?? QuestMark.None;
            VisualElement Tag(string building) => root.Q("town-tag-" + building);
            var camp = (VisualElement)Get("campRow");
            Call("RefreshTownMarks");
            Assert.AreEqual(QuestMark.None, On(Tag("blacksmith")));
            Assert.AreEqual(QuestMark.None, On(camp), "a quest that only waits is no news");
            var ask = root.Q<Button>("camp-ask");
            Assert.AreEqual(DisplayStyle.Flex, ask.style.display.value);
            StringAssert.StartsWith("Bramble", ask.Q<Label>().text);
            session.Inventory.Add("pine_logs", 20);
            Call("RefreshTownMarks");
            Assert.AreEqual(QuestMark.Ready, On(camp));

            ComeTo(session, "quest.mining.first-vein");
            Call("RefreshTownMarks");
            Assert.AreEqual(QuestMark.Waiting, On(Tag("blacksmith")));
            Assert.IsTrue(Tag("blacksmith").ClassListContains("town-tag--asks"), "a warm line round the name");
            Assert.AreEqual(QuestMark.None, On((VisualElement)Get("townRow")));
            session.Inventory.Add("stone", 25);
            Call("RefreshTownMarks");
            Assert.AreEqual(QuestMark.Ready, On(Tag("blacksmith")));
            Assert.IsFalse(Tag("blacksmith").ClassListContains("town-tag--asks"), "gold is enough");
            Assert.AreEqual(QuestMark.Ready, On((VisualElement)Get("townRow")));
        }

        [Test]
        public void AnotherProfileFindsNoCardsOfTheLastOne()
        {
            Visit("quest.act1.bows-for-the-wall", "market");
            Call("Unbind");
            Assert.IsEmpty(Cards);
            Assert.IsEmpty(Faces);
        }
    }
}
