using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The late game says what happened: the end of an act, a map that was found, a fight the game was closed in.</summary>
    public class EndOfGameTests
    {
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;

        [SetUp]
        public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private GameSession Reload(GameSession session, Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            return GameSession.FromSave(0, data, database);
        }

        // ---- Quests ----

        [Test]
        public void NoQuestAsksForLessThanItsEnemyOrPlaceNeeds()
        {
            var quests = GameSession.CreateNew(0, "Reader", T0, database).Quests.Definitions;
            foreach (var quest in quests.Where(q => !string.IsNullOrEmpty(q.TargetEnemyId)))
            {
                var places = database.CombatAreas.Where(a => a.Enemies.Any(e => e.Id == quest.TargetEnemyId))
                    .Select(a => Math.Max(a.RequiredLevel, a.Enemies.First(e => e.Id == quest.TargetEnemyId).Level))
                    .Concat(database.Dungeons.Where(d => d.Waves.Any(w => w.Enemy.Id == quest.TargetEnemyId)).Select(d => d.RecommendedLevel)).ToList();
                Assert.IsNotEmpty(places, quest.Id);
                Assert.GreaterOrEqual(quest.RequiredSkillLevel, places.Min(), $"{quest.Title} asks for {quest.RequiredSkillLevel}");
            }
            foreach (var quest in quests.Where(q => !string.IsNullOrEmpty(q.TargetItemId)))
                if (database.FindSourceAction(quest.TargetItemId) is { Skill: not null } recipe && recipe.Skill.Id == quest.RequiredSkillId)
                    Assert.GreaterOrEqual(quest.RequiredSkillLevel, recipe.RequiredLevel, quest.Title);
        }

        [Test]
        public void TheEndOfAnActIsNewsOnceAlsoAfterARestart()
        {
            var session = GameSession.CreateNew(0, "Hero", T0, database);
            var quests = session.Quests;
            quests.Restore(quests.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Id != Act4Quests.Finale, progress = q.Goal }));
            Assert.IsFalse(quests.IsAllDone);
            Assert.AreEqual(0, quests.ActNews, "acts of an older save are not told again");
            Assert.IsTrue(quests.TryClaim(Act4Quests.Finale));
            Assert.IsTrue(quests.IsAllDone);
            Assert.AreEqual(4, quests.ActNews);
            var back = Reload(session);
            Assert.AreEqual(4, back.Quests.ActNews, "not seen yet");
            back.Quests.ActSeen();
            Assert.AreEqual(0, Reload(back).Quests.ActNews);
            foreach (var quest in quests.Definitions.Where(q => q.IsActFinal)) StringAssert.StartsWith($"{quest.ActTitle} complete! ", quests.EndingOf(quest), "the window leaves these words out");
        }

        // ---- Maps ----

        [Test]
        public void AMapFoundWhileAwayIsNamedInTheStory()
        {
            var session = RaidSimulation.Crafted(database, 90);
            foreach (var foe in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[foe.Id] = CombatManager.MapForSure - 1;
            foreach (var dungeon in database.Dungeons.Where(d => d.Id != "buried_sun")) session.Combat.Note(dungeon.Id);
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "night_drake"));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "night_drake"), "melee"), session.Combat.LastMessage);
            var found = new List<string>();
            session.Combat.MapFound += (id, _) => found.Add(id);
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(1));
            CollectionAssert.AreEqual(new[] { "buried_sun" }, found);
            CollectionAssert.AreEqual(new[] { "Temple of the Buried Sun" }, report.Fight.Maps);
            var story = WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem), new WelcomeStory.Facts());
            StringAssert.Contains("You found the map of Temple of the Buried Sun.", string.Join(" ", story.Sentences));
        }

        [Test]
        public void TheSummitsMapIsKeptWithWhatTheRunsBrought()
        {
            var session = RaidSimulation.Crafted(database, 90);
            foreach (var foe in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[foe.Id] = 1000;
            foreach (var place in database.Dungeons.Where(d => d.Id != "starfall_summit")) session.Combat.Note(place.Id);
            session.Combat.Records["void_citadel"] = 3; // for sure on the 4th
            var citadel = database.Dungeons.First(d => d.Id == "void_citadel");
            Assert.IsTrue(session.Combat.StartDungeon(citadel, "melee"), session.Combat.LastMessage);
            for (int i = 0; i < 20000 && session.Combat.IsActive; i++) session.Combat.Tick(.5f);
            Assert.AreEqual(4, session.Combat.DefeatedCount("void_citadel"));
            Assert.AreEqual("Starfall Summit", session.Combat.Haul.map);
        }

        // ---- Closed in the middle ----

        [Test]
        public void ClosingTheGameInTheTowerIsToldWithWhatWasKept()
        {
            var session = RaidSimulation.Crafted(database, 70);
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            Assert.IsTrue(Reload(session).LoadNotes.Any(n => n.Contains("during your climb") && n.Contains("not beaten a floor")));
            for (int i = 0; i < 100000 && session.Tower.IsRunning && session.Tower.Floor.Number <= 3; i++) session.Tower.Tick(.5f);
            var back = Reload(session);
            Assert.IsTrue(back.LoadNotes.Any(n => n.Contains("rewards of the 3 floors you beat")), string.Join(" ", back.LoadNotes));
            Assert.IsEmpty(Reload(back).LoadNotes, "told once");
            session.Tower.Leave();
            Assert.IsEmpty(Reload(session).LoadNotes);
        }

        [Test]
        public void ClosingTheGameInADungeonWithFriendsIsTold()
        {
            var session = GameSession.CreateNew(0, "Hero", T0, database);
            var back = Reload(session, data => data.closedInDungeon = "Sunken Mine");
            Assert.AreEqual(1, back.LoadNotes.Count(n => n.Contains("Sunken Mine with your friends") && n.Contains("It paid you nothing")));
            Assert.IsEmpty(Reload(back).LoadNotes);
        }

        // ---- Small words ----

        [Test]
        public void TowerRewardsSayThatTheyWaitForAFreeSlot()
        {
            var session = RaidSimulation.Crafted(database, 70);
            var told = new List<string>();
            session.Tower.Told += told.Add;
            string reward = TowerCatalog.FirstTimeReward(TowerCatalog.RewardEvery).itemId;
            session.Inventory.Set(reward, 0);
            foreach (var item in database.AllItems.Where(i => i.Id != reward && session.Inventory.Count(i.Id) == 0))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Set(item.Id, 1);
            Assert.IsFalse(session.Inventory.CanAdd(reward), $"{session.Inventory.UsedSlots} of {session.Inventory.Capacity}");
            Assert.IsTrue(session.Tower.Enter());
            for (int i = 0; i < 100000 && session.Tower.IsRunning && session.Tower.Floor.Number <= TowerCatalog.RewardEvery; i++) session.Tower.Tick(.5f);
            StringAssert.Contains("the items wait until a slot is free", told.First());
        }

        [Test]
        public void ABlockedHitIsNotNone()
        {
            var session = RaidSimulation.Crafted(database, 70);
            var boss = RaidCatalog.Bosses.First();
            var fighter = new RaidFighter(session, database, boss, 1, "melee", new System.Random(1));
            Assert.AreEqual("none yet", fighter.LastBlowText);
            var seen = new HashSet<string>();
            for (int i = 0; i < 400; i++) { fighter.Tick(.5f, new RaidMoment(boss.Foe(0, 70), 1, 1)); seen.Add(fighter.LastBlowText); }
            Assert.IsTrue(seen.Contains("blocked"));
            Assert.IsTrue(seen.Any(text => int.TryParse(text, System.Globalization.NumberStyles.AllowThousands, null, out int hit) && hit > 0));
        }

        [Test]
        public void WhatIsLostIsSaidOnceWhereItHasItsOwnLine()
        {
            var worn = database.AllItems.First(i => i.IsEquipment && i.GearPerks.Count > 0);
            var other = database.AllItems.First(i => i.IsEquipment && i.EquipmentSlot == worn.EquipmentSlot && i.GearPerks.Count == 0);
            StringAssert.Contains("You lose:", GearLook.Difference(worn, other));
            StringAssert.DoesNotContain("You lose:", GearLook.Difference(worn, other, withLost: false));
        }

        [Test]
        public void ATipWithNoFreePlaceSaysSo()
        {
            var row = new Rect(20, 200, 200, 40);
            var size = new Vector2(300, 126);
            var screen = new Vector2(1000, 700);
            var beside = new[] { GuideSide.Right };
            Assert.IsNull(GuidePlacement.PlaceFree(row, size, screen, beside, new[] { new Rect(0, 0, 1000, 700) }));
            Assert.IsNotNull(GuidePlacement.PlaceFree(row, size, screen, beside, new[] { new Rect(230, 0, 770, 300) }));
        }
    }
}
