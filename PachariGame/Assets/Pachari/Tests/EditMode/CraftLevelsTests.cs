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
    /// <summary>Smithing and Woodworking open their gear for fights level by level (<see cref="CraftLevels"/>), and nobody loses a recipe or a night of work by it.</summary>
    public class CraftLevelsTests
    {
        private static readonly Dictionary<string, string[]> ForFights = new()
        {
            ["smithing"] = new[] { "Armor", "Swords", "Greatswords", "Maces", "Shields", "Arrowheads", "Bolt Heads", "Rings", "Necklaces" },
            ["woodworking"] = new[] { "Bows", "Crossbows", "Arrows", "Bolts", "Spears" },
            ["runecarving"] = new[] { "Staves", "Wands" },
        };
        /// <summary>The levels at which the ten shields are worn, before and after the work on shields. The recipes suit both.</summary>
        private static readonly int[] WornBefore = { 5, 1, 27, 35, 42, 57, 65, 80, 90, 95 }, WornAfter = { 5, 16, 27, 35, 42, 57, 65, 78, 86, 93 };

        private SkillDatabase db;
        private bool jewelry, maces;

        [SetUp]
        public void SetUp()
        {
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            (jewelry, maces) = (NewJewelry.IsOn, NewMaces.IsOn);
        }

        [TearDown] public void TearDown() => (NewJewelry.IsOn, NewMaces.IsOn) = (jewelry, maces);

        private List<SkillAction> Gear(string skill) => db.Get(skill).Actions.Where(a => a != null && ForFights[skill].Contains(a.Category)).ToList();
        private static int[] Without(IEnumerable<int> levels) => Enumerable.Range(1, 99).Except(levels).ToArray();

        // ---- The table ----

        [Test]
        public void EveryRecipeOpensWhereTheTableSays()
        {
            NewJewelry.IsOn = NewMaces.IsOn = true;
            foreach (var (id, entry) in CraftLevels.All.Select(e => (e.Key, e.Value)))
            {
                var recipe = db.FindAction(id);
                Assert.IsNotNull(recipe, id);
                Assert.AreEqual(entry.Level, recipe.RequiredLevel, id);
            }
            foreach (string skill in ForFights.Keys)
                foreach (var recipe in Gear(skill)) Assert.IsTrue(CraftLevels.All.ContainsKey(recipe.Id), $"{recipe.Id} is not in the table");
        }

        [Test]
        public void AlmostEveryLevelBringsSomethingForFights()
        {
            (NewJewelry.IsOn, NewMaces.IsOn) = (true, true);
            CollectionAssert.IsEmpty(Without(Gear("smithing").Select(a => a.RequiredLevel)), "with the small gems and the maces no level is empty");
            NewMaces.IsOn = false;
            CollectionAssert.AreEqual(new[] { 15, 25, 54, 64, 76, 88 }, Without(Gear("smithing").Select(a => a.RequiredLevel)));
            NewJewelry.IsOn = false;
            CollectionAssert.AreEqual(new[] { 9, 13, 15, 25, 33, 34, 49, 51, 54, 64, 76, 88 }, Without(Gear("smithing").Select(a => a.RequiredLevel)));
            // Woodworking and Runecarving have other things on the levels between: RunecarvingTests.
        }

        [Test]
        public void AShieldOpensNearTheLevelItIsWornAtAndNeverWithArmor()
        {
            var shields = Gear("smithing").Where(a => a.Category == "Shields").OrderBy(a => a.RequiredLevel).ToList();
            CollectionAssert.AreEqual(new[] { 5, 16, 27, 35, 42, 57, 65, 80, 90, 95 }, shields.Select(a => a.RequiredLevel));
            Assert.AreEqual("defence_tool_kit", shields[1].Item.Id, "the Bulwark Shield");
            var armor = Gear("smithing").Where(a => a.Category == "Armor").ToList();
            CollectionAssert.IsEmpty(armor.Select(a => a.RequiredLevel).Intersect(shields.Select(a => a.RequiredLevel)));
            CollectionAssert.IsEmpty(armor.Select(a => a.Item.GearLevel).Intersect(WornAfter));
            for (int i = 0; i < shields.Count; i++)
            {
                Assert.Contains(shields[i].Item.RequiredSkillLevel, new[] { WornBefore[i], WornAfter[i] }, shields[i].Id);
                Assert.That(shields[i].RequiredLevel - WornAfter[i], Is.InRange(0, 4), shields[i].Id);
                Assert.GreaterOrEqual(shields[i].RequiredLevel, WornBefore[i], shields[i].Id);
            }
        }

        /// <summary>A generator that runs again gives its own levels. The table has the last word.</summary>
        [Test]
        public void NoGeneratorBringsAnOldLevelBack()
        {
            var recipe = ScriptableObject.CreateInstance<SkillAction>();
            recipe.EditorInit("smithing.cobalt_chestplate", "Test", db.Get("smithing"), 69, 3, 1, null);
            Assert.AreEqual(73, recipe.RequiredLevel);
            recipe.EditorSetBalance(69, 3, 1);
            Assert.AreEqual(73, recipe.RequiredLevel);
            recipe.EditorInit("smithing.something_else", "Test", db.Get("smithing"), 69, 3, 1, null);
            Assert.AreEqual(69, recipe.RequiredLevel);
            UnityEngine.Object.DestroyImmediate(recipe);
        }

        // ---- Old saves ----

        private static SaveData Copy(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

        // The skill that made it then: the staffs and wands came from Woodworking.
        private static string MadeWith(string recipeId) => recipeId.Substring(0, recipeId.IndexOf('.'));

        /// <summary>A save from before the change, eight hours old, with this job running.</summary>
        private SaveData Old(string recipeId, int level)
        {
            var recipe = db.FindAction(recipeId);
            var session = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
            session.Skills.SetXp(MadeWith(recipeId), XpTable.XpForLevel(level));
            foreach (var need in recipe.Ingredients) session.Inventory.Add(need.item.Id, need.quantity * 100_000L);
            var data = session.SaveDataAsOf(DateTime.UtcNow.AddHours(-8).Ticks);
            (data.currentActionId, data.craftLevelsKnown, data.keptRecipes) = (recipeId, false, null);
            return data;
        }

        [TestCase("smithing.cobalt_chestplate", 69)]
        [TestCase("smithing.silver_leggings", 37)]
        [TestCase("woodworking.maple_bolts", 41)]
        [TestCase("woodworking.birch_wand", 10)]
        public void AJobThatRanGoesOnWithTheTimeAway(string recipeId, int level)
        {
            var data = Old(recipeId, level);
            var recipe = db.FindAction(recipeId);
            Assert.Greater(recipe.RequiredLevel, level, "it is closed at this level now");
            var session = GameSession.FromSave(0, Copy(data), db);
            Assert.AreEqual(recipeId, session.Runner.Current?.Id);
            var report = session.ApplyOfflineProgress(data.LastSavedUtc, DateTime.UtcNow);
            Assert.That(report.Completions * (double)recipe.Duration, Is.EqualTo(8 * 3600).Within(5).Percent.Or.GreaterThan(8 * 3600), "all eight hours were worked");
            Assert.GreaterOrEqual(session.Inventory.Count(recipe.Item.Id), report.Completions * recipe.Quantity);

            // A save that knows the new levels keeps nothing open that it should not.
            data.craftLevelsKnown = true;
            Assert.IsNull(GameSession.FromSave(0, Copy(data), db).Runner.Current);
        }

        [Test]
        public void WhatWasOpenStaysOpenForGoodAndNothingElseOpens([Values(1, 7, 20, 30, 46, 60, 69, 83, 95)] int level)
        {
            var old = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
            foreach (string skill in new[] { "smithing", "woodworking", "mining" }) old.Skills.SetXp(skill, XpTable.XpForLevel(level));
            var data = Copy(old.ToSaveData(DateTime.UtcNow));
            (data.craftLevelsKnown, data.keptRecipes) = (false, null);
            var session = GameSession.FromSave(0, data, db);
            void Check(GameSession now, string when)
            {
                foreach (var (id, entry) in CraftLevels.All.Select(e => (e.Key, e.Value)))
                    if (db.FindAction(id) is { } recipe)
                        Assert.AreEqual(level >= entry.Level || entry.Before > 0 && level >= entry.Before, recipe.IsUnlocked(now.Skills), $"{id} at {level}, {when}");
            }
            Check(session, "after the first start");
            var next = Copy(session.ToSaveData(DateTime.UtcNow));
            Assert.IsTrue(next.craftLevelsKnown);
            Assert.AreEqual(SaveData.CurrentVersion, next.version);
            Check(GameSession.FromSave(0, next, db), "after the second start");
            var fresh = GameSession.CreateNew(0, "New", DateTime.UtcNow, db);
            Assert.IsEmpty(fresh.Skills.KeptRecipes);
            fresh.Skills.SetXp("smithing", XpTable.XpForLevel(level));
            Assert.IsEmpty(GameSession.FromSave(0, Copy(fresh.ToSaveData(DateTime.UtcNow)), db).Skills.KeptRecipes, "a new player learns them at the new levels");
        }

        /// <summary>No page says "needs level 73" to somebody who can make it.</summary>
        [Test]
        public void AKeptRecipeIsNoLongerAhead()
        {
            var data = Old("smithing.silver_chestplate", 39);
            data.currentActionId = "";
            var session = GameSession.FromSave(0, data, db);
            var recipe = db.FindAction("smithing.silver_chestplate");
            Assert.IsFalse(recipe.IsAhead(session.Skills));
            Assert.IsTrue(session.Runner.TryStart(recipe));
            Assert.IsFalse(QuestGoods.MissingFor(session, db, new RecipeIngredient(recipe.Item, 6)).Any(m => m.skill.Id == "smithing"));
            var other = GameSession.CreateNew(0, "New", DateTime.UtcNow, db);
            other.Skills.SetXp("smithing", XpTable.XpForLevel(39));
            Assert.IsTrue(QuestGoods.MissingFor(other, db, new RecipeIngredient(recipe.Item, 6)).Any(m => m.skill.Id == "smithing" && m.level == 41));
        }
    }
}
