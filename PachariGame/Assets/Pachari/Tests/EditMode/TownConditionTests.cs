using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Ruins that wait for a skill or for the story: what they say, that nothing is lost, and that everybody in them can still be reached.</summary>
    public class TownConditionTests : PageTests
    {
        private GameSession session;
        private bool story;
        private TownView Town => (TownView)Get("town");
        private VisualElement Window => root.Q("town-rebuild");
        private string Name(string building) => root.Q("town-tag-" + building).Q<Label>().text;
        private Label Line(string name) => root.Q<Label>(name);

        [SetUp]
        public void KeepTheStory() => story = StorySwitch.IsOn;
        [TearDown]
        public void PutTheStoryBack()
        {
            StorySwitch.IsOn = story;
            if (!TownHallEndsActOne.IsOn) SwitchEnd(true);
        }

        private static void SwitchEnd(bool on)
        {
            TownHallEndsActOne.IsOn = on;
            QuestJournal.BuildStory();
        }

        /// <summary>A player for whom no building waits: every skill that one asks for is high enough, the Town Hall stands and, if wanted, the story is over.</summary>
        internal static GameSession Opened(GameSession session, bool wholeStory = false, int hall = 5)
        {
            session.Town.SetLevel(TownConditions.Hall, hall);
            foreach (string skill in new[] { "smithing", "cooking", "alchemy", "farming", "hunting", "mining" })
                if (session.Skills.GetLevel(skill) < 10) session.Skills.SetXp(skill, XpTable.XpForLevel(10));
            if (wholeStory) TownPeopleTests.ComeTo(session, null);
            return session;
        }

        private void Begin()
        {
            StorySwitch.IsOn = true;
            session = GameSession.CreateNew(0, "Town", DateTime.UtcNow, database).WithoutPetLuck();
            Call("Bind", session);
            session.Fire.SawPrologue();
            Call("ShowTown");
        }

        private void Reach(string skill, int level) { session.Skills.SetXp(skill, XpTable.XpForLevel(level)); Call("RefreshTownConditions", true); Call("RefreshTownRebuild"); }

        // ---- The rules ----

        [Test]
        public void EveryBuildingWaitsForWhatTheOwnerSaid()
        {
            StorySwitch.IsOn = true;
            string Of(string building, int level) => string.Join(", ", TownConditions.For(building, level).Select(c => $"{c.Kind} {c.Id} {c.Count}".Replace("  ", " ")));
            Assert.AreEqual("TownHall 1, Skill smithing 10", Of("blacksmith", 1));
            Assert.AreEqual("TownHall 1, Skill cooking 10", Of("bakery", 1));
            Assert.AreEqual("TownHall 1, Skill alchemy 10", Of("apothecary", 1));
            Assert.AreEqual("TownHall 1, Skill farming 10", Of("market", 1));
            Assert.AreEqual("TownHall 1, Skill hunting 10", Of("watchtower", 1));
            Assert.AreEqual("TownHall 1, Skill mining 10", Of("chapel", 1));
            foreach (string free in new[] { "inn", "library", "tavern" }) Assert.AreEqual("TownHall 1", Of(free, 1), free);
            Assert.AreEqual("LastQuestOfAct 1, Act 3, Act 5, Act 7, Act 10", string.Join(", ", Enumerable.Range(1, 5).Select(level => Of("town_hall", level))));
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "town_hall"))
                for (int level = 2; level <= 5; level++) Assert.AreEqual($"TownHall {level}", Of(building.Id, level), "no building goes above the Town Hall");
            Assert.AreEqual("", Of("town_hall", 6) + Of("town_hall", 0) + Of("castle", 1) + Of("inn", 6) + Of(null, 1));
            StorySwitch.IsOn = false;
            for (int level = 1; level <= 5; level++) Assert.AreEqual("", Of("town_hall", level), "without the story nothing waits for an act");
            Assert.AreEqual("TownHall 1, Skill smithing 10", Of("blacksmith", 1));
        }

        [Test]
        public void EveryKindOfConditionCountsAndSpeaks()
        {
            StorySwitch.IsOn = true;
            var game = GameSession.CreateNew(0, "Kinds", DateTime.UtcNow, database);
            var skill = TownCondition.Skill("smithing", 10);
            Assert.IsFalse(skill.IsMet(game));
            Assert.AreEqual("Reach Smithing level 10 to rebuild this. You are level 1.", skill.Describe(game, 1));
            game.Skills.SetXp("smithing", XpTable.XpForLevel(10) - 1);
            Assert.AreEqual("Reach Smithing level 10 to rebuild this. You are level 9.", skill.Describe(game, 1));
            Assert.IsFalse(skill.IsMet(game));
            game.Skills.SetXp("smithing", XpTable.XpForLevel(10));
            Assert.IsTrue(skill.IsMet(game));

            var act = TownCondition.Act(4);
            Assert.AreEqual("Finish act 4 of the story to raise this to level 2. You are in act 1.", act.Describe(game, 2));
            Assert.IsFalse(act.IsMet(game));
            TownPeopleTests.ComeTo(game, game.Quests.Definitions.First(q => q.ActNumber == 4).Id);
            Assert.IsFalse(act.IsMet(game));
            Assert.IsTrue(TownCondition.Act(3).IsMet(game));
            TownPeopleTests.ComeTo(game, game.Quests.Definitions.First(q => q.ActNumber == 5).Id);
            Assert.IsTrue(act.IsMet(game));

            var hall = TownCondition.TownHall(2);
            Assert.AreEqual("Raise the Town Hall to level 2 first. It is still in ruins.", hall.Describe(game, 1));
            Assert.AreEqual("Rebuild the Town Hall first. It is still in ruins.", TownCondition.TownHall(1).Describe(game, 1));
            game.Town.SetLevel("town_hall", 1);
            Assert.AreEqual("Raise the Town Hall to level 2 first. It is level 1.", hall.Describe(game, 2));
            Assert.AreEqual("Raise the Town Hall to level 5 first. It is level 1. This building keeps its level and its bonus.", TownCondition.TownHall(5).Describe(game, 5));
            Assert.IsFalse(hall.IsMet(game));
            game.Town.SetLevel("town_hall", 2);
            Assert.IsTrue(hall.IsMet(game));

            var quests = TownCondition.Quests(500);
            Assert.AreEqual($"Finish 500 quests to rebuild this. You have finished {game.Quests.GetCompleted().Count()}.", quests.Describe(game, 1));
            Assert.IsFalse(quests.IsMet(game));
            Assert.IsTrue(TownCondition.Quests(game.Quests.GetCompleted().Count()).IsMet(game));

            int found = game.Statistics.FoundItemIds.Count;
            var finds = TownCondition.Discoveries(found + 1);
            StringAssert.EndsWith($"You have found {found}.", finds.Describe(game, 1));
            Assert.IsFalse(finds.IsMet(game));
            game.Statistics.RecordFound(database.AllItems.First(i => !game.Statistics.HasFound(i.Id)).Id);
            Assert.IsTrue(finds.IsMet(game));

            var dungeon = TownCondition.Dungeon(database.Dungeons[0].Id);
            Assert.AreEqual($"Clear {database.Dungeons[0].DisplayName} once to rebuild this.", dungeon.Describe(game, 1));
            Assert.IsFalse(dungeon.IsMet(game));
            game.Combat.Note(database.Dungeons[0].Id);
            Assert.IsTrue(dungeon.IsMet(game));
        }

        [Test]
        public void ARuinThatWaitsTakesNothingAndIsNeverPayable()
        {
            StorySwitch.IsOn = true;
            var game = GameSession.CreateNew(0, "Rich", DateTime.UtcNow, database);
            game.AddTestGold(1_000_000);
            foreach (var item in database.AllItems) game.Inventory.AddSilently(item.Id, 1000);
            foreach (var building in TownCatalog.Buildings)
            {
                Assert.IsFalse(TownConditions.MayRise(game, building.Id), "the Town Hall is still in ruins, so nothing rises: " + building.Id);
                Assert.AreEqual(building.StartLevel == 0, TownConditions.IsUnknown(game, building.Id), building.Id);
                Assert.IsFalse(game.CanPayBuilding(building.Id), building.Id);
                Assert.AreEqual(0, game.DonateToTown(building.Id, 0, 100), building.Id);
                Assert.AreEqual(1_000_000, game.Gold);
            }
            game.Town.SetLevel("town_hall", 1);
            Assert.AreEqual("library tavern", string.Join(" ", TownCatalog.Buildings.Where(b => TownConditions.MayRise(game, b.Id)).Select(b => b.Id)), "the others wait for their skill, the inn for the hall at level 2");
            Opened(game, hall: 2);
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "town_hall"))
            {
                Assert.IsTrue(TownConditions.MayRise(game, building.Id), building.Id);
                Assert.AreEqual(100, game.DonateToTown(building.Id, 0, 100), building.Id);
            }
        }

        [Test]
        public void AnOlderSaveLosesNoLevelAndNoGift()
        {
            StorySwitch.IsOn = true;
            var data = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.town = new List<TownBuildingEntry> { new() { id = "blacksmith", level = 2 }, new() { id = "town_hall", level = 3 }, new() { id = "bakery", level = 0 } };
            data.townDonations = new List<TownDonationEntry> { new() { building = "bakery", need = 0, amount = 150 }, new() { building = "town_hall", need = 0, amount = 1000 } };
            var game = GameSession.FromSave(0, data, database);
            Assert.AreEqual((2, 3, 0), (game.Town.GetLevel("blacksmith"), game.Town.GetLevel("town_hall"), game.Town.GetLevel("bakery")));
            // The same part of the way as before: 150 of 400 gold, 1,000 of 400,000.
            long bakery = 150 * TownNeeds.GoldFor("bakery", 1) / 400, hall = 1000 * TownNeeds.GoldFor("town_hall", 4) / 400_000;
            Assert.AreEqual((bakery, hall), (game.Town.Given("bakery", 0), game.Town.Given("town_hall", 0)));
            Assert.IsNull(TownConditions.Holding(game, "blacksmith"), "it stands already, and the hall is higher");
            Assert.AreEqual(7, TownConditions.Holding(game, "town_hall").First.Count, "only its next level waits");
            Assert.IsFalse(TownConditions.IsUnknown(game, "town_hall"));
            Assert.AreEqual(4, TownBonuses.SkillXpPercent(game.Town, "smithing") + 2, "and its bonus goes on");
            var again = GameSession.FromSave(0, game.ToSaveData(DateTime.UtcNow), database);
            Assert.AreEqual((3, bakery, hall), (again.Town.GetLevel("town_hall"), again.Town.Given("bakery", 0), again.Town.Given("town_hall", 0)));
            Opened(again, hall: 3);
            again.AddTestGold(1000);
            Assert.AreEqual(TownNeeds.GoldFor("bakery", 1) - bakery, again.DonateToTown("bakery", 0, 1000), "the rest of the 400");
        }

        [Test]
        public void ABuildingHigherThanTheTownHallKeepsWhatItHasAndWaits()
        {
            StorySwitch.IsOn = true;
            var data = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.town = new List<TownBuildingEntry> { new() { id = "library", level = 4 }, new() { id = "town_hall", level = 1 } };
            data.townDonations = new List<TownDonationEntry> { new() { building = "library", need = 0, amount = 5000 } };
            var game = GameSession.FromSave(0, data, database);
            Assert.AreEqual((4, 5000L, 4), (game.Town.GetLevel("library"), game.Town.Given("library", 0), TownBonuses.SkillXpPercent(game.Town, "mining")));
            Assert.AreEqual("Raise the Town Hall to level 5 first. It is level 1. This building keeps its level and its bonus.", TownConditions.Holding(game, "library").Describe(game));
            game.AddTestGold(5000);
            Assert.AreEqual(0, game.DonateToTown("library", 0, 5000));
            game.Town.SetLevel("town_hall", 5);
            Assert.AreEqual(5000, game.DonateToTown("library", 0, 5000));
        }

        [Test]
        public void TheTownHallOpensWithTheLastQuestOfActOne()
        {
            StorySwitch.IsOn = true;
            var game = GameSession.CreateNew(0, "Act", DateTime.UtcNow, database);
            var act = game.Quests.Definitions.Where(q => q.ActNumber == 1).ToList();
            var last = act.Single(q => q.IsActFinal);
            foreach (var quest in act)
            {
                TownPeopleTests.ComeTo(game, quest.Id);
                bool open = quest == last;
                Assert.AreEqual(open, TownConditions.MayRise(game, "town_hall"), quest.Id);
                if (!open) Assert.AreEqual($"Play the story to the last quest of act 1 to rebuild this. You have finished {act.IndexOf(quest)} of its {act.Count} quests.", TownConditions.Holding(game, "town_hall").Describe(game));
            }
            TownPeopleTests.ComeTo(game, game.Quests.Definitions.First(q => q.ActNumber == 2).Id);
            Assert.IsTrue(TownConditions.MayRise(game, "town_hall"), "and it stays open");
        }

        // ---- The end of act 1 ----

        [Test]
        public void WithItsSwitchOffActOneEndsWithGhelbakAsBefore()
        {
            Assert.IsTrue(TownHallEndsActOne.IsOn, "this version has the new end");
            SwitchEnd(false);
            var game = GameSession.CreateNew(0, "Off", DateTime.UtcNow, database);
            Assert.IsFalse(game.Quests.Definitions.Any(q => q.Id == TownHallEndsActOne.QuestId));
            Assert.IsTrue(game.Quests.Definitions.Single(q => q.Id == TownHallEndsActOne.After).IsActFinal);
        }

        [Test]
        public void ActOneEndsWithTheTownHall()
        {
            StorySwitch.IsOn = true;
            var game = GameSession.CreateNew(0, "On", DateTime.UtcNow, database).WithoutPetLuck();
            var act = game.Quests.Definitions.Where(q => q.ActNumber == 1).ToList();
            Assert.AreEqual(TownHallEndsActOne.QuestId, act.Single(q => q.IsActFinal).Id);
            Assert.AreEqual((TownHallEndsActOne.After, TownHallEndsActOne.QuestId), (act[^2].Id, act[^1].Id), "right after Ghelbak");
            game.Skills.SetXp("melee", XpTable.XpForLevel(20));
            game.Skills.SetXp("defence", XpTable.XpForLevel(20));
            TownPeopleTests.ComeTo(game, TownHallEndsActOne.After);
            Assert.IsFalse(TownConditions.MayRise(game, "town_hall"), "Ghelbak first");
            game.Quests.RecordEnemyDefeat("hobgoblin_chief");
            Assert.IsTrue(game.Quests.TryClaim(TownHallEndsActOne.After), game.Quests.LastMessage);
            Assert.AreEqual((false, 1, 0), (game.Quests.IsActFinished(1), game.Quests.CurrentActNumber, game.Quests.ActNews), "the act goes on");
            Assert.IsTrue(TownConditions.MayRise(game, "town_hall"));
            Assert.IsFalse(game.Quests.TryClaim(TownHallEndsActOne.QuestId), "not before it stands");

            // Saved and loaded in the middle of it.
            var loaded = GameSession.FromSave(0, game.ToSaveData(DateTime.UtcNow), database);
            Assert.IsFalse(loaded.Quests.IsActFinished(1));
            var needs = loaded.Town.NextNeeds("town_hall");
            for (int i = 0; i < needs.Count; i++)
            {
                if (needs[i].IsGold) loaded.AddTestGold(needs[i].Count); else loaded.Inventory.AddSilently(needs[i].ItemId, needs[i].Count);
                loaded.DonateToTown("town_hall", i, needs[i].Count);
            }
            Assert.AreEqual(1, loaded.Town.GetLevel("town_hall"));
            Assert.IsTrue(loaded.Quests.GetReadyToClaim().Any(q => q.Id == TownHallEndsActOne.QuestId), "done in the moment in which it rises");
            Assert.IsTrue(loaded.Quests.TryClaim(TownHallEndsActOne.QuestId), loaded.Quests.LastMessage);
            Assert.AreEqual((true, 2, 1), (loaded.Quests.IsActFinished(1), loaded.Quests.CurrentActNumber, loaded.Quests.ActNews));
        }

        [Test]
        public void NobodyFromBeforeIsSentBackOrStopped()
        {
            // Every place in the story, saved before there was this quest and loaded with it.
            SwitchEnd(false);
            var before = GameSession.CreateNew(0, "Before", DateTime.UtcNow, database);
            var saves = new List<(string at, bool actOneOver, SaveData data)>();
            foreach (var quest in before.Quests.Definitions.ToList())
            {
                TownPeopleTests.ComeTo(before, quest.Id);
                saves.Add((quest.Id, before.Quests.IsActFinished(1), before.ToSaveData(DateTime.UtcNow)));
                // A save that was carried over from the four acts stands somewhere without the quests before it.
                if (quest.ActNumber < 2) continue;
                foreach (bool withChief in new[] { true, false })
                {
                    var carried = before.ToSaveData(DateTime.UtcNow);
                    carried.quests = carried.quests.Where(q => withChief && q.id == TownHallEndsActOne.After || !q.claimed).ToList();
                    carried.storyFrom = quest.Stop;
                    saves.Add(($"{quest.Id} carried over {withChief}", true, carried));
                }
            }
            SwitchEnd(true);
            foreach (var (at, over, data) in saves)
            {
                data.storyPlan = QuestJournal.WithTownHall - 1;
                var game = GameSession.FromSave(0, data, database);
                var quest = game.Quests.Definitions.Single(q => q.Id == at.Split(' ')[0]);
                Assert.AreEqual(over, game.Quests.IsActFinished(1), at);
                Assert.AreEqual(quest.ActNumber, game.Quests.CurrentActNumber, at);
                Assert.AreEqual(quest.Stop, game.Quests.Current?.Stop, at + ": the story goes on in the same step");
                // A save that was carried over may lack the quests before it in its step: those come first now, one at a time.
                if (!at.Contains(" carried")) Assert.AreEqual(quest, game.Quests.Current, at + " is still open");
                Assert.IsFalse(game.Quests.IsLeftBehind(quest), at + " is still where the player stands");
                Assert.AreEqual(data.gold, game.Gold, at + ": nobody is paid for it by loading");
                game.Quests.TakeNext();
                var again = GameSession.FromSave(0, game.ToSaveData(DateTime.UtcNow), database);
                Assert.AreEqual((game.Quests.CurrentStop, game.Quests.StoryFrom), (again.Quests.CurrentStop, again.Quests.StoryFrom), at + ": loading twice moves nobody");
            }
            // The hall of an older save may stand already: then the new step is done at once.
            var early = GameSession.CreateNew(0, "Hall", DateTime.UtcNow, database);
            early.Town.SetLevel("town_hall", 2);
            TownPeopleTests.ComeTo(early, TownHallEndsActOne.QuestId);
            Assert.IsTrue(early.Quests.GetReadyToClaim().Any(q => q.Id == TownHallEndsActOne.QuestId));
        }

        [Test]
        public void TobinsListIsWhatTheHallCosts([Values(true, false)] bool told)
        {
            Begin();
            StorySwitch.IsOn = told;
            var quest = session.Quests.Definitions.Single(q => q.Id == TownHallEndsActOne.QuestId);
            Assert.AreEqual(("A House Without Bowls", told ? "Tobin Reed, Inn" : ""), (quest.Title, quest.GivenBy));
            string list = StoryTownHall.List();
            foreach (var need in TownNeeds.For("town_hall", 1))
                StringAssert.Contains($"{StoryTownHall.InWords(need.Count)} {(need.IsGold ? "gold" : database.FindItem(need.ItemId).DisplayName.ToLowerInvariant())}", list.ToLowerInvariant());
            Assert.AreEqual(told, quest.Description.Contains(list), "without the story nothing of it is told");
            // The plain goal is there either way.
            Assert.AreEqual("Rebuild the Town Hall to level 1", NextSteps.PartName(database, quest.Parts[0]));
            string goods = NextSteps.BuildingGoods(database, quest.Parts[0]);
            foreach (var need in TownNeeds.For("town_hall", 1)) StringAssert.Contains($"{need.Count:N0} {(need.IsGold ? "gold" : database.FindItem(need.ItemId).DisplayName)}", goods);
            Assert.AreEqual("forty", StoryTownHall.InWords(40));
            Assert.AreEqual("twenty-five", StoryTownHall.InWords(25));
            Assert.AreEqual("four hundred", StoryTownHall.InWords(400));
            Assert.AreEqual("two thousand", StoryTownHall.InWords(2000));
            Assert.AreEqual("12,500", StoryTownHall.InWords(12500));
        }

        /// <summary>A later level of the hall opens with the end of an act, and whoever says something about it does so in that window.</summary>
        [Test]
        public void SomebodyHasAWordWhenALevelOfTheHallOpens()
        {
            StorySwitch.IsOn = true;
            Begin();
            CollectionAssert.AreEquivalent(StoryTownHall.WhenALevelOpens.Keys, Enumerable.Range(1, 12).Where(act => StoryTownHall.LevelAfter(act) > 0), "one line for each");
            string[] Lines(int act)
            {
                var texts = new VisualElement();
                Call("AddTownHallLine", texts, act);
                return texts.Query<Label>().ToList().Select(l => l.text).ToArray();
            }
            session.Town.SetLevel("town_hall", 1);
            foreach (var (act, level) in new[] { (3, 2), (5, 3), (7, 4), (10, 5) })
            {
                Assert.AreEqual(level, StoryTownHall.LevelAfter(act));
                Assert.AreEqual($"The Town Hall can go up to level {level} now.", Lines(act).Last());
                Assert.AreEqual(2, Lines(act).Length);
            }
            foreach (int act in new[] { 1, 2, 4, 6, 8, 9, 11, 12 }) Assert.IsEmpty(Lines(act), "act " + act);
            session.Town.SetLevel("town_hall", 3);
            Assert.IsEmpty(Lines(3), "an older hall stands there already");
            Assert.IsEmpty(Lines(5));
            Assert.IsNotEmpty(Lines(7));
            StorySwitch.IsOn = false;
            Assert.IsEmpty(Lines(7), "without the story no level waits for an act");
        }

        // ---- What the player sees ----

        [Test]
        public void AWaitingRuinShowsQuestionMarksAndSaysWhatItNeeds()
        {
            Begin();
            Assert.AreEqual("???", Name("blacksmith"));
            Assert.IsTrue(root.Q("town-tag-blacksmith").ClassListContains("town-tag--unknown"));
            Assert.AreEqual("Inn · level 1", Name("inn"));
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "inn")) Assert.AreEqual("???", Name(building.Id), building.Id);
            Town.Select("blacksmith");
            Assert.AreEqual("Rebuild the Town Hall first. It is still in ruins. Then: Reach Smithing level 10 to rebuild this. You are level 1.", Window.Q<Label>(className: "town-rebuild__condition-text").text);
            Assert.AreEqual("Show the Town Hall", Window.Q<Button>("town-condition-go").text);
            Town.Select(null);
            session.Town.SetLevel("town_hall", 1);
            Assert.AreEqual("Library", Name("library"), "the hall stands: at once, not only after a moment");
            Assert.AreEqual("???", Name("blacksmith"));
            Reach("smithing", 6);
            Town.Select("blacksmith");
            Town.SetReserved(0f, false); // the card stands beside the building when the window does not
            Assert.AreEqual("???", Line("town-info-name").text);
            Assert.AreEqual("Reach Smithing level 10 to rebuild this. You are level 6.", Line("town-info-waits").text);
            Assert.AreEqual("???", Window.Q<Label>(className: "town-rebuild__title").text);
            Assert.AreEqual("Reach Smithing level 10 to rebuild this. You are level 6.", Window.Q<Label>(className: "town-rebuild__condition-text").text);
            Assert.AreEqual(DisplayStyle.None, Window.Q(className: "town-rebuild__level-row").style.display.value);
            Assert.IsFalse(Window.Query(className: "town-need").ToList().Any(n => n.style.display != DisplayStyle.None), "nothing to give yet");
            var go = Window.Q<Button>("town-condition-go");
            Assert.AreEqual("Go to Smithing", go.text);
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = go; go.SendEvent(submit); }
            Assert.AreEqual("smithing", ((SkillDefinition)Get("selected")).Id);

            Call("ShowTown");
            Reach("smithing", 10);
            Assert.AreEqual("Blacksmith", Name("blacksmith"));
            Assert.IsFalse(root.Q("town-tag-blacksmith").ClassListContains("town-tag--unknown"));
            Assert.AreEqual("You can rebuild the Blacksmith in the town now.", ((Label)Get("statusText")).text);
            Town.Select(null);
            Town.Select("blacksmith");
            Assert.AreEqual("Blacksmith", Window.Q<Label>(className: "town-rebuild__title").text);
            Assert.AreEqual(DisplayStyle.None, Window.Q(className: "town-rebuild__condition").style.display.value);
            Assert.AreEqual(3, Window.Query(className: "town-need").ToList().Count(n => n.style.display != DisplayStyle.None));
        }

        [Test]
        public void TheFirstHallSaysWhatElseTheRuinsNeed()
        {
            const string some = "Now other ruins can be rebuilt. Some of them also need a skill at level 10", all = "Now the other ruins can be rebuilt";
            string Said() => ((Label)Get("statusText")).text;
            Begin();
            session.Town.SetLevel("town_hall", 1);
            StringAssert.EndsWith(some, Said());
            // Five of the six skills are there: one ruin still waits.
            Begin();
            Opened(session, hall: 0);
            session.Skills.SetXp("mining", 0);
            session.Town.SetLevel("town_hall", 1);
            StringAssert.EndsWith(some, Said());
            Begin();
            Opened(session, hall: 0);
            session.Town.SetLevel("town_hall", 1);
            StringAssert.EndsWith(all, Said());
            // Somebody from before the hall led the others has no ruins any more.
            Begin();
            foreach (var building in TownCatalog.Buildings.Where(b => b.Id != "town_hall")) session.Town.SetLevel(building.Id, 1);
            session.Town.SetLevel("town_hall", 1);
            StringAssert.DoesNotContain("ruins", Said());
        }

        [Test]
        public void TheTownHallShowsWhatItsNextLevelAsksForButTakesNothingYet()
        {
            Begin();
            TownPeopleTests.ComeTo(session, session.Quests.Definitions.First(q => q.ActNumber == 2).Id);
            session.Town.SetLevel("town_hall", 1);
            session.AddTestGold(100_000);
            Town.Select("town_hall");
            Call("RefreshTownConditions", true);
            Call("RefreshTownRebuild");
            Assert.AreEqual("Town Hall · level 1", Name("town_hall"));
            Assert.AreEqual("Finish act 3 of the story to raise this to level 2. You are in act 2.", Window.Q<Label>(className: "town-rebuild__condition-text").text);
            var give = Window.Query<Button>(className: "town-need__give").ToList().Where(b => b.parent.style.display != DisplayStyle.None).ToList();
            Assert.AreEqual(TownNeeds.For("town_hall", 2).Count, give.Count);
            foreach (var button in give) Assert.IsFalse(button.enabledSelf);
            Assert.AreEqual("Go to the Quest Board", Window.Q<Button>("town-condition-go").text);
        }

        [Test]
        public void AnotherProfileHearsNothingOfThisOne()
        {
            Begin();
            Assert.AreEqual("???", Name("chapel"));
            var other = Opened(GameSession.CreateNew(1, "Other", DateTime.UtcNow, database).WithoutPetLuck());
            ((Label)Get("statusText")).text = "";
            Call("Bind", other);
            Assert.AreEqual("Chapel", Name("chapel"));
            StringAssert.DoesNotContain("rebuild", ((Label)Get("statusText")).text);
        }

        /// <summary>Every person with a quest in a ruin can be visited while it waits, and the quest is on their card.</summary>
        [Test]
        public void EveryQuestInARuinCanBeReachedWhileItWaits()
        {
            Begin();
            var bad = new List<string>();
            foreach (var quest in session.Quests.Definitions.Where(q => q.Building != null).ToList())
            {
                session = GameSession.CreateNew(0, "Town", DateTime.UtcNow, database).WithoutPetLuck();
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(skill.Id is "smithing" or "cooking" or "alchemy" or "farming" or "hunting" or "mining" ? 9 : 99));
                Call("Bind", session);
                TownPeopleTests.ComeTo(session, quest.Id);
                Call("ShowTown");
                Call("RefreshTownMarks");
                Town.Select(null);
                Town.Select(quest.Place);
                Set("townPerson", quest.Giver);
                Call("RefreshTownRebuild");
                if (Window.style.display == DisplayStyle.None || !Window.Query<Label>(className: "town-person__name").ToList().Any(l => l.text == quest.Giver)) bad.Add($"{quest.Id}: {quest.Giver} is not there");
                else if (!Window.Query<Label>(className: "quest-card__title").ToList().Any(l => l.text == quest.Title)) bad.Add($"{quest.Id}: no card");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>No other quest asks for a building, so a condition can never close the way to itself. When that changes, look at TownConditions.</summary>
        [Test]
        public void NothingElseInTheStoryNeedsABuilding()
        {
            var asks = GameSession.CreateNew(0, "All", DateTime.UtcNow, database).Quests.Definitions.Where(q => q.Parts.Any(p => p.Kind == QuestPartKind.Building)).Select(q => q.Id).ToList();
            CollectionAssert.AreEqual(new[] { TownHallEndsActOne.QuestId }, asks);
            foreach (var need in TownNeeds.For("town_hall", 1).Where(n => !n.IsGold)) Assert.LessOrEqual(QuestGoods.MakerOf(database, need.ItemId)?.level ?? QuestGoods.MakerOf(database, "pine_logs").Value.level, 10, need.ItemId + " can be had in act 1"); // the sticks fall beside the logs
            // Nobody may be stuck at the end of the act: the gold is there from the quest before, and the goods are an hour's work at most for somebody who has just learned them.
            var chief = GameSession.CreateNew(0, "Gold", DateTime.UtcNow, database).Quests.Definitions.Single(q => q.Id == TownHallEndsActOne.After);
            Assert.LessOrEqual(TownNeeds.For("town_hall", 1).Single(n => n.IsGold).Count, chief.GoldReward);
            var effort = new ItemEffort(database);
            double seconds = TownNeeds.For("town_hall", 1).Where(n => !n.IsGold).Sum(n => effort.SecondsFor(n.ItemId) * n.Count);
            Assert.LessOrEqual(seconds, 3600, "the goods of the first hall");
            foreach (string skill in new[] { "smithing", "cooking", "alchemy", "hunting", "mining" })
                Assert.IsTrue(database.Get(skill).Actions.Any(a => a.RequiredLevel <= 1), skill + " can be trained from the first minute");
            Assert.IsTrue(database.Get("farming").Crops.Any(c => c.RequiredLevel <= 1));
        }

        [Test]
        public void SearchGoalsAndIdeasKnowTheRule()
        {
            Begin();
            StringAssert.Contains("next needs Town Hall level 1 and Smithing level 10", new EverythingSearch(session, database).All.Single(e => e.Group == SearchGroup.Town && e.Id == "blacksmith").Note);
            session.Pins.Pin(GoalKind.Town, "blacksmith", 1);
            Assert.AreEqual("First: Town Hall level 1 and Smithing level 10", session.Pins.StatusOf(session.Pins.Find(GoalKind.Town, "blacksmith")).Detail);
            session.AddTestGold(1_000_000);
            foreach (var need in session.Town.NextNeeds("blacksmith")) if (!need.IsGold) session.Inventory.AddSilently(need.ItemId, need.Count);
            Assert.AreNotEqual("blacksmith", GoldUses.For(session, database).FirstOrDefault(u => u.Link?.Group == SearchGroup.Town)?.Link.Id);
            var use = ItemRoutes.Uses(session, database, database.FindItem("copper_bar")).Single(r => r.Text == "Build the Blacksmith");
            Assert.IsFalse(use.Open);
            Assert.AreEqual($"level 1 needs {TownNeeds.For("blacksmith", 1)[1].Count}, first Town Hall level 1 and Smithing level 10", use.Note);
            Opened(session, hall: 1);
            Assert.AreEqual("blacksmith", GoldUses.For(session, database).First(u => u.Link?.Group == SearchGroup.Town).Link.Id);
            Assert.IsTrue(ItemRoutes.Uses(session, database, database.FindItem("copper_bar")).Single(r => r.Text == "Build the Blacksmith").Open);
        }

        [Test]
        public void WhoComesBackHearsWhatCanBeRebuilt()
        {
            var game = GameSession.CreateNew(0, "Away", DateTime.UtcNow, database);
            string Now(int from, int to) => string.Join(" ", TownConditions.OpenedBy(game, "smithing", from, to).Select(b => b.Id));
            game.Skills.SetXp("smithing", XpTable.XpForLevel(12));
            Assert.AreEqual("", Now(6, 12), "the Town Hall is in ruins");
            game.Town.SetLevel("town_hall", 1);
            Assert.AreEqual("blacksmith", Now(6, 12));
            Assert.AreEqual("", Now(6, 9));
            Assert.AreEqual("", Now(10, 12));
            game.Town.SetLevel("blacksmith", 1);
            Assert.AreEqual("", Now(6, 12));
        }
    }
}
