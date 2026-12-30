using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Folding low cards away: only when the player asks, never a card that is in use, and kept in the profile.</summary>
    public class LowCardsTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New(string skill, int level)
        {
            var session = GameSession.CreateNew(0, "Low", DateTime.UtcNow, database);
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            return session;
        }
        private List<SkillAction> Cards(string skill) => database.Get(skill).Actions.Where(a => a != null).ToList();

        [Test]
        public void NothingIsFoldedUntilThePlayerAsksAndItIsKeptPerSkill()
        {
            var session = New("woodcutting", 80);
            Assert.IsFalse(session.LowCards.AreHidden("woodcutting"));
            session.LowCards.SetHidden("woodcutting", true);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var loaded = GameSession.FromSave(0, data, database);
            Assert.IsTrue(loaded.LowCards.AreHidden("woodcutting"));
            Assert.IsFalse(loaded.LowCards.AreHidden("mining"));
            loaded.LowCards.SetHidden("woodcutting", false);
            CollectionAssert.IsEmpty(loaded.ToSaveData(DateTime.UtcNow).lowCardsHidden);
            data.lowCardsHidden = null;
            Assert.IsFalse(GameSession.FromSave(0, data, database).LowCards.AreHidden("woodcutting"), "an older save");
        }

        /// <summary>Goods for a quest unfold their card only as long as the bank has too few of them.</summary>
        [Test]
        public void ACardForAQuestStaysOpenOnlyWhileTheBankHasTooFew()
        {
            var session = New("cooking", 90);
            const string healers = "quest.act3.crater-camp", curry = "goat_supper";
            var quest = session.Quests.Definitions.Single(q => q.Id == healers);
            foreach (var skill in database.Skills) if (skill.Id != "cooking") session.Skills.SetXp(skill.Id, XpTable.XpForLevel(45));
            session.Quests.Restore(session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            session.Quests.TakeNext();
            bool IsLow() => session.LowCards.Among(Cards("cooking")).Any(a => a.Item != null && a.Item.Id == curry);
            session.Inventory.Add(curry, 19);
            Assert.IsFalse(IsLow(), "one is missing");
            session.Inventory.Add(curry, 1);
            Assert.IsTrue(IsLow(), "the quest can have all it wants");
        }

        /// <summary>One question for all quests has the same answer as one for every item.</summary>
        [Test]
        public void AllMissingQuestGoodsAreTheOnesThatAreMissingOneByOne()
        {
            int most = 0;
            foreach (int done in new[] { 0, 5, 20, 45, 80, 120 })
                foreach (int have in new[] { 0, 1, 12 })
                {
                    var session = New("cooking", 90);
                    foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(90));
                    session.Quests.Restore(session.Quests.Definitions.Take(done).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
                    session.Quests.TakeNext();
                    var items = session.Quests.Definitions.SelectMany(q => q.Parts).Select(p => p.TargetId).Where(id => id != null).Distinct().ToList();
                    foreach (string id in items) if (have > 0 && database.FindItem(id) != null) session.Inventory.Set(id, have);
                    var missing = session.Quests.MissingItems();
                    CollectionAssert.AreEquivalent(items.Where(id => session.Quests.MissingOf(id) > 0), missing, $"{done} quests done, {have} of everything in the bank");
                    most = Math.Max(most, missing.Count);
                }
            Assert.Greater(most, 0, "at least one of them asks for goods");
        }

        [Test]
        public void OnlyCardsFarBelowAreLowAndTheBestAlwaysStays()
        {
            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat))
                foreach (int level in new[] { 1, 20, 31, 60, 99 })
                {
                    var session = New(skill.Id, level);
                    foreach (var group in Cards(skill.Id).GroupBy(a => a.Category))
                    {
                        var low = session.LowCards.Among(group);
                        Assert.IsTrue(low.All(a => a.RequiredLevel <= level - LowCards.LevelsBelow && a.Skill == skill), skill.Id);
                        if (group.Any(a => a.IsUnlocked(session.Skills)))
                            Assert.Greater(group.Count(a => a.IsUnlocked(session.Skills)), low.Count, $"{skill.Id} {group.Key}: something stays");
                        if (level <= LowCards.LevelsBelow) CollectionAssert.IsEmpty(low);
                    }
                }
            Assert.Greater(New("woodcutting", 99).LowCards.Among(Cards("woodcutting")).Count, 3);
        }

        [Test]
        public void ACardInUseOrAskedForStays()
        {
            var session = New("woodcutting", 99);
            var all = Cards("woodcutting");
            List<SkillAction> Low(IEnumerable<string> asked = null, SkillAction kept = null) => session.LowCards.Among(all, asked, kept);
            foreach (var done in session.Bounties.Today) done.Progress = done.Goal; // today's jobs are not what this is about
            int most = Low().Count;
            var card = Low()[0];
            void Stays(string why) { CollectionAssert.DoesNotContain(Low(), card, why); }
            void Folds(string why) { CollectionAssert.Contains(Low(), card, why); Assert.AreEqual(most, Low().Count, why); }

            Assert.IsTrue(session.Runner.TryStart(card)); Stays("it runs");
            session.Runner.Stop(); Folds("stopped");
            session.Runner.Goals.SetAmount(card.Id, card.Skill.Id, 50); Stays("stop after 50");
            session.Runner.Goals.Clear(card.Id); Folds("no goal");
            session.Pins.Pin(GoalKind.Item, card.Item.Id, 500); Stays("a pinned goal");
            session.Pins.Unpin(session.Pins.Find(GoalKind.Item, card.Item.Id)); Folds("unpinned");
            Assert.IsTrue(session.Requests.Ask(card.Item.Id, 100)); Stays("my own request");
            session.Requests.Remove(session.Requests.Own[0].id); Folds("no request");
            CollectionAssert.DoesNotContain(Low(new[] { card.Item.Id }), card, "a friend asks for it");
            CollectionAssert.DoesNotContain(Low(null, card), card, "opened from the search");
        }

        [Test]
        public void ACardAQuestAsksForStays()
        {
            int seen = 0;
            foreach (var quest in GameSession.CreateNew(0, "Q", DateTime.UtcNow, database).Quests.Definitions.Where(q => q.Parts.Any(p => p.Kind == QuestPartKind.Bring)))
                foreach (var part in quest.Parts)
            {
                var action = database.Skills.SelectMany(s => s.Actions).FirstOrDefault(a => a?.Item != null && a.Item.Id == part.TargetId && a.Skill.Group != SkillGroup.Combat);
                if (action == null) continue;
                var session = New(action.Skill.Id, 99);
                foreach (var done in session.Bounties.Today) done.Progress = done.Goal;
                var group = Cards(action.Skill.Id).Where(a => a.Category == action.Category).ToList();
                if (!session.LowCards.Among(group).Contains(action)) continue;
                var data = session.ToSaveData(DateTime.UtcNow);
                data.quests = session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal })
                    .Append(new QuestProgressEntry { id = quest.Id, accepted = true }).ToList();
                var loaded = GameSession.FromSave(0, data, database);
                foreach (var done in loaded.Bounties.Today) done.Progress = done.Goal;
                CollectionAssert.DoesNotContain(loaded.LowCards.Among(group), action, quest.Id);
                seen++;
            }
            Assert.Greater(seen, 2);
        }
    }
}
