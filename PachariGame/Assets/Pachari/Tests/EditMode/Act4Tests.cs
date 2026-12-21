using System;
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
    /// <summary>Act 4, The Last Light: the contracts, the dungeon they lead to, the boss and the charm.</summary>
    public class Act4Tests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private static GameSession New(SkillDatabase database) => GameSession.CreateNew(0, "Act4", DateTime.UtcNow, database);
        private static QuestDefinition[] LastActOf(QuestJournal journal) => journal.Definitions.Where(q => q.ActNumber == journal.Definitions[^1].ActNumber).OrderBy(q => q.Step).ToArray();

        [Test]
        public void TheLastActFollowsTheHydraAndEndsInTheThrone()
        {
            var journal = New(database).Quests;
            var act = LastActOf(journal);
            Assert.AreEqual(12, act[0].ActNumber);
            Assert.AreEqual(journal.Definitions.Single(q => q.Id == "quest.act3.astral_hydra").Stop + 1, act[0].Stop);
            Assert.AreEqual(1, act.Count(q => q.IsActFinal));
            Assert.AreEqual(LastAct.Finale, act.Last().Id);
            Assert.AreSame(act.Last(), journal.Definitions.Last());
            Assert.AreEqual(95, act.Last().RequiredSkillLevel);
        }

        [Test]
        public void EveryTargetAndEveryRewardExists()
        {
            foreach (var quest in LastActOf(New(database).Quests))
            {
                if (!string.IsNullOrEmpty(quest.TargetEnemyId))
                    Assert.IsTrue(database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                        .Any(e => e.Id == quest.TargetEnemyId), $"{quest.Id}: no enemy {quest.TargetEnemyId}");
                foreach (var reward in quest.ItemRewards.Concat(quest.ActItemRewards))
                    Assert.IsTrue(reward.ItemIds.Any(id => database.FindItem(id) != null), $"{quest.Id}: reward {string.Join("/", reward.ItemIds)} missing");
            }
        }

        [Test]
        public void TheLastActIsClosedUntilTheHydraFallsAndPromisesNoOther()
        {
            var session = New(database);
            var journal = session.Quests;
            var first = LastActOf(journal)[0];
            Assert.IsFalse(journal.IsUnlocked(first));
            journal.Restore(journal.Definitions.TakeWhile(q => q.ActNumber < 12).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.IsTrue(journal.IsUnlocked(first));
            StringAssert.DoesNotContain("next act", LastActOf(journal).Last().ActEnding);
        }

        [Test]
        public void TheDungeonIsShortAndHoldsTheHardBossAndAChest()
        {
            var dungeon = database.Dungeons.Single(d => d.Id == "hollow_throne");
            Assert.AreEqual(95, dungeon.RecommendedLevel);
            Assert.LessOrEqual(dungeon.Waves.Count, 3);
            var boss = dungeon.Waves.Last().Enemy;
            Assert.AreEqual("hollow_sovereign", boss.Id);
            Assert.IsTrue(boss.IsBoss);
            Assert.AreEqual(1, dungeon.Waves.Last().Count);
            Assert.IsNotNull(boss.Icon, "its picture");
            Assert.Greater(boss.MaximumHealth, database.Dungeons.Single(d => d.Id == "starfall_raid").Waves.Last().Enemy.MaximumHealth, "harder than the Astral Hydra");
            Assert.AreEqual(100, dungeon.ChestDrops.Sum(d => d.ChancePercent), "the chest table adds up");
            Assert.IsNotNull(dungeon.Chest);
            Assert.IsNotNull(dungeon.Chest.Icon);
        }

        [Test]
        public void TheDungeonOpensWhenTheFinaleIsTakenAndStaysOpenThroughASave()
        {
            var session = New(database);
            var dungeon = database.Dungeons.Single(d => d.Id == "hollow_throne");
            StringAssert.Contains("the last quest of the story", session.Combat.Gate("hollow_throne"));
            session.Quests.Restore(session.Quests.Definitions.Select(q => new QuestProgressEntry
                { id = q.Id, accepted = true, claimed = q.Id != LastAct.Finale, progress = q.Goal }));
            session.Quests.TryAccept(LastAct.Finale); // the journal tells the session it changed
            session.TickContent(1.1f);
            Assert.IsEmpty(session.Combat.Gate("hollow_throne"));
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            Assert.IsEmpty(back.Combat.Gate("hollow_throne"));
        }

        [Test]
        public void TheCharmIsAHigherLevelCombatCharmThatTheFinaleGives()
        {
            var charm = database.FindItem("sealkeepers_lantern");
            var pendant = database.FindItem("sunstone_pendant");
            Assert.IsNotNull(charm);
            Assert.AreEqual(EquipmentSlot.Charm, charm.EquipmentSlot);
            Assert.AreEqual(95, charm.RequiredSkillLevel);
            Assert.Greater(charm.CombatPower, pendant.CombatPower);
            Assert.GreaterOrEqual(charm.CombatGuard, pendant.CombatGuard);
            Assert.IsNotNull(charm.Icon, "a painted picture");
            Assert.IsTrue(LastActOf(New(database).Quests).Last().ActItemRewards.Any(r => r.ItemIds.Contains("sealkeepers_lantern")), "obtainable");
        }

        [Test]
        public void FilingTheFinalContractPaysTheCharmAndTheActGold()
        {
            var session = New(database);
            var journal = session.Quests;
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Id != LastAct.Finale, progress = q.Goal }));
            long before = session.Gold;
            Assert.IsTrue(journal.TryClaim(LastAct.Finale), journal.LastMessage);
            Assert.AreEqual(1, session.Inventory.Count("sealkeepers_lantern"));
            Assert.GreaterOrEqual(session.Gold - before, 400000);
            Assert.AreEqual(LastActOf(journal).Last().ActEnding, journal.LastMessage);
            Assert.IsTrue(journal.CurrentActComplete);
        }

        [Test]
        public void ALostLanternCanBeBoughtAgainOnceTheActIsDone()
        {
            var session = New(database);
            var journal = session.Quests;
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Id != LastAct.Finale, progress = q.Goal }));
            Assert.IsFalse(session.CanBuyLantern, "not before the act is done");
            journal.TryClaim(LastAct.Finale);
            Assert.IsFalse(session.CanBuyLantern, "still has it");
            session.Inventory.TryRemove("sealkeepers_lantern", 1); // a death took it
            Assert.IsTrue(session.CanBuyLantern);
            long before = session.Gold;
            Assert.IsTrue(session.TryBuyLantern());
            Assert.AreEqual(GameSession.LanternPrice, before - session.Gold, "the whole price was taken");
            Assert.AreEqual(1, session.Inventory.Count("sealkeepers_lantern"));
            Assert.IsFalse(session.CanBuyLantern, "only one at a time");

            var poor = New(database); // the act was filed long ago and it has no gold
            poor.Quests.Restore(poor.Quests.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.IsTrue(poor.CanBuyLantern);
            Assert.IsFalse(poor.TryBuyLantern(), "too little gold");
            poor.AddTestGold(GameSession.LanternPrice);
            Assert.IsFalse(session.CanBuyLantern, "only one at a time");
        }
    }
}
