using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Save;

namespace Pachari.Tests
{
    /// <summary>The maker of the game got another name, and with it the saves another folder.</summary>
    public class OldHomeTests
    {
        private string root, from, to;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "pachari-old-home-" + Guid.NewGuid().ToString("N"));
            from = Path.Combine(root, "DefaultCompany", "Gäme ł", "saves");
            to = Path.Combine(root, "Pachari Games", "Gäme ł", "saves");
            Directory.CreateDirectory(Path.Combine(from, "thispc"));
            File.WriteAllText(Path.Combine(from, "slot1.json"), "one");
            File.WriteAllText(Path.Combine(from, "slot1.json.bak"), "one before");
            File.WriteAllText(Path.Combine(from, "slot3.json"), new string('3', 300000));
            File.WriteAllText(Path.Combine(from, "thispc", "pc.txt"), "abc");
            File.WriteAllText(Path.Combine(from, "thispc", "slot1.copy"), "one");
            File.SetLastWriteTimeUtc(Path.Combine(from, "slot1.json"), new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(root, true);
        }

        private static string[] Look(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(f => $"{Path.GetRelativePath(folder, f)} {File.GetLastWriteTimeUtc(f).Ticks} {File.ReadAllText(f)}").OrderBy(l => l, StringComparer.Ordinal).ToArray();

        [Test]
        public void EverythingIsCopiedAndTheOldFolderStaysAsItWas()
        {
            var before = Look(from);
            Assert.IsTrue(OldHome.BringSaves(from, to));
            CollectionAssert.AreEqual(before, Look(to));
            CollectionAssert.AreEqual(before, Look(from));
            CollectionAssert.AreEqual(new[] { to }, Directory.GetFileSystemEntries(Path.GetDirectoryName(to)), "something was left beside the saves");
            Assert.IsFalse(OldHome.BringSaves(from, to), "copied a second time");
        }

        [Test]
        public void ACopyThatWasCutOffIsMadeAgain()
        {
            Directory.CreateDirectory(to + ".moving");
            File.WriteAllText(Path.Combine(to + ".moving", "slot1.json"), "on");
            File.WriteAllText(Path.Combine(to + ".moving", "slot2.json"), "from nowhere");
            Directory.CreateDirectory(Path.Combine(to, "thispc")); // empty folders are not saves
            Assert.IsTrue(OldHome.BringSaves(from, to));
            CollectionAssert.AreEqual(Look(from), Look(to));
        }

        [Test]
        public void SavesInTheNewPlaceWin()
        {
            Directory.CreateDirectory(to);
            File.WriteAllText(Path.Combine(to, "slot2.json"), "new");
            var before = Look(to);
            Assert.IsFalse(OldHome.BringSaves(from, to));
            CollectionAssert.AreEqual(before, Look(to));
        }

        [Test]
        public void ReadOnlyOldSavesAreCopiedAndCanBeWrittenAfterwards()
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.ReadOnly);
            Assert.IsTrue(OldHome.BringSaves(from, to));
            CollectionAssert.AreEqual(Look(from), Look(to));
            File.WriteAllText(Path.Combine(to, "slot1.json"), "played on");
            Assert.AreEqual("one", File.ReadAllText(Path.Combine(from, "slot1.json")));
        }

        [Test]
        public void AFileThatCannotBeReadStopsItAndNothingHalfIsShown()
        {
            using (new FileStream(Path.Combine(from, "thispc", "slot1.copy"), FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Catch<IOException>(() => OldHome.BringSaves(from, to));
            Assert.IsFalse(Directory.Exists(to));
            Assert.IsTrue(OldHome.BringSaves(from, to), "the next try works");
            CollectionAssert.AreEqual(Look(from), Look(to));
        }

        [Test]
        public void WithoutOldSavesNothingIsMade()
        {
            Assert.IsFalse(OldHome.BringSaves(Path.Combine(root, "nothing", "saves"), to));
            Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(to)));
        }

        [Test]
        public void TheOldFolderIsTheOneWithTheOldMakersName() =>
            Assert.AreEqual(from, OldHome.OldSavesFor(Path.GetDirectoryName(to).Replace('\\', '/')));

        [Test]
        public void SettingsAreReadAsUnityWritesThem()
        {
            Assert.AreEqual(("pachari.settings.quality", (object)3), OldHome.Decode("pachari.settings.quality_h123", 4, BitConverter.GetBytes(3), 4));
            Assert.AreEqual(("pachari.music.volume", (object)0.35f), OldHome.Decode("pachari.music.volume_h1", 4, BitConverter.GetBytes((double)0.35f), 8));
            Assert.AreEqual(("pachari.a_h.b", (object)"ö,x"), OldHome.Decode("pachari.a_h.b_h9", 3, System.Text.Encoding.UTF8.GetBytes("ö,x\0"), 5));
            Assert.IsNull(OldHome.Decode("unity.cloud_userid_h2665564582", 3, new byte[] { 65, 0 }, 2));
            Assert.IsNull(OldHome.Decode("Screenmanager Resolution Width_h182942802", 4, new byte[4], 4));
            Assert.IsNull(OldHome.Decode(OldHome.SettingsDoneKey + "_h5", 4, BitConverter.GetBytes(1), 4));
        }
    }
}
