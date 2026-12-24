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
    /// <summary>The one companion that is given: for finishing Act 1, once, at random among those the player does not have.</summary>
    public class ActOnePetTests
    {
        private const string Finale = TownHallEndsActOne.QuestId;
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        // A profile one click away from finishing the act, with known dice for its companions.
        private GameSession BeforeTheClaim(Func<double> dice = null)
        {
            var session = GameSession.CreateNew(0, "Friend", DateTime.UtcNow, database);
            session.Companions = new Companions(session.Skills, dice ?? (() => .5));
            session.Quests.Restore(session.Quests.Definitions.Where(q => q.ActNumber == 1)
                .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, progress = q.Goal, claimed = q.Id != Finale }));
            return session;
        }

        private GameSession Reload(GameSession session) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);

        [Test]
        public void ItComesWithTheClaimAndOnlyOnce()
        {
            var session = BeforeTheClaim();
            session.TickContent(2);
            Assert.AreEqual(0, session.Companions.FoundCount, "not before the reward is claimed");
            var joined = new List<Companion>();
            session.Companions.Found += joined.Add;
            Assert.IsTrue(session.Quests.TryClaim(Finale));
            Assert.AreEqual(1, joined.Count);
            Assert.AreEqual(joined[0].Id, session.Companions.FreeId);
            Assert.IsTrue(session.Companions.FreeNews, "the player has to be told");
            for (int i = 0; i < 5; i++) session.TickContent(2);
            Assert.IsNull(session.Companions.GiveFree());
            Assert.AreEqual(1, session.Companions.FoundCount);
        }

        [Test]
        public void OnlyTheFirstActGivesOne()
        {
            var session = BeforeTheClaim();
            Assert.IsTrue(session.Quests.TryClaim(Finale));
            session.Quests.Restore(session.Quests.Definitions.Select(q => new QuestProgressEntry { id = q.Id, accepted = true, progress = q.Goal, claimed = true }));
            session.TickContent(2);
            Assert.AreEqual(1, session.Companions.FoundCount);
        }

        [Test]
        public void EveryOneOfThemIsAsLikelyAsAnyOther()
        {
            var random = new System.Random(7);
            var count = CompanionCatalog.All.ToDictionary(c => c.Id, _ => 0);
            const int each = 1000;
            for (int i = 0; i < each * count.Count; i++)
            {
                var pets = new Companions(new PlayerSkills(), random.NextDouble);
                count[pets.GiveFree().Id]++;
            }
            foreach (var (id, times) in count) Assert.That(times, Is.InRange(each * .85, each * 1.15), id);
        }

        [Test]
        public void ItIsNeverOneThePlayerHasAlready()
        {
            foreach (double dice in new[] { 0, .3, .999, 1 })
                for (int owned = 0; owned < CompanionCatalog.All.Count; owned++)
                {
                    var pets = new Companions(new PlayerSkills(), () => dice);
                    foreach (var pet in CompanionCatalog.All.Take(owned)) pets.Add(pet);
                    Assert.IsNotNull(pets.GiveFree());
                    Assert.AreEqual(owned + 1, pets.FoundCount);
                }
        }

        [Test]
        public void WhoHasThemAllGetsNothingAndNoWindow()
        {
            var session = BeforeTheClaim();
            foreach (var pet in CompanionCatalog.All) session.Companions.Add(pet);
            Assert.IsTrue(session.Quests.TryClaim(Finale));
            Assert.AreEqual(15, session.Companions.FoundCount);
            Assert.AreEqual((true, "", false), (session.Companions.FreeGiven, session.Companions.FreeId, session.Companions.FreeNews));
            var back = Reload(session);
            back.TickContent(2);
            Assert.AreEqual((true, "", false), (back.Companions.FreeGiven, back.Companions.FreeId, back.Companions.FreeNews));
        }

        [Test]
        public void AnOlderSaveThatFinishedTheActGetsItOnceAfterLoading()
        {
            var session = BeforeTheClaim();
            session.Quests.TryClaim(Finale);
            var data = session.ToSaveData(DateTime.UtcNow);
            // As the game before this one wrote it: a pet of its own and nothing about a present.
            (data.version, data.companionFree, data.companionFreeNews) = (14, null, false);
            data.companionsFound = new List<string> { "pet.mining" };
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database);
            Assert.AreEqual(1, old.Companions.FoundCount);
            old.TickContent(2);
            Assert.AreEqual(2, old.Companions.FoundCount);
            Assert.AreNotEqual("pet.mining", old.Companions.FreeId);
            Assert.IsTrue(old.Companions.FreeNews);
            var again = Reload(old);
            again.TickContent(2);
            Assert.AreEqual(2, again.Companions.FoundCount);
        }

        [Test]
        public void ItSurvivesASaveAndTheNewsIsTemporaryButTheLineStays()
        {
            var session = BeforeTheClaim();
            session.Quests.TryClaim(Finale);
            string free = session.Companions.FreeId;
            var unread = Reload(session);
            Assert.AreEqual((free, true), (unread.Companions.FreeId, unread.Companions.FreeNews), "closed before it was read: it is told next time");
            unread.Companions.FreeSeen();
            var read = Reload(unread);
            Assert.AreEqual((free, false), (read.Companions.FreeId, read.Companions.FreeNews));
            Assert.IsTrue(read.Companions.Has(free));
        }

        [Test]
        public void ItHelpsOnlyItsOwnSkillAndChangesNoOtherChance()
        {
            var session = BeforeTheClaim(() => 1);
            session.Quests.TryClaim(Finale);
            var pet = CompanionCatalog.Find(session.Companions.FreeId);
            foreach (var skill in database.Skills)
                Assert.AreEqual(skill.Id == pet.SkillId ? Companions.XpPercent : 0, session.Companions.XpBonusFor(skill.Id), skill.Id);
            Assert.AreEqual(0, session.Companions.GrowthSeconds(pet.Id), "it comes small like every other");
            var lucky = new Companions(new PlayerSkills(), () => 0);
            var free = lucky.GiveFree();
            foreach (var other in CompanionCatalog.All.Where(c => c != free)) { lucky.Work(other.SkillId, 1); Assert.IsTrue(lucky.Has(other.Id), "still found by training"); }
        }

        [Test]
        public void TheWordsSayThatItIsTheOnlyOneForFree()
        {
            StringAssert.Contains("first act", MainText.FreePet);
            StringAssert.Contains("only one", MainText.FreePet);
            StringAssert.Contains("training", MainText.OtherPets);
        }
    }
}
