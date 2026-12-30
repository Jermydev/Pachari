using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Runecarving: runes level by level as the owner wrote them down, staffs and wands, and a climb of sixty days.</summary>
    public class RunecarvingTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static List<SkillAction> Recipes(Func<SkillAction, bool> which) => Database().Get("runecarving").Actions.Where(a => a != null && which(a)).ToList();

        [Test]
        public void AllRunesAreCarvedInTheOrderOfTheirElementsAndGrades()
        {
            var runes = Recipes(a => a.Item.IsRune);
            Assert.AreEqual(36, runes.Count);
            Assert.AreEqual("Runecarving", runes[0].Skill.DisplayName);
            for (int grade = 0; grade < 6; grade++)
                for (int e = 0; e < 6; e++)
                {
                    string id = $"rune_{RunecarvingGenerator.Elements[e].ToLowerInvariant()}_{grade + 1}";
                    var recipe = runes.Single(a => a.Item.Id == id);
                    Assert.AreEqual("runecarving." + id, recipe.Id);
                    Assert.AreEqual(RunecarvingGenerator.Levels[grade][e], recipe.RequiredLevel, id);
                    Assert.AreEqual(RunecarvingGenerator.Categories[e], recipe.Category, id);
                    Assert.AreEqual(RunecarvingGenerator.Bundle, recipe.Quantity, id);
                    Assert.AreEqual(2, recipe.Ingredients.Count, id);
                    StringAssert.StartsWith("Carve ", recipe.DisplayName);
                }
            // One element after the other, one or two levels apart, and then a rest of about ten levels.
            var levels = RunecarvingGenerator.Levels.SelectMany(l => l).ToList();
            Assert.AreEqual(1, levels[0]);
            for (int i = 1; i < levels.Count; i++) Assert.That(levels[i] - levels[i - 1], i % 6 == 0 ? Is.InRange(9, 10) : Is.InRange(1, 2), $"rune {i + 1}");
        }

        /// <summary>The goods for a rune can be had long before it opens, and none needs a fight.</summary>
        [Test]
        public void NobodyCarvesARuneTheyCannotCastYet()
        {
            foreach (var rune in Recipes(a => a.Item.IsRune))
                Assert.LessOrEqual(rune.Item.RequiredSkillLevel, rune.RequiredLevel, $"{rune.Item.Id}: Magic level, then Runecarving level");
        }

        [Test]
        public void TheGoodsForARuneCanBeHadBefore()
        {
            var db = Database();
            foreach (var recipe in Recipes(a => a.Item.IsRune))
                foreach (var need in recipe.Ingredients)
                    Assert.LessOrEqual(db.FindSourceAction(need.item.Id).RequiredLevel, recipe.RequiredLevel, $"{recipe.Id}: {need.item.Id}");
        }

        [Test]
        public void StaffsAndWandsMovedWithTheirIdsAndLevels()
        {
            var db = Database();
            var staffs = Recipes(a => a.Category == "Staves").Select(a => a.RequiredLevel).OrderBy(l => l);
            var wands = Recipes(a => a.Category == "Wands").Select(a => a.RequiredLevel).OrderBy(l => l);
            CollectionAssert.AreEqual(new[] { 1, 10, 21, 30, 40, 50, 60, 70, 80, 90, 95 }, staffs);
            CollectionAssert.AreEqual(new[] { 3, 14, 25, 34, 44, 55, 64, 74, 84, 93, 97 }, wands);
            Assert.IsTrue(Recipes(a => a.Category is "Staves" or "Wands").All(a => a.Id.StartsWith("woodworking.")), "old saves know them by these ids");
            Assert.IsFalse(db.Get("woodworking").Actions.Any(a => a?.Item != null && a.Item.EquipmentSkillId == "magic"), "Woodworking makes nothing for Mages");
            foreach (var recipe in db.Get("runecarving").Actions) Assert.AreEqual("runecarving", recipe.Skill.Id, recipe.Id);
            foreach (var recipe in db.Get("woodworking").Actions) Assert.AreEqual("woodworking", recipe.Skill.Id, recipe.Id);
        }

        /// <summary>As in every other set: gloves, shoes and coat are leather, cap and trousers cloth, the tool is forged, and each takes a stone the runes are made of.</summary>
        [Test]
        public void OthersMakeTheWorkGear()
        {
            var gear = Database().Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null && a.Item.GearSetId == SkillSet.IdOf("runecarving", false)).OrderBy(a => a.RequiredLevel);
            CollectionAssert.AreEqual(new[]
            {
                "33 leatherworking.glowstone_gloves goose_leather quartz", "36 weaving.glowstone_cap silk_cloth quartz", "39 leatherworking.glowstone_shoes fox_leather quartz",
                "42 weaving.glowstone_trousers frostlace_cloth obsidian", "45 smithing.glowstone_chisel obsidian_bar obsidian", "48 leatherworking.glowstone_coat owl_leather obsidian",
            }, gear.Select(a => $"{a.RequiredLevel} {a.Id} {string.Join(" ", a.Ingredients.Select(i => i.item.Id))}"));
            CollectionAssert.IsEmpty(Recipes(a => !a.Item.IsRune && a.Category is not ("Staves" or "Wands")), "runes, staffs and wands, and nothing else");
        }

        /// <summary>Somebody who only carves runes, or only makes staffs and wands, is not faster than the sixty days of a crafting skill.</summary>
        [TestCase("runes")]
        [TestCase("staffs and wands")]
        public void OneKindAloneIsNotFaster(string kind)
        {
            double days = BalanceTests.CraftingHours(Database(), "runecarving", false, b => b.Mastery = false, a => a.Item.IsRune == (kind == "runes"))[99] / 24;
            Assert.That(days, Is.InRange(57, 80), $"{kind}: {days:0.0} days");
        }

        /// <summary>The runes of one grade pay by their level alone, whether they take two logs or six buckets.</summary>
        [Test]
        public void TheGoodsOfARuneDoNotChangeItsXp()
        {
            foreach (var grade in Recipes(a => a.Item.IsRune).GroupBy(a => a.Item.Id[^1]))
            {
                var xp = grade.OrderBy(a => a.RequiredLevel).Select(a => (double)a.Xp).ToList();
                for (int i = 1; i < xp.Count; i++) Assert.That(xp[i] / xp[i - 1], Is.InRange(1, 1.3), $"grade {grade.Key}");
            }
        }

        // Levels that bring no recipe, no upgrade in the shop, no step of Mastery and no goal.
        private static int[] Empty(string skillId)
        {
            var db = Database();
            var levels = db.Get(skillId).Actions.Where(a => a != null && !a.IsSecret).Select(a => a.RequiredLevel)
                .Concat(ToolUpgrades.ForSkill(db, skillId).Select(u => u.RequiredLevel))
                .Concat(SkillMasteryCatalog.ForSkill(db, skillId).Select(m => m.RequiredLevel))
                .Concat(LevelGoalCatalog.LevelsOf(skillId));
            return Enumerable.Range(1, 99).Except(levels).ToArray();
        }

        [Test]
        public void TheLevelsWithNothingNewAreKnown()
        {
            CollectionAssert.AreEqual(new[] { 2, 6, 12, 13, 15, 17, 19, 22, 29, 31, 32, 33, 35, 36, 39, 42, 45, 46, 48, 49, 51, 52, 53, 62, 63, 65, 66, 68, 69, 73, 81, 83 }, Empty("runecarving"));
            CollectionAssert.AreEqual(new[] { 3, 7, 14, 21, 25, 28, 33, 44, 47, 55, 64, 65, 74, 80 }, Empty("woodworking"));
        }

        /// <summary>Seven crafting skills and seven days: no day of the week may always ask for the same one.</summary>
        [Test]
        public void EveryDayOfTheWeekGetsAnotherCraftEachWeek()
        {
            foreach (var craftOf in new Func<long, string>[] { day => CampGoalCalendar.For(day)[2].SkillId, BountyCalendar.CraftSkill })
                for (long today = 739_600; today < 739_607; today++)
                {
                    Assert.AreEqual(7, Enumerable.Range(0, 7).Select(week => craftOf(today + week * 7)).Distinct().Count());
                    Assert.AreEqual(7, Enumerable.Range(0, 7 * 7).Select(d => craftOf(today + d)).Distinct().Count());
                    Assert.AreNotEqual(craftOf(today), craftOf(today + 1));
                }
        }
    }
}
