using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Pachari.Tests
{
    /// <summary>
    /// The whole story from the first quest to the last, in an order of the dice: what takes its time is done first, in between or as the last
    /// one that is open, and the game is closed and opened on the way. Older saves join in somewhere in the middle.
    /// </summary>
    public class StoryWalkTests
    {
        private SkillDatabase database;
        private GameSession session;
        private Random dice;
        private readonly List<int> ended = new();
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            ended.Clear();
        }

        // A player who can do everything, so that only the story decides what is open.
        private void Begin(int seed)
        {
            dice = new Random(seed);
            session = GameSession.CreateNew(0, "Walker", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            Able();
            Quests.TakeNext();
        }

        private void Able()
        {
            Quests.TowerFloor = () => 99;
            Quests.FullCauldrons = () => 1;
            Quests.TownLevel = _ => TownCatalog.MaxLevel;
        }

        private void Reload(Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            session = GameSession.FromSave(0, data, database);
            Able();
            Quests.TakeNext();
        }

        private void Win(string enemyId, string style, int times) { for (int i = 0; i < times; i++) Quests.RecordEnemyDefeat(enemyId, style); }

        // Some of what a quest asks for, or all that is left.
        private void Work(QuestDefinition quest, bool all)
        {
            int Some(int left) => all ? left : dice.Next(left + 1);
            if (quest.Objective == QuestObjectiveKind.SkillActions) Quests.RecordAction(database.Get(quest.SkillId).Actions[0], Some(quest.Goal));
            else if (quest.Objective == QuestObjectiveKind.EnemyDefeats) Win(string.IsNullOrEmpty(quest.TargetEnemyId) ? "goblin_scout" : quest.TargetEnemyId, "melee", Some(quest.Goal));
            foreach (var part in quest.Parts)
            {
                int some = Some(Quests.LeftOf(quest, part));
                if (some <= 0) continue;
                if (part.Kind == QuestPartKind.Defeat) Win(part.TargetId.Length > 0 ? part.TargetId : "stellar_colossus", part.Style.Length > 0 ? part.Style : "magic", some);
                if (part.Kind != QuestPartKind.Bring) continue;
                long before = session.Inventory.Count(part.TargetId);
                var others = Quests.GetActiveOrAvailable().Where(q => q != quest).SelectMany(q => q.Parts.Where(p => p.Key == part.Key).Select(p => (q, p, left: Quests.LeftOf(q, p)))).ToList();
                if (!session.Inventory.Add(part.TargetId, some)) Assert.Fail($"no room for {part.TargetId}");
                Assert.IsTrue(Quests.HandOver(quest.Id), $"{quest.Id}: {part.TargetId}");
                Assert.LessOrEqual(session.Inventory.Count(part.TargetId), before, "what was brought was given");
                foreach (var (other, line, left) in others) Assert.AreEqual(left, Quests.LeftOf(other, line), $"{other.Id} got nothing of what was given to {quest.Id}");
            }
        }

        /// <summary>What is open, and what is hidden, at every moment.</summary>
        private void Look(string when)
        {
            var open = Quests.GetActiveOrAvailable().ToList();
            Assert.IsNotEmpty(open, $"{when}: something is always to be done");
            var now = Quests.Definitions.FirstOrDefault(q => q.Stop >= Quests.StoryFrom && Quests.GetProgress(q.Id)?.claimed != true);
            Assert.AreEqual(now, Quests.Current, when);
            Assert.AreEqual(now == null ? 0 : 1, open.Count(q => !Quests.IsLeftBehind(q)), $"{when}: one main quest at a time");
            foreach (var quest in Quests.Definitions)
            {
                bool claimed = Quests.GetProgress(quest.Id)?.claimed == true;
                bool due = quest == now || quest.Stop < Quests.StoryFrom;
                if (!claimed) Assert.AreEqual(due, !Quests.IsAhead(quest), $"{when}: {quest.Id}, stop {Quests.CurrentStop}, from {Quests.StoryFrom}");
                Assert.AreEqual(due || claimed, Quests.Shown.Contains(quest), $"{when}: {quest.Id} is shown when its time has come, and not before");
                if (due && !claimed) Assert.IsTrue(Quests.GetProgress(quest.Id)?.accepted, $"{when}: {quest.Id} began by itself");
            }
            string board = QuestBoardWords.Status(Quests, QuestJournalView.Active);
            foreach (var shown in Quests.Shown.OrderByDescending(q => q.Title.Length)) board = board.Replace(shown.Title, ""); // "Two for Everybody" is not "Everybody"
            foreach (var hidden in Quests.Definitions.Where(q => !Quests.Shown.Contains(q))) StringAssert.DoesNotMatch($@"(?<!\w){Regex.Escape(hidden.Title)}(?!\w)", board, when); // one is called V
        }

        private void Claim(QuestDefinition quest, string when)
        {
            int act = quest.ActNumber;
            bool isBehind = Quests.IsLeftBehind(quest);
            Assert.IsTrue(Quests.TryClaim(quest.Id), $"{when}: {quest.Id}: {Quests.LastMessage}");
            Assert.IsFalse(Quests.TryClaim(quest.Id), "nothing is paid twice");
            if (quest.IsActFinal && !isBehind)
            {
                Assert.AreEqual(act, Quests.ActNews, when);
                CollectionAssert.DoesNotContain(ended, act, "no act ends twice");
                ended.Add(act);
                foreach (var left in Quests.Definitions.Where(q => q.ActNumber == act && Quests.GetProgress(q.Id)?.claimed != true)) Assert.IsTrue(Quests.IsLeftBehind(left), $"{when}: {left.Id} is still open at the end of act {act}");
            }
            Quests.ActSeen();
            if (Quests.LastActWaits)
            {
                Assert.AreEqual(11, act, when);
                Assert.IsEmpty(Quests.GetActiveOrAvailable().Where(q => !Quests.IsLeftBehind(q)), $"{when}: the last act has not begun");
                if (dice.Next(2) == 0) { Reload(); Assert.IsTrue(Quests.LastActWaits, "also after the next start"); }
                Quests.BeginLastAct();
            }
        }

        private void WalkToTheEnd(int seed, int order)
        {
            for (int step = 0; !Quests.IsAllDone; step++)
            {
                string when = $"seed {seed}, step {step}";
                Assert.Less(step, 1000, when);
                if (dice.Next(6) == 0) Reload();
                Look(when);
                var open = Quests.GetActiveOrAvailable().ToList();
                if (dice.Next(3) == 0) Work(open[dice.Next(open.Count)], false);
                // The main quest first, what was left behind first, or as the dice say.
                var next = order == 0 ? open[0] : order == 1 ? open[^1] : open[dice.Next(open.Count)];
                if (!Quests.GetReadyToClaim().Contains(next)) Work(next, true);
                CollectionAssert.Contains(Quests.GetReadyToClaim().ToList(), next, $"{when}: {next.Id} is done");
                Claim(next, when);
                foreach (string item in session.Inventory.Slots.ToList()) if (!session.Equipment.All.Any(e => e.itemId == item)) session.Inventory.Set(item, 0); // room for the next goods
            }
        }

        [Test]
        public void TheStoryIsWalkedOneQuestAfterTheOther()
        {
            for (int seed = 0; seed < 6; seed++)
            {
                ended.Clear();
                Begin(seed);
                WalkToTheEnd(seed, 0);
                CollectionAssert.AreEqual(Enumerable.Range(1, 12), ended, "every act ended once, in its turn");
            }
        }

        /// <summary>A save of the plan before, from any stop: what was done stays done, nothing more is to do, and the story goes on to its end.</summary>
        [Test] public void ASaveOfThePlanBeforeGoesOnFromAnyStop() => Cases.Run(this);
        private void ASaveOfThePlanBeforeGoesOnFromAnyStop([Values(6, 5, 4, 3, 2)] int plan)
        {
            // The first ten stops shared out between the five plans, and four more of each plan by luck.
            int turn = 6 - plan;
            for (int seed = turn * 6; seed < turn * 6 + 6; seed++)
            {
                ended.Clear();
                Begin(seed);
                int stop = seed % 6 < 2 ? turn * 2 + seed % 6 + 1 : dice.Next(1, Quests.Definitions[^1].Stop + 1), from = dice.Next(3) == 0 ? dice.Next(1, stop + 1) : 0;
                var gave = new Dictionary<(string quest, string part), int>();
                var entries = new List<QuestProgressEntry>();
                foreach (var quest in Quests.Definitions.Where(q => q.Stop <= stop))
                {
                    // In that plan every quest held up its own stop. Of the time before "from" some were never done.
                    bool claimed = quest.Stop < stop ? quest.Stop >= from || dice.Next(4) > 0 : dice.Next(3) == 0 && Quests.Definitions.Count(q => q.Stop == stop) > 1 && entries.Count(e => !e.claimed && Quests.Definitions.First(q => q.Id == e.id).Stop == stop) > 0;
                    var entry = new QuestProgressEntry { id = quest.Id, accepted = true, claimed = claimed, progress = claimed ? quest.Goal : 0 };
                    if (!claimed)
                    {
                        var asked = StoryBefore.Of(quest.Id, plan) ?? quest.Parts.Where(p => p.Since == 0).Select(p => (key: p.Key, count: p.Count)).ToArray();
                        foreach (var (key, count) in asked)
                        {
                            int given = dice.Next(3) == 0 ? count : dice.Next(count);
                            if (given == 0) continue;
                            entry.parts.Add(new QuestPartEntry { key = key, count = given });
                            gave[(quest.Id, key)] = given;
                        }
                        entry.progress = asked.Length == 1 ? entry.parts.Sum(p => p.count) : asked.Count(a => entry.parts.Any(p => p.key == a.key && p.count == a.count));
                    }
                    entries.Add(entry);
                }
                Reload(data => (data.version, data.storyPlan, data.storyFrom, data.quests) = (21, plan, from, entries));
                string when = $"plan {plan}, seed {seed}, stop {stop}, from {from}";
                Assert.GreaterOrEqual(Quests.CurrentStop, stop, when);
                foreach (var entry in entries)
                {
                    var quest = Quests.Definitions.First(q => q.Id == entry.id);
                    Assert.AreEqual(entry.claimed, Quests.GetProgress(quest.Id).claimed, $"{when}: {quest.Id}");
                    if (entry.claimed) continue;
                    foreach (var part in quest.Parts)
                        if (part.Since > plan) Assert.AreEqual(0, Quests.LeftOf(quest, part), $"{when}: {quest.Id} had begun, so {part.Key} is no more work");
                        else if (gave.TryGetValue((quest.Id, part.Key), out int given)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), Math.Min(part.Count, given), $"{when}: {quest.Id} {part.Key}");
                    if (quest.Stop < from) Assert.IsTrue(Quests.IsLeftBehind(quest), $"{when}: {quest.Id} still holds nothing up");
                }
                WalkToTheEnd(seed, seed % 3);
                CollectionAssert.IsOrdered(ended, when);
            }
        }
    }
}
