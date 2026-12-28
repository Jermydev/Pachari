using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>What to do for a closed place, what dungeon runs brought, all better gear at once, and which building can be paid for.</summary>
    public class WayOnTests
    {
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Way", T0, database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));

        // ---- Closed places ----

        [Test]
        public void EveryClosedPlaceLeadsToSomethingThatCanBeDoneNowUntilItIsOpen()
        {
            foreach (string id in database.CombatAreas.Select(a => a.Id).Concat(database.Dungeons.Select(d => d.Id)))
            {
                SetUp();
                int steps = 0;
                while (session.Combat.StepTo(id) is { } step)
                {
                    Assert.Less(steps++, 60, id);
                    Assert.IsNotEmpty(step.text, id);
                    var area = database.CombatAreas.FirstOrDefault(a => a.Enemies.Any(e => e.Id == step.targetId));
                    var dungeon = database.Dungeons.FirstOrDefault(d => d.Id == step.targetId);
                    Assert.IsTrue(area != null || dungeon != null, $"{id}: {step.targetId}");
                    Assert.IsEmpty(session.Combat.Gate(area != null ? area.Id : dungeon.Id), $"{id}: {step.text} is closed itself");
                    long before = session.Combat.Records.GetValueOrDefault(step.targetId);
                    session.Combat.Records[step.targetId] = before < 100 ? 100 : 1000;
                    // The maps are found by fighting on.
                    foreach (var other in database.Dungeons)
                        if (step.text.StartsWith("Find the map of " + ItemCatalog.DungeonInText(other.DisplayName))) session.Combat.Records[other.Id + "_map"] = 1;
                    if (step.targetId == "void_citadel") session.Combat.Records["summit_map"] = 1;
                }
                if (id != "hollow_throne") Assert.IsEmpty(session.Combat.Gate(id), id);
            }
        }

        [Test]
        public void AQuestForAClosedDungeonNamesTheMissingStepAndGoesThere()
        {
            var quests = session.Quests.Definitions.Where(q => q.Objective == QuestObjectiveKind.EnemyDefeats).ToList();
            var boss = quests.First(q => database.Dungeons.Any(d => d.Id == "ashen_sanctum" && d.Waves.Any(w => w.Enemy.Id == q.TargetEnemyId))
                && !database.CombatAreas.Any(a => a.Enemies.Any(e => e.Id == q.TargetEnemyId)));
            foreach (var area in database.CombatAreas) foreach (var enemy in area.Enemies) session.Combat.Records[enemy.Id] = 100;
            session.Combat.Records["hobgoblin_camp"] = 1;
            session.Combat.Records["sunken_mine"] = 1;
            session.Combat.Records["crystal_golem"] = 4;
            var goal = NextSteps.Goal(session, database, boss).Value;
            Assert.AreEqual("First beat 15 Crystal Golems: 4 of 15.", goal.text);
            Assert.AreEqual((SearchGroup.Areas, "crystal_golem"), (goal.link.Group, goal.link.Extra));
            Assert.IsTrue(database.CombatAreas.Single(a => a.Id == goal.link.Id).Enemies.Any(e => e.Id == "crystal_golem"));

            session.Combat.Records["crystal_golem"] = 15;
            goal = NextSteps.Goal(session, database, boss).Value;
            StringAssert.StartsWith("Find the map of the Ashen Sanctum: the Cave Troll carries it", goal.text);
            Assert.AreEqual("cave_troll", goal.link.Extra);

            session.Combat.Records["ashen_sanctum_map"] = 1;
            goal = NextSteps.Goal(session, database, boss).Value;
            Assert.AreEqual((SearchGroup.Dungeons, "ashen_sanctum"), (goal.link.Group, goal.link.Id));
        }

        // ---- Chests and runs ----

        [Test]
        public void EveryDungeonChestSaysWhereItIsFromAndWhatToDo()
        {
            foreach (var dungeon in database.Dungeons.Where(d => d.Chest != null))
            {
                Assert.AreEqual(dungeon, database.DungeonForChest(dungeon.Chest.Id));
                StringAssert.Contains(ItemCatalog.DungeonInText(dungeon.DisplayName), RareMomentWords.DungeonChestText(dungeon));
            }
            Assert.IsNull(RareMomentWords.DungeonChestText(database.DungeonForChest("copper_bar")));
        }

        [Test]
        public void WhatRunsBroughtInWords()
        {
            var chest = database.Dungeons.First(d => d.Chest.DisplayName == "Briar Chest").Chest;
            Assert.AreEqual("12,345 gold, 88,000 Knight XP, 40,000 Defense XP and 4 Briar Chests", RareMomentWords.HaulText(12345, "melee", 88000, 40000, chest, 4));
            Assert.AreEqual("10 gold", RareMomentWords.HaulText(10, "melee", 0, 0, chest, 0));
            Assert.AreEqual("", RareMomentWords.HaulText(0, "melee", 0, 0, null, 0));
            Assert.AreEqual("2 Coral Reliquaries", RareMomentWords.Several("Coral Reliquary", 2));
            Assert.AreEqual("1 Coral Reliquary", RareMomentWords.Several("Coral Reliquary", 1));
        }

        private GameSession InDungeon(out DungeonDefinition dungeon)
        {
            var ready = RaidSimulation.Crafted(database, 60, 100000);
            dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).First();
            DungeonSimulation.Open(ready, dungeon.Id);
            Assert.IsTrue(ready.Combat.StartDungeon(dungeon, "melee"), ready.Combat.LastMessage);
            return ready;
        }

        [Test]
        public void TheRunsCountTheirGoldXpAndChestsAlsoAcrossASave()
        {
            var ready = InDungeon(out var dungeon);
            long gold = ready.Gold, melee = ready.Skills.GetXp("melee"), defence = ready.Skills.GetXp("defence");
            for (int i = 0; i < 40; i++) ready.Combat.Tick(.25f);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(ready.ToSaveData(T0)));
            Assert.AreEqual(dungeon.Id, data.runHaul.dungeonId);
            ready = GameSession.FromSave(0, data, database);
            Assert.IsTrue(ready.Combat.IsActive, "the fight goes on after loading");
            for (int i = 0; ready.Combat.IsActive && i < 400000; i++) ready.Combat.Tick(.25f);
            var haul = ready.Combat.Haul;
            Assert.AreEqual((1, 1), (haul.runs, haul.chests));
            Assert.AreEqual(ready.Gold - gold, haul.gold);
            Assert.AreEqual(ready.Skills.GetXp("melee") - melee, haul.styleXp);
            Assert.AreEqual(ready.Skills.GetXp("defence") - defence, haul.defenceXp);
            Assert.Greater(haul.styleXp, 0);
        }

        [Test]
        public void TheWelcomeTellsWhatTheRunsBrought()
        {
            var ready = InDungeon(out var dungeon);
            var report = ready.Combat.SimulateAway(4 * 3600);
            Assert.AreEqual(1, report.Runs);
            Assert.AreEqual(dungeon.Chest, report.Chest);
            Assert.AreEqual(1, report.ChestsFound);
        }

        // ---- Better gear ----

        [Test]
        public void AllBetterGearIsFoundAtOnceAndNothingIsLeftAfterwards()
        {
            foreach (string id in new[] { "mining", "fishing", "smithing" })
            {
                SetUp();
                Level(id, 60);
                var skill = database.Get(id);
                foreach (var item in skill.EquipmentItems.Where(i => i.RequiredSkillLevel <= 60 && !i.IsBait)) session.Inventory.Set(item.Id, 1);
                var swaps = BetterGear.For(session, database, skill);
                Assert.Greater(swaps.Count, 2, id);
                CollectionAssert.AllItemsAreUnique(swaps.Select(s => s.Slot));
                Assert.AreEqual(swaps.Count, BetterGear.Wear(session, swaps), id);
                Assert.AreEqual(0, SkillGear.Better(session, database, skill).Count, id);
                Assert.AreEqual(0, BetterGear.For(session, database, skill).Count, id);
            }
        }

        [Test]
        public void WhatANewPieceLacksIsAlwaysNamed()
        {
            int named = 0;
            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                SetUp();
                Level(skill.Id, 99);
                var all = database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill.Id && !i.IsBait).ToList();
                foreach (var old in all)
                foreach (var other in all.Where(o => o != old && o.EquipmentSlot == old.EquipmentSlot && o.GearRarity >= old.GearRarity))
                {
                    session.Inventory.Set(old.Id, 1);
                    if (!session.Equipment.TryEquip(skill.Id, old.EquipmentSlot, old, session.Inventory, 99)) continue;
                    foreach (var item in all) session.Inventory.Set(item.Id, item == other ? 1 : 0);
                    foreach (var swap in BetterGear.For(session, database, skill).Where(s => s.Old != null))
                    {
                        var kept = GearPerks.Of(swap.New).Select(p => p.perk).ToList();
                        if (GearPerks.Of(swap.Old).All(p => kept.Contains(p.perk))) continue;
                        named++;
                        Assert.IsNotEmpty(swap.Lost, $"{swap.Old.DisplayName} to {swap.New.DisplayName}");
                    }
                }
            }
            Assert.Greater(named, 0, "the test met no such case");
        }

        [Test]
        public void EverySkillAtOnceTakesFightsToo()
        {
            Level("melee", 20); Level("defence", 20); Level("mining", 20);
            session.Inventory.Add("iron_sword", 1);
            session.Inventory.Add(database.Get("mining").EquipmentItems.First(i => i.RequiredSkillLevel <= 20 && i.EquipmentSlot == EquipmentSlot.Helmet).Id, 1);
            var swaps = BetterGear.ForAll(session, database);
            CollectionAssert.IsSubsetOf(new[] { "melee", "mining" }, swaps.Select(s => s.Skill.Id).ToList());
            Assert.AreEqual(swaps.Count, BetterGear.Wear(session, swaps));
            Assert.AreEqual("iron_sword", session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
        }

        [Test]
        public void EveryPieceIsOnceInTheListForAllSkills()
        {
            foreach (string style in RaidFighter.Styles) Level(style, 60);
            Level("defence", 60);
            foreach (var item in database.AllItems.Where(i => i.IsEquipment && i.RequiredSkillLevel <= 60)) session.Inventory.Set(item.Id, 1);
            var swaps = BetterGear.ForAll(session, database);
            CollectionAssert.AllItemsAreUnique(swaps.Select(s => s.New.Id));
            Assert.IsTrue(swaps.Any(s => s.Skill.Id == "defence"), "the shield");
            // One row is unticked: that piece stays in the bank.
            var kept = swaps.First(s => s.Skill.Id == "melee" && s.Slot == EquipmentSlot.Helmet);
            Assert.AreEqual(swaps.Count - 1, BetterGear.Wear(session, swaps.Where(s => s != kept)));
            Assert.AreEqual(1, session.Inventory.Count(kept.New.Id));
            Assert.AreNotEqual(kept.New.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Helmet));
        }

        // ---- The town ----

        [Test]
        public void ABuildingIsMarkedOnlyWhenEverythingIsThere()
        {
            TownConditionTests.Opened(session);
            var needs = session.Town.NextNeeds("blacksmith");
            Assert.IsFalse(session.CanPayBuilding("blacksmith"));
            session.AddTestGold(needs[0].Count);
            for (int i = 1; i < needs.Count; i++) session.Inventory.Set(needs[i].ItemId, needs[i].Count);
            Assert.IsTrue(session.CanPayBuilding("blacksmith"));
            session.Inventory.Marks.SetLocked(needs[1].ItemId, true);
            Assert.IsFalse(session.CanPayBuilding("blacksmith"), "a locked item is never given away");
            session.Inventory.Marks.SetLocked(needs[1].ItemId, false);
            session.DonateToTown("blacksmith", 1, needs[1].Count);
            Assert.IsTrue(session.CanPayBuilding("blacksmith"), "what was given already counts");
            Assert.IsFalse(session.CanPayBuilding("castle"), "no such building");
        }
    }
}
