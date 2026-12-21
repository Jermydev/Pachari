using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>What counts as a rare moment, and that a find shown by the chest window is not told a second time.</summary>
    public class RareMomentTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static GameSession Player()
        {
            var session = GameSession.CreateNew(0, "Finder", DateTime.UtcNow, Database());
            foreach (var skill in Database().Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            return session;
        }

        [Test]
        public void GeodesLogsAndTrophiesAreMomentsAndOrdinaryItemsAreNot()
        {
            foreach (var find in GearFinds.WorkFinds) Assert.AreEqual("Lucky find", RareMomentWords.AboveWorkFind(Database().FindItem(find.Id)), find.Id);
            var trophies = Database().AllItems.Where(i => i != null && i.Rarity == "Trophy").ToList();
            Assert.Greater(trophies.Count, 0);
            Assert.IsTrue(trophies.All(i => RareMomentWords.AboveWorkFind(i) == "A trophy catch"));
            foreach (var action in Database().Get("woodcutting").Actions) Assert.IsNull(RareMomentWords.AboveWorkFind(action.Item), action.Id);
            Assert.IsNull(RareMomentWords.AboveWorkFind(null));
        }

        [Test]
        public void OnlyTheRunningWorkTurnsThemUp()
        {
            var session = Player();
            Assert.IsFalse(RareMomentWords.IsFromWork(session.Runner, "small_hollow_log"), "Nothing is running");
            Assert.IsTrue(session.Runner.TryStart(Database().Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            Assert.IsTrue(RareMomentWords.IsFromWork(session.Runner, "small_hollow_log"));
            Assert.IsFalse(RareMomentWords.IsFromWork(session.Runner, "dusty_geode"), "A geode in the bank came from somewhere else");
        }

        [TestCase(true, false, true, ClearTelling.Moment)]
        [TestCase(true, true, true, ClearTelling.Card)]
        [TestCase(false, true, true, ClearTelling.Card)]
        [TestCase(false, false, true, ClearTelling.Quiet)]
        [TestCase(false, false, false, ClearTelling.Quiet)]
        [TestCase(true, false, false, ClearTelling.Note)]
        [TestCase(false, true, false, ClearTelling.Note)]
        public void OnlyTheFirstAndTheLastRunAreShownLargeAndNeverOverAnotherPage(bool first, bool last, bool here, ClearTelling told) =>
            Assert.AreEqual(told, RareMomentWords.TellClear(first, last, here));

        [TestCase(true, false, true)]
        [TestCase(false, true, true)]
        [TestCase(false, false, false)]
        public void AStoryPageOrAGoldenEnemyIsLargeOnlyAtTheFightsOrTheFirstTime(bool first, bool here, bool large) =>
            Assert.AreEqual(large, RareMomentWords.IsLarge(first, here));

        [Test]
        public void EveryDungeonHasABossWithAPictureForItsBanner()
        {
            foreach (var dungeon in Database().Dungeons)
            {
                Assert.IsNotNull(RareMomentWords.LastBoss(dungeon)?.Icon, dungeon.Id);
                StringAssert.EndsWith("in your bank", RareMomentWords.ChestLine(dungeon.Chest, false));
                StringAssert.Contains("free a bank slot", RareMomentWords.ChestLine(dungeon.Chest, true));
            }
            Assert.IsNull(RareMomentWords.LastBoss(null));
            Assert.IsNull(RareMomentWords.ChestLine(null, false));
        }

        [Test]
        public void AFindShownByTheChestWindowIsNotToldAgainButALegendaryOneIs()
        {
            var session = Player();
            var rare = Database().AllItems.First(i => i != null && i.GearRarity == GearRarity.Rare);
            var legendary = Database().AllItems.First(i => i != null && i.GearRarity == GearRarity.Legendary);
            session.GiveFoundGear(rare);
            session.GiveFoundGear(rare);
            session.GiveFoundGear(legendary);
            session.FindWasShown(rare);
            session.FindWasShown(legendary);
            session.FindWasShown(null);
            CollectionAssert.AreEquivalent(new[] { rare.Id, legendary.Id }, session.UnseenFinds, "The other rare one was found elsewhere");
        }
    }
}
