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
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The first quests ask for exact goods that a new player can get at once, and a save from when they only counted jobs loses nothing.</summary>
    public class FirstQuestsTests
    {
        private static readonly (string id, string skill, string item, int count)[] First =
        {
            ("quest.woodcutting.first-chips", "woodcutting", "pine_logs", 20), ("quest.mining.first-vein", "mining", "stone", 25), ("quest.herbalism.first-bundle", "herbalism", "mint", 20),
        };
        private const string Catch = "quest.fishing.cast-and-catch";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "First", DateTime.UtcNow, database);
        private static QuestDefinition Quest(GameSession session, string id) => session.Quests.Definitions.Single(q => q.Id == id);

        // Everything before this quest is done, and it stands at so many jobs, as the game before the new story wrote it.
        private GameSession OldSave(string id, int progress, bool claimed = false)
        {
            var session = New();
            var quest = Quest(session, id);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.version = SaveData.NewStoryVersion - 1;
            data.quests = session.Quests.Definitions.TakeWhile(q => q != quest).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal })
                .Append(new QuestProgressEntry { id = id, accepted = true, claimed = claimed, progress = progress }).ToList();
            return GameSession.FromSave(0, data, database);
        }

        [Test]
        public void TheyAskForGoodsThatTheFirstLevelBrings()
        {
            var session = New();
            foreach (var (id, skill, item, count) in First)
            {
                var part = Quest(session, id).Parts.Single();
                Assert.AreEqual((QuestPartKind.Bring, item, count), (part.Kind, part.TargetId, part.Count), id);
                Assert.IsTrue(database.Get(skill).Actions.Any(a => a.Item?.Id == item && a.RequiredLevel == 1), item);
            }
            var fish = Quest(session, Catch);
            Assert.AreEqual((QuestObjectiveKind.SkillActions, "fishing", 25), (fish.Objective, fish.SkillId, fish.Goal), "any fish counts");
        }

        [Test]
        public void ANewGameChopsHandsOverAndGoesOn()
        {
            var session = New();
            session.TickContent(.02f);
            session.Inventory.Marks.SetAutoSell("pine_logs", true);
            Assert.IsFalse(session.ShouldSellOnArrival("pine_logs"), "what the quest still needs is not sold");
            session.Inventory.Marks.SetAutoSell("pine_logs", false);
            session.Inventory.Add("pine_logs", 25);
            Assert.IsTrue(session.Quests.HandOver(First[0].id));
            Assert.AreEqual(5, session.Inventory.Count("pine_logs"));
            Assert.IsTrue(session.Quests.TryClaim(First[0].id));
            Assert.IsTrue(session.Quests.GetProgress(First[1].id).accepted, "the next one began");
        }

        [Test]
        public void WhatWasDoneInAnOldSaveCounts()
        {
            foreach (var (id, _, item, count) in First)
                for (int done = 0; done <= count; done++)
                {
                    var session = OldSave(id, done);
                    var quest = Quest(session, id);
                    string what = $"{id} at {done}";
                    Assert.AreEqual(done, session.Quests.DoneOf(quest, quest.Parts[0]), what);
                    Assert.AreEqual(done, session.Quests.GetProgress(id).progress, what);
                    Assert.AreEqual(done == count, session.Quests.GetReadyToClaim().Any(q => q.Id == id), what);
                    var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
                    Assert.AreEqual(done, again.Quests.DoneOf(quest, quest.Parts[0]), what + ", after the next start");
                    if (done < count)
                    {
                        again.Inventory.Add(item, count);
                        Assert.IsTrue(again.Quests.HandOver(id), what);
                        Assert.AreEqual(done, again.Inventory.Count(item), what + ": only what is missing is taken");
                    }
                    long gold = again.Gold;
                    Assert.IsTrue(again.Quests.TryClaim(id), what);
                    Assert.AreEqual(quest.GoldReward, again.Gold - gold, what);
                }
            foreach (var (id, _, _, count) in First) Assert.IsFalse(OldSave(id, count, claimed: true).Quests.TryClaim(id), "paid already");
            Assert.AreEqual(9, OldSave(Catch, 9).Quests.GetProgress(Catch).progress);
        }
    }

    /// <summary>Every quest has somebody and a place, the card says so, and a building knows whether a quest waits in it.</summary>
    public class StoryGiversTests : PageTests
    {
        [Test]
        public void EveryQuestBelongsToAKnownPlace()
        {
            foreach (var quest in StoryQuests.Build())
            {
                Assert.IsTrue(quest.Place == StoryGivers.Fire || TownCatalog.Find(quest.Place) != null, $"{quest.Id}: {quest.Place}");
                Assert.AreEqual(quest.Giver.Trim(), quest.Giver, quest.Id);
                Assert.IsTrue(quest.Place == StoryGivers.Fire || quest.Giver.Length > 0, $"{quest.Id}: a building, but nobody in it");
            }
            CollectionAssert.IsSubsetOf(StoryGivers.Quests.Keys, StoryQuests.Build().Select(q => q.Id));
            Assert.AreEqual(("", StoryGivers.Fire), StoryGivers.Of("quest.nobody"));
        }

        [Test]
        public void TheCardAndTheBuildingSayWhoHasAQuest()
        {
            var session = GameSession.CreateNew(0, "Town", DateTime.UtcNow, database);
            var quest = session.Quests.Definitions[0];
            var before = (quest.Giver, quest.Place);
            try
            {
                (quest.Giver, quest.Place) = ("Marla Flint", "library");
                Assert.AreEqual("Marla Flint, Library", quest.GivenBy);
                Call("Bind", session);
                session.Quests.TakeNext();
                Call("ShowQuests");
                Call("RefreshQuestView");
                Assert.AreEqual("Marla Flint, Library", root.Q<TextElement>(className: "quest-card__giver")?.text);
                Assert.AreEqual((QuestMark.Waiting, QuestMark.None), (session.Quests.MarkAt("library"), session.Quests.MarkAt("inn")));
                session.Inventory.Add("pine_logs", 20);
                Assert.AreEqual(QuestMark.Ready, session.Quests.MarkAt("library"), "it can be handed over");
                session.Quests.HandOver(quest.Id);
                Assert.AreEqual(QuestMark.Ready, session.Quests.MarkAt("library"), "it can be claimed");
                session.Quests.TryClaim(quest.Id);
                Assert.AreEqual(QuestMark.None, session.Quests.MarkAt("library"));
                (quest.Giver, quest.Place) = ("Wren", StoryGivers.Fire);
                Assert.AreEqual("Wren", quest.GivenBy, "she is not always at the fire");
                quest.Giver = "";
                Assert.AreEqual("", quest.GivenBy);
            }
            finally { (quest.Giver, quest.Place) = before; }
        }

        [Test]
        public void QuestsLeftBehindPutNoMarkOnTheHouses()
        {
            var session = GameSession.CreateNew(0, "Late", DateTime.UtcNow, database);
            var quests = session.Quests;
            quests.Restore(quests.Definitions.Where(q => q.ActNumber == 5 && q.IsActFinal).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), -1, 0);
            quests.TakeNext();
            Assert.Greater(quests.GetActiveOrAvailable().Count(), 20);
            // Only the one quest of the story has a mark, wherever that is.
            foreach (string place in TownCatalog.Buildings.Select(b => b.Id).Append(StoryGivers.Fire))
                CollectionAssert.AreEqual(place == quests.Current.Place ? new[] { quests.Current } : new QuestDefinition[0], quests.At(place), place);
            Assert.AreNotEqual(QuestMark.None, quests.MarkAt(quests.Current.Place));
        }
    }
}
