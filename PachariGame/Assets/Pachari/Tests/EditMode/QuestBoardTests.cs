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
            // The people do not say the names on the map; the card does, below the text.
            var session = GameSession.CreateNew(0, "Where", System.DateTime.UtcNow, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            var dungeon = database.Dungeons.Single(d => d.Waves.Any(w => w.Enemy.Id == "geode_warden"));
            TownPeopleTests.ComeTo(session, "quest.act2.stormglass-finale");
            StringAssert.Contains(dungeon.DisplayName, NextSteps.Goal(session, database, Quest("quest.act2.stormglass-finale")).Value.text);
        }

        [Test]
        public void OnlyTheLastActSaysThereIsNoNextAct()
        {
            // Every other finale opens the quests of the next act, but for the one before the last: that act waits until it is opened.
            foreach (var finale in journal.Definitions.Where(q => q.IsActFinal && q.ActNumber < 12))
            {
                FinishAllBefore(finale.Id);
                Assert.IsTrue(journal.TryClaim(finale.Id), finale.Id);
                StringAssert.Contains(finale.ActNumber == 11 ? "The last act waits for you." : "New quest", journal.LastMessage);
            }
            // The last one does not.
            var last = journal.Definitions.Last();
            Assert.IsTrue(last.IsActFinal);
            FinishAllBefore(last.Id);
            Assert.IsTrue(journal.TryClaim(last.Id));
            StringAssert.DoesNotContain("New quest", journal.LastMessage);
            StringAssert.Contains("The Top Button complete", journal.LastMessage);
            Assert.IsTrue(journal.CurrentActComplete);
        }

        [Test]
        public void TheBoardCountsContractsInProgress()
        {
            Assert.AreEqual(0, journal.ActiveCount);
            Assert.IsTrue(journal.TryAccept("quest.woodcutting.first-chips"));
            Assert.AreEqual(1, journal.ActiveCount, "a quest in progress is active");
            var first = journal.Definitions[0];
            journal.Restore(new[] { new QuestProgressEntry { id = first.Id, accepted = true, progress = 20 } });
            Assert.AreEqual(1, journal.ActiveCount, "a finished quest waiting to be claimed is still active");
            Assert.IsTrue(journal.TryClaim("quest.woodcutting.first-chips"));
            Assert.IsTrue(journal.GetProgress("quest.woodcutting.first-chips").claimed);
            Assert.AreEqual(2, journal.ActiveCount, "a filed quest is not, but the two of the next stop began");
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
            StringAssert.Contains("Melee, Ranged or Magic level 5", reason);

            // Once its quest is filed only the level is missing.
            FinishAllBefore(goblins.Id);
            journal.Restore(journal.AllProgress.Where(e => e.id != goblins.Id));
            Assert.AreEqual("Requires Melee, Ranged or Magic level 5", journal.UnlockReason(goblins));
        }

        [Test]
        public void NothingIsSealedOnceEveryContractIsFiled()
        {
            journal.Restore(journal.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.IsNull(journal.GetNextLocked());
            Assert.AreEqual(0, journal.ActiveCount);
        }

        [Test]
        public void EachBossPaysMoreThanTheLast()
        {
            int previous = 0;
            foreach (var quest in journal.Definitions.Where(q => q.IsActFinal))
            {
                Assert.Greater(quest.GoldReward, previous, quest.Id);
                previous = quest.GoldReward;
            }
        }
    }
}
