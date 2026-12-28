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
    /// <summary>Plant with seeds, grow, harvest by hand, plant again: nothing happens by itself, and nothing is lost by waiting.</summary>
    public class FarmingHarvestTests
    {
        private SkillDatabase database;
        private GameSession session;
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Farm", T0, database).WithoutPetLuck();
        }

        private PassiveFarming Farm => session.Farming;
        private long Count(string item) => session.Inventory.Count(item);
        private void AllPlots() => session.Skills.SetXp("farming", XpTable.XpForLevel(60));
        private void FillTheBank() { for (int i = 0; !session.Inventory.IsFull; i++) session.Inventory.Set("filler" + i, 1); }
        private GameSession Reopened(GameSession from, DateTime closed)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(from.ToSaveData(closed)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = closed.Ticks;
            return GameSession.FromSave(0, data, database).WithoutPetLuck();
        }

        [Test]
        public void SeedsGoIntoTheGroundAndNoneComesBack()
        {
            Assert.AreEqual(10, Count("wheat_seed"));
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            Assert.AreEqual(5, Count("wheat_seed"));
            var result = Farm.Harvest(0, T0.AddHours(1));
            Assert.AreEqual((1, 1, false), (result.Ripe, result.Harvested, result.IsBankFull));
            var wheat = Farm.GetCrop("wheat");
            Assert.AreEqual(((long)wheat.HarvestQuantity, 5L), (Count("wheat"), Count("wheat_seed")));
            Assert.AreEqual(((long)wheat.Xp, (long)wheat.Xp), (result.Xp, session.Skills.GetXp("farming")));
            Assert.IsTrue(string.IsNullOrEmpty(Farm.GetPlot(0).cropId), "the plot is empty");
        }

        [Test]
        public void WithTooFewSeedsNothingIsPlantedAndNothingIsTaken()
        {
            session.Inventory.Set("wheat_seed", PassiveFarming.SeedsPerPlot - 1);
            Assert.IsFalse(Farm.TryPlant(0, "wheat", T0));
            Assert.AreEqual(4, Count("wheat_seed"));
            Assert.IsTrue(string.IsNullOrEmpty(Farm.GetPlot(0).cropId));
        }

        [Test]
        public void AnUnripeCropCannotBeHarvested()
        {
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            var result = Farm.Harvest(0, T0.AddMinutes(29));
            Assert.AreEqual((0, 0L), (result.Ripe, Count("wheat")));
            Assert.AreEqual("wheat", Farm.GetPlot(0).cropId);
            Assert.AreEqual("Nothing is ripe yet", FarmingNotices.Harvest(result));
        }

        /// <summary>Live, away and after loading: it waits for forty days and gives one harvest.</summary>
        [Test] public void ACropRipeForFortyDaysGivesExactlyOneHarvest() => Cases.Run(this);
        private void ACropRipeForFortyDaysGivesExactlyOneHarvest([Values("live", "away", "loaded twice")] string how)
        {
            var start = DateTime.UtcNow.AddDays(-40);
            Assert.IsTrue(Farm.TryPlant(0, "wheat", start));
            session.Farming.RestoreTimes(start.Ticks, start.Ticks);
            var now = start.AddDays(40);
            if (how == "live") for (int hour = 0; hour <= 960; hour++) Farm.Tick(start.AddHours(hour));
            else
                for (int time = how == "away" ? 1 : 0; time < 2; time++)
                {
                    session = Reopened(session, time == 0 ? start : how == "away" ? start : start.AddDays(20));
                    var report = session.ApplyOfflineProgress(time == 0 ? start : start.AddDays(how == "away" ? 0 : 20), time == 0 ? start.AddDays(20) : now);
                    Assert.AreEqual((1, 0L, 0), (report.RipePlots, report.FarmingXpGained, report.Harvests.Count));
                }
            Assert.AreEqual((0L, 5L, 0L, 1), (Count("wheat"), Count("wheat_seed"), session.Skills.GetXp("farming"), Farm.RipePlots), "nothing without a click");
            Assert.AreEqual(1, Farm.HarvestAll(now).Harvested);
            Assert.AreEqual(0, Farm.HarvestAll(now).Ripe);
            var wheat = Farm.GetCrop("wheat");
            Assert.AreEqual(((long)wheat.HarvestQuantity, (long)wheat.Xp, 5L), (Count("wheat"), session.Skills.GetXp("farming"), Count("wheat_seed")));
        }

        [Test]
        public void WithAFullBankTheCropStaysAndNothingIsLost()
        {
            AllPlots();
            session.Inventory.Set("carrot_seed", 5);
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            Assert.IsTrue(Farm.TryPlant(1, "carrot", T0));
            session.Inventory.Set("wheat", 1);
            FillTheBank();
            long xp = session.Skills.GetXp("farming");
            var result = Farm.HarvestAll(T0.AddDays(3));
            Assert.AreEqual((2, 1, true), (result.Ripe, result.Harvested, result.IsBankFull), "there is a slot for wheat");
            StringAssert.EndsWith("Your bank is full, so the rest stays on the plots", FarmingNotices.Harvest(result));
            Assert.AreEqual(("carrot", 1, 0L), (Farm.GetPlot(1).cropId, Farm.RipePlots, Count("carrot")));
            long afterWheat = session.Skills.GetXp("farming");
            Assert.Greater(afterWheat, xp);
            Assert.AreEqual("Your bank is full. The crops stay on their plots until you make room", FarmingNotices.Harvest(Farm.Harvest(1, T0.AddDays(3))));
            Assert.AreEqual(afterWheat, session.Skills.GetXp("farming"));
            session.Inventory.Set("filler0", 0);
            Assert.AreEqual(1, Farm.Harvest(1, T0.AddDays(4)).Harvested);
            Assert.GreaterOrEqual(Count("carrot"), Farm.GetCrop("carrot").HarvestQuantity);
        }

        [Test]
        public void HarvestAllAndPlantAllAreTwoClicks()
        {
            AllPlots();
            session.GiveGold(100_000);
            Assert.AreEqual(6, session.PlantAllPlots(i => i < 5 ? "carrot" : null, T0).Planted);
            var result = Farm.HarvestAll(T0.AddHours(2));
            Assert.AreEqual((5, 5), (result.Ripe, result.Harvested), "the silverbeet needs six hours");
            Assert.AreEqual(5, Farm.FreePlotCount, "nothing plants itself");
            StringAssert.IsMatch(@"^Harvested \d+ Carrot\. \+[\d,]+ Farming XP$", FarmingNotices.Harvest(result));
            Farm.Tick(T0.AddDays(10));
            Assert.AreEqual((5, 1), (Farm.FreePlotCount, Farm.RipePlots));
            Assert.AreEqual(5, session.PlantAllPlots(null, T0.AddDays(10)).Planted);
            Assert.AreEqual(1, Farm.RipePlots, "and nothing is harvested by it");
        }

        [Test]
        public void WhatIsRipeIsToldOnce()
        {
            int told = 0;
            Farm.Ripened += crops => told += crops.Count;
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            for (int minute = 0; minute < 300; minute++) Farm.Tick(T0.AddMinutes(minute));
            Assert.AreEqual((1, 1, false), (told, Farm.RipePlots, Farm.HasGrowingPlots));
        }

        /// <summary>Somebody who listens to the harvest and harvests again gets nothing twice.</summary>
        [Test]
        public void AHarvestInsideAHarvestPaysNothing()
        {
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            Farm.Harvested += (_, _) => Farm.HarvestAll(T0.AddHours(1));
            Farm.HarvestAll(T0.AddHours(1));
            Assert.AreEqual(1, session.Statistics.ForSkill("farming").ActionsCompleted);
        }

        [Test]
        public void ARipeFarmIsNoWorkAnyMore()
        {
            Assert.IsTrue(Farm.TryPlant(0, "wheat", T0));
            Farm.Tick(T0.AddMinutes(10));
            Assert.AreEqual("farming", session.ActiveSkillId);
            Farm.Tick(T0.AddMinutes(31));
            Assert.AreEqual("", session.ActiveSkillId, "it only waits");
        }
    }
}
