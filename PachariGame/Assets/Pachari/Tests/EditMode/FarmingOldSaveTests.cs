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
    /// <summary>
    /// A save from before version 35, when plots harvested and planted by themselves: what grew until it is opened is paid by the rule and the
    /// numbers of then, exactly once. Then crops wait for the player.
    /// </summary>
    public class FarmingOldSaveTests
    {
        private SkillDatabase database;
        private DateTime closed;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            closed = DateTime.UtcNow.AddDays(-60);
        }

        private SaveData OldSave(Action<GameSession> prepare, params FarmingPlotEntry[] plots)
        {
            var session = GameSession.CreateNew(0, "Old", closed, database);
            session.Skills.SetXp("farming", XpTable.XpForLevel(98)); // no level on the way changes a bonus
            foreach (var crop in session.Farming.Crops) session.Inventory.Set(crop.SeedItem.Id, 0);
            prepare?.Invoke(session);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(closed)));
            data.version = 34;
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = closed.Ticks;
            data.farmingPlots = plots.ToList();
            // The field did not exist.
            return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data).Replace("\"cropsWait\"", "\"unknown\""));
        }

        private GameSession Open(SaveData data)
        {
            var session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database).WithoutPetLuck();
            session.Farming.Luck = () => default; // no dice in these numbers
            return session;
        }

        private SaveData Close(GameSession session, DateTime at)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(at)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = at.Ticks;
            return data;
        }

        private FarmingPlotEntry Plot(int index, string crop, double ripeInHours, bool off = false, string next = null, double askedHoursAgo = 0) => new()
        {
            index = index, cropId = crop, nextHarvestUtcTicks = closed.AddHours(ripeInHours).Ticks, growthDurationTicks = TimeSpan.FromHours(1).Ticks,
            noReplant = off, nextCropId = next, nextAskedUtcTicks = next == null ? 0 : closed.AddHours(-askedHoursAgo).Ticks,
        };

        /// <summary>How long a crop of then takes for this player, and how often it came in.</summary>
        private static double Hours(GameSession session, double then) =>
            then * session.Farming.GrowthTicks(session.Farming.GetCrop("wheat")) / TimeSpan.FromHours(.5).Ticks;
        private static long Rounds(double hoursSinceRipe, double each) => (long)Math.Floor(hoursSinceRipe / each) + 1;
        private static long Paid(GameSession session, double xp) => (long)Math.Round(xp * (100 + session.FarmingXpPercent) / 100.0);

        [Test]
        public void EveryKindOfPlotIsPaidOnceByTheOldRule()
        {
            var data = OldSave(s => s.Inventory.Set("corn_seed", 1),
                Plot(0, "wheat", .25), Plot(1, "corn", -7), Plot(2, "carrot", 1, off: true), Plot(3, "cabbage", 1, next: "corn", askedHoursAgo: 1), Plot(5, "dawnfruit", 40));
            var session = Open(data);
            StringAssert.StartsWith("Crops wait for you now.", session.LoadNotes.Last(n => n.StartsWith("Crops")));
            long xp = session.Skills.GetXp("farming");
            const double Away = 30;
            var now = closed.AddHours(Away);
            var report = session.ApplyOfflineProgress(closed, now);
            long wheat = Rounds(Away - .25, Hours(session, .5)), corn = Rounds(Away + 7, Hours(session, 3)), after = Rounds(Away - 1 - Hours(session, 3), Hours(session, 3));
            long expected = Paid(session, 50 * wheat) + Paid(session, 4860 * corn) + Paid(session, 420) + Paid(session, 1130) + Paid(session, 4860 * after);
            Assert.AreEqual(expected, session.Skills.GetXp("farming") - xp, 1);
            Assert.AreEqual(session.Skills.GetXp("farming") - xp, report.FarmingXpGained);
            foreach (var (crop, least) in new[] { ("wheat", 5 * wheat), ("corn", 6 * (corn + after)), ("carrot", 5), ("cabbage", 5) })
            {
                Assert.That(session.Inventory.Count(crop), Is.InRange(least, least * 1.2 + 1), crop);
                Assert.AreEqual(session.Inventory.Count(crop), report.Harvests.Single(h => h.itemId == crop).quantity, crop);
            }
            CollectionAssert.AreEqual(new[] { "wheat", "corn", "", "corn", "", "dawnfruit" }, session.Farming.AllPlots.Select(p => p.cropId ?? ""));
            Assert.AreEqual(closed.AddHours(40).Ticks, session.Farming.GetPlot(5).nextHarvestUtcTicks, "what grows goes on growing");
            Assert.AreEqual(0, session.Farming.RipePlots, "all that was ripe is paid");
            // The seeds in the ground belong to the player.
            foreach (var (seed, count) in new[] { ("wheat_seed", 1), ("corn_seed", 2), ("carrot_seed", 1), ("cabbage_seed", 1), ("dawnfruit_seed", 1) }) Assert.AreEqual(count, session.Inventory.Count(seed), seed);

            // From now on the new rule: opened again and again, and nothing comes in.
            long then = session.Skills.GetXp("farming");
            for (int time = 1; time <= 3; time++)
            {
                session = Open(Close(session, now));
                Assert.IsFalse(session.LoadNotes.Any(n => n.StartsWith("Crops wait")), "told once");
                var next = now.AddDays(5);
                Assert.AreEqual(0, session.ApplyOfflineProgress(now, next).Harvests.Count);
                now = next;
            }
            Assert.AreEqual((then, 4), (session.Skills.GetXp("farming"), session.Farming.RipePlots));
            Assert.AreEqual(4, session.Farming.HarvestAll(now).Harvested);
            Assert.AreEqual(6, session.Farming.FreePlotCount);
        }

        /// <summary>Read and written again before anybody opened it, for the cloud or a copy: it is still owed, and it is paid once.</summary>
        [Test]
        public void ASaveThatGoesThroughTwiceIsPaidOnce()
        {
            var data = OldSave(null, Plot(0, "wheat", 0), Plot(1, "corn", 0, off: true));
            GameSession once = Open(data), twice = Open(Close(Open(Close(Open(data), closed)), closed));
            foreach (var session in new[] { once, twice }) session.ApplyOfflineProgress(closed, closed.AddDays(2));
            Assert.Greater(once.Inventory.Count("wheat"), 400);
            Assert.AreEqual(once.Skills.GetXp("farming"), twice.Skills.GetXp("farming"));
            foreach (string item in new[] { "wheat", "corn", "wheat_seed", "corn_seed" }) Assert.AreEqual(once.Inventory.Count(item), twice.Inventory.Count(item), item);
            long xp = once.Skills.GetXp("farming");
            var again = Open(Close(once, closed.AddDays(2)));
            again.ApplyOfflineProgress(closed.AddDays(2), closed.AddDays(9));
            Assert.AreEqual(xp, again.Skills.GetXp("farming"));
        }

        [Test]
        public void AFullBankLosesNothing()
        {
            void Fill(GameSession s) { for (int i = 0; !s.Inventory.IsFull; i++) s.Inventory.Set("filler" + i, 1); }
            var plots = new[] { Plot(0, "wheat", -100), Plot(1, "carrot", 0, off: true) };
            GameSession full = Open(OldSave(Fill, plots)), free = Open(OldSave(null, plots));
            foreach (var session in new[] { full, free }) session.ApplyOfflineProgress(closed, closed.AddHours(5));
            Assert.AreEqual(free.Skills.GetXp("farming"), full.Skills.GetXp("farming"));
            Assert.AreEqual(0, full.Inventory.Count("wheat"));
            full = Open(Close(full, closed.AddHours(5))); // what waits is in the save
            for (int i = 0; i < 40; i++) full.Inventory.Set("filler" + i, 0); // room for everything that waits: work gear is found by chance and waits first
            full.Trade.Deliver();
            foreach (string item in new[] { "wheat", "carrot", "wheat_seed", "carrot_seed" })
            {
                Assert.Greater(free.Inventory.Count(item), 0, item);
                Assert.AreEqual(free.Inventory.Count(item), full.Inventory.Count(item), item);
            }
        }

        [Test]
        public void MoreThanThirtyDaysPayThirtyAsBefore()
        {
            var session = Open(OldSave(null, Plot(0, "wheat", 0)));
            session.ApplyOfflineProgress(closed, closed.AddDays(50));
            Assert.AreEqual((long)(PassiveFarming.OldMostDays * 24 / Hours(session, .5)), session.Statistics.ForSkill("farming").ActionsCompleted, 1);
            Assert.AreEqual(0, session.Farming.RipePlots);
        }

        [Test]
        public void WithoutPlantedPlotsNothingIsPaidAndNothingIsTold()
        {
            var session = Open(OldSave(null));
            Assert.IsFalse(session.LoadNotes.Any(n => n.StartsWith("Crops wait")));
            Assert.AreEqual(0, session.ApplyOfflineProgress(closed, closed.AddDays(3)).Harvests.Count);
            Assert.IsTrue(session.ToSaveData(DateTime.UtcNow).cropsWait);
        }

        /// <summary>Nobody gets less for a harvest than before, no crop takes longer, and a harvest is worth more than its seeds.</summary>
        [Test]
        public void NoCropGivesLessThanItDid()
        {
            var then = new Dictionary<string, (double hours, int xp, int quantity)>
            {
                ["wheat"] = (.5, 50, 5), ["potato"] = (1, 150, 5), ["carrot"] = (1.5, 420, 5), ["cabbage"] = (2, 1130, 5), ["corn"] = (3, 4860, 6), ["pumpkin"] = (4, 18500, 8),
                ["silverbeet"] = (6, 92000, 8), ["emberroot"] = (8, 408000, 8), ["frostmelon"] = (10, 1700000, 10), ["duskberry"] = (12, 6750000, 10), ["dawnfruit"] = (16, 16400000, 12),
            };
            var crops = database.Get("farming").Crops;
            Assert.AreEqual(then.Count, crops.Count);
            foreach (var crop in crops)
            {
                var (hours, xp, quantity) = then[crop.Id];
                Assert.LessOrEqual(crop.GrowthHours, hours, crop.Id);
                Assert.Greater(crop.Xp, xp, crop.Id);
                Assert.Greater(crop.HarvestQuantity, quantity, crop.Id);
            }
        }
    }
}
