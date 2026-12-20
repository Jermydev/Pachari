using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pachari.Tests
{
    /// <summary>
    /// Saves on two PCs with Steam Cloud between them. Here each PC is a folder, and the cloud copies the slot file
    /// (only that) from one to the other, as the Steamworks settings in docs/steam_setup.md do.
    /// </summary>
    public class CloudSaveTests
    {
        private static readonly DateTime T0 = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        private string root;
        private SaveSystem desk, laptop;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "pachari-cloud-" + Guid.NewGuid().ToString("N"));
            (desk, laptop) = (new SaveSystem(Path.Combine(root, "desk")), new SaveSystem(Path.Combine(root, "laptop")));
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(root)) Directory.Delete(root, true); }

        private static void Cloud(SaveSystem from, SaveSystem to, int slot = 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to.PathFor(slot))!);
            File.Copy(from.PathFor(slot), to.PathFor(slot), true);
        }

        // Opens the slot, earns gold, and saves a few times as the game does.
        private static void Play(SaveSystem pc, long gold, int hour)
        {
            Assert.IsNull(pc.FindClash(0), "nothing to ask before playing");
            var session = GameSession.FromSave(0, pc.Load(0), null);
            for (int i = 0; i < 3; i++)
            {
                session.AddTestGold(gold);
                pc.Save(0, session.ToSaveData(T0.AddHours(hour).AddMinutes(i)));
            }
        }

        private void NewProfileOnBoth()
        {
            desk.Save(0, GameSession.CreateNew(0, "Pace", T0).ToSaveData(T0));
            Play(desk, 10, 1);
            Cloud(desk, laptop);
        }

        [Test]
        public void TakingTurnsNeverAsks()
        {
            NewProfileOnBoth();
            for (int turn = 0; turn < 4; turn++)
            {
                Play(laptop, 100, 2 + turn * 2);
                Cloud(laptop, desk);
                Play(desk, 10, 3 + turn * 2);
                Cloud(desk, laptop);
            }
            Assert.AreEqual(desk.Load(0).gold, laptop.Load(0).gold);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TwoSavesThatWentSeparateWaysAreBothShownAndThePickSticksEverywhere(bool keepDesk)
        {
            NewProfileOnBoth();
            Play(desk, 1, 2);       // played offline on the desk PC
            Play(laptop, 1000, 3);  // and later on the laptop, which reached the cloud
            long deskGold = desk.Load(0).gold, laptopGold = laptop.Load(0).gold;
            Cloud(laptop, desk);

            var clash = desk.FindClash(0);
            Assert.IsNotNull(clash, "the newer laptop save must not silently replace the desk's");
            Assert.AreEqual((laptopGold, deskGold), (clash.InSlot.gold, clash.Other.gold));
            Assert.IsTrue(desk.IsFromHere(clash.Other));
            Assert.IsFalse(desk.IsFromHere(clash.InSlot));

            desk.Settle(0, keepDesk);
            long kept = keepDesk ? deskGold : laptopGold;
            Assert.IsNull(desk.FindClash(0));
            Assert.AreEqual(kept, desk.Load(0).gold);
            Assert.IsTrue(File.Exists(desk.NotPickedPathFor(0)), "the other one is set aside");
            Play(desk, 5, 4);
            Cloud(desk, laptop);
            Assert.IsNull(laptop.FindClash(0), "the laptop is not asked the same thing again");
            Assert.AreEqual(kept + 15, laptop.Load(0).gold);
        }

        [Test]
        public void AnOlderSaveComingBackIsAskedAboutToo()
        {
            NewProfileOnBoth();
            Play(desk, 10, 2);
            long newest = desk.Load(0).gold;
            Cloud(laptop, desk); // the cloud still had yesterday's
            Assert.AreEqual(newest, desk.FindClash(0).Other.gold);
            desk.Settle(0, true);
            Assert.AreEqual(newest, desk.Load(0).gold);
        }

        [Test]
        public void ASaveThatArrivesDuringPlayIsKeptForThePlayer()
        {
            NewProfileOnBoth();
            Play(laptop, 1000, 2);
            var session = GameSession.FromSave(0, desk.Load(0), null);
            Cloud(laptop, desk); // the Deck wakes up and Steam brings another PC's save under the running game
            File.SetLastWriteTimeUtc(desk.PathFor(0), T0.AddDays(1));
            session.AddTestGold(1);
            desk.Save(0, session.ToSaveData(T0.AddHours(3)));
            desk.Save(0, session.ToSaveData(T0.AddHours(4)));
            var clash = desk.FindClash(0);
            Assert.AreEqual((session.Gold, laptop.Load(0).gold), (clash.InSlot.gold, clash.Other.gold));
            desk.Settle(0, true);
            Assert.AreEqual(laptop.Load(0).gold, desk.Load(0).gold);
            Assert.IsNull(desk.FindClash(0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AProfileDeletedOnAnotherPcIsNotLostHereWithoutAsking(bool keep)
        {
            NewProfileOnBoth();
            Play(laptop, 1, 2);
            File.Delete(laptop.PathFor(0)); // Steam carries the deletion over
            var clash = laptop.FindClash(0);
            Assert.IsTrue(clash.DeletedElsewhere);
            laptop.Settle(0, keep);
            Assert.AreEqual(keep, laptop.HasSave(0));
            Assert.IsNull(laptop.FindClash(0));
        }

        [Test]
        public void DeletingHereLeavesNothingToAskAbout()
        {
            NewProfileOnBoth();
            desk.Delete(0);
            Assert.IsNull(desk.FindClash(0));
            Assert.IsNull(desk.Load(0));
            desk.Save(0, GameSession.CreateNew(0, "Next", T0).ToSaveData(T0));
            Assert.IsNull(desk.FindClash(0));
            // The other PC still has the old profile and now gets a different one in the same slot.
            Cloud(desk, laptop);
            Play(desk, 1, 1);
            Assert.IsNull(laptop.FindClash(0), "the laptop never played it, so it has nothing to lose");
        }

        [Test]
        public void AnotherProfileInTheSameSlotIsAskedAbout([Values] bool keepOwn)
        {
            NewProfileOnBoth();
            Play(laptop, 1, 2);
            desk.Delete(0);
            desk.Save(0, GameSession.CreateNew(0, "Next", T0).ToSaveData(T0.AddHours(5)));
            Cloud(desk, laptop);
            var clash = laptop.FindClash(0);
            Assert.AreEqual(("Next", "Pace"), (clash.InSlot.profileName, clash.Other.profileName));
            laptop.Settle(0, keepOwn);
            Assert.IsNull(laptop.FindClash(0), "asked once, not again and again");
            Assert.AreEqual(keepOwn ? "Pace" : "Next", laptop.Load(0).profileName);
            Assert.IsTrue(File.Exists(laptop.NotPickedPathFor(0)), "the other one is set aside");
        }

        [Test]
        public void SavesFromBeforeTheCounterLoadWithoutQuestions()
        {
            var old = GameSession.CreateNew(0, "Old", T0).ToSaveData(T0);
            Directory.CreateDirectory(Path.GetDirectoryName(desk.PathFor(0))!);
            File.WriteAllText(desk.PathFor(0), JsonUtility.ToJson(old));
            Assert.AreEqual(0, desk.Load(0).writtenBy.Count);
            Play(desk, 1, 1);
            Assert.IsNull(desk.FindClash(0));
            Assert.AreEqual(3, desk.Load(0).writtenBy.Single().count);
        }

        [Test]
        public void ADamagedSaveComesBackWholeFromThisPcsCopy()
        {
            NewProfileOnBoth();
            long gold = desk.Load(0).gold;
            File.WriteAllText(desk.PathFor(0), ""); // what a power cut can leave behind
            Assert.IsNull(desk.FindClash(0));
            Assert.AreEqual(gold, desk.Load(0).gold);
            File.WriteAllText(desk.PathFor(0), "{ \"version\": 11, \"prof");
            LogAssert.Expect(LogType.Warning, new Regex("Could not read save file"));
            Assert.AreEqual(gold, desk.Load(0).gold);
        }

        [Test]
        public void OnlyTheSlotFilesMatchTheCloudRuleAndNoHalfFilesStay()
        {
            NewProfileOnBoth();
            Play(desk, 1, 2);
            string folder = Path.GetDirectoryName(desk.PathFor(0));
            CollectionAssert.AreEqual(new[] { "slot1.json" },
                Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".json")).Select(Path.GetFileName));
            Assert.IsEmpty(Directory.GetFiles(folder, "*.tmp", SearchOption.AllDirectories));
        }

        [Test]
        public void AFileInUseForAMomentDoesNotLoseTheSave()
        {
            NewProfileOnBoth();
            var session = GameSession.FromSave(0, desk.Load(0), null);
            session.AddTestGold(7);
            var reader = new FileStream(desk.PathFor(0), FileMode.Open, FileAccess.Read, FileShare.Read);
            var letGo = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(30); reader.Dispose(); });
            desk.Save(0, session.ToSaveData(T0.AddHours(2)));
            letGo.Wait();
            Assert.AreEqual(session.Gold, desk.Load(0).gold);
        }

        // Two versions of the game ---------------------------------------------------------------

        // What a newer game would write: a higher version and a part this game does not know.
        private static string Newer(SaveData data)
        {
            data.version = SaveData.CurrentVersion + 1;
            return JsonUtility.ToJson(data, true).Replace("\"profileName\"", "\"moonBase\": 7,\n    \"profileName\"");
        }

        private static string[] Files(SaveSystem pc) => Directory.GetFiles(Path.GetDirectoryName(pc.PathFor(0))!, "*", SearchOption.AllDirectories)
            .OrderBy(f => f).Select(f => Path.GetFileName(f) + ": " + File.ReadAllText(f)).ToArray();

        [Test]
        public void ASaveFromANewerGameIsNotOpenedAndStaysAsItIs()
        {
            NewProfileOnBoth();
            Play(laptop, 1, 2);
            File.WriteAllText(laptop.PathFor(0), Newer(desk.Load(0)));
            var before = Files(laptop);
            Assert.IsTrue(laptop.NeedsNewerGame(0));
            Assert.IsTrue(laptop.HasSave(0));
            Assert.IsNull(laptop.Load(0), "not the older copy or backup either");
            Assert.IsNull(laptop.FindClash(0));
            laptop.Settle(0, true);
            laptop.Settle(0, false);
            CollectionAssert.AreEqual(before, Files(laptop));
            Assert.IsFalse(laptop.NeedsNewerGame(1), "the other slots are not touched by it");
        }

        [Test]
        public void ANewerSaveIsKnownEvenIfTheRestIsWrittenDifferently()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(desk.PathFor(0))!);
            File.WriteAllText(desk.PathFor(0), $"{{ \"version\": {SaveData.CurrentVersion + 5}, \"gold\": {{ \"coins\": [1, 2");
            Assert.IsTrue(desk.NeedsNewerGame(0));
            Assert.IsNull(desk.Load(0));
        }

        [Test]
        public void ANewerSaveThatArrivesWhilePlayingIsNotWrittenOver()
        {
            NewProfileOnBoth();
            var session = GameSession.FromSave(0, laptop.Load(0), null);
            Play(desk, 5, 2);
            string newer = Newer(desk.Load(0));
            File.WriteAllText(laptop.PathFor(0), newer);
            session.AddTestGold(1000);
            laptop.Save(0, session.ToSaveData(T0.AddHours(3)));
            laptop.Save(0, session.ToSaveData(T0.AddHours(4)));
            Assert.AreEqual(newer, File.ReadAllText(laptop.PathFor(0)));
            StringAssert.Contains($"\"gold\": {session.Gold}", File.ReadAllText(laptop.CopyPathFor(0)), "what was played here is kept for after the update");
            Assert.IsTrue(laptop.NeedsNewerGame(0));
        }

        [Test]
        public void ANewerSaveKeptOnThisPcIsNotLostToAnOlderOneFromTheCloud()
        {
            NewProfileOnBoth();
            File.WriteAllText(laptop.CopyPathFor(0), Newer(NextSave(laptop)));
            Play(desk, 5, 2);
            Cloud(desk, laptop);
            Assert.IsTrue(laptop.NeedsNewerGame(0));
            Assert.IsNull(laptop.FindClash(0), "no choice that would replace it");
        }

        private static SaveData NextSave(SaveSystem pc) // one save further than what is in the slot
        {
            Play(pc, 1, 3);
            return pc.Load(0);
        }

        [Test]
        public void SavesFromOlderGamesStillOpenAndGetTheNewVersion()
        {
            var old = GameSession.CreateNew(0, "Old", T0).ToSaveData(T0);
            old.version = 11;
            Directory.CreateDirectory(Path.GetDirectoryName(desk.PathFor(0))!);
            File.WriteAllText(desk.PathFor(0), JsonUtility.ToJson(old));
            Assert.IsFalse(desk.NeedsNewerGame(0));
            Play(desk, 1, 1);
            Assert.AreEqual(SaveData.CurrentVersion, desk.Load(0).version);
            Assert.Greater(SaveData.CurrentVersion, 11);
        }

        // A save that fails ------------------------------------------------------------------------

        [Test]
        public void AFailedSaveIsTriedAgainAfterLongerAndLongerPauses()
        {
            var clock = new SaveClock();
            clock.Tick(30f);
            Assert.IsTrue(clock.IsDue(30f));
            foreach (float pause in new[] { 5f, 15f, 60f, 60f })
            {
                clock.Failed(30f);
                Assert.IsTrue(clock.IsFailing);
                clock.Tick(pause - 0.1f);
                Assert.IsFalse(clock.IsDue(30f), $"waits {pause} s");
                clock.Failed(30f); // a trade asked for a save in between
                clock.Tick(0.2f);
                Assert.IsTrue(clock.IsDue(30f));
            }
            clock.Worked();
            Assert.IsFalse(clock.IsFailing);
            clock.Tick(29f);
            Assert.IsFalse(clock.IsDue(30f), "back to the normal pace");
        }
    }
}
