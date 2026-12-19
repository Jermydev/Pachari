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
        private static QuestDefinition[] Act4(QuestJournal journal) => journal.Definitions.Where(q => q.ActNumber == 4).OrderBy(q => q.Step).ToArray();

        [Test]
        public void SixContractsFollowTheLastFiveSealsAndEndInTheThrone()
        {
            var journal = New(database).Quests;
            var act = Act4(journal);
            Assert.AreEqual(6, act.Length);
            Assert.AreEqual("quest.act3.astral_hydra", act[0].PrerequisiteQuestId);
            for (int i = 1; i < act.Length; i++) Assert.AreEqual(act[i - 1].Id, act[i].PrerequisiteQuestId);
            Assert.IsTrue(act.Last().IsActFinal);
            Assert.AreEqual(1, act.Count(q => q.IsActFinal));
            Assert.AreEqual(Act4Quests.Finale, act.Last().Id);
            Assert.AreSame(act.Last(), journal.Definitions.Last());
        }

        [Test]
        public void EachContractNeedsLevel90ToFightAndPaysAboutAnHourOfGold()
        {
            var journal = New(database).Quests;
            foreach (var quest in Act4(journal))
            {
                Assert.That(quest.GoldReward, Is.InRange(150000, 250000), quest.Id);
                int needed = quest.RequiredSkillId == "combat" ? quest.RequiredSkillLevel : 90;
                Assert.GreaterOrEqual(needed, quest.RequiredSkillId == "combat" ? 90 : 88, quest.Id);
                StringAssert.DoesNotContain(" - ", quest.Description);
            }
            Assert.AreEqual(95, journal.Definitions.Single(q => q.Id == Act4Quests.Finale).RequiredSkillLevel);
        }

        [Test]
        public void EveryTargetExistsAndItsWorkNeedsTheSkillLevelTheContractSays()
        {
            foreach (var quest in Act4(New(database).Quests))
            {
                if (!string.IsNullOrEmpty(quest.TargetEnemyId))
                    Assert.IsTrue(database.CombatAreas.SelectMany(a => a.Enemies).Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                        .Any(e => e.Id == quest.TargetEnemyId), $"{quest.Id}: no enemy {quest.TargetEnemyId}");
                if (!string.IsNullOrEmpty(quest.TargetItemId))
                {
                    var makers = database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null && a.Item.Id == quest.TargetItemId).ToList();
                    Assert.IsNotEmpty(makers, $"{quest.Id}: nothing makes {quest.TargetItemId}");
                    Assert.IsTrue(makers.Any(a => a.RequiredLevel <= quest.RequiredSkillLevel), quest.Id);
                }
                foreach (var reward in quest.ItemRewards.Concat(quest.ActItemRewards))
                    Assert.IsTrue(reward.ItemIds.Any(id => database.FindItem(id) != null), $"{quest.Id}: reward {string.Join("/", reward.ItemIds)} missing");
            }
        }

        [Test]
        public void TheMixHasFightingAGatheringJobACraftAndAPotionJob()
        {
            var act = Act4(New(database).Quests);
            Assert.GreaterOrEqual(act.Count(q => q.Objective == QuestObjectiveKind.EnemyDefeats), 3);
            Assert.IsTrue(act.Any(q => q.TargetItemId == "aetherite_ore"), "a gathering job");
            Assert.IsTrue(act.Any(q => q.TargetItemId == "aetherite_bar"), "a crafting job");
            Assert.IsTrue(act.Any(q => q.TargetItemId == "divine_health_potion" && q.RequiredSkillLevel == 88), "the potion job");
        }

        [Test]
        public void ActThreeLeadsIntoItAndActFourHasATrueEnding()
        {
            var session = New(database);
            var journal = session.Quests;
            var hydra = journal.Definitions.Single(q => q.Id == "quest.act3.astral_hydra");
            StringAssert.Contains("last seal breaks", hydra.Description);
            StringAssert.Contains("Act 4 is now open", hydra.ActEnding);
            // The Act 4 contracts are closed until the Act 3 finale is filed, then the first one opens.
            Assert.IsFalse(journal.IsUnlocked(journal.Definitions.Single(q => q.Id == "quest.act4.cold-stars")));
            var all = journal.Definitions.TakeWhile(q => q.ActNumber < 4).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
            journal.Restore(all);
            session.Skills.SetXp("melee", XpTable.XpForLevel(90));
            session.Skills.SetXp("defence", XpTable.XpForLevel(90));
            Assert.IsTrue(journal.IsUnlocked(journal.Definitions.Single(q => q.Id == "quest.act4.cold-stars")));
            // The last act says its own ending and promises no next act.
            var finale = Act4(journal).Last();
            Assert.AreEqual(Act4Quests.ActEnding, finale.ActEnding);
            StringAssert.DoesNotContain("next act", finale.ActEnding);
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
            StringAssert.Contains("Act 4", session.Combat.Gate("hollow_throne"));
            session.Quests.Restore(session.Quests.Definitions.Select(q => new QuestProgressEntry
                { id = q.Id, accepted = true, claimed = q.Id != Act4Quests.Finale, progress = q.Goal }));
            session.Quests.TryAccept(Act4Quests.Finale); // the journal tells the session it changed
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
            Assert.IsTrue(Act4(New(database).Quests).Last().ActItemRewards.Any(r => r.ItemIds.Contains("sealkeepers_lantern")), "obtainable");
        }

        [Test]
        public void FilingTheFinalContractPaysTheCharmAndTheActGold()
        {
            var session = New(database);
            var journal = session.Quests;
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Id != Act4Quests.Finale, progress = q.Goal }));
            long before = session.Gold;
            Assert.IsTrue(journal.TryClaim(Act4Quests.Finale), journal.LastMessage);
            Assert.AreEqual(1, session.Inventory.Count("sealkeepers_lantern"));
            Assert.GreaterOrEqual(session.Gold - before, 400000);
            Assert.AreEqual(Act4Quests.ActEnding, journal.LastMessage);
            Assert.IsTrue(journal.CurrentActComplete);
        }

        [Test]
        public void ALostLanternCanBeBoughtAgainOnceTheActIsDone()
        {
            var session = New(database);
            var journal = session.Quests;
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = q.Id != Act4Quests.Finale, progress = q.Goal }));
            Assert.IsFalse(session.CanBuyLantern, "not before the act is done");
            journal.TryClaim(Act4Quests.Finale);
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

        [Test]
        public void OilForTheLongDarkNeedsBothAlchemyAndHerbalism()
        {
            var session = New(database);
            var journal = session.Quests;
            var oil = journal.Definitions.Single(q => q.Id == "quest.act4.long-dark");
            journal.Restore(journal.Definitions.Where(q => q.Step < oil.Step || q.ActNumber < 4).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            session.Skills.SetXp("alchemy", XpTable.XpForLevel(88));
            session.Skills.SetXp("herbalism", XpTable.XpForLevel(60));
            Assert.IsFalse(journal.IsUnlocked(oil));
            StringAssert.Contains("Herbalism level 90", journal.UnlockReason(oil));
            StringAssert.DoesNotContain("Alchemy", journal.UnlockReason(oil));
            StringAssert.Contains("Herbalism level 90", oil.Description);
            session.Skills.SetXp("herbalism", XpTable.XpForLevel(90));
            Assert.IsTrue(journal.IsUnlocked(oil), journal.UnlockReason(oil));
        }
    }
}
