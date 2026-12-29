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
    /// <summary>
    /// A save can hold goods this game does not know: it was written by a game that has more (a second PC that was updated first), or a switch was turned back.
    /// Whatever has an id stays in the save under that id and is there again once a game knows it. The three switches of December 2026 play the later game here.
    /// </summary>
    public class LaterGoodsTests
    {
        private SkillDatabase db;
        private (bool animals, bool mauls, bool gear) before;

        [SetUp]
        public void SetUp()
        {
            before = (NewAnimals.IsOn, NewMauls.IsOn, NewWorkGear.IsOn);
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Later(true);
        }

        [TearDown] public void TearDown() => (NewAnimals.IsOn, NewMauls.IsOn, NewWorkGear.IsOn) = before;

        private static void Later(bool on) => NewAnimals.IsOn = NewMauls.IsOn = NewWorkGear.IsOn = on;
        private static SaveData File(GameSession session) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
        private GameSession Open(SaveData data) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), db);

        /// <summary>Opened and saved twice by the game that does not know it all, and then opened by the one that does.</summary>
        private GameSession ThereAndBack(SaveData data, Action<GameSession> check = null)
        {
            Later(false);
            for (int i = 0; i < 2; i++)
            {
                var small = Open(data);
                check?.Invoke(small);
                data = File(small);
            }
            Later(true);
            return Open(data);
        }

        private GameSession Player()
        {
            var session = GameSession.CreateNew(0, "Later", DateTime.UtcNow, db);
            foreach (var skill in db.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            return session;
        }

        [Test]
        public void WornGearThatIsNotKnownWaitsInTheBank()
        {
            var session = Player();
            var maul = db.FindItem("last_word_maul");
            var worn = new List<string> { maul.Id };
            session.Inventory.Add(maul.Id, 2); // one stays in the bank
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, maul));
            foreach (var piece in db.LaterItems.GroupBy(i => (i.EquipmentSkillId, i.EquipmentSlot)).Select(g => g.First()))
            {
                session.Inventory.Add(piece.Id, 1);
                Assert.IsTrue(session.Combat.TryEquipItem(piece.EquipmentSkillId, piece.EquipmentSlot, piece), piece.Id);
                worn.Add(piece.Id);
            }
            Assert.Greater(worn.Count, 12);
            var known = session.Equipment.All.Select(e => e.itemId).Except(worn).ToList();

            var back = ThereAndBack(File(session), small =>
            {
                foreach (string id in worn)
                {
                    Assert.IsNull(db.FindItem(id), id);
                    Assert.AreEqual(id == maul.Id ? 2 : 1, small.Inventory.Count(id), id);
                    Assert.IsFalse(small.Equipment.Wears(id), id);
                }
                CollectionAssert.AreEquivalent(known, small.Equipment.All.Select(e => e.itemId));
            });
            foreach (string id in worn) Assert.AreEqual(id == maul.Id ? 2 : 1, back.Inventory.Count(id), id);
            Assert.IsTrue(back.Combat.TryEquipItem("melee", EquipmentSlot.Tool, maul), "it can be worn again");
        }

        /// <summary>A piece that is known but has another place now came out of the bank as well, so it goes back there.</summary>
        [Test]
        public void WornGearThatFitsNoMoreIsInTheBank()
        {
            var data = File(Player());
            data.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Helmet, itemId = "worldheart_sword" });
            Assert.AreEqual(1, Open(data).Inventory.Count("worldheart_sword"));
        }

        /// <summary>Which potion, bait or arrows to use is a choice and no item: nothing is added to the bank, and the choice is there again later.</summary>
        [Test]
        public void AChoiceThatIsNotKnownIsKeptAndIsNoItem()
        {
            var data = File(Player());
            data.equipment.RemoveAll(e => e.slot == EquipmentSlot.Potion);
            data.equipment.Add(new EquipmentEntry { skillId = "combat", slot = EquipmentSlot.Potion, itemId = "potion_of_next_year" });
            var session = Open(data);
            Assert.AreEqual(0, session.Inventory.Count("potion_of_next_year"));
            Assert.AreEqual(1, File(session).equipment.Count(e => e.itemId == "potion_of_next_year"));
            session.Inventory.Add(GameSession.StarterPotionId, 1);
            Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, db.FindItem(GameSession.StarterPotionId), session.Inventory));
            Assert.AreEqual(GameSession.StarterPotionId, File(session).equipment.Single(e => e.slot == EquipmentSlot.Potion).itemId, "another choice takes its place");
        }

        [Test]
        public void MarksTabsAndSalesKeepWhatIsNotKnown()
        {
            var session = Player();
            foreach (string id in new[] { "wool", "wool_blanket", "last_word_maul" }) session.Inventory.Add(id, 9);
            session.Inventory.Marks.SetLocked("last_word_maul", true);
            session.Inventory.Marks.SetAutoSell("wool", true);
            var tab = session.BankTabs.Add("Mine");
            session.BankTabs.Move("wool_blanket", tab);
            session.BankTabs.Move("oak_logs", tab);
            Assert.IsTrue(session.SellItem("wool_blanket", 4, db));
            long price = session.SoldLately.All.Single(s => s.itemId == "wool_blanket").gold;

            var back = ThereAndBack(File(session));
            Assert.IsTrue(back.Inventory.IsLocked("last_word_maul"));
            Assert.IsTrue(back.Inventory.Marks.IsAutoSell("wool"));
            CollectionAssert.AreEqual(new[] { "wool_blanket", "oak_logs" }, back.BankTabs.All.Single().items);
            var sale = back.SoldLately.All.Single(s => s.itemId == "wool_blanket");
            Assert.AreEqual((4L, price), (sale.amount, sale.gold));
            Assert.IsTrue(back.BuyBack(sale, 4));
            Assert.AreEqual(9, back.Inventory.Count("wool_blanket"));
        }

        [Test]
        public void ARewardThatWasTakenIsNotPaidAgain()
        {
            var session = Player();
            var set = session.ItemSets.Find("gear.mining.found");
            foreach (string id in set.Pieces) session.Inventory.Add(id, 1);
            session.ItemSets.Check();
            Assert.Greater(session.ItemSets.Claim(set.Id), 0);
            var back = ThereAndBack(File(session), small => { small.ItemSets.Check(); Assert.AreEqual(small.ItemSets.All.Count(s => small.ItemSets.CanClaim(s.Id)), small.ItemSets.ReadyCount); });
            back.ItemSets.Check();
            Assert.IsTrue(back.ItemSets.IsClaimed(set.Id));
            Assert.AreEqual(0, back.ItemSets.Claim(set.Id));
        }

        [Test]
        public void TheRewardOfABountyThatIsNotKnownGoesToTheBank()
        {
            var session = Player();
            session.Bounties.Tick(DateTime.Now);
            var data = File(session);
            Assert.AreEqual(DailyBounties.Count, data.bounties.Count);
            var job = data.bounties[0];
            (job.progress, job.claimed, job.rewardItemId, job.rewardItemCount) = (job.goal, false, "wool", 12);
            data.bounties[0] = job;
            Later(false);
            var small = Open(data);
            Assert.IsTrue(small.Bounties.TryClaim(0));
            Assert.AreEqual(12, small.Inventory.Count("wool"));
            Assert.IsFalse(small.Bounties.TryClaim(0));
        }

        [Test]
        public void WishesOffersAndNewsKeepWhatIsNotKnown()
        {
            var session = Player();
            Assert.IsTrue(session.Requests.Ask("wool", 50));
            Assert.IsTrue(session.Requests.Ask("oak_logs", 20));
            session.Merchant.ForceAppear();
            var data = File(session);
            var piece = db.LaterItems.First(i => i.GearRarity == GearRarity.Legendary);
            data.merchantOffers.Insert(0, new MerchantOfferEntry { id = piece.Id, rarity = "LEGENDARY", detail = "", cost = 1000, units = 1, stock = 1 });
            data.gearUnseen.Add(piece.Id);

            var back = ThereAndBack(data, small =>
            {
                Assert.AreEqual("oak_logs", small.Requests.Own.Single().item);
                Assert.IsTrue(small.Merchant.Offers.All(o => o.Item != null));
                Assert.IsNull(small.TakeUnseenFind());
            });
            Assert.AreEqual(50, back.Requests.Own.Single(r => r.item == "wool").want);
            Assert.AreEqual(2, back.Requests.Own.Count);
            Assert.AreEqual(1000, back.Merchant.Offers.Single(o => o.Item.Id == piece.Id).GoldCost);
            Assert.AreEqual(piece.Id, back.TakeUnseenFind()?.Id);
            Assert.IsNull(back.TakeUnseenFind());

            // His next cart is a new one.
            Later(false);
            var gone = Open(data);
            gone.Merchant.ForceAppear();
            Assert.IsFalse(File(gone).merchantOffers.Any(o => o.id == piece.Id));
        }

        [Test]
        public void WhatWasPaidForWithMarksOrGoldStaysBought()
        {
            var data = File(Player());
            data.ownedLooks = new() { "moss", "hat_of_next_year" };
            data.contractGoods = new() { "good_of_next_year" };
            for (int i = 0; i < 2; i++)
            {
                var session = Open(data);
                Assert.IsFalse(session.Wardrobe.Owns("hat_of_next_year"));
                Assert.IsFalse(session.Wardrobe.Wear("hat_of_next_year"));
                data = File(session);
                CollectionAssert.IsSupersetOf(data.ownedLooks, new[] { "moss", "hat_of_next_year" });
                CollectionAssert.AllItemsAreUnique(data.ownedLooks);
                CollectionAssert.AreEqual(new[] { "good_of_next_year" }, data.contractGoods);
            }
        }

        private SkillAction Brew(string id) => db.Get(Cauldrons.SkillId).Actions.First(a => a.Item?.Id == id);

        private GameSession Brewer(SkillAction recipe, int potions)
        {
            var session = Player();
            foreach (var input in recipe.Ingredients) session.Inventory.Set(input.item.Id, 1000);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, potions));
            return session;
        }

        [Test]
        public void AFillingThatIsNotKnownWaitsForItsRecipe([Values("masters_tonic", "ramhorn_draught", "shellback_draught")] string id)
        {
            var recipe = Brew(id);
            var session = Brewer(recipe, 60);
            var filled = session.Cauldrons.All[0];
            session.Cauldrons.Tick(session.Cauldrons.SecondsPerRound(recipe) * 7.5, false);
            Assert.AreEqual(7, filled.RoundsDone);

            var back = ThereAndBack(File(session), small => Assert.AreEqual(CauldronState.Empty, small.Cauldrons.All[0].State));
            var again = back.Cauldrons.All[0];
            Assert.AreEqual((recipe, filled.Rounds, recipe), (again.Recipe, again.Rounds, again.LastRecipe));
            Assert.AreEqual(filled.Done, again.Done, 1e-3);
            Assert.AreEqual(1, File(back).cauldrons.Count(c => c.rounds > 0), "it is there once");
            Assert.AreEqual(CauldronAnswer.Done, back.Cauldrons.Collect(0));
            Assert.GreaterOrEqual(back.Inventory.Count(id), 7 * recipe.Quantity);
            foreach (var input in recipe.Ingredients) Assert.AreEqual(1000 - 7 * input.quantity, back.Inventory.Count(input.item.Id), input.item.Id);
            back.Cauldrons.Tick(1, false);
            Assert.IsTrue(back.Cauldrons.All.All(c => c.State == CauldronState.Empty), "and does not come a second time");
        }

        /// <summary>The small game brewed something else in the same cauldron: both fillings are there, one after the other.</summary>
        [Test]
        public void AFillingThatWaitsNeverTakesThePlaceOfAnother()
        {
            var recipe = Brew("masters_tonic");
            var data = File(Brewer(recipe, 60));
            Later(false);
            var small = Open(data);
            Assert.AreEqual(1, small.Cauldrons.Count);
            var other = Brew(GameSession.StarterPotionId);
            foreach (var input in other.Ingredients) small.Inventory.Set(input.item.Id, 1000);
            Assert.AreEqual(CauldronAnswer.Done, small.Cauldrons.Fill(0, other, 30));
            data = File(small);
            Later(true);
            for (int i = 0; i < 2; i++)
            {
                var full = Open(data);
                full.Cauldrons.Tick(1, false);
                Assert.AreEqual(other, full.Cauldrons.All[0].Recipe);
                data = File(full);
                CollectionAssert.AreEquivalent(new[] { recipe.Id, other.Id }, data.cauldrons.Where(c => c.rounds > 0).Select(c => c.recipe));
            }
            var back = Open(data);
            Assert.AreEqual(CauldronAnswer.Done, back.Cauldrons.Collect(0));
            back.Cauldrons.Tick(1, false);
            Assert.AreEqual(recipe, back.Cauldrons.All[0].Recipe);
            Assert.AreEqual(1, File(back).cauldrons.Count(c => c.rounds > 0));
        }

        [Test]
        public void ACompanionAndATrophyThatAreNotKnownStayInTheSave()
        {
            var data = File(Player());
            data.companionsFound = new() { "pet.mining", "pet.next_year" };
            data.raidTrophies = new() { "mirejaw", "boss_of_next_year" };
            for (int i = 0; i < 2; i++)
            {
                var session = Open(data);
                Assert.AreEqual((1, 1), (session.Companions.FoundCount, session.Raids.TrophyCount), "they do nothing here");
                data = File(session);
                CollectionAssert.AreEquivalent(new[] { "pet.mining", "pet.next_year" }, data.companionsFound);
                CollectionAssert.AreEquivalent(new[] { "mirejaw", "boss_of_next_year" }, data.raidTrophies);
            }
        }

        /// <summary>The second level of the inn asks for one good more with the new animals. What was given of it is still given afterwards, and is gone with the level.</summary>
        [Test]
        public void GiftsToTheTownThatAreNotAskedForStayGiven([Values(1, 30, 80)] int given)
        {
            var session = Player();
            session.Town.SetLevel("inn", 1);
            int last = session.Town.NextNeeds("inn").Count - 1;
            Assert.AreEqual(given, session.Town.Give("inn", last, given));
            var data = File(session);
            var town = ThereAndBack(data, small => Assert.AreEqual(last, small.Town.NextNeeds("inn").Count)).Town;
            Assert.AreEqual(given, town.Given("inn", last));
            for (int i = 0; i < last; i++) Assert.AreEqual(0, town.Given("inn", i), "nothing was given of the others");

            Later(false);
            var done = Open(data);
            for (int i = 0; i < last; i++) done.Town.Give("inn", i, done.Town.NextNeeds("inn")[i].Count);
            Assert.AreEqual(2, done.Town.GetLevel("inn"));
            Assert.IsEmpty(File(done).townDonations, "it belonged to the level that is reached now");
        }

        /// <summary>What was taken out of the game for good is not kept: it was sold when the save was opened.</summary>
        [Test]
        public void WhatIsRetiredIsStillSold()
        {
            var data = File(Player());
            data.equipment.RemoveAll(e => e.skillId == "melee");
            data.equipment.Add(new EquipmentEntry { skillId = "melee", slot = EquipmentSlot.Tool, itemId = "gold_sword" });
            data.lockedItemIds.Add("gold_sword");
            var session = Open(data);
            Assert.AreEqual((0L, data.gold + RetiredItems.ValueOf("gold_sword")), (session.Inventory.Count("gold_sword"), session.Gold));
            CollectionAssert.DoesNotContain(File(session).lockedItemIds, "gold_sword");
        }
    }
}
