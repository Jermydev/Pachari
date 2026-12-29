using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pachari.Tests
{
    public class SaveAndOfflineTests
    {
        private string directory;
        private SaveSystem saves;
        private SkillDatabase database;
        private SkillDefinition mining;
        private ItemDefinition stone, coal;
        private SkillAction mineStone, mineCoal;
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pachari tests Zoë 日本 ł " + Guid.NewGuid().ToString("N"));
            saves = new SaveSystem(directory);

            mining = ScriptableObject.CreateInstance<SkillDefinition>();
            mining.EditorInit("mining", "Mining", SkillGroup.Gathering, "");
            stone = ScriptableObject.CreateInstance<ItemDefinition>();
            stone.EditorInit("stone", "Stone", 1);
            coal = ScriptableObject.CreateInstance<ItemDefinition>();
            coal.EditorInit("coal", "Coal", 3);
            mineStone = ScriptableObject.CreateInstance<SkillAction>();
            mineStone.EditorInit("mining.stone", "Mine Stone", mining, 1, 3f, 5, stone);
            mineCoal = ScriptableObject.CreateInstance<SkillAction>();
            mineCoal.EditorInit("mining.coal", "Mine Coal", mining, 10, 3.5f, 12, coal);
            mining.EditorSetActions(new[] { mineStone, mineCoal });
            database = ScriptableObject.CreateInstance<SkillDatabase>();
            database.EditorSetSkills(new[] { mining });
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            foreach (var o in new Object[] { database, mineStone, mineCoal, stone, coal, mining })
                Object.DestroyImmediate(o);
        }

        // Save slots ----------------------------------------------------------------------------

        [Test]
        public void EmptySlotLoadsNull()
        {
            Assert.IsFalse(saves.HasSave(0));
            Assert.IsNull(saves.Load(0));
        }

        [Test]
        public void SessionRoundTripsThroughASlot()
        {
            var session = GameSession.CreateNew(1, "Pace", T0);
            session.Skills.AddXp("mining", XpTable.XpForLevel(12));
            session.Inventory.Add("coal", 40);
            session.Runner.TryStart(mineCoal);
            session.Runner.Tick(1.25);
            saves.Save(1, session.ToSaveData(T0));

            var loaded = GameSession.FromSave(1, saves.Load(1), database);
            Assert.AreEqual("Pace", loaded.ProfileName);
            Assert.AreEqual(12, loaded.Skills.GetLevel("mining"));
            Assert.AreEqual(40, loaded.Inventory.Count("coal"));
            Assert.AreEqual(mineCoal, loaded.Runner.Current);
            Assert.AreEqual(1.25, loaded.Runner.Elapsed, 1e-6);
        }

        [Test]
        public void SlotsAreIndependent()
        {
            saves.Save(0, GameSession.CreateNew(0, "A", T0).ToSaveData(T0));
            saves.Save(2, GameSession.CreateNew(2, "C", T0).ToSaveData(T0));
            Assert.AreEqual("A", saves.Load(0).profileName);
            Assert.IsNull(saves.Load(1));
            Assert.AreEqual("C", saves.Load(2).profileName);
        }

        [Test]
        public void DeleteEmptiesTheSlot()
        {
            var data = GameSession.CreateNew(0, "A", T0).ToSaveData(T0);
            saves.Save(0, data);
            saves.Save(0, data); // second save creates a .bak
            saves.Delete(0);
            Assert.IsFalse(saves.HasSave(0));
            Assert.IsNull(saves.Load(0));
        }

        [Test]
        public void AnAutosaveHoldsWhatWasTrueWhenItWasAskedFor()
        {
            var data = new SaveData { profileName = "Robin", gold = 7 };
            var writing = saves.SaveInBackground(0, data);
            data.gold = 8; // the game goes on while the disk is busy
            Assert.AreEqual(7, saves.Load(0).gold, "looking at the slot waits for the save to be there");
            Assert.IsTrue(writing.IsCompletedSuccessfully);
        }

        [Test]
        public void ASaveAfterAnAutosaveIsTheOneThatStays()
        {
            for (int i = 1; i <= 20; i++)
            {
                saves.SaveInBackground(0, new SaveData { profileName = "Robin", gold = i });
                saves.Save(0, new SaveData { profileName = "Robin", gold = 100 + i });
                Assert.AreEqual(100 + i, saves.Load(0).gold);
            }
        }

        [Test]
        public void AnAutosaveThatFailsSaysSoAndTheNextSaveWorks()
        {
            File.WriteAllText(directory, "in the way"); // the folder cannot be made
            var writing = saves.SaveInBackground(0, new SaveData { profileName = "Robin" });
            Assert.IsFalse(saves.HasSave(0));
            Assert.IsTrue(writing.IsFaulted);
            File.Delete(directory);
            saves.Save(0, new SaveData { profileName = "Robin", gold = 3 });
            Assert.AreEqual(3, saves.Load(0).gold);
        }

        [Test]
        public void APickThatCannotBeWrittenLosesNeitherSaveAndIsAskedAboutAgain()
        {
            var other = new SaveSystem(Path.Combine(directory, "another PC"));
            saves.Save(0, new SaveData { profileName = "Robin", profileId = "robin", gold = 1 });
            Directory.CreateDirectory(Path.GetDirectoryName(other.PathFor(0))!);
            File.Copy(saves.PathFor(0), other.PathFor(0));
            var there = other.Load(0);
            there.gold = 5000;
            other.Save(0, there);
            var here = saves.Load(0);
            File.Copy(other.PathFor(0), saves.PathFor(0), true); // it turns up under the running game, which keeps it for the player
            File.SetLastWriteTimeUtc(saves.PathFor(0), T0.AddDays(1));
            here.gold = 20;
            saves.Save(0, here);

            using (new FileStream(saves.PathFor(0), FileMode.Open, FileAccess.Read, FileShare.Read)) // another program holds on to it
                Assert.Catch(() => saves.Settle(0, true));
            foreach (var look in new[] { saves, new SaveSystem(directory) }) // at once, and after the next start
            {
                var clash = look.FindClash(0);
                Assert.IsNotNull(clash, "the player is asked again");
                Assert.AreEqual((20L, 5000L), (clash.InSlot.gold, clash.Other.gold));
            }
            saves.Settle(0, true);
            Assert.AreEqual(5000, saves.Load(0).gold);
            Assert.IsNull(saves.FindClash(0));
        }

        /// <summary>The power goes out between the two steps that put a save in its place: the old save is the backup already, the slot is empty.</summary>
        [Test]
        public void ASaveCutShortBetweenItsTwoStepsIsFinishedAtTheNextStart()
        {
            var data = new SaveData { profileName = "Robin" };
            void SaveWith(long gold) { data.gold = gold; saves.Save(0, data); }
            SaveWith(100);
            SaveWith(200);
            byte[] copy = File.ReadAllBytes(saves.CopyPathFor(0));
            SaveWith(300);
            File.Move(saves.PathFor(0), saves.PathFor(0) + ".tmp");
            File.WriteAllBytes(saves.CopyPathFor(0), copy); // it is written after the slot, so it is still the one before

            var next = new SaveSystem(directory);
            Assert.IsNull(next.FindClash(0), "nobody deleted this profile");
            Assert.AreEqual(300, next.Load(0).gold);
            Assert.IsEmpty(Directory.GetFiles(directory, "*.tmp", SearchOption.AllDirectories));
        }

        /// <summary>The game ended before the first of the two steps, and then the profile was deleted on another PC.</summary>
        [Test]
        public void ASaveThatNeverTookItsPlaceDoesNotBringBackADeletedProfile()
        {
            var data = new SaveData { profileName = "Robin", gold = 100 };
            saves.Save(0, data);
            data.gold = 200;
            saves.Save(0, data);
            File.Move(saves.PathFor(0), saves.PathFor(0) + ".tmp"); // as good as the save after it
            var clash = new SaveSystem(directory).FindClash(0);
            Assert.IsNotNull(clash, "the player is asked");
            Assert.AreEqual((true, 200L), (clash.DeletedElsewhere, clash.Other.gold));
        }

        [Test]
        public void AProfileDeletedOnAnotherPcOnlyGoesHereOnceItIsSetAside()
        {
            saves.Save(0, new SaveData { profileName = "Robin", gold = 200 });
            File.Delete(saves.PathFor(0)); // Steam carries the deletion over
            using (new FileStream(saves.NotPickedPathFor(0) + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None)) // nothing can be written there now
                Assert.Catch(() => saves.Settle(0, false));
            var clash = new SaveSystem(directory).FindClash(0);
            Assert.IsNotNull(clash, "the player is asked again");
            Assert.AreEqual((true, 200L), (clash.DeletedElsewhere, clash.Other.gold));

            saves.Settle(0, false);
            Assert.IsFalse(saves.HasSave(0));
            Assert.IsNull(saves.FindClash(0));
            File.Copy(saves.NotPickedPathFor(0), saves.PathFor(0)); // in case they regret it: put back by hand, it is there again
            var back = new SaveSystem(directory);
            Assert.IsNull(back.FindClash(0));
            Assert.AreEqual(200, back.Load(0).gold);
        }

        /// <summary>One save turned up while this PC was playing, and Steam brought another one afterwards.</summary>
        [Test]
        public void AThirdSaveIsAskedAboutTooAlsoWhenThisPcWroteItOnlyOnce()
        {
            saves.Save(0, new SaveData { profileName = "Robin", profileId = "robin", gold = 1 });
            var here = saves.Load(0);
            SaveSystem Elsewhere(string name, long gold)
            {
                var pc = new SaveSystem(Path.Combine(directory, name));
                Directory.CreateDirectory(Path.GetDirectoryName(pc.PathFor(0))!);
                File.Copy(saves.PathFor(0), pc.PathFor(0));
                var there = pc.Load(0);
                there.gold = gold;
                pc.Save(0, there);
                return pc;
            }
            SaveSystem second = Elsewhere("second PC", 2), third = Elsewhere("third PC", 3);
            File.Copy(second.PathFor(0), saves.PathFor(0), true);
            File.SetLastWriteTimeUtc(saves.PathFor(0), T0.AddDays(1));
            here.gold = 12;
            saves.Save(0, here);
            File.Copy(third.PathFor(0), saves.PathFor(0), true);

            var next = new SaveSystem(directory);
            var asked = new List<long>();
            while (asked.Count < 4 && next.FindClash(0) is { } clash)
            {
                Assert.AreEqual(3, clash.InSlot.gold);
                asked.Add(clash.Other.gold);
                next.Settle(0, false);
            }
            CollectionAssert.AreEqual(new[] { 2L, 12L }, asked, "each of the others once");
            Assert.AreEqual(3, next.Load(0).gold);
        }

        [Test]
        public void OneLookAtASlotSaysTheSameAsAskingOneByOne()
        {
            Assert.IsTrue(saves.Look(0) is (false, null, null));
            saves.Save(0, new SaveData { profileName = "Robin", gold = 5 });
            var (newer, clash, data) = saves.Look(0);
            Assert.IsFalse(newer);
            Assert.IsNull(clash);
            Assert.AreEqual(5, data.gold);
            File.WriteAllText(saves.PathFor(0), "{ \"version\": 9999, \"profileName\": \"Robin\" }");
            Assert.IsTrue(saves.Look(0).needsNewerGame);
            Assert.IsTrue(saves.NeedsNewerGame(0));
        }

        [Test]
        public void CorruptSaveFallsBackToBackup()
        {
            saves.Save(0, GameSession.CreateNew(0, "Old", T0).ToSaveData(T0));
            saves.Save(0, GameSession.CreateNew(0, "New", T0).ToSaveData(T0));
            File.WriteAllText(saves.PathFor(0), "{ not json");
            File.Delete(saves.CopyPathFor(0)); // with the copy there, not even the last save is lost: see CloudSaveTests
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                new System.Text.RegularExpressions.Regex("Could not read save file"));
            Assert.AreEqual("Old", saves.Load(0).profileName);
        }

        [Test]
        public void ThreeSlotsExist()
        {
            Assert.AreEqual(3, SaveSystem.SlotCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => saves.PathFor(3));
        }

        // Offline progress ----------------------------------------------------------------------

        private GameSession MiningStone()
        {
            var session = GameSession.CreateNew(0, "P", T0).WithoutPetLuck();
            session.Runner.TryStart(mineStone);
            return session;
        }

        private static OfflineReport ApplyAway(GameSession s, TimeSpan away) =>
            OfflineProgress.Apply(s.Runner, s.Skills, s.Inventory, T0, T0 + away);

        [Test]
        public void OfflineTimeCompletesTheRunningAction()
        {
            var s = MiningStone();
            var report = ApplyAway(s, TimeSpan.FromMinutes(30));
            Assert.AreEqual(600, report.Completions); // 1800s / 3s
            Assert.AreEqual(600, s.Inventory.Count("stone"));
            Assert.AreEqual(3000, report.XpGained);
            Assert.IsFalse(report.WasCapped);
        }

        [Test]
        public void OfflineTimeIsCappedAt48Hours()
        {
            var s = MiningStone();
            var report = ApplyAway(s, TimeSpan.FromHours(200));
            Assert.IsTrue(report.WasCapped);
            Assert.AreEqual(TimeSpan.FromHours(48), report.TimeApplied);
            Assert.AreEqual(TimeSpan.FromHours(200), report.TimeAway);
            Assert.AreEqual(48 * 3600 / 3, report.Completions);
        }

        [Test]
        public void ClockSetBackwardsGivesNothing()
        {
            var s = MiningStone();
            var report = ApplyAway(s, TimeSpan.FromHours(-5));
            Assert.AreEqual(0, report.Completions);
            Assert.AreEqual(0, s.Inventory.Count("stone"));
        }

        [Test]
        public void NothingRunningGivesNothingAndNoActiveTime()
        {
            var s = GameSession.CreateNew(0, "P", T0).WithoutPetLuck();
            var report = ApplyAway(s, TimeSpan.FromHours(5));
            Assert.IsNull(report.Action);
            Assert.AreEqual(0, report.Completions);
            Assert.AreEqual(OfflineStopReason.NothingRunning, report.StopReason);
            Assert.AreEqual(TimeSpan.Zero, report.TimeActive);
        }

        [Test]
        public void OfflineReportsLevelUps()
        {
            var s = MiningStone();
            var report = ApplyAway(s, TimeSpan.FromHours(10));
            Assert.AreEqual(1, report.LevelBefore);
            Assert.Greater(report.LevelAfter, 1);
        }

        // Return summary ------------------------------------------------------------------------

        [Test]
        public void ActionStillRunningWasActiveTheWholeTime()
        {
            var s = MiningStone();
            var report = ApplyAway(s, TimeSpan.FromHours(6));
            Assert.AreEqual(OfflineStopReason.StillRunning, report.StopReason);
            Assert.AreEqual(TimeSpan.FromHours(6), report.TimeActive);
            Assert.AreEqual(1, report.Produced.Count);
            Assert.AreEqual(stone, report.Produced[0].item);
            Assert.AreEqual(6 * 3600 / 3, report.Produced[0].quantity);
            Assert.IsEmpty(report.Used);
        }

        [Test]
        public void RunningOutOfMaterialsSaysHowLongItRanAndWhatRanOut()
        {
            // Crush 2 stone into 1 coal every 3s; 280 stone lasts 140 crafts = 7 minutes.
            var crush = ScriptableObject.CreateInstance<SkillAction>();
            try
            {
                crush.EditorInit("mining.crush", "Crush Stone", mining, 1, 3f, 2, coal);
                crush.EditorSetRecipe(new[] { new RecipeIngredient(stone, 2) });
                var s = GameSession.CreateNew(0, "P", T0).WithoutPetLuck();
                s.Inventory.Add("stone", 280);
                Assert.IsTrue(s.Runner.TryStart(crush));

                var report = ApplyAway(s, TimeSpan.FromHours(6));
                Assert.AreEqual(TimeSpan.FromHours(6), report.TimeAway);
                Assert.AreEqual(OfflineStopReason.OutOfMaterials, report.StopReason);
                Assert.AreEqual(stone, report.MissingItem);
                Assert.AreEqual(140, report.Completions);
                Assert.AreEqual(TimeSpan.FromMinutes(7), report.TimeActive);
                Assert.AreEqual(coal, report.Produced[0].item);
                Assert.AreEqual(140, report.Produced[0].quantity);
                Assert.AreEqual(stone, report.Used[0].item);
                Assert.AreEqual(280, report.Used[0].quantity);
            }
            finally { Object.DestroyImmediate(crush); }
        }

    }
}
