using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Sell-price rules: no free money from the shop or merchant, and sensible values for sticks and finished gear.</summary>
    public class EconomyTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private SkillDatabase database;

        [SetUp] public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);

        private static readonly (string sticks, string logs)[] Trees =
        {
            ("hazel_sticks", "pine_logs"), ("juniper_sticks", "birch_logs"), ("holly_sticks", "oak_logs"), ("hawthorn_sticks", "yew_logs"),
            ("briar_sticks", "maple_logs"), ("boxwood_sticks", "ash_logs"), ("sumac_sticks", "redwood_logs"), ("duskthorn_sticks", "cedar_logs"),
            ("emberbriar_sticks", "ironwood_logs"), ("starthorn_sticks", "elderwood_logs"), ("starwood_sticks", "starwood_logs"),
        };

        [Test]
        public void SticksSellForAboutAThirdOfTheirLogs()
        {
            foreach (var (sticks, logs) in Trees)
            {
                int stick = database.FindItem(sticks).BaseValue, log = database.FindItem(logs).BaseValue;
                Assert.GreaterOrEqual(stick, 1, sticks);
                Assert.That(stick, Is.EqualTo(Math.Max(1, log / 3.0)).Within(0.5), $"{sticks} {stick}g vs {logs} {log}g");
                Assert.LessOrEqual(stick, log, $"{sticks} must not sell for more than its logs");
            }
        }

        [Test]
        public void CookingAFishNeitherWastesItNorPrintsGold()
        {
            foreach (var fish in new[] { "minnow", "trout", "bass", "salmon", "pike", "tuna", "swordfish" })
                Assert.GreaterOrEqual(database.FindItem("cooked_" + fish).BaseValue, database.FindItem("raw_" + fish).BaseValue, fish);
            foreach (var action in database.Get("cooking").Actions.Where(a => a != null && a.Ingredients.Any(i => i.IsAnyFish)))
            {
                int tier = action.Ingredients.First(i => i.IsAnyFish).fishTier;
                double fish = database.FishOfTier(tier).Average(f => f.BaseValue), fillets = action.Item.BaseValue * action.Quantity;
                Assert.That(fillets, Is.InRange(fish, fish * 1.35), $"{action.Id}: fillets sell for {fillets}g, the fish for {fish:0.0}g");
            }
        }

        private static bool IsWeaponOrArmour(ItemDefinition item) => item != null && item.IsEquipment && CombatSkills.Contains(item.EquipmentSkillId)
            && item.EquipmentSlot is EquipmentSlot.Helmet or EquipmentSlot.Chest or EquipmentSlot.Legs or EquipmentSlot.Boots or EquipmentSlot.Tool;

        [Test]
        public void FinishedWeaponsAndArmourSellForTheirIngredientsUpToAboutOnePointThreeTimes()
        {
            var bad = new List<string>();
            foreach (var skill in database.Skills.Where(s => s.Group == SkillGroup.Crafting && s.Id != "cooking"))
                foreach (var action in skill.Actions.Where(a => a != null && IsWeaponOrArmour(a.Item) && a.Ingredients.Count > 0))
                {
                    double ingredients = action.Ingredients.Sum(g => (double)g.item.BaseValue * g.quantity) / action.Quantity;
                    // Values are whole gold, so allow one gold of rounding.
                    if (action.Item.BaseValue < ingredients - 1 || action.Item.BaseValue > ingredients * 1.3 + 1)
                        bad.Add($"{action.Id} sells {action.Item.BaseValue}g, ingredients {ingredients}g");
                }
            Assert.IsEmpty(bad);
        }

        /// <summary>What one unit costs from the shop or the travelling merchant (the merchant charges 3 times the sell value).</summary>
        private Dictionary<string, double> BuyPrices()
        {
            var price = new Dictionary<string, double>();
            void Offer(ItemDefinition item, double each) { if (item != null) price[item.Id] = Math.Min(price.TryGetValue(item.Id, out var old) ? old : double.MaxValue, each); }
            foreach (var offer in ShopCatalog.GetOffers(database)) Offer(offer.Item, offer.GoldCost / (double)offer.UnitsPerPurchase);
            foreach (var skill in database.Skills.Where(s => s.Id != "farming" && s.Group != SkillGroup.Combat))
                foreach (var action in skill.Actions.Where(a => a != null && a.Item != null && a.Category != "Relics" && !a.CatchesFromTool && a.Item.BaseValue > 0))
                {
                    var item = action.Item;
                    if (!item.IsEquipment && (item.HasSkillBuff || item.HealingAmount > 0 || skill.Group == SkillGroup.Gathering || action.Category == "Smelting"))
                        Offer(item, item.BaseValue * 3.0);
                }
            return price;
        }

        [Test]
        public void BuyingFromTheShopOrMerchantThenCraftingAndSellingNeverMakesGold()
        {
            var price = BuyPrices();
            var bad = new List<string>();
            // Cooking is left as it is; farming's seeds are a time game, not a loop.
            foreach (var skill in database.Skills.Where(s => s.Id != "cooking"))
                foreach (var action in skill.Actions.Where(a => a != null && a.Item != null && a.Ingredients.Count > 0))
                {
                    if (!action.Ingredients.All(g => price.ContainsKey(g.item.Id))) continue; // something has to be gathered
                    double cost = action.Ingredients.Sum(g => price[g.item.Id] * g.quantity);
                    double worth = action.Item.BaseValue * (double)action.Quantity + action.Byproducts.Sum(b => b.item.BaseValue * (double)b.quantity);
                    if (worth > cost) bad.Add($"{action.Id}: bought for {cost}g, sells for {worth}g");
                }
            Assert.IsEmpty(bad);
        }

        [Test]
        public void StarterGearCostsOneToTwoThousandAndNobodyNeedsItToBegin()
        {
            var gear = ShopCatalog.GetOffers(database).Where(o => o.Item.IsEquipment && !o.Item.IsAmmo).ToList();
            Assert.AreEqual(12 * 6 + 3 * 4, gear.Count);
            foreach (var offer in gear)
            {
                Assert.That(offer.GoldCost, Is.InRange(1_000, 2_000), offer.Item.Id);
                Assert.Less(offer.Item.BaseValue, 100, $"{offer.Item.Id} sells for next to nothing");
            }

            // Every gathering and crafting skill can be begun with what a new player has; the first fights are in BeginnerFightTests.
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, database);
            Assert.AreEqual(0, session.Gold);
            bool CanBegin(string id) => database.Get(id).Actions.Any(a => a != null && a.IsUnlocked(session.Skills) && session.Runner.HasTool(a));
            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat && s.Id is not ("farming" or "fishing")))
                Assert.IsTrue(CanBegin(skill.Id), skill.Id);
            // Fishing takes a rod, and the first one is made at level 1 from what grows in the first wood.
            var rod = database.FindSourceAction("wooden_rod");
            Assert.IsTrue(rod.IsUnlocked(session.Skills) && rod.Ingredients.All(i => database.FindSourceAction(i.item.Id).IsUnlocked(session.Skills)), "the first rod can be made");
            session.Inventory.Add("wooden_rod", 1);
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("wooden_rod"), session.Inventory, 1));
            Assert.IsTrue(CanBegin("fishing"), "and catches fish");
            Assert.IsTrue(database.Get("farming").Crops.Any(c => c.RequiredLevel <= 1 && session.Inventory.Count(c.SeedItem.Id) > 0), "seeds to begin with");

            // The first act asks for none of it.
            var starter = gear.Select(o => o.Item.Id).ToHashSet();
            foreach (var quest in session.Quests.Definitions.Where(q => q.ActNumber == 1))
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring))
                    Assert.IsFalse(starter.Contains(part.TargetId), $"{quest.Id} asks for {part.TargetId}");
        }

        [Test]
        public void ShopItemsAlwaysCostMoreThanTheySellFor()
        {
            foreach (var offer in ShopCatalog.GetOffers(database))
                Assert.Greater(offer.GoldCost, offer.Item.BaseValue * offer.UnitsPerPurchase, offer.Item.Id);
        }
    }
}
