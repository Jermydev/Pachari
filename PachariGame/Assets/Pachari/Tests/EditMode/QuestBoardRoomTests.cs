using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The words of the Quest Board beside the story: each number once, no long texts where the cards need the room, and the rod a fish needs.</summary>
    public class QuestBoardRoomTests
    {
        private const string Bass = "raw_bass", BassQuest = "quest.act2.hot-meal";
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Reader", new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc), database);
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);

        private void ComeTo(int stop) =>
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));

        [Test]
        public void AQuestThatBringsGoodsLeavesTheNumbersToItsLines()
        {
            foreach (var quest in Quests.Definitions)
            {
                string line = QuestBoardWords.Progress(quest, 0, "There.");
                if (quest.Parts.Count > 0) Assert.AreEqual("", line, quest.Id);
                else Assert.AreEqual(1, Regex.Matches(line, $@"\b{quest.Goal:N0}\b").Count, line);
            }
        }

        [Test]
        public void TheOpeningOfAnActIsToldAtItsFirstStopOnly()
        {
            foreach (var act in Quests.Definitions.GroupBy(q => q.ActNumber))
                foreach (int stop in act.Select(q => q.Stop).Distinct())
                {
                    ComeTo(stop);
                    string first = BookText.FirstSentence(act.First().ActOpening);
                    string line = QuestBoardWords.Status(Quests, QuestJournalView.Active);
                    Assert.AreEqual(stop == act.First().Stop, line.StartsWith(first), $"act {act.Key}, stop {stop}: {line}");
                    Assert.Less(line.Length, first.Length + 80, "one sentence, the rest is behind Read");
                    if (stop != act.First().Stop) Assert.Less(line.Length, 80);
                }
        }

        [Test]
        public void TheLastQuestDoesNotPromiseANextOne()
        {
            int last = Quests.Definitions[^1].Stop;
            ComeTo(last - 1);
            StringAssert.Contains("What comes next", QuestBoardWords.Status(Quests, QuestJournalView.Active));
            ComeTo(last);
            Assert.AreEqual("This is the last quest of the story.", QuestBoardWords.Status(Quests, QuestJournalView.Active));
            // The story is over, and a quest from an old save is still open.
            Quests.Restore(Quests.Definitions.Skip(1).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), last);
            Assert.IsFalse(Quests.IsAllDone);
            Assert.AreEqual("", QuestBoardWords.Status(Quests, QuestJournalView.Active));
        }

        [Test]
        public void TheLineSaysThatAnActEndedAndNotItsWholeEnding()
        {
            foreach (var last in Quests.Definitions.Where(q => q.IsActFinal))
            {
                ComeTo(last.Stop);
                Quests.Restore(Quests.AllProgress.Append(new QuestProgressEntry { id = last.Id, accepted = true, progress = last.Goal }), 0);
                Assert.IsTrue(Quests.TryClaim(last.Id), last.Id);
                string line = QuestBoardWords.Status(Quests, QuestJournalView.Active);
                StringAssert.StartsWith($"{last.ActTitle} complete!", line);
                StringAssert.DoesNotContain(last.ActEnding, line);
                Assert.Less(line.Length, 230, line);
                if (last.ActNumber < 12) StringAssert.Contains(last.ActNumber == 11 ? "The last act waits for you." : "New quest", line);
            }
        }

        [Test]
        public void TheCountsAreOfTheTabAndNeverOfWhatIsHidden()
        {
            ComeTo(11);
            int open = Quests.Definitions.Count(q => q.Stop == 11), done = Quests.Definitions.Count(q => q.Stop < 11);
            Assert.AreEqual($"{open} active", QuestBoardWords.Count(Quests, QuestJournalView.Active));
            Assert.AreEqual($"{done} done in the whole story, {open} open", QuestBoardWords.Count(Quests, QuestJournalView.All));
            Assert.AreEqual($"{done} done in the whole story", QuestBoardWords.Count(Quests, QuestJournalView.Completed));
            Assert.AreEqual(done + open, Quests.Shown.Count(), "the numbers are the cards that are there");
        }

        [Test]
        public void AFishSaysWhichRodItNeeds()
        {
            Assert.IsTrue(Quest(BassQuest).Parts.Any(p => p.TargetId == Bass));
            Level("fishing", 29);
            Level("woodworking", 12);
            foreach (string behind in new[] { "weaving", "herbalism", "woodcutting" }) Level(behind, 20);
            Assert.AreEqual("also needs a Willow Rod", QuestBoardWords.Also(session, database, "raw_trout", 5), "the rod that is easiest to make, not the kit from Smithing 15");
            Assert.AreEqual("Hazel Rod needs Woodworking 15", QuestBoardWords.Also(session, database, Bass, 5));
            Level("woodworking", 15);
            Assert.AreEqual("also needs a Hazel Rod", QuestBoardWords.Also(session, database, Bass, 5), "it can be made now, but is not there yet");
            session.Inventory.Add("hazel_rod", 1);
            Assert.IsNull(QuestBoardWords.Also(session, database, Bass, 5), "in the bank is enough");
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("hazel_rod"), session.Inventory, 99));
            Assert.IsNull(QuestBoardWords.Also(session, database, Bass, 5), "and in the hand");
        }

        [Test]
        public void EveryFishOfTheStoryHasARod()
        {
            foreach (var part in Quests.Definitions.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring))
            {
                bool caught = QuestGoods.MakerOf(database, part.TargetId)?.skill.Id == "fishing";
                bool rod = QuestGoods.AlsoMissing(session, database, part.TargetId, 1).rods.Count > 0;
                if (caught && part.TargetId != "raw_minnow") Assert.IsTrue(rod, $"{part.TargetId}: a new player has no rod for it");
            }
        }
    }
}
