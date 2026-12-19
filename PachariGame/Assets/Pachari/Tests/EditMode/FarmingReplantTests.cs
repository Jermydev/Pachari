using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A plot that plants its crop again by itself, its switch, and the crop the chooser starts on.</summary>
    public class FarmingReplantTests
    {
        private SkillDatabase database;
        private GameSession session;
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            session = GameSession.CreateNew(0, "Farm", T0, database);
        }

        private double WheatHours => session.Farming.GetCrop("wheat").GrowthHours;

        [Test]
        public void ThePlotsSwitchIsOnUntilTurnedOff()
        {
            Assert.IsTrue(session.Farming.ReplantOn(0));
            session.Farming.SetReplant(0, false);
            Assert.IsFalse(session.Farming.ReplantOn(0));
            Assert.IsTrue(session.Farming.ReplantOn(1));
        }

        [Test]
        public void ACropPlantsItselfAgainAndKeepsItsSeeds()
        {
            int before = (int)session.Inventory.Count("wheat_seed");
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            session.Farming.Tick(T0.AddHours(WheatHours * 3 + 0.01)); // three harvests due
            Assert.AreEqual(15, session.Inventory.Count("wheat"), "3 harvests of 5");
            Assert.AreEqual(before - 1, session.Inventory.Count("wheat_seed"), "each seed that came back was planted again");
            Assert.IsFalse(string.IsNullOrEmpty(session.Farming.GetPlot(0).cropId), "still growing");
        }

        [Test]
        public void WithTheSwitchOffThePlotIsEmptyAfterOneHarvest()
        {
            session.Farming.SetReplant(0, false);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            int seeds = (int)session.Inventory.Count("wheat_seed");
            session.Farming.Tick(T0.AddHours(WheatHours * 3 + 0.01));
            Assert.AreEqual(5, session.Inventory.Count("wheat"), "one harvest only");
            Assert.AreEqual(seeds + 1, session.Inventory.Count("wheat_seed"), "the seed comes back to the bank");
            Assert.IsTrue(string.IsNullOrEmpty(session.Farming.GetPlot(0).cropId));
            Assert.IsFalse(session.Farming.ReplantOn(0), "the switch stays as it was");
        }

        [Test]
        public void TheSwitchSurvivesASave()
        {
            session.Farming.SetReplant(2, false);
            var loaded = GameSession.FromSave(0, session.ToSaveData(T0), database);
            Assert.IsFalse(loaded.Farming.ReplantOn(2));
            Assert.IsTrue(loaded.Farming.ReplantOn(0));
        }

        [Test]
        public void ChooserStartsOnTheBestCropThereAreSeedsFor()
        {
            var crops = session.Farming.Crops.Where(c => c != null).Take(4).ToList();
            long Seeds(FarmingCropDefinition c) => c == crops[1] || c == crops[2] ? 3 : 0;
            Assert.AreEqual(2, PassiveFarming.BestCropIndex(crops, Seeds));
            Assert.AreEqual(0, PassiveFarming.BestCropIndex(crops, _ => 0), "no seeds at all: the first crop");
            Assert.AreEqual(3, PassiveFarming.BestCropIndex(crops, _ => 1));
        }
    }
}
