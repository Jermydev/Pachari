using System;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>Quests in the buildings of the town and on the board at the same time: goods and rewards change hands once, and the names lead to somebody who is there.</summary>
    public class TownVisitTests : PageTests
    {
        private GameSession session;
        private TownView Town => (TownView)Get("town");
        private VisualElement Window => root.Q("town-rebuild");
        private VisualElement Board => root.Q("quest-view");

        private static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private void Begin(string questId)
        {
            session = GameSession.CreateNew(0, "Town", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            foreach (string item in session.Inventory.Slots.ToList()) session.Inventory.Set(item, 0);
            Call("Bind", session);
            TownPeopleTests.ComeTo(session, questId);
        }

        private static IEnumerable<string> InTown => StoryQuests.Build().Where(q => q.Building != null && q.Parts.Any(p => p.Kind == QuestPartKind.Bring)).Select(q => q.Id);
        private Button HandOver(VisualElement where, QuestDefinition quest) =>
            where.Query(className: "quest-card").ToList().FirstOrDefault(c => c.Q<Label>(className: "quest-card__title").text == quest.Title)?.Query<Button>().ToList().FirstOrDefault(b => b.text is "Hand over" or "Claim reward" && b.style.visibility != Visibility.Hidden);

        [Test]
        public void GoodsAreTakenOnceWhereverTheyAreHandedIn()
        {
            var bad = new List<string>();
            foreach (string id in InTown)
                foreach (int percent in new[] { 50, 100, 150 })
                {
                    Begin(id);
                    var quest = session.Quests.Definitions.Single(q => q.Id == id);
                    var goods = quest.Parts.Where(p => p.Kind == QuestPartKind.Bring).ToList();
                    var had = goods.ToDictionary(p => p, p => (long)Math.Max(1, p.Count * percent / 100));
                    foreach (var part in goods) session.Inventory.Add(part.TargetId, had[part]);
                    Call("ShowTown");
                    Town.Select(quest.Place);
                    Call("RefreshTownRebuild");
                    var button = HandOver(Window, quest);
                    if (button == null) { bad.Add($"{id} {percent}%: no button in the town"); continue; }
                    Click(button); Click(button); Click(button);
                    if (session.Quests.GetProgress(id).claimed) bad.Add($"{id} {percent}%: a third click of the same press claimed");
                    Call("ShowQuests"); Call("RefreshQuestView");
                    if (HandOver(Board, quest) is { } again && !session.Quests.GetReadyToClaim().Contains(quest)) { Click(again); Click(again); }
                    foreach (var part in goods)
                    {
                        long given = Math.Min(part.Count, had[part]);
                        if (session.Inventory.Count(part.TargetId) != had[part] - given) bad.Add($"{id} {percent}%: {part.TargetId} {session.Inventory.Count(part.TargetId)} left of {had[part]}, {given} wanted");
                        if (session.Quests.DoneOf(quest, part) != given) bad.Add($"{id} {percent}%: {part.TargetId} counts {session.Quests.DoneOf(quest, part)}");
                    }
                }
            Assert.IsEmpty(bad, string.Join("\n", bad.Take(40)));
        }

        [Test]
        public void TheRewardIsPaidOnceWhenBoardAndTownAreClickedTogether()
        {
            foreach (string id in InTown)
            {
                Begin(id);
                var quest = session.Quests.Definitions.Single(q => q.Id == id);
                session.Quests.Restore(session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal })
                    .Append(new QuestProgressEntry { id = id, accepted = true, progress = quest.Goal, parts = quest.Parts.Select(p => new QuestPartEntry { key = p.Key, count = p.Count }).ToList() }), 0);
                Call("ShowQuests"); Call("RefreshQuestView");
                var board = HandOver(Board, quest);
                Call("ShowTown"); Town.Select(null); Town.Select(quest.Place); Call("RefreshTownRebuild");
                var town = HandOver(Window, quest);
                Assert.IsNotNull(board, id); Assert.IsNotNull(town, id);
                Assert.AreEqual("Claim reward", town.text);
                long gold = session.Gold;
                Click(town); Click(board); Click(town); Click(board);
                long paid = session.Gold - gold;
                Assert.IsTrue(session.Quests.GetProgress(id).claimed, id);
                Assert.AreEqual((long)quest.GoldReward + (quest.IsActFinal ? quest.ActGoldReward : 0), paid, id);
            }
        }

        [Test]
        public void TheOldCardOfAnotherProfileGivesNothing()
        {
            Begin("quest.mining.first-vein");
            var one = session;
            one.Inventory.Add("stone", 25);
            Call("ShowTown"); Town.Select("blacksmith"); Call("RefreshTownRebuild");
            var button = HandOver(Window, one.Quests.Definitions.Single(q => q.Id == "quest.mining.first-vein"));
            Begin("quest.mining.first-vein");
            session.Inventory.Add("stone", 25);
            if (button.panel != null) Click(button);
            Assert.AreEqual(25, one.Inventory.Count("stone"), "the first profile is not open any more");
            Assert.AreEqual(25, session.Inventory.Count("stone"));
            Call("ShowTown"); Town.Select("blacksmith"); Call("RefreshTownRebuild");
            Click(HandOver(Window, session.Quests.Definitions.Single(q => q.Id == "quest.mining.first-vein")));
            Assert.AreEqual(25, one.Inventory.Count("stone"));
            Assert.AreEqual(0, session.Inventory.Count("stone"));
        }

        [Test]
        public void HandingInWhileAFightRunsChangesNothingElse()
        {
            Begin("quest.mining.first-vein");
            session.Inventory.Add("stone", 25);
            session.Inventory.Add("large_health_potion", 100);
            var area = database.CombatAreas.First();
            session.Combat.TryEquipItem("melee", Pachari.Items.EquipmentSlot.Potion, database.FindItem("large_health_potion"));
            Call("ShowTown"); Town.Select("blacksmith"); Call("RefreshTownRebuild");
            bool fights = session.Combat.StartAreaCombat(area, area.Enemies[0], "melee");
            var enemy = session.Combat.CurrentEnemy;
            Click(HandOver(Window, session.Quests.Definitions.Single(q => q.Id == "quest.mining.first-vein")));
            Assert.AreEqual(0, session.Inventory.Count("stone"));
            Assert.AreEqual((fights, enemy), (session.Combat.IsActive, session.Combat.CurrentEnemy));
        }

        /// <summary>The window of a house stays open while the player is on the Quest Board. What the board said there has nothing to do with whoever lives here.</summary>
        [Test]
        public void WhatTheBoardSaidIsNoNewsInAHouse()
        {
            Begin("quest.act1.first-fight");
            Label News() => Window.Q<Label>(className: "town-people__news");
            Call("ShowTown"); Town.Select("inn"); Call("RefreshTownRebuild");
            Assert.AreEqual("", News().text);
            Call("ShowQuests");
            for (int i = 0; i < 5; i++) session.Quests.RecordEnemyDefeat("goblin_scout", "melee");
            Assert.IsTrue(session.Quests.TryClaim("quest.act1.first-fight"));
            Call("ShowTown"); Call("RefreshTownRebuild");
            Assert.AreEqual("", News().text, "Tobin has nothing to do with the scouts");
            Begin("quest.mining.first-vein");
            Call("ShowTown");
            Town.Select("blacksmith"); Call("RefreshTownRebuild");
            session.Inventory.Add("stone", 25);
            session.Quests.HandOver("quest.mining.first-vein");
            Call("RefreshTownRebuild");
            StringAssert.Contains("Handed over", News().text, "but here it was just handed in");
        }

        // ---- Names ----

        /// <summary>The story names Kester on the quest. The dungeon's card has to say the same name then.</summary>
        [Test]
        public void TheDungeonCardNamesTheBossLikeTheQuest()
        {
            Begin("quest.act6.moonlit-herd");
            var panel = Get("combatPanel");
            string Card() => string.Join(" | ", root.Query<Label>(className: "dungeon-wave__name").ToList().Select(l => l.text).Concat(root.Query<Label>(className: "combat-region__description").ToList().Select(l => l.text)).Where(t => t.Contains("Black Rider") || t.Contains("Kester")));
            void Look()
            {
                panel.GetType().GetMethod("Refresh", Hidden | System.Reflection.BindingFlags.Public, null, Type.EmptyTypes, null)?.Invoke(panel, null);
                panel.GetType().GetMethod("ShowDungeons").Invoke(panel, null);
            }
            Look();
            StringAssert.Contains("The Black Rider", Card());
            foreach (var quest in session.Quests.Definitions.Where(q => q.ActNumber == 6 && !q.IsActFinal).ToList())
            {
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) { session.Inventory.Add(part.TargetId, part.Count); session.Quests.HandOver(quest.Id); }
                for (int i = 0; i < 60 && quest.Parts.Count == 0; i++) session.Quests.RecordEnemyDefeat(quest.TargetEnemyId, "melee");
                session.Quests.TryClaim(quest.Id);
            }
            Assert.IsTrue(session.Quests.HasComeTo("quest.act3.antler_saint"));
            Look();
            Assert.AreEqual("Kester", database.Dungeons.Single(d => d.Id == "spiritwood_hollow").Waves.Last().Enemy.DisplayName);
            StringAssert.DoesNotContain("The Black Rider", Card(), "the quest says Kester, the card of the same dungeon still another name");
        }

        // ---- Where people are ----

        /// <summary>Whoever is far away in the texts of a step is not at home in the town.</summary>
        [Test]
        public void NobodyIsAtHomeWhileTheirQuestSaysThatTheyAreFarAway()
        {
            var far = new Dictionary<string, string>
            {
                ["quest.act7.gargoyles"] = "Bram Oakes", ["quest.act3.winter_king"] = "Bram Oakes", ["quest.act3.summit-ropes"] = "Bram Oakes", ["quest.act3.above-the-clouds"] = "Bram Oakes",
                ["quest.act10.sand-boots"] = "Tobin Reed", ["quest.act10.wells"] = "Pell", ["quest.act10.neferis"] = "Pell",
            };
            var bad = new List<string>();
            foreach (var (quest, person) in far)
            {
                Begin(quest);
                foreach (var building in TownCatalog.Buildings)
                    foreach (var here in TownPeople.At(building.Id, session.Quests).Where(p => p.Name == person)) bad.Add($"{quest}: {person} is in the {building.Name} (\"{here.Line}\")");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>"Idda, Market" on a card leads to the market only as long as she is there; later it is a line of text.</summary>
        [Test]
        public void ANameThatLeadsToTheTownLeadsToThatPerson()
        {
            var bad = new List<string>();
            foreach (string stop in new[] { "quest.act9.cold-stove", "quest.act3.above-the-clouds", "quest.act4.ridge-fires", "quest.act4.long-dark", null })
            {
                Begin(stop);
                Call("ShowQuests");
                Call("SetQuestView", QuestJournalView.Completed);
                Call("RefreshQuestView");
                foreach (string text in Board.Query<Button>(className: "quest-card__giver").ToList().Select(b => b.text).Distinct())
                {
                    string name = text.Substring(0, text.LastIndexOf(',')), place = text.Substring(text.LastIndexOf(',') + 2);
                    if (!TownPeople.At(TownCatalog.Buildings.Single(b => b.Name == place).Id, session.Quests).Any(p => p.Name == name)) bad.Add($"{stop ?? "after the end"}: {text}");
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
