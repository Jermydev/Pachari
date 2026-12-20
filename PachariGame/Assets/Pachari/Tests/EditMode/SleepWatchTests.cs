using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    // The computer slept with the game open: that time counts as if the game had been closed.
    public class SleepWatchTests
    {
        [Test]
        public void OnlyALongGapBetweenTwoFramesIsSleep()
        {
            var watch = new SleepWatch();
            Assert.AreEqual(TimeSpan.Zero, watch.Look(5_000_000), "the first frame");
            Assert.AreEqual(TimeSpan.Zero, watch.Look(5_000_016));
            Assert.AreEqual(TimeSpan.Zero, watch.Look(5_020_016), "a window dragged for 20 seconds");
            Assert.AreEqual(TimeSpan.FromHours(8), watch.Look(5_020_016 + 8 * 3600 * 1000));
            Assert.AreEqual(TimeSpan.Zero, watch.Look(5_020_032 + 8 * 3600 * 1000), "paid once");

            var longOn = new SleepWatch();
            longOn.Look(int.MaxValue - 10);
            Assert.AreEqual(TimeSpan.Zero, longOn.Look(int.MinValue + 10), "the counter starts over");
        }

        [Test]
        public void AProfileOpenedAgainAsItWasBeforeTheSleepGetsTheWork()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "Sleep", now, database);
            var action = database.Get("mining").Actions.First(a => a != null && a.RequiredLevel == 1);
            Assert.IsTrue(session.Runner.TryStart(action));
            session.TimeMark.Observe(now); // the first look at the clock after waking up
            var data = session.SaveDataAsOf(now.AddHours(-2).Ticks);
            var again = GameSession.FromSave(0, data, database);
            var report = again.ApplyOfflineProgress(data.LastSavedUtc, now);
            Assert.AreEqual(2, report.TimeAway.TotalHours, .01);
            Assert.Greater(again.Inventory.Count(action.Item.Id), 100);
            Assert.AreEqual(action, again.Runner.Current, "and it goes on");
        }
    }
}
