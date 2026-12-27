using System.Collections.Generic;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>The wording and numbers that the screens show: the skill goal and where an XP boost comes from.</summary>
    public class ScreenTextTests
    {
        [Test]
        public void AGoalStillAheadStaysAndOnePassedMovesOnByTen()
        {
            Assert.AreEqual(30, ForecastGoal.Next(30, 12));
            Assert.AreEqual(20, ForecastGoal.Next(20, 20), "Exactly on the goal keeps showing it as reached");
            Assert.AreEqual(31, ForecastGoal.Next(11, 21), "Level 21 is past a goal of 11");
            Assert.AreEqual(99, ForecastGoal.Next(80, 95), "Never past the top level");
            Assert.AreEqual(12, ForecastGoal.Next(0, 2));
        }

        [Test]
        public void OpeningTheScreenMovesAMetGoalOn()
        {
            Assert.AreEqual(30, ForecastGoal.NextOnOpen(20, 20));
            Assert.AreEqual(30, ForecastGoal.NextOnOpen(11, 20));
            Assert.AreEqual(40, ForecastGoal.NextOnOpen(40, 20));
        }

        [Test]
        public void AMaxedSkillSaysMasteredAndNeverReached11()
        {
            Assert.AreEqual(99, ForecastGoal.Next(11, 99));
            StringAssert.StartsWith("Mastered", ForecastGoal.DoneText(99, 11, 0));
            Assert.AreEqual("Level 20 reached", ForecastGoal.DoneText(20, 20, 0));
            Assert.IsNull(ForecastGoal.DoneText(20, 30, 5000));
        }

        [Test]
        public void XpBoostNamesItsSources()
        {
            var sources = new List<(string, int)> { ("Gear", 3), ("Mastery", 6), ("Meal", 0) };
            Assert.AreEqual("Gear +3%, Mastery +6%", XpBonusText.Parts(sources));
            Assert.AreEqual("Base 19 XP. Boosted to 21 XP by: Gear +3%, Mastery +6%.", XpBonusText.Tooltip(19, 21, sources));
        }

        [Test]
        public void NoBoostMeansNoNote()
        {
            Assert.AreEqual("", XpBonusText.Tooltip(19, 19, new List<(string, int)> { ("Gear", 3) }));
            Assert.AreEqual("", XpBonusText.Tooltip(19, 19, null));
            Assert.AreEqual("", XpBonusText.Parts(null));
        }

        [Test]
        public void EveryBuildingCardTextIsTrueForItsLevel()
        {
            foreach (var building in Pachari.Game.TownCatalog.Buildings)
            {
                string ruin = Pachari.Game.TownCatalog.StateText(building, 0);
                StringAssert.StartsWith("Destroyed", ruin);
                if (building.WorksInRuins != null)
                {
                    StringAssert.Contains(building.WorksInRuins, ruin);
                    StringAssert.DoesNotContain("not usable", ruin);
                }
                else StringAssert.Contains("no bonus for you", ruin);
            }
            Assert.IsNotNull(Pachari.Game.TownCatalog.Find("library").WorksInRuins, "Research works from the ruined Library");
            for (int level = 0; level <= Pachari.Game.TownCatalog.MaxLevel; level++)
                StringAssert.DoesNotContain(Pachari.Game.TownCatalog.LevelName(level).ToLowerInvariant(), Pachari.Game.TownCatalog.LevelDescription(level).ToLowerInvariant(), "the name stands before it already");
            StringAssert.Contains("Standing again", Pachari.Game.TownCatalog.StateText(Pachari.Game.TownCatalog.Find("inn"), 1));
        }

        [Test]
        public void GearDifferenceListsOnlyWhatChanges()
        {
            var worn = new GearStats(5, 2, 3, 0, 0);
            Assert.AreEqual("+4 power, -1 defense, +2% XP", EquipmentCompare.Difference(worn, new GearStats(9, 1, 5, 0, 0)));
            Assert.AreEqual("No change", EquipmentCompare.Difference(worn, worn));
            Assert.AreEqual("+7% speed", EquipmentCompare.Difference(default, new GearStats(0, 0, 0, 7, 0)));
            Assert.IsTrue(EquipmentCompare.IsUpgrade(worn, new GearStats(6, 2, 3, 0, 0)));
            Assert.IsFalse(EquipmentCompare.IsUpgrade(worn, new GearStats(9, 1, 5, 0, 0)));
            Assert.IsFalse(EquipmentCompare.IsUpgrade(worn, worn));
        }

        [Test]
        public void EmptyPickerSaysWhatIsMissingAndWhereToGetIt()
        {
            StringAssert.Contains("Shop", EquipmentCompare.EmptyText("Ring", false, null));
            StringAssert.Contains("under Health potions", EquipmentCompare.EmptyText("Potion", true, null));
        }
    }
}
