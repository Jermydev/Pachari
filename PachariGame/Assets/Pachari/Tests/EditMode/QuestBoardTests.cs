using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The real quest chain: honest gates, true text, the active count, the next sealed contract, and Act 3 gold.</summary>
    public class QuestBoardTests
    {
        private SkillDatabase database;
        private PlayerSkills skills;
        private Inventory bank;
        private long gold;
        private QuestJournal journal;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            skills = new PlayerSkills();
            bank = new Inventory();
            gold = 0;
            journal = new QuestJournal(skills, bank, database, amount => gold += amount);
        }

        private QuestDefinition Quest(string id) => journal.Definitions.Single(q => q.Id == id);

        /// <summary>Marks every quest before this one as filed, and this one as finished but not claimed.</summary>
        private void FinishAllBefore(string id)
        {
            var entries = new List<QuestProgressEntry>();
            foreach (var quest in journal.Definitions)
            {
                if (quest.Id == id) { entries.Add(new QuestProgressEntry { id = id, accepted = true, progress = quest.Goal }); break; }
                entries.Add(new QuestProgressEntry { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal });
            }
            journal.Restore(entries);
        }

        [Test]
        public void TheStormglassWardenNamesTheDungeonHeIsIn()
        {
            var dungeon = database.Dungeons.Single(d => d.Waves.Any(w => w.Enemy.Id == "geode_warden"));
            StringAssert.Contains(dungeon.DisplayName, Quest("quest.act2.stormglass-finale").Description);
        }

        [Test]
        public void OnlyTheLastActSaysThereIsNoNextAct()
        {
            // The Act 1 to 3 finales still open the next act.
            foreach (var finale in journal.Definitions.Where(q => q.IsActFinal && q.ActNumber < 4))
            {
                FinishAllBefore(finale.Id);
                Assert.IsTrue(journal.TryClaim(finale.Id), finale.Id);
                StringAssert.Contains("now open", journal.LastMessage);
            }
            // The last contract of Act 4 does not.
            var last = journal.Definitions.Last();
            Assert.IsTrue(last.IsActFinal);
            FinishAllBefore(last.Id);
            Assert.IsTrue(journal.TryClaim(last.Id));
            StringAssert.DoesNotContain("next act", journal.LastMessage);
            StringAssert.Contains("The Last Light complete", journal.LastMessage);
            Assert.IsTrue(journal.CurrentActComplete);
        }

        [Test]
        public void TheBoardCountsContractsInProgress()
        {
            Assert.AreEqual(0, journal.ActiveCount);
            Assert.IsTrue(journal.TryAccept("quest.woodcutting.first-chips"));
            Assert.AreEqual(1, journal.ActiveCount, "a quest in progress is active");
            journal.RecordAction(database.Get("woodcutting").Actions.First(a => a != null), 20);
            Assert.AreEqual(1, journal.ActiveCount, "a finished quest waiting to be claimed is still active");
            Assert.IsTrue(journal.TryClaim("quest.woodcutting.first-chips"));
            Assert.IsTrue(journal.GetProgress("quest.woodcutting.first-chips").claimed);
            Assert.AreEqual(1, journal.ActiveCount, "a filed quest is not, but the next one began");
        }

        [Test]
        public void TheNextSealedContractShowsEverythingItWaitsFor()
        {
            var next = journal.GetNextLocked();
            Assert.IsNotNull(next, "something is always waiting while the story is unfinished");
            Assert.IsFalse(journal.IsUnlocked(next));
            StringAssert.StartsWith("Finish first:", journal.UnlockReason(next));

            // A quest that waits for others and for a skill level says both.
            var goblins = Quest("quest.combat.goblins-at-the-gate");
            string reason = journal.UnlockReason(goblins);
            StringAssert.Contains("Finish first: " + string.Join(", ", journal.Definitions.Where(q => q.Stop == goblins.Stop - 1).Take(2).Select(q => q.Title)), reason);
            StringAssert.Contains("Melee, Ranged or Magic level 8", reason);

            // Once its quest is filed only the level is missing.
            FinishAllBefore(goblins.Id);
            journal.Restore(journal.AllProgress.Where(e => e.id != goblins.Id));
            Assert.AreEqual("Requires Melee, Ranged or Magic level 8", journal.UnlockReason(goblins));
        }

        [Test]
        public void NothingIsSealedOnceEveryContractIsFiled()
        {
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.IsNull(journal.GetNextLocked());
            Assert.AreEqual(0, journal.ActiveCount);
        }

        [Test]
        public void ActThreeBossesPayAnHourOfTheirLevelAndNothingToDraw()
        {
            int previous = 0;
            foreach (var quest in journal.Definitions.Where(q => q.ActNumber == 3 && q.Objective == QuestObjectiveKind.EnemyDefeats))
            {
                Assert.IsEmpty(quest.ItemRewards, quest.Id);
                Assert.IsEmpty(quest.ActItemRewards, quest.Id);
                Assert.Greater(quest.GoldReward, previous, "each boss pays more than the last");
                previous = quest.GoldReward;
                Assert.AreEqual(QuestPay.FightGold(quest.RequiredSkillLevel, 1), quest.GoldReward);
            }
        }
    }
}
