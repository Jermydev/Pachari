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
    /// <summary>The named running totals: they add up, are saved, and the game feeds them.</summary>
    public class GameStatsTests
    {
        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void CountersAddUpAndNeverGoDown()
        {
            var stats = new GameStats();
            Assert.AreEqual(0, stats.Get("raids.won"));
            stats.Add("raids.won", 2);
            stats.Add("raids.won", 3);
            stats.Add("raids.won", -4);
            stats.Add("raids.won", 0);
            Assert.AreEqual(5, stats.Get("raids.won"));
            stats.RaiseTo("best", 7);
            stats.RaiseTo("best", 3);
            Assert.AreEqual(7, stats.Get("best"));
            stats.Add(null, 5);
            stats.Add("", 5);
            Assert.AreEqual(0, stats.Get(null));
            stats.Add("big", long.MaxValue);
            stats.Add("big", 5);
            Assert.AreEqual(long.MaxValue, stats.Get("big"));
        }

        [Test]
        public void ChangesAreAnnounced()
        {
            var stats = new GameStats();
            string name = null; long total = 0; int count = 0;
            stats.Changed += (id, now) => { name = id; total = now; count++; };
            stats.Add("trades.done", 4);
            stats.Add("trades.done", 0);
            Assert.AreEqual(("trades.done", 4L, 1), (name, total, count));
        }

        [Test]
        public void CountersSurviveASaveAndAnOldSaveStartsAtZero()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Stats", DateTime.UtcNow, database);
            session.Stats.Add(GameStats.RaidsWon, 3);
            var json = JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow));
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), database);
            Assert.AreEqual(3, back.Stats.Get(GameStats.RaidsWon));

            var old = JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":9,\"gold\":5}");
            Assert.AreEqual(0, GameSession.FromSave(0, old, database).Stats.Get(GameStats.Kills));
        }

        [Test]
        public void TheGameCountsGoldActionsAndKills()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Stats", DateTime.UtcNow, database);
            session.AddTestGold(250);
            Assert.AreEqual(250, session.Stats.Get(GameStats.GoldEarned));
            var logs = database.Get("woodcutting").Actions.First(a => a.RequiredLevel <= 1);
            Assert.IsTrue(session.Runner.TryStart(logs));
            session.Runner.Tick(30);
            Assert.AreEqual(10, session.Stats.Get(GameStats.Actions));
            Assert.AreEqual(10, session.Stats.Get(GameStats.ActionsIn("woodcutting")));
            Assert.AreEqual(0, session.Stats.Get(GameStats.ActionsIn("mining")));
        }
    }
}
