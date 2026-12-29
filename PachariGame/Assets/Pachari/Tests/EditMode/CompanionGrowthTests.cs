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
    /// <summary>Companions that grow: the steps, the time that counts (open and away), their looks, and that nobody who had one loses anything.</summary>
    public class CompanionGrowthTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession With(string skill, double hours = 0)
        {
            var data = new SaveData { profileName = "Friend", companionsFound = new List<string> { "pet." + skill } };
            if (hours > 0) data.companionGrowth.Add(new ItemCountEntry { id = "pet." + skill, count = (long)(hours * 3600) });
            return GameSession.FromSave(0, data, database);
        }

        [Test]
        public void ItStartsAsItAlwaysWasAndGivesTwiceAsMuchWhenGrown()
        {
            var small = With("mining").Companions;
            Assert.AreEqual((2, 1), (small.XpBonusFor("mining"), small.SpeedBonusFor("mining")), "what it gave before companions could grow");
            Assert.AreEqual(CompanionGrowth.Small, small.StageOf("pet.mining"));
            var grown = With("mining", 50).Companions;
            Assert.AreEqual((4, 2), (grown.XpBonusFor("mining"), grown.SpeedBonusFor("mining")));
            Assert.AreEqual(CompanionGrowth.Grown, grown.StageOf("pet.mining"));
            Assert.AreEqual(0, grown.XpBonusFor("fishing"), "only its own skill");
            Assert.IsNull(grown.NextStep("pet.mining"));
        }

        [Test]
        public void EveryStepGivesMoreAndNeverLess()
        {
            for (int i = 1; i < CompanionGrowth.Steps.Count; i++)
            {
                var (before, after) = (CompanionGrowth.Steps[i - 1], CompanionGrowth.Steps[i]);
                Assert.Greater(after.Hours, before.Hours);
                Assert.GreaterOrEqual(after.Stage, before.Stage);
                Assert.Greater(after.Xp + after.Speed, before.Xp + before.Speed);
                Assert.IsTrue(after.Xp >= before.Xp && after.Speed >= before.Speed);
            }
        }

        [Test]
        public void ItGrowsWithTheWorkOfItsOwnSkillOnly()
        {
            var session = With("woodcutting");
            var told = new List<int>();
            session.Companions.Grew += (_, step) => told.Add(step.Hours);
            Assert.IsTrue(session.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            for (double s = 0; s < 51 * 3600; s += 5) session.Runner.Tick(5);
            CollectionAssert.AreEqual(new[] { 15, 30, 50 }, told);
            Assert.AreEqual(50 * 3600.0, session.Companions.GrowthSeconds("pet.woodcutting"), "it stops when full grown");
            var other = With("mining");
            Assert.IsTrue(other.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            other.Runner.Tick(9 * 3600);
            Assert.AreEqual(0, other.Companions.GrowthSeconds("pet.mining"), "the work of another skill");
        }

        [Test]
        public void APetThatJoinsWhileAwayDoesNotGrowByTheHoursBeforeItCame()
        {
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            var session = GameSession.CreateNew(0, "Lucky", now, database);
            session.Companions = new Companions(session.Skills, () => 0.0);
            Assert.IsTrue(session.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            session.ApplyOfflineProgress(now, now.AddHours(40));
            Assert.IsTrue(session.Companions.Has("pet.woodcutting"));
            Assert.Less(session.Companions.GrowthSeconds("pet.woodcutting"), 40 * 3600);
        }

        [Test]
        public void TimeAwayCountsTheSameAndTheWelcomeTellsIt()
        {
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            var session = With("woodcutting", 10);
            Assert.IsTrue(session.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            var notes = new AwayNotes(session);
            var report = session.ApplyOfflineProgress(now, now.AddHours(8));
            notes.Finish(report);
            Assert.AreEqual(18, session.Companions.GrowthSeconds("pet.woodcutting") / 3600, .1);
            Assert.AreEqual(1, report.PetsGrown.Count);
        }

        [Test]
        public void TheFarmingOneGrowsWithTheCropsWhateverElseGoesOnAndNoFasterThanTheClock()
        {
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            var session = With("farming");
            var crop = session.Farming.Crops.First();
            session.Inventory.Add(crop.SeedItem.Id, 500);
            for (int plot = 0; plot < session.Farming.UnlockedPlotCount; plot++) Assert.IsTrue(session.Farming.TryPlant(plot, crop.Id, now));
            Assert.IsTrue(session.Runner.TryStart(database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            double hours = crop.GrowthHours;
            session.Farming.HarvestAll(now.AddHours(hours));
            Assert.AreEqual(hours, session.Companions.GrowthSeconds("pet.farming") / 3600, hours * .05);
            // A field that is looked after every five hours counts all day long, and one that is forgotten only half a day.
            var time = now.AddHours(hours);
            foreach (var (away, counts) in new[] { (5.0, 5.0), (8.0, 8.0), (900.0, PassiveFarming.MostHoursAPlotCounts) })
            {
                double before = session.Companions.GrowthSeconds("pet.farming") / 3600;
                for (int plot = 0; plot < session.Farming.UnlockedPlotCount; plot++) Assert.IsTrue(session.Farming.TryPlant(plot, crop.Id, time));
                time = time.AddHours(away);
                session.Farming.HarvestAll(time);
                Assert.AreEqual(counts, session.Companions.GrowthSeconds("pet.farming") / 3600 - before, counts * .05);
            }
        }

        [Test]
        public void EveryStageHasItsOwnPictureOfTheSameSize()
        {
            foreach (var pet in CompanionCatalog.All)
            {
                var pictures = new[] { 1, 2, 3 }.Select(s => Pachari.UI.CompanionArt.Icon(pet, s)).ToList();
                CollectionAssert.AllItemsAreUnique(pictures, pet.Id);
                foreach (var picture in pictures) Assert.AreEqual((512, 512), (picture.width, picture.height), pet.Id);
                foreach (int stage in new[] { 1, 2, 3 }) Assert.IsNotEmpty(CompanionGrowth.KindAt(pet, stage));
                Assert.AreEqual(pet.Kind, CompanionGrowth.KindAt(pet, CompanionGrowth.Small));
            }
        }

        [Test]
        public void ASaveKeepsTheGrowthAndAnOddOneIsPutRight()
        {
            var session = With("mining", 33);
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(33 * 3600.0, back.Companions.GrowthSeconds("pet.mining"));
            var odd = With("mining", 5000).Companions;
            Assert.AreEqual(50 * 3600.0, odd.GrowthSeconds("pet.mining"));
            var data = new SaveData { profileName = "Odd" };
            data.companionGrowth.Add(new ItemCountEntry { id = "pet.mining", count = 99999 });
            Assert.AreEqual(0, GameSession.FromSave(0, data, database).Companions.GrowthSeconds("pet.mining"), "never found");
        }

        [Test]
        public void AFriendSeesHowFarItHasGrownAndOldCardsStillWork()
        {
            var session = With("mining", 50);
            Assert.AreEqual("", FriendCard.Of(session, database).ActivePet, "resting: no pet helps");
            Assert.IsTrue(session.Runner.TryStart(database.Get("mining").Actions.First(a => a.RequiredLevel == 1)));
            string text = FriendCard.Of(session, database).Write();
            var card = FriendCard.Read(text, database);
            Assert.AreEqual(CompanionGrowth.Grown, card.StageOf("pet.mining"));
            Assert.AreEqual("pet.mining", card.ActivePet);
            var old = FriendCard.Read(text.Replace("pet.mining:3", "pet.mining"), database);
            Assert.AreEqual(CompanionGrowth.Small, old.StageOf("pet.mining"));
            CollectionAssert.Contains(old.Pets, "pet.mining");
            var odd = FriendCard.Read(text.Replace("pet.mining:3", "pet.mining:77"), database);
            Assert.AreEqual(CompanionGrowth.Small, odd.StageOf("pet.mining"));
        }
    }
}
