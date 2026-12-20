using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class AchievementTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Ach", DateTime.UtcNow, database);

        [Test]
        public void AboutFiftyGoalsWithSteamReadyIdsAndFairRewards()
        {
            Assert.That(AchievementCatalog.All.Count, Is.InRange(40, 60));
            CollectionAssert.AllItemsAreUnique(AchievementCatalog.All.Select(a => a.Id));
            CollectionAssert.AllItemsAreUnique(AchievementCatalog.All.Select(a => a.Name));
            foreach (var a in AchievementCatalog.All)
            {
                StringAssert.StartsWith("ACH_", a.SteamId);
                Assert.AreEqual(a.SteamId, a.SteamId.ToUpperInvariant());
                Assert.IsNotEmpty(a.Name); Assert.IsNotEmpty(a.Text);
                Assert.Contains(a.Category, AchievementCatalog.Categories);
                Assert.Greater(a.Goal, 0, a.Id);
                Assert.That(a.GoldReward, Is.InRange(1, 250000), a.Id);
                StringAssert.DoesNotContain("-", a.Text, "no dashes as punctuation in " + a.Id);
            }
        }

        [Test]
        public void EveryGoalIsReachableThroughTheGame()
        {
            // Each goal reads a real number from the session, and nothing is earned on a brand new profile.
            var session = New();
            foreach (var a in AchievementCatalog.All)
                Assert.DoesNotThrow(() => a.Progress(session), a.Id);
            session.Achievements.Check();
            Assert.AreEqual(0, session.Achievements.EarnedCount);
        }

        [Test]
        public void ReachingAGoalEarnsItOnceAndPaysGold()
        {
            var session = New();
            session.Achievements.Check(); // the quiet first check
            var seen = new System.Collections.Generic.List<string>();
            session.Achievements.Unlocked += a => seen.Add(a.Id);
            long gold = session.Gold;
            session.Stats.Add(GameStats.Kills, 1);
            session.Achievements.Check();
            session.Achievements.Check();
            CollectionAssert.AreEqual(new[] { "first_kill" }, seen);
            Assert.AreEqual(gold + AchievementCatalog.Find("first_kill").GoldReward, session.Gold);
            Assert.IsTrue(session.Achievements.IsEarned("first_kill"));
        }

        [Test]
        public void ProgressIsCappedAtTheGoal()
        {
            var session = New();
            session.Stats.Add(GameStats.Kills, 150);
            Assert.AreEqual(100, Achievements.ProgressOf(AchievementCatalog.Find("kills_100"), session));
        }

        [Test]
        public void OlderSavesGetEverythingTheyEarnedWithOneSummary()
        {
            var session = New();
            session.Stats.Add(GameStats.Kills, 1200);
            session.Stats.Add(GameStats.Actions, 2000);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            int pop = 0, summaries = 0, count = 0;
            back.Achievements.Unlocked += _ => pop++;
            back.Achievements.CaughtUp += (n, _) => { summaries++; count = n; };
            back.Achievements.Check();
            Assert.AreEqual(0, pop, "no pop-up flood");
            Assert.AreEqual(1, summaries);
            Assert.That(count, Is.EqualTo(4));
            Assert.IsTrue(back.Achievements.IsEarned("kills_1000"));
            back.Achievements.Check();
            Assert.AreEqual(1, summaries, "only once");
        }

        [Test]
        public void EarnedGoalsAreSavedAndUnknownOnesDropped()
        {
            var session = New();
            session.Stats.Add(GameStats.Kills, 1);
            session.Achievements.Check();
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            CollectionAssert.Contains(data.achievementsEarned, "first_kill");
            data.achievementsEarned.Add("not_real");
            var back = GameSession.FromSave(0, data, database);
            Assert.IsTrue(back.Achievements.IsEarned("first_kill"));
            Assert.IsFalse(back.Achievements.IsEarned("not_real"));
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":9}"), database);
            Assert.AreEqual(0, old.Achievements.EarnedCount);
        }

        private sealed class Listener : IAchievementListener
        {
            public System.Collections.Generic.List<string> Heard = new();
            public void OnAchievementEarned(string steamId, string name) => Heard.Add(steamId);
        }

        [Test]
        public void ASteamVersionCanListenWithoutAnyCallsHere()
        {
            var listener = new Listener();
            AchievementListeners.Add(listener);
            try
            {
                var session = New();
                session.Stats.Add(GameStats.Kills, 1);
                session.Achievements.Check();
                CollectionAssert.Contains(listener.Heard, "ACH_FIRST_KILL");
            }
            finally { AchievementListeners.Remove(listener); }
        }

        [Test]
        public void RaidsTownAndTradesAreReadByCounterName()
        {
            var session = New();
            session.Achievements.Check();
            session.Stats.Add(GameStats.RaidsWon, 1);
            session.Stats.Add(GameStats.RaidsJoined, 1);
            session.Stats.Add(GameStats.TradesDone, 1);
            session.Stats.Add(GameStats.CampMinutes, 600);
            session.Achievements.Check();
            foreach (string id in new[] { "raid_1", "raid_joined", "trade_1", "camp_10h" })
                Assert.IsTrue(session.Achievements.IsEarned(id), id);
        }

        [Test]
        public void TheLateGameHasItsOwnThree()
        {
            var session = New();
            session.Achievements.Check();
            var pages = Stories.All.SelectMany(s => s.Pages).ToList();
            Assert.AreEqual(pages.Count, AchievementCatalog.Find("stories").GoalFor(session), "all pages, however many there are");
            foreach (var page in pages.Skip(1)) session.Stories.Find(page);
            session.Achievements.Check();
            Assert.IsFalse(session.Achievements.IsEarned("stories"), "one page is still missing");
            session.Stories.Find(pages[0]);
            for (int i = 0; i < TreasureMaps.PiecesPerMap; i++) session.Maps.AddPiece();
            Assert.IsFalse(session.Achievements.IsEarned("map_1"));
            Assert.AreEqual(DigResult.Found, session.Maps.Dig(session.Maps.Place.Id));
            session.Achievements.Check();
            Assert.IsTrue(session.Achievements.IsEarned("stories"));
            Assert.IsTrue(session.Achievements.IsEarned("map_1"));
            Assert.IsFalse(session.Achievements.IsEarned("pet_grown"));
        }

        [Test]
        public void ACompanionCountsOnceItIsFullGrown()
        {
            GameSession With(double hours)
            {
                var data = new SaveData { profileName = "Friend", companionsFound = new System.Collections.Generic.List<string> { "pet.mining" }, companionActive = "pet.mining" };
                data.companionGrowth.Add(new ItemCountEntry { id = "pet.mining", count = (long)(hours * 3600) });
                return GameSession.FromSave(0, data, database);
            }
            var young = With(CompanionGrowth.GrownHours - 1);
            young.Achievements.Check();
            Assert.IsFalse(young.Achievements.IsEarned("pet_grown"));
            young.Companions.Grow(3600);
            young.Achievements.Check();
            Assert.IsTrue(young.Achievements.IsEarned("pet_grown"), "earned while playing");
            var old = With(CompanionGrowth.GrownHours);
            old.Achievements.Check();
            Assert.IsTrue(old.Achievements.IsEarned("pet_grown"), "and given to a profile that already has one");
        }
    }
}
