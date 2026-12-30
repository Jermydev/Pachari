using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Some upgrades of the shop open a little earlier than the level they are made for (<see cref="UpgradeLevels"/>), and nothing else about them changes.</summary>
    public class UpgradeLevelsTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        [Test]
        public void NothingOpensLaterAndNothingMuchEarlier()
        {
            foreach (string id in UpgradeLevels.All.Keys) Assert.IsNotNull(ToolUpgrades.Find(database, id), id);
            foreach (var upgrade in ToolUpgrades.All(database))
            {
                int earlier = upgrade.MadeFor - upgrade.RequiredLevel;
                if (UpgradeLevels.All.ContainsKey(upgrade.Id)) Assert.That(earlier, Is.InRange(1, UpgradeLevels.MostEarlier), upgrade.Id);
                else Assert.AreEqual(0, earlier, upgrade.Id);
                if (upgrade.PreviousId != null) Assert.Greater(upgrade.RequiredLevel, ToolUpgrades.Find(database, upgrade.PreviousId).RequiredLevel, upgrade.Id);
            }
        }

        /// <summary>Two upgrades on one level leave another level without anything.</summary>
        [Test]
        public void EachOfThemHasALevelForItself()
        {
            foreach (var skill in database.Skills)
            {
                var upgrades = ToolUpgrades.ForSkill(database, skill.Id);
                foreach (var moved in upgrades.Where(u => UpgradeLevels.All.ContainsKey(u.Id)))
                {
                    CollectionAssert.IsEmpty(upgrades.Where(u => u != moved && u.RequiredLevel == moved.RequiredLevel).Select(u => u.Id), moved.Id);
                    CollectionAssert.IsEmpty(skill.Actions.Where(a => a != null && a.RequiredLevel == moved.RequiredLevel).Select(a => a.Id), $"{moved.Id} at {moved.RequiredLevel}");
                }
            }
        }

        [Test]
        public void ThePricesStayAndSoDoesWhatTheyDo()
        {
            // Every price of December 28, 2026, added up skill by skill: a price goes by the level an upgrade is made for.
            var sums = ToolUpgrades.All(database).GroupBy(u => u.SkillId).ToDictionary(g => g.Key, g => g.Sum(u => u.GoldCost));
            foreach (var (skill, sum) in Prices) Assert.AreEqual(sum, sums[skill], skill);
            Assert.AreEqual(Prices.Count, sums.Count);
        }

        private static readonly Dictionary<string, long> Prices = new()
        {
            ["woodcutting"] = 62_445_100, ["mining"] = 67_923_500, ["fishing"] = 26_652_500, ["herbalism"] = 49_429_500,
            ["farming"] = 28_376_000, ["hunting"] = 75_317_500, ["smithing"] = 42_495_500, ["woodworking"] = 51_613_600,
            ["cooking"] = 35_313_500, ["alchemy"] = 30_999_500, ["leatherworking"] = 38_421_500, ["weaving"] = 44_530_500, ["runecarving"] = 51_613_100,
            ["melee"] = 92_509_000, ["ranged"] = 92_509_000, ["magic"] = 92_509_000, ["defence"] = 78_383_000,
            ["all"] = 174_360_000,
        };
    }
}
