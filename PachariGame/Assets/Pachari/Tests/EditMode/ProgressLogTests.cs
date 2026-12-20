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
    /// <summary>The rows behind the progress charts: what came on which day, small in the save.</summary>
    public class ProgressLogTests
    {
        private static readonly DateTime Day = new(2026, 12, 20, 12, 0, 0);
        private static SkillDatabase Database() { var d = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); d.ClearIndex(); return d; }

        private sealed class Totals
        {
            public readonly Dictionary<string, long> Xp = new() { ["a"] = 1000, ["b"] = 0 };
            public long Gold = 50;
            public double Seconds = 3;
            public ProgressLog Log() { var log = new ProgressLog(Xp.Keys.ToList(), id => Xp[id], () => Gold, () => Seconds); log.Start(Day); return log; }
        }

        [Test]
        public void OnlyWhatIsNewCountsOnItsDay()
        {
            var t = new Totals();
            var log = t.Log();
            log.Look(Day.AddHours(1));
            Assert.IsNull(log.Last(30, Day)[^1], "nothing came, so no row");
            (t.Xp["b"], t.Gold, t.Seconds) = (40, 60, 63.5);
            log.Look(Day.AddHours(2));
            t.Xp["a"] += 5;
            log.Look(Day.AddDays(1).Date); // the last work before midnight belongs to the old day
            t.Xp["a"] += 7;
            log.Look(Day.AddDays(1));
            var days = log.Last(30, Day.AddDays(1));
            Assert.AreEqual((45L, 10L, 60L), (days[^2].TotalXp, days[^2].gold, days[^2].seconds));
            Assert.AreEqual(5, log.XpOf(days[^2], "a"));
            Assert.AreEqual(7, log.XpOf(days[^1], "a"));
            Assert.AreEqual(ProgressLog.DayOf(Day), log.BestDay.day);
            Assert.AreEqual(Day.Date, ProgressLog.DateOf(log.BestDay.day));
        }

        [Test]
        public void FallingAndBuyingBackNeverMakeABarNegative()
        {
            var t = new Totals();
            var log = t.Log();
            t.Xp["a"] -= 500;
            t.Gold = 20;
            log.Look(Day.AddMinutes(1));
            Assert.IsNull(log.Last(30, Day)[^1]);
            t.Xp["a"] += 100;
            t.Gold = 120;
            log.Look(Day.AddMinutes(2));
            t.Gold = 90; // a sale bought back
            log.Look(Day.AddMinutes(3));
            var today = log.Last(30, Day)[^1];
            Assert.AreEqual((100L, 70L), (today.TotalXp, today.gold));
        }

        [Test]
        public void SixtyDaysAtMostAlsoWhenTheClockGoesBack()
        {
            var t = new Totals();
            var log = t.Log();
            for (int i = 0; i < 100; i++) { t.Xp["a"]++; log.Look(Day.AddDays(i)); }
            Assert.AreEqual(ProgressLog.MostDays, log.Save().days.Count);
            log.Look(Day.AddDays(-50));
            t.Xp["a"]++;
            log.Look(Day.AddDays(-50));
            var days = log.Save().days;
            Assert.AreEqual(ProgressLog.MostDays, days.Count);
            CollectionAssert.IsOrdered(days.Select(d => d.day));
        }

        [Test]
        public void TimeAwayFallsOnItsOwnDays()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Away", DateTime.UtcNow, database);
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("woodcutting.pine")));
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var now = DateTime.UtcNow;
            data.lastSavedUtcTicks = now.AddHours(-47).Ticks;
            var loaded = GameSession.FromSave(0, data, database);
            loaded.ApplyOfflineProgress(now.AddHours(-47), now);
            loaded.Progress.Look(now.ToLocalTime());
            var days = loaded.Progress.Last(4, now.ToLocalTime()).Where(d => d != null).ToList();
            Assert.That(days.Count, Is.InRange(2, 3), "47 hours touch two or three days");
            Assert.AreEqual(loaded.Skills.GetXp("woodcutting"), days.Sum(d => loaded.Progress.XpOf(d, "woodcutting")));
        }

        [Test]
        public void TheRowsAreSavedSmallAndOldSavesHaveNone()
        {
            var database = Database();
            var skills = database.Skills.Where(s => s != null).Select(s => s.Id).ToList();
            var xp = skills.ToDictionary(s => s, _ => 0L);
            var log = new ProgressLog(skills, id => xp[id], () => 0, () => 0);
            log.Start(Day);
            for (int i = 0; i < 60; i++) { foreach (string id in skills) xp[id] += 123456; log.Look(Day.AddDays(i)); }
            string text = JsonUtility.ToJson(log.Save());
            Assert.Less(text.Length, 16000, "sixty full days");
            var again = new ProgressLog(skills, id => xp[id], () => 0, () => 0);
            again.Restore(JsonUtility.FromJson<ProgressSave>(text), Day.AddDays(60));
            Assert.AreEqual(text, JsonUtility.ToJson(again.Save()));
            Assert.IsNull(GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":12}"), database).Progress.BestDay);
        }
    }
}
