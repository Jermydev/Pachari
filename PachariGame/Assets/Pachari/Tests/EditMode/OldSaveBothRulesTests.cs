using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>
    /// Save version 35 changed two things at once: crops wait for the player, and a bow without arrows does half the damage. A save from before that has planted plots and an
    /// archer without arrows in a fight is paid by both old rules for its time away, once, and neither changes what the other pays.
    /// </summary>
    public class OldSaveBothRulesTests
    {
        private SkillDatabase database;
        private DateTime closed;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            closed = DateTime.UtcNow.AddDays(-20);
        }

        private GameSession Archer(bool fights, int arrows)
        {
            var session = RaidSimulation.Crafted(database, 40);
            foreach (string old in session.Inventory.Slots.Where(id => database.FindItem(id)?.IsAmmo == true).ToList()) session.Inventory.Set(old, 0);
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            if (arrows > 0)
            {
                Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Ammo, "wood_arrow", database, 99));
                session.Inventory.Set("wood_arrow", arrows);
            }
            session.Skills.SetXp("farming", XpTable.XpForLevel(98)); // no level on the way changes a bonus
            foreach (var crop in session.Farming.Crops) session.Inventory.Set(crop.SeedItem.Id, 0);
            session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), 100000);
            foreach (var place in database.CombatAreas) session.Combat.Records[place.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "cave_troll"));
            if (fights) Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "cave_troll"), "ranged"), session.Combat.LastMessage);
            return session;
        }

        // As version 34 wrote it: none of the four fields was there.
        private SaveData From34(bool fights, bool farms, int arrows = 0)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Archer(fights, arrows).ToSaveData(closed)));
            data.version = 34;
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = closed.Ticks;
            if (farms)
                data.farmingPlots = new List<FarmingPlotEntry>
                {
                    new() { index = 0, cropId = "wheat", nextHarvestUtcTicks = closed.AddMinutes(10).Ticks, growthDurationTicks = TimeSpan.FromMinutes(30).Ticks },
                    new() { index = 1, cropId = "corn", nextHarvestUtcTicks = closed.AddHours(-3).Ticks, growthDurationTicks = TimeSpan.FromHours(3).Ticks },
                };
            string json = JsonUtility.ToJson(data);
            foreach (string field in new[] { "cropsWait", "arrowRuleTold", "firstArrowsGiven", "arrowsAreShots" })
            {
                StringAssert.Contains($"\"{field}\"", json);
                json = json.Replace($"\"{field}\"", "\"unknown\"");
            }
            return JsonUtility.FromJson<SaveData>(json);
        }

        private GameSession Open(SaveData data)
        {
            var session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database).WithoutPetLuck();
            session.Farming.Luck = () => default;
            return session;
        }

        private static SaveData Close(GameSession session, DateTime at)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(at)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = at.Ticks;
            return data;
        }

        private static OfflineReport Away(GameSession session, DateTime from, double hours)
        {
            UnityEngine.Random.InitState(3);
            return session.ApplyOfflineProgress(from, from.AddHours(hours));
        }

        private WelcomeStory Tell(OfflineReport report, GameSession session) =>
            WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem), new WelcomeStory.Facts { SkillName = id => database.Get(id).DisplayName });

        [Test]
        public void BothOldRulesPayOnceAndNeitherChangesTheOther()
        {
            GameSession both = Open(From34(true, true)), archer = Open(From34(true, false)), farmer = Open(From34(false, true));
            long farmingXp = both.Skills.GetXp("farming");
            CollectionAssert.IsSubsetOf(new[] { GameSession.ArrowsNote, FarmingNotices.CropsWaitNow }, both.LoadNotes);
            Assert.AreEqual(both.LoadNotes.Count, both.LoadNotes.Distinct().Count());
            OfflineReport first = Away(both, closed, 10), fight = Away(archer, closed, 10), farm = Away(farmer, closed, 10);
            Assert.AreEqual(CombatAwayStop.StillFighting, first.Fight.Stop);
            Assert.AreEqual((fight.Fight.Kills, fight.Fight.StyleXp), (first.Fight.Kills, first.Fight.StyleXp), "the farm changes nothing in the fight");
            Assert.Greater(first.FarmingXpGained, 0);
            Assert.AreEqual(farm.FarmingXpGained, first.FarmingXpGained, "and the fight nothing on the farm");
            CollectionAssert.AreEquivalent(farm.Harvests, first.Harvests);
            Assert.AreEqual(first.FarmingXpGained, both.Skills.GetXp("farming") - farmingXp);
            Assert.AreEqual((false, false, 0), (both.Combat.OldArrowRule, both.Farming.OldRule, both.Farming.RipePlots));
            Assert.IsTrue(both.Combat.IsMakeshift("ranged"), "from now on");

            // Opened a second time: the new rules, and nothing is told or paid again.
            farmingXp = both.Skills.GetXp("farming");
            var saved = Close(both, closed.AddHours(10));
            Assert.AreEqual((36, true, true), (saved.version, saved.cropsWait, saved.arrowRuleTold));
            var again = Open(saved);
            Assert.IsFalse(again.LoadNotes.Any(n => n == GameSession.ArrowsNote || n == FarmingNotices.CropsWaitNow), "told once");
            var second = Away(again, closed.AddHours(10), 10);
            Assert.AreEqual((0, 0L, 2), (second.Harvests.Count, again.Skills.GetXp("farming") - farmingXp, second.RipePlots));
            Assert.Less(second.Fight.Kills, first.Fight.Kills * .75, "makeshift arrows");
            Assert.AreEqual(1, Tell(second, again).Sentences.Count(s => s == "2 crops are ripe and wait for you."));
        }

        /// <summary>Read and written before anybody opened it, for a copy: both are still owed and still told, and paid once.</summary>
        [Test]
        public void ACopyThatNobodyOpenedOwesBoth()
        {
            var data = From34(true, true);
            GameSession once = Open(data), copied = Open(Close(Open(Close(Open(data), closed)), closed));
            CollectionAssert.AreEqual(once.LoadNotes, copied.LoadNotes);
            OfflineReport a = Away(once, closed, 10), b = Away(copied, closed, 10);
            Assert.AreEqual((a.Fight.Kills, a.FarmingXpGained), (b.Fight.Kills, b.FarmingXpGained));
            Assert.AreEqual(0, database.GearFor("ranged", EquipmentSlot.Ammo).Sum(i => copied.Inventory.Count(i.Id)), "whoever shot before gets no first arrows");
        }

        /// <summary>50 arrows from before are 500 now, however often the file is read and written before its time away is counted. In that time each of the 50 is still good for five shots.</summary>
        [Test]
        public void ArrowsFromBeforeAreTenTimesAsManyOnceAndLastAsLongInTheTimeAway()
        {
            var data = From34(true, false, 50);
            GameSession once = Open(data), copied = Open(Close(Open(Close(Open(data), closed)), closed));
            foreach (var session in new[] { once, copied })
            {
                Assert.AreEqual((500L, true), (session.Inventory.Count("wood_arrow"), session.Combat.OldArrowRule));
                int shots = 0;
                void Shot(bool mine) { if (mine && session.Inventory.Count("wood_arrow") > 0) shots++; }
                session.Combat.Hit += Shot;
                session.Combat.Missed += () => Shot(true); // one that is dodged takes its arrow too
                var fight = Away(session, closed, 10).Fight;
                Assert.AreEqual((250, 500L, 0L), (shots, fight.AmmoUsed.Single().quantity, session.Inventory.Count("wood_arrow")));
                Assert.IsNull(fight.AmmoOutAfter, "a bow without arrows shot as well as ever then");
                var saved = Close(session, closed.AddHours(10));
                Assert.AreEqual((true, true), (saved.arrowRuleTold, saved.arrowsAreShots));
            }
        }

        [Test]
        public void TheWelcomeWindowTellsOfTheArrowsAndTheCrops()
        {
            var session = Open(Close(Archer(true, 30), closed));
            session.Inventory.Set("wheat_seed", PassiveFarming.SeedsPerPlot);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", closed));
            var report = Away(session, closed, 10);
            Assert.IsNotNull(report.Fight.AmmoOutAfter);
            var story = Tell(report, session).Sentences;
            Assert.AreEqual(1, story.Count(s => s.StartsWith("Your arrows ran out after ")), string.Join("\n", story));
            Assert.AreEqual("1 crop is ripe and waits for you.", story.Last());
        }
    }
}
