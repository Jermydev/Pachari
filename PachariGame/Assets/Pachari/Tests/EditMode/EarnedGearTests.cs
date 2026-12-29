using System;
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
    /// <summary>
    /// The player makes the gear and has the level of its fighting style to wear it. Strong potions are only sold to people who could brew them,
    /// and no text says how many potions a fight takes.
    /// </summary>
    public class EarnedGearTests
    {
        private static readonly DateTime T0 = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Test", T0, database).WithoutPetLuck();
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));

        // ---- Wearing ----

        [Test] public void EveryPieceAsksForTheLevelOfItsOwnStyle() => Cases.Run(this);
        [Case("melee", "cobalt_helmet", EquipmentSlot.Helmet, "Knight")]
        [Case("defence", "cobalt_shield", EquipmentSlot.Tool, "Knight")]
        [Case("melee", "cobalt_sword", EquipmentSlot.Tool, "Knight")]
        [Case("ranged", "moose_leather_body", EquipmentSlot.Chest, "Ranger")]
        [Case("ranged", "cedar_bow", EquipmentSlot.Tool, "Ranger")]
        [Case("magic", "spidersilk_cloth_robe", EquipmentSlot.Chest, "Mage")]
        [Case("magic", "cedar_staff", EquipmentSlot.Tool, "Mage")]
        private void EveryPieceAsksForTheLevelOfItsOwnStyle(string owner, string id, EquipmentSlot slot, string name)
        {
            var item = database.FindItem(id);
            string own = owner == "defence" ? "melee" : owner; // a shield belongs to the Knight
            foreach (string skill in CombatSkills.Ids) Level(skill, skill == own ? item.RequiredSkillLevel - 1 : 99);
            session.Inventory.Add(id, 1);
            Assert.IsFalse(session.Combat.TryEquipItem(owner, slot, item), "the other levels do not help");
            StringAssert.Contains($"needs {name} level {item.RequiredSkillLevel}. You are level {item.RequiredSkillLevel - 1}", session.Combat.LastMessage);
            foreach (string skill in CombatSkills.Ids) Level(skill, skill == own ? item.RequiredSkillLevel : 1);
            Assert.IsTrue(session.Combat.TryEquipItem(owner, slot, item), session.Combat.LastMessage);
        }

        [Test]
        public void TheWordsOfAnItemNameTheLevelOfItsStyle()
        {
            foreach (var item in database.AllItems.Where(i => i != null && i.WearStyle != null && i.RequiredSkillLevel > 1))
            {
                string text = ItemCatalog.Describe(item, database);
                StringAssert.Contains($"Needs {item.WearStyleName} level {item.RequiredSkillLevel}", text, item.Id);
                StringAssert.DoesNotContain("Defense level", text, item.Id);
            }
        }

        [Test]
        public void WhatAnOldSaveWearsStaysOnAndIsToldOnce()
        {
            // Armour once asked for Defence: a mage with Defence 70 wore cobalt with Knight 20.
            Level("defence", 70); Level("melee", 20);
            var save = session.ToSaveData(T0);
            save.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Helmet, itemId = "cobalt_helmet" });
            save.equipment.Add(new EquipmentEntry { skillId = "defence", slot = EquipmentSlot.Tool, itemId = "cobalt_shield" });
            save.armourByStyleTold = false;
            for (int start = 0; start < 2; start++)
            {
                session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)), database);
                Assert.AreEqual("cobalt_helmet", session.Equipment.GetItemId("melee", EquipmentSlot.Helmet));
                Assert.AreEqual("cobalt_shield", session.Equipment.GetItemId("defence", EquipmentSlot.Tool));
                Assert.AreEqual(start == 0 ? 1 : 0, session.LoadNotes.Count(n => n == GameSession.ArmourByStyleNote));
                save = session.ToSaveData(T0);
            }
            Assert.IsTrue(session.Combat.TryUnequipItem("melee", EquipmentSlot.Helmet));
            Assert.IsFalse(session.Combat.TryEquipItem("melee", EquipmentSlot.Helmet, database.FindItem("cobalt_helmet")), "not again without the level");
            Assert.AreEqual(1, session.Inventory.Count("cobalt_helmet"), "it is not lost");
        }

        // ---- Potions for gold ----

        private ShopOffer Offer(string id) => ShopCatalog.FindOffer(id, database);

        [Test]
        public void StrongPotionsAreOnlySoldToPeopleWhoCouldBrewThem()
        {
            session.GiveGold(1_000_000_000);
            foreach (var potion in database.HealingItems.Where(i => i.Id.EndsWith("_health_potion")))
            {
                int level = QuestGoods.MakerOf(database, potion.Id).Value.level;
                bool forAll = level < GameSession.PotionsForAll;
                Level("alchemy", level - 1);
                Assert.AreEqual(forAll, session.BuyShopOffer(potion.Id, 1, database), potion.Id);
                Assert.AreEqual(forAll, session.BuyMerchantOffer(potion.Id, 3, 1000, database), potion.Id);
                if (!forAll)
                {
                    Assert.AreEqual($"Ysolde sells these only to people who know what is in them. Alchemy {level}.", session.WhyNotSold(potion));
                    Assert.AreEqual(ShopRank.Later, ShopOrder.RankOf(session, database, Offer(potion.Id)));
                    StringAssert.DoesNotContain("shop", PotionPlaces.Ways(session, database, potion));
                }
                Level("alchemy", level);
                Assert.IsTrue(session.BuyShopOffer(potion.Id, 1, database), potion.Id);
                StringAssert.Contains("buy them in the shop", PotionPlaces.Ways(session, database, potion));
            }
        }

        [Test]
        public void NobodyEarnsWithPotionsAndTheStrongerOnesCostMoreForWhatTheyHeal()
        {
            double before = 0;
            foreach (var offer in ShopTabs.Find(database, ShopTabs.PotionsKey).Potions)
            {
                double each = offer.GoldCost / (double)offer.UnitsPerPurchase, heal = each / offer.Item.HealingAmount;
                Assert.Greater(each * .7, offer.Item.BaseValue, $"{offer.Item.Id}: even with the discount of the market");
                Assert.Greater(heal, before * .9, offer.Item.Id);
                before = heal;
            }
        }

        [Test] public void GarrickSellsNoPotionsThatThePlayerCouldNotBrewAndIsNoBargain() => Cases.Run(this);
        private void GarrickSellsNoPotionsThatThePlayerCouldNotBrewAndIsNoBargain([Values(40, 60, 75, 90)] int level)
        {
            Level("melee", level);
            Level("alchemy", 1);
            Assert.Less(PotionPlaces.BrewLevel(database, session.Contracts.Potion), GameSession.PotionsForAll);
            Level("alchemy", 99);
            var potion = session.Contracts.Potion;
            Assert.LessOrEqual(PotionPlaces.BrewLevel(database, potion), level);
            double hours = Contracts.Find(Contracts.Potions).Price / (double)Contracts.MarksPerHour;
            long gold = QuestPay.FightGold(level, hours);
            Assert.LessOrEqual(session.Contracts.PotionPack * (long)ShopCatalog.PotionPrice(database, potion), Math.Max(gold, (long)ShopCatalog.PotionPrice(database, potion)));
            Assert.GreaterOrEqual(session.Contracts.PotionPack, 1);
        }

        [Test]
        public void ThePeddlerOnlyBringsPotionsThatThePlayerCouldBrewAndForNoLessThanTheShop()
        {
            foreach (int level in new[] { 20, 32, 43, 60, 75 })
            {
                Level("alchemy", level);
                for (int visit = 0; visit < 40; visit++)
                {
                    session.Merchant.ForceAppear();
                    foreach (var offer in session.Merchant.Offers.Where(o => ShopCatalog.PotionPrice(database, o.Item) != null))
                    {
                        Assert.IsEmpty(session.WhyNotSold(offer.Item), offer.Item.Id);
                        Assert.GreaterOrEqual(offer.GoldCost, ShopCatalog.PotionPrice(database, offer.Item) * offer.UnitsPerPurchase, offer.Item.Id);
                    }
                }
            }
        }

        [Test]
        public void ThePeddlerBringsArmourForTheLevelOfItsOwnStyle()
        {
            foreach (string skill in CombatSkills.Ids) Level(skill, 1);
            Level("defence", 40); Level("ranged", 60);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int visit = 0; visit < 400; visit++)
            {
                session.Merchant.ForceAppear();
                foreach (var offer in session.Merchant.Offers.Where(o => o.Item.WearStyle != null && o.Item.GearRarity == GearRarity.None))
                {
                    int level = session.Skills.GetLevel(offer.Item.WearStyle);
                    Assert.LessOrEqual(Math.Abs(offer.Item.RequiredSkillLevel - level), 5, $"{offer.Item.Id} for {offer.Item.WearStyle} {level}");
                    StringAssert.StartsWith($"{offer.Item.WearStyleName} Lv {offer.Item.RequiredSkillLevel}", offer.Detail);
                    seen.Add(offer.Item.WearStyle);
                }
            }
            Assert.Contains("ranged", seen.ToList());
        }

        [Test]
        public void ACartFromBeforeHasNoPotionsThatNobodySellsToThePlayerNow()
        {
            var save = session.ToSaveData(T0);
            save.merchantSaved = true;
            save.merchantVisitLeft = 600;
            foreach (string id in new[] { "grand_health_potion", "small_health_potion", "iron_bar" })
                save.merchantOffers.Add(new MerchantOfferEntry { id = id, rarity = "SUPPLIES", detail = "", cost = 100, units = 3, stock = 2 });
            var loaded = GameSession.FromSave(0, save, database);
            CollectionAssert.AreEqual(new[] { "small_health_potion", "iron_bar" }, loaded.Merchant.Offers.Select(o => o.Item.Id));
            Assert.IsTrue(loaded.Merchant.IsPresent);
        }

        [Test] public void ACardOfAQuestNamesEachRewardOnce() => Cases.Run(this);
        private void ACardOfAQuestNamesEachRewardOnce([Values("melee", "ranged", "magic")] string style)
        {
            Level(style, 50);
            foreach (var quest in session.Quests.Definitions)
            {
                var rewards = session.Quests.GetResolvedRewards(quest);
                Assert.AreEqual(rewards.Select(r => r.item).Distinct().Count(), rewards.Count, quest.Id);
            }
            var boss = session.Quests.Definitions.Single(q => q.IsActFinal && q.ActNumber == 2);
            if (style == "melee") Assert.AreEqual(40, session.Quests.GetResolvedRewards(boss).Single(r => r.item.Id == "iron_bar").quantity, "20 for all and 20 for the knight");
        }

        // ---- Warnings in words ----

        [Test]
        public void TheShopCountsStrongPotionsThatItDoesNotSellToThePlayer()
        {
            var story = StoryQuests.Build();
            var fighter = new StoryFighter(database, story, story.Single(q => q.TargetEnemyId == "winter_king"), "melee").With(("smithing", 43)); // with better armor the kind on sale is strong enough, too
            var ready = fighter.Ready(100_000);
            ready.Skills.SetXp("alchemy", XpTable.XpForLevel(1)); // a friend brewed them
            Assert.IsNotEmpty(ready.WhyNotSold(fighter.Potion), "the test needs a kind that is not sold");
            Assert.IsTrue(ready.Combat.StartDungeon(fighter.Dungeon, "melee"));
            var sold = ShopTabs.Find(database, ShopTabs.PotionsKey).Potions;
            while (!ready.KnowsPotionToBuy(sold)) { }
            var offered = ready.PotionToBuy(sold).Item;
            Assert.AreNotEqual(fighter.Potion, offered);
            while (!ready.KnowsPotionAdvice(offered)) { }
            Assert.AreEqual("your potions should last you a long night there.", ready.PotionAdvice(offered));
            ready.Inventory.Set(fighter.Potion.Id, 3);
            Assert.AreEqual("you have very few potions for that place.", ready.PotionAdvice(offered));
            ready.Inventory.Set(fighter.Potion.Id, 0);
            Assert.AreEqual(CombatManager.TooWeakText(offered, "there"), ready.PotionAdvice(offered));
        }

        [Test]
        public void WhoFallsWithAnEmptySlotIsNotToldThatThePotionsRanOut()
        {
            var story = StoryQuests.Build();
            var fighter = new StoryFighter(database, story, story.Single(q => q.TargetEnemyId == "winter_king"), "melee");
            var careless = fighter.Ready(500);
            Assert.IsTrue(careless.Equipment.Unequip("combat", EquipmentSlot.Potion, careless.Inventory));
            Assert.IsTrue(careless.Combat.StartDungeon(fighter.Dungeon, "melee"));
            for (double t = 0; t < 7200 && careless.Combat.IsActive; t += .25) careless.Combat.Tick(.25f);
            if (!careless.Combat.IsDead) Assert.Inconclusive("a lucky run");
            StringAssert.DoesNotContain("You had no potions left", careless.Combat.LastMessage, "500 lie in the bank");
            StringAssert.Contains("Your potion slot was empty.", careless.Combat.LastMessage);
        }

        [Test]
        public void NoWarningOfAFightHasANumber()
        {
            var story = StoryQuests.Build();
            int turn = 0;
            foreach (var boss in StoryFighter.Bosses(database, story))
            {
                string style = new[] { "melee", "ranged", "magic" }[turn++ % 3]; // the styles in turn: the words are the same for all three
                var fighter = new StoryFighter(database, story, boss, style);
                foreach (long held in new long[] { 0, 12, 5000 })
                {
                    var ready = fighter.Ready(Math.Max(1, held));
                    if (held == 0) ready.Inventory.Set(fighter.Potion.Id, 0);
                    string text = ready.Combat.WhatToBring(fighter.Dungeon, style).text;
                    // "Alchemy 45" tells where potions come from, not how many.
                    StringAssert.DoesNotMatch(@"\d", System.Text.RegularExpressions.Regex.Replace(text, @"Alchemy \d+", ""), $"{fighter.Dungeon.Id}, {style}, {held}");
                    ready.Combat.StartDungeon(fighter.Dungeon, style);
                    StringAssert.DoesNotMatch(@"\d", System.Text.RegularExpressions.Regex.Replace(ready.Combat.SurvivalText, @"Alchemy \d+", ""), $"{fighter.Dungeon.Id}, {style}, {held}");
                    StringAssert.DoesNotMatch(@"\d", System.Text.RegularExpressions.Regex.Replace(ready.Combat.WhyNoOtherRun(fighter.Dungeon), @"Alchemy \d+", ""), $"{fighter.Dungeon.Id}, {style}, {held}");
                }
            }
        }

        [Test]
        public void AfterAFallTheHintSaysThatThePotionsWereGone()
        {
            var story = StoryQuests.Build();
            var fighter = new StoryFighter(database, story, story.Single(q => q.TargetEnemyId == "winter_king"), "melee");
            GameSession poor = null;
            for (int luck = 1; luck <= 40 && poor?.Combat.IsDead != true; luck++) // about one run in twelve is a lucky one, forty in a row are not
            {
                poor = fighter.Ready(1);
                UnityEngine.Random.InitState(luck);
                Assert.IsTrue(poor.Combat.StartDungeon(fighter.Dungeon, "melee"));
                for (double t = 0; t < 7200 && poor.Combat.IsActive; t += .25) poor.Combat.Tick(.25f);
            }
            Assert.IsTrue(poor.Combat.IsDead, "one potion is not enough for the Winter King");
            StringAssert.Contains("You had no potions left, and the fight was not over.", poor.Combat.LastMessage);
        }
    }
}
