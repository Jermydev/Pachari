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
    /// <summary>Secret recipes: hidden until found, all of them can be found alone, worth their materials and not stronger than other things of their level.</summary>
    public class SecretRecipeTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New() => GameSession.CreateNew(0, "Finder", DateTime.UtcNow, database);
        private SkillAction[] Made => SecretRecipes.All.Select(r => database.FindAction(r.Id)).ToArray();
        private static int Strength(ItemDefinition i) => i.SkillXpBonusPercent + i.ActionSpeedBonusPercent + i.YieldBonusPercent;

        [Test]
        public void TheListAndTheGameDataAgree()
        {
            Assert.AreEqual(12, SecretRecipes.All.Count);
            CollectionAssert.AreEquivalent(SecretRecipes.All.Select(r => r.Id), database.Skills.SelectMany(s => s.SecretActions).Select(a => a.Id));
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting))
                Assert.That(skill.SecretActions.Count, Is.InRange(1, 2), skill.Id);
            foreach (var recipe in SecretRecipes.All)
            {
                var action = database.FindAction(recipe.Id);
                Assert.IsTrue(action.IsSecret, recipe.Id);
                Assert.IsNotNull(action.Item.Icon, recipe.Id);
                Assert.Greater(action.Ingredients.Count, 1, recipe.Id);
                Assert.IsTrue(action.Ingredients.All(i => i.item != null), recipe.Id);
                Assert.That(recipe.Hint.Length, Is.InRange(15, 90), recipe.Id);
                if (recipe.Source == SecretSource.Story) StringAssert.Contains($"page {recipe.Target.Split('.')[1]}", recipe.Hint);
                if (recipe.Source == SecretSource.Level) StringAssert.Contains($"{database.Get(recipe.Target).DisplayName} level {recipe.Level}", recipe.Hint);
                StringAssert.DoesNotContain(action.Item.DisplayName, recipe.Hint, "the hint does not give it away");
            }
        }

        [Test]
        public void NothingShowsOrStartsARecipeThatWasNotFound()
        {
            var session = New();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            session.Inventory.AddSlots(500);
            foreach (var action in Made)
            {
                foreach (var need in action.Ingredients) session.Inventory.Add(need.item.Id, need.quantity);
                CollectionAssert.DoesNotContain(action.Skill.Actions, action, "no list of recipes has it");
                Assert.IsFalse(action.IsUnlocked(session.Skills), action.Id);
                Assert.IsFalse(session.Runner.TryStart(action), action.Id);
                Assert.IsTrue(session.Secrets.IsHidden(action.Item), action.Id);
                var route = ItemRoutes.Sources(session, database, action.Item).Single();
                Assert.AreEqual("journal.recipes", route.Link.Id);
            }
            var search = new EverythingSearch(session, database);
            foreach (var action in Made)
                Assert.IsFalse(search.Find(action.Item.DisplayName).Groups.Any(g => g.entries.Any(e => System.Text.RegularExpressions.Regex.IsMatch(e.Name, action.Item.DisplayName + @"\b"))), action.Id);
        }

        [Test]
        public void AFoundRecipeWorksAndAPieceOfGearIsMadeOnce()
        {
            foreach (var action in Made)
            {
                var session = New();
                int told = 0;
                session.Secrets.Learned += _ => told++;
                Assert.IsTrue(session.Secrets.Learn(action.Id));
                Assert.IsFalse(session.Secrets.Learn(action.Id), "only once");
                Assert.AreEqual(1, told);
                Assert.IsFalse(action.IsUnlocked(session.Skills), "its level is still needed");
                session.Skills.SetXp(action.Skill.Id, XpTable.XpForLevel(action.RequiredLevel));
                foreach (var need in action.Ingredients) session.Inventory.Add(need.item.Id, need.quantity);
                Assert.IsTrue(session.Runner.TryStart(action), action.Id);
                session.Runner.Tick(action.Duration + 1);
                Assert.AreEqual(1, session.Inventory.Count(action.Item.Id), action.Id);
                Assert.AreEqual(action.Item.IsEquipment, action.IsOneOff);
                CollectionAssert.Contains(session.Secrets.KnownOf(action.Skill), action);
            }
            Assert.IsFalse(New().Secrets.Learn("cooking.cook_minnow"), "not a secret one");
            Assert.IsFalse(New().Secrets.Learn("secret.nothing"));
        }

        /// <summary>One system, not two: the recipes "at a level" are part of that level goal, which names them when it is reached.</summary>
        [Test]
        public void RecipesOfALevelAreGivenByItsLevelGoal()
        {
            var session = New();
            var all = SecretRecipes.All.Where(r => r.Source == SecretSource.Level).ToList();
            CollectionAssert.AreEquivalent(all.Select(r => r.Id), LevelGoalCatalog.All.Where(g => g.RecipeId != null).Select(g => g.RecipeId));
            foreach (var recipe in all)
            {
                var goal = LevelGoalCatalog.All.Single(g => g.RecipeId == recipe.Id);
                Assert.AreEqual((recipe.Target, recipe.Level), (goal.SkillId, goal.Level), recipe.Id);
                StringAssert.EndsWith($"level {goal.Level}.", recipe.Hint, "the hint names the level that gives it");
                string name = database.FindAction(recipe.Id).Item.DisplayName;
                StringAssert.EndsWith("a secret recipe", goal.RewardText(session.Titles.Catalog));
                StringAssert.DoesNotContain(name, goal.RewardText(session.Titles.Catalog), "not told before");
                StringAssert.EndsWith(name, goal.RewardText(session.Titles.Catalog, database));
                session.Skills.SetXp(recipe.Target, XpTable.XpForLevel(recipe.Level) - 1);
                session.TickContent(1.1f);
                Assert.IsFalse(session.Secrets.Knows(recipe.Id), recipe.Id);
                session.Skills.SetXp(recipe.Target, XpTable.XpForLevel(recipe.Level));
                session.TickContent(1.1f);
                Assert.IsTrue(session.Secrets.Knows(recipe.Id), recipe.Id);
            }
        }

        [Test]
        public void AllTwelveCanBeFoundByAPlayerAlone()
        {
            var session = New();
            session.Maps.Dice = new System.Random(3);
            foreach (var recipe in SecretRecipes.All.Where(r => r.Source == SecretSource.Level)) session.Skills.SetXp(recipe.Target, XpTable.XpForLevel(recipe.Level));
            foreach (var recipe in SecretRecipes.All.Where(r => r.Source == SecretSource.Story)) Assert.IsTrue(session.Stories.Find(Stories.FindPage(recipe.Target)), recipe.Target);
            session.TickContent(1.1f);
            Assert.AreEqual(8, session.Secrets.KnownCount);
            int digs = 0;
            while (session.Secrets.KnownCount < 12 && digs++ < 100)
            {
                for (int i = 0; i < 4; i++) session.Maps.AddPiece();
                session.Maps.Dig(session.Maps.Place.Id);
            }
            Assert.AreEqual(12, session.Secrets.KnownCount);
            Assert.Less(digs, 40);
        }

        [Test]
        public void GearIsNotStrongerThanTheRarePiecesThatCanBeFoundAndTakesHoursToMake()
        {
            var effort = new ItemEffort(database);
            foreach (var action in Made.Where(a => a.Item.IsEquipment))
            {
                var item = action.Item;
                var rare = database.AllItems.Where(i => i.GearRarity == GearRarity.Rare && i.EquipmentSkillId == item.EquipmentSkillId && i.EquipmentSlot == item.EquipmentSlot).ToList();
                Assert.IsNotEmpty(rare, item.Id);
                Assert.LessOrEqual(Strength(item), rare.Max(Strength) + 1, item.Id);
                Assert.AreEqual(action.RequiredLevel, item.RequiredSkillLevel, item.Id);
                Assert.AreEqual(GearRarity.None, item.GearRarity, item.Id + " never turns up by itself");
                double hours = effort.CraftSeconds(action) / 3600;
                long materials = action.Ingredients.Sum(i => (long)i.quantity * i.item.BaseValue);
                Debug.Log($"{item.Id}: {hours:0.0} h of work, materials {materials:N0} gold, worth {item.BaseValue:N0}");
                Assert.That(hours, Is.InRange(1.5, 12), item.Id);
                Assert.GreaterOrEqual(materials, item.BaseValue, item.Id + " is no way to make gold");
            }
        }

        [Test]
        public void MealsAreAsGoodAsTheOthersOfTheirLevelAndNoWayToTrainFaster()
        {
            foreach (var action in Made.Where(a => !a.Item.IsEquipment))
            {
                var item = action.Item;
                var dishes = database.Get("cooking").Actions.Where(a => a.Item != null && a.Item.HasSkillBuff && a.RequiredLevel <= action.RequiredLevel + 2).Select(a => a.Item).ToList();
                // Both together: a meal for the farm gives all of it as XP, because a crop cannot be made faster by it.
                Assert.LessOrEqual(item.SkillBuffXpPercent + item.SkillBuffActionSpeedPercent, dishes.Max(d => d.SkillBuffXpPercent + d.SkillBuffActionSpeedPercent), item.Id);
                Assert.LessOrEqual(item.SkillBuffActionSpeedPercent, dishes.Max(d => d.SkillBuffActionSpeedPercent), item.Id);
                Assert.LessOrEqual(item.SkillBuffDurationSeconds, dishes.Max(d => d.SkillBuffDurationSeconds), item.Id);
                Assert.AreEqual(0, item.HealingAmount, item.Id + " changes nothing about who wins a fight");
                int best = action.Skill.Actions.Where(a => a.Item != null && a.RequiredLevel <= action.RequiredLevel && !a.IsOneOff).Max(a => a.Xp);
                Assert.LessOrEqual(action.Xp, best, item.Id);
                long materials = action.Ingredients.Sum(i => (long)i.quantity * i.item.BaseValue);
                double usual = action.Skill.Actions.Where(a => a.Item != null && a.Item.BaseValue > 0 && a.Ingredients.Count > 0 && !a.IsOneOff)
                    .Max(a => a.Quantity * (double)a.Item.BaseValue / Math.Max(1, a.Ingredients.Sum(i => i.quantity * i.item.BaseValue)));
                Debug.Log($"{item.Id}: {action.Xp} XP (best normal one {best}), {materials} gold in, {item.BaseValue} out, usual up to x{usual:0.0}");
                Assert.LessOrEqual(item.BaseValue / (double)Math.Max(1, materials), usual, item.Id);
            }
        }

        [Test]
        public void ASaveKeepsThemAndAnOldProfileLearnsQuietly()
        {
            var session = New();
            session.Secrets.Learn("secret.lantern_shawl");
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            CollectionAssert.AreEqual(new[] { "secret.lantern_shawl" }, back.ToSaveData(DateTime.UtcNow).secretRecipes);
            Assert.IsEmpty(back.LoadNotes);

            session.Skills.SetXp("weaving", XpTable.XpForLevel(60));
            session.Skills.SetXp("mining", XpTable.XpForLevel(60));
            data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.secretRecipes = new List<string> { "secret.gone" };
            var old = GameSession.FromSave(0, data, database);
            int told = 0;
            old.Secrets.Learned += _ => told++;
            old.TickContent(1.1f);
            Assert.AreEqual((2, 0, 1), (old.Secrets.KnownCount, told, old.LoadNotes.Count));
        }

        [Test]
        public void ARunningSecretRecipeGoesOnAfterLoading()
        {
            var session = New();
            var action = database.FindAction("secret.weavers_honey_cakes");
            session.Skills.SetXp("cooking", XpTable.XpForLevel(30));
            session.Secrets.Learn(action.Id);
            foreach (var need in action.Ingredients) session.Inventory.Add(need.item.Id, need.quantity * 5000);
            Assert.IsTrue(session.Runner.TryStart(action));
            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(now))), database);
            back.ApplyOfflineProgress(now, now.AddHours(1));
            Assert.Greater(back.Inventory.Count(action.Item.Id), 1000);
        }
    }
}
