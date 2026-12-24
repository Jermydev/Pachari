using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// The main story has one quest open at a time, in its order. A save from when two or three were open together keeps what was done for each of them.
    /// </summary>
    public class OneQuestAtATimeTests
    {
        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "One", DateTime.UtcNow, database).WithoutPetLuck();
        }

        [TearDown] public void StoryOn() => StorySwitch.IsOn = true;

        private static QuestProgressEntry Claimed(QuestDefinition q) => new() { id = q.Id, accepted = true, claimed = true, progress = q.Goal };
        private static QuestProgressEntry Finished(QuestDefinition q) => new() { id = q.Id, accepted = true, progress = q.Goal, parts = q.Parts.Select(p => new QuestPartEntry { key = p.Key, count = p.Count }).ToList() };
        private static QuestProgressEntry Half(QuestDefinition q) => q.Parts.Count == 0 ? new() { id = q.Id, accepted = true, progress = q.Goal / 2 }
            : new() { id = q.Id, accepted = true, progress = q.Parts.Count == 1 ? q.Goal / 2 : 0, parts = q.Parts.Where(p => p.Count > 1).Select(p => new QuestPartEntry { key = p.Key, count = p.Count / 2 }).ToList() };
        private List<QuestDefinition> Stop(int stop) => Quests.Definitions.Where(q => q.Stop == stop).ToList();
        private static string Of(QuestProgressEntry p) => $"{p.progress} {p.claimed} {string.Join(",", p.parts.Select(x => x.key + x.count))}";

        // As a save of the version before: these quests of a stop ran side by side.
        private void Load(int stop, Func<QuestDefinition, int, QuestProgressEntry> running, int level = 99)
        {
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop).Select(Claimed).Concat(Stop(stop).Select(running)).ToList(), 0);
            session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Quests.TakeNext();
        }

        private IEnumerable<int> Shared => Quests.Definitions.GroupBy(q => q.Stop).Where(g => g.Count() > 1).Select(g => g.Key).ToList();

        [Test]
        public void ANewGameHasOneQuestFromTheFirstToTheLast([Values(true, false)] bool story)
        {
            StorySwitch.IsOn = story;
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            Quests.TowerFloor = () => 99;
            Quests.TakeNext();
            foreach (var quest in Quests.Definitions)
            {
                Quests.BeginLastAct();
                CollectionAssert.AreEqual(new[] { quest }, Quests.GetActiveOrAvailable());
                Assert.AreEqual(quest, Quests.Current);
                CollectionAssert.AreEqual(Quests.Definitions.TakeWhile(q => q != quest).Append(quest), Quests.Shown, quest.Id);
                Quests.Restore(Quests.AllProgress.Where(p => p.id != quest.Id).Append(Finished(quest)).ToList(), 0);
                Assert.IsTrue(Quests.TryClaim(quest.Id), quest.Id);
            }
            Assert.IsNull(Quests.Current);
            Assert.IsTrue(Quests.IsAllDone);
        }

        [Test]
        public void WhatRanSideBySideWaitsWithWhatWasDoneAndGoesOnInItsTurn()
        {
            foreach (int stop in Shared)
            {
                Load(stop, (q, _) => Half(q));
                var ofStop = Stop(stop);
                var before = ofStop.ToDictionary(q => q, q => Of(Quests.GetProgress(q.Id)));
                foreach (var quest in ofStop)
                {
                    Assert.AreEqual(quest, Quests.Current);
                    Assert.AreEqual(1, Quests.ActiveCount);
                    // Whatever is done now counts only for the quest of now.
                    foreach (var waiting in ofStop.SkipWhile(q => q != quest).Skip(1))
                    {
                        if (waiting.SkillId != null) Quests.RecordAction(database.Get(waiting.SkillId).Actions[0], 3);
                        foreach (string style in new[] { "melee", "ranged", "magic" })
                        {
                            if (!string.IsNullOrEmpty(waiting.TargetEnemyId)) Quests.RecordEnemyDefeat(waiting.TargetEnemyId, style);
                            foreach (var part in waiting.Parts.Where(p => p.Kind == QuestPartKind.Defeat)) Quests.RecordEnemyDefeat(part.TargetId.Length > 0 ? part.TargetId : "stellar_colossus", style);
                        }
                        foreach (var part in waiting.Parts.Where(p => p.Kind == QuestPartKind.Bring)) session.Inventory.Add(part.TargetId, 1);
                        Assert.IsFalse(Quests.HandOver(waiting.Id) || Quests.TryClaim(waiting.Id), waiting.Id);
                        Assert.AreEqual(before[waiting], Of(Quests.GetProgress(waiting.Id)), waiting.Id);
                    }
                    Quests.Restore(Quests.AllProgress.Where(p => p.id != quest.Id).Append(Finished(quest)).ToList(), 0);
                    Assert.IsTrue(Quests.TryClaim(quest.Id), quest.Id);
                    if (quest == ofStop[^1]) continue;
                    StringAssert.Contains($"Next quest: {Quests.Current.Title}. What you did for it before still counts.", Quests.LastMessage);
                }
            }
        }

        [Test]
        public void OneThatIsFinishedIsHandedInInItsTurnAndPaidOnce()
        {
            foreach (int stop in Shared)
            {
                Load(stop, (q, i) => i == 0 ? Half(q) : Finished(q));
                var ofStop = Stop(stop);
                Assert.IsEmpty(Quests.GetReadyToClaim(), $"stop {stop}");
                long gold = session.Gold;
                Quests.Restore(Quests.AllProgress.Where(p => p.id != ofStop[0].Id).Append(Finished(ofStop[0])).ToList(), 0);
                foreach (var quest in ofStop)
                {
                    CollectionAssert.AreEqual(new[] { quest }, Quests.GetReadyToClaim());
                    Assert.IsTrue(Quests.TryClaim(quest.Id), quest.Id);
                    Assert.IsFalse(Quests.TryClaim(quest.Id), "nothing is paid twice");
                    if (quest != ofStop[^1]) StringAssert.Contains("It is done already. Claim its reward.", Quests.LastMessage);
                }
                Assert.AreEqual(ofStop.Sum(q => (long)q.GoldReward), session.Gold - gold);
            }
        }

        /// <summary>Somebody had done the later ones of a stop first: only the first is missing, and nothing is asked for again.</summary>
        [Test]
        public void WhatWasClaimedOutOfTurnStaysDone()
        {
            foreach (int stop in Shared)
            {
                Load(stop, (q, i) => i == 0 ? Half(q) : Claimed(q));
                var first = Stop(stop)[0];
                Assert.AreEqual(first, Quests.Current);
                Assert.AreEqual(Quests.Definitions.Count(q => q.Stop <= stop), Quests.Shown.Count(), "all of them can be seen and read");
                Quests.Restore(Quests.AllProgress.Where(p => p.id != first.Id).Append(Finished(first)).ToList(), 0);
                Assert.IsTrue(Quests.TryClaim(first.Id));
                Assert.AreEqual(Quests.Definitions.First(q => q.Stop > stop), Quests.Current);
            }
        }

        [Test]
        public void NobodyIsStuckAtALevel()
        {
            foreach (var quest in Quests.Definitions.Where(q => q.RequiredSkillId != null))
            {
                foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, 0);
                Quests.Restore(Quests.Definitions.TakeWhile(q => q != quest).Select(Claimed), 0);
                Quests.TakeNext();
                if (Quests.GetProgress(quest.Id) != null) continue; // level 1 is enough
                Assert.AreEqual(quest, Quests.WaitingForLevel, quest.Id);
                StringAssert.StartsWith("Requires ", QuestBoardWords.Beside(Quests));
                foreach (var skill in database.Skills) session.Skills.AddXp(skill.Id, XpTable.XpForLevel(quest.RequiredSkillLevel) + 1);
                Assert.IsTrue(Quests.GetProgress(quest.Id)?.accepted, $"{quest.Id} begins with the level");
            }
        }

        /// <summary>Quests from before the place of an older save are optional: they are never the quest of now, and they are folded away.</summary>
        [Test]
        public void QuestsFromEarlierAreOptionalAndNeverTheMainQuest()
        {
            var finale = Quests.Definitions.Single(q => q.ActNumber == 5 && q.IsActFinal);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            Quests.Restore(new[] { Claimed(finale) }, -1, 0);
            Quests.TakeNext();
            Assert.AreEqual((6, Quests.Definitions.First(q => q.ActNumber == 6)), (Quests.CurrentActNumber, Quests.Current));
            Assert.AreEqual(1, Quests.GetActiveOrAvailable().Count(q => !Quests.IsLeftBehind(q)));
            Assert.AreEqual(Quests.Current, Quests.GetActiveOrAvailable().First());
            StringAssert.Contains("optional quests from earlier wait below", Quests.LastMessage);
            StringAssert.Contains(Quests.Current.Title, NextSteps.For(session, database).Single(s => s.Id == "quest").Title, "the hint is about the story");
            Assert.AreEqual(Quests.Current.Title, QuestBoardWords.QuestName(Quests));
        }
    }
}
