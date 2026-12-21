using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Fillets (a recipe that takes any fish of a tier), the crop-free dishes, and food that heals in combat.</summary>
    public class CookingFilletTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);

        /// <summary>The fish the waters give: catch table entries that are neither junk nor a rare find.</summary>
        private static ItemDefinition[] FishCaught(SkillDatabase db) =>
            db.Get("fishing").Actions.Where(a => a != null).SelectMany(a => a.RodTables).Where(t => t?.catches != null)
                .SelectMany(t => t.catches).Where(c => c.item != null && !c.junk && !c.rare && c.item.Id.StartsWith("raw_"))
                .Select(c => c.item).Distinct().ToArray();

        private static bool HasOwnRecipe(SkillDatabase db, ItemDefinition fish) =>
            db.Skills.SelectMany(s => s.Actions).Where(a => a != null).SelectMany(a => a.Ingredients)
                .Any(i => !i.IsAnyFish && i.item == fish);

        [Test]
        public void EveryFishWithNoRecipeOfItsOwnHasAFilletTierAndTheRestDoNot()
        {
            var db = Database;
            var fish = FishCaught(db);
            // Chum takes a few of these; a night at the Sunlit Coast brings thousands.
            var ofTheCoast = new[] { "raw_sardine", "raw_herring", "raw_mackerel" };
            Assert.GreaterOrEqual(fish.Length, 60, "the waters' fish");
            foreach (var one in fish)
                Assert.AreEqual(!HasOwnRecipe(db, one) || ofTheCoast.Contains(one.Id), one.FilletTier > 0, $"{one.Id}: a tier only for fish with no recipe of their own");
            Assert.AreEqual(57, fish.Count(f => f.FilletTier > 0), "the 54 fish that have no other use, and three of the coast");
            foreach (string id in ofTheCoast) Assert.AreEqual(2, db.FindItem(id).FilletTier, id);
            foreach (int tier in new[] { 1, 2, 3 }) Assert.GreaterOrEqual(db.FishOfTier(tier).Count, 10, $"tier {tier}");
            // Junk catches stay sell-only.
            foreach (var junk in db.Get("fishing").Actions.Where(a => a != null).SelectMany(a => a.RodTables).Where(t => t?.catches != null)
                         .SelectMany(t => t.catches).Where(c => c.item != null && c.junk).Select(c => c.item).Distinct())
                Assert.AreEqual(0, junk.FilletTier, junk.Id);
        }

        [Test]
        public void HigherTiersHoldHigherLevelFish()
        {
            var db = Database;
            double Average(int tier) => db.FishOfTier(tier).Average(f => f.BaseValue);
            Assert.Less(Average(1), Average(2));
            Assert.Less(Average(2), Average(3));
        }

        [Test]
        public void OneFilletActionPerTierTakesAnyFishOfThatTier()
        {
            var db = Database;
            var cooking = db.Get("cooking");
            for (int tier = 1; tier <= 3; tier++)
            {
                string name = RecipeIngredient.TierName(tier);
                var action = cooking.Actions.Single(a => a != null && a.Id == $"cooking.fillet_{name}");
                Assert.AreEqual(1, action.Ingredients.Count);
                Assert.AreEqual(tier, action.Ingredients[0].fishTier);
                Assert.AreEqual($"Any {name} fish", action.Ingredients[0].DisplayName);
                Assert.AreEqual($"{name}_fillet", action.Item.Id);
                Assert.AreEqual(2, action.Quantity, "a fish gives two fillets");
                foreach (var fish in db.FishOfTier(tier)) Assert.IsTrue(action.Ingredients[0].Accepts(fish), fish.Id);
                foreach (var other in db.AllItems.Where(i => i.FilletTier != tier)) Assert.IsFalse(action.Ingredients[0].Accepts(other), other.Id);
            }
        }

        [Test]
        public void FilletingUsesTheCheapestFishFirstAndCountsAllFishOfTheTier()
        {
            var db = Database;
            var action = db.Get("cooking").Actions.Single(a => a != null && a.Id == "cooking.fillet_common");
            var common = db.FishOfTier(1);
            var cheap = common[0]; var dear = common[common.Count - 1];
            var finer = db.FishOfTier(2)[0];
            Assert.Less(cheap.BaseValue, dear.BaseValue);

            var skills = new PlayerSkills();
            skills.AddXp("cooking", XpTable.XpForLevel(action.RequiredLevel));
            var bank = new Inventory();
            var runner = new ActionRunner(skills, bank, null, db);

            bank.Add(finer.Id, 5);
            Assert.IsFalse(runner.TryStart(action), "a fish of another tier is no use");
            Assert.AreEqual(0, db.Count(bank, action.Ingredients[0]));

            bank.Add(cheap.Id, 1);
            bank.Add(dear.Id, 2);
            Assert.AreEqual(3, db.Count(bank, action.Ingredients[0]), "different fish of the tier add up");
            Assert.IsTrue(runner.HasMaterials(action));
            Assert.IsTrue(runner.TryStart(action));
            runner.Tick(action.Duration * 2 + 0.1);

            Assert.AreEqual(0, bank.Count(cheap.Id), "the cheapest fish went first");
            Assert.AreEqual(1, bank.Count(dear.Id));
            Assert.AreEqual(5, bank.Count(finer.Id), "the finer fish was not touched");
            Assert.AreEqual(4, bank.Count("common_fillet"), "two fish, two fillets each");
            Assert.Greater(skills.GetXp("cooking"), XpTable.XpForLevel(action.RequiredLevel));
        }

        [Test]
        public void FilletingStopsWhenTheLastFishIsUsed()
        {
            var db = Database;
            var action = db.Get("cooking").Actions.Single(a => a != null && a.Id == "cooking.fillet_prized");
            var skills = new PlayerSkills();
            skills.AddXp("cooking", XpTable.XpForLevel(action.RequiredLevel));
            var bank = new Inventory();
            var fish = db.FishOfTier(3);
            bank.Add(fish[0].Id, 1);
            bank.Add(fish[1].Id, 1);
            var runner = new ActionRunner(skills, bank, null, db);
            bool stopped = false;
            runner.MaterialsMissing += _ => stopped = true;
            Assert.IsTrue(runner.TryStart(action));
            runner.Tick(action.Duration * 10);
            Assert.AreEqual(4, bank.Count("prized_fillet"));
            Assert.AreEqual(0, db.Count(bank, action.Ingredients[0]));
            runner.Tick(action.Duration);
            Assert.IsTrue(stopped || runner.Current == null);
        }

        [Test]
        public void FilletingWorksWhileTheGameIsClosed()
        {
            var db = Database;
            var action = db.Get("cooking").Actions.Single(a => a != null && a.Id == "cooking.fillet_fine");
            var skills = new PlayerSkills();
            skills.AddXp("cooking", XpTable.XpForLevel(action.RequiredLevel));
            var bank = new Inventory();
            var fish = db.FishOfTier(2);
            bank.Add(fish[0].Id, 4);
            bank.Add(fish[1].Id, 3);
            var runner = new ActionRunner(skills, bank, null, db);
            Assert.IsTrue(runner.TryStart(action));
            var from = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            var report = OfflineProgress.Apply(runner, skills, bank, from, from.AddHours(1));
            Assert.AreEqual(7, report.Completions, "all seven fish, from two different kinds");
            Assert.AreEqual(14, bank.Count("fine_fillet"));
            Assert.AreEqual(0, db.Count(bank, action.Ingredients[0]));
            Assert.AreEqual(OfflineStopReason.OutOfMaterials, report.StopReason);
        }

        [Test]
        public void FiveCropFreeDishesSpanLevelsThirtyToNinetyFive()
        {
            var db = Database;
            var crops = db.Get("farming").Crops.Select(c => c.ProduceItem).ToHashSet();
            var dishes = db.Get("cooking").Actions.Where(a => a != null && a.Category == "Hearty Recipes" &&
                a.Ingredients.Any(i => i.item != null && i.item.FilletTier == 0 && i.item.Id.EndsWith("_fillet"))).OrderBy(a => a.RequiredLevel).ToList();
            Assert.AreEqual(5, dishes.Count);
            Assert.AreEqual(30, dishes.First().RequiredLevel);
            Assert.AreEqual(95, dishes.Last().RequiredLevel);
            for (int i = 1; i < dishes.Count; i++)
                Assert.LessOrEqual(dishes[i].RequiredLevel - dishes[i - 1].RequiredLevel, 21, "spread out");
            foreach (var dish in dishes)
            {
                Assert.IsFalse(dish.Ingredients.Any(i => crops.Contains(i.item)), $"{dish.Id} needs no crop");
                Assert.IsTrue(dish.Item.HasSkillBuff, $"{dish.Id} keeps a meal bonus");
                Assert.IsNotNull(dish.Item.Icon, dish.Id);
            }
        }

        // ---- food that heals ----

        /// <summary>The healing of the best Health Potion a player with this much Alchemy can brew: the one they would use.</summary>
        private static int PotionHealAt(SkillDatabase db, int level) =>
            db.Get("alchemy").Actions.Where(a => a != null && a.Category == "Health Potions" && a.RequiredLevel <= level)
                .Select(a => a.Item.HealingAmount).DefaultIfEmpty(0).Max();

        private static readonly string[] DishIds = { "herbed_fillet_parcel", "smoked_fillet_platter", "hunters_fillet_skewers", "coral_fillet_stew", "royal_fillet_banquet" };

        private static SkillAction[] HealingFoods(SkillDatabase db) =>
            db.Get("cooking").Actions.Where(a => a != null && a.Item != null && (a.Item.Id.StartsWith("cooked_") || DishIds.Contains(a.Item.Id))).ToArray();

        [Test]
        public void CookedFishAndFilletDishesHealALittleLessThanThePotionForTheirLevel()
        {
            var db = Database;
            var foods = HealingFoods(db);
            Assert.AreEqual(12, foods.Length, "seven cooked fish and five fillet dishes");
            foreach (var food in foods)
            {
                int potion = PotionHealAt(db, food.RequiredLevel);
                int heal = food.Item.HealingAmount;
                Assert.Greater(heal, 0, food.Id);
                Assert.Less(heal, potion, $"{food.Id} heals less than the potion");
                Assert.GreaterOrEqual(heal, potion * 0.7, $"{food.Id} is not far below the potion");
            }
        }

        [Test]
        public void HealingFoodFitsTheCombatPotionSlotAndKeepsItsMealBonus()
        {
            var db = Database;
            var loadout = new EquipmentLoadout();
            foreach (var food in HealingFoods(db))
            {
                var bank = new Inventory();
                bank.Add(food.Item.Id, 3);
                Assert.IsTrue(loadout.TryEquip("combat", EquipmentSlot.Potion, food.Item, bank), food.Id);
                Assert.IsTrue(food.Item.HasSkillBuff, $"{food.Id} keeps its meal bonus");
            }
            // Raw fish and fillets heal nothing.
            Assert.AreEqual(0, db.FindItem("common_fillet").HealingAmount);
            Assert.AreEqual(0, db.FindItem("raw_minnow").HealingAmount);
        }

        [Test]
        public void ItemTextSaysHowMuchFoodHeals()
        {
            var db = Database;
            var minnow = db.FindItem("cooked_minnow");
            StringAssert.Contains($"Heals {minnow.HealingAmount} HP", ItemCatalog.Stats(minnow));
            Assert.IsTrue(ItemCatalog.GetVisualProvenance(minnow, db).SelectMany(g => g.Entries)
                .Any(e => e.Details.Any(d => d.Contains($"heals {minnow.HealingAmount} HP"))), "the item page says it is eaten in combat");
        }

        [Test]
        public void TheActOneMinnowRewardHealsEnoughToHelpInTheGoblinFight()
        {
            var quest = new QuestJournal(null, null, Database, null).Definitions.Single(q => q.Id == "quest.cooking.first-supper");
            var reward = quest.ItemRewards.Single(r => r.ItemIds.Contains("cooked_minnow"));
            var minnow = Database.FindItem("cooked_minnow");
            Assert.GreaterOrEqual(reward.Quantity, 8);
            Assert.GreaterOrEqual(minnow.HealingAmount, 8, "a cooked minnow is as good as a tiny potion, nearly");
            Assert.Less(minnow.HealingAmount, Database.FindItem("tiny_health_potion").HealingAmount);
        }

        // ---- the farming reward ----

        [Test]
        public void CropDishesPayMoreXpThanCropFreeDishesNearTheirLevel()
        {
            var db = Database;
            var crops = db.Get("farming").Crops.Select(c => c.ProduceItem).ToHashSet();
            bool NeedsCrop(SkillAction a) => a.Ingredients.Any(i => crops.Contains(i.item));
            var cooking = db.Get("cooking").Actions.Where(a => a != null && a.Category != "Bait" && !a.Id.Contains(".chum.") && !a.Id.StartsWith("cooking.fillet_")).ToList();
            var plain = cooking.Where(a => !NeedsCrop(a)).ToList();
            foreach (var crop in cooking.Where(NeedsCrop))
            {
                var near = plain.Where(p => p.RequiredLevel <= crop.RequiredLevel && p.RequiredLevel >= crop.RequiredLevel - 10).ToList();
                if (near.Count == 0) continue;
                double best = near.Max(p => p.Xp);
                Assert.GreaterOrEqual(crop.Xp, best * 1.1, $"{crop.Id} ({crop.Xp} XP) should pay a bit more than the best crop-free dish up to 10 levels below ({best})");
                Assert.LessOrEqual(crop.Xp, best * 5, $"{crop.Id} pays {crop.Xp / best:0.0} times a crop-free dish");
            }
        }
    }
}
