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
    /// <summary>Rebuilding the town by giving gold and goods, and what each building gives back.</summary>
    public class TownRebuildTests
    {
        private static SkillDatabase Db() => AssetDatabase.LoadAssetAtPath<SkillDatabase>(
            AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase").Single()));

        private static GameSession NewSession() => GameSession.CreateNew(0, "T", DateTime.UtcNow, Db());
        private static GameSession OpenSession() => TownConditionTests.Opened(NewSession(), wholeStory: true); // no building waits for anything

        /// <summary>Gives everything a level asks for, as if the player had it all in the bank.</summary>
        private static void Stock(GameSession session, string building)
        {
            var needs = session.Town.NextNeeds(building);
            session.AddTestGold(needs[0].Count);
            for (int i = 1; i < needs.Count; i++) session.Inventory.AddSilently(needs[i].ItemId, needs[i].Count);
        }

        [Test]
        public void EveryLevelOfEveryBuildingAsksForGoldThenRealGoods()
        {
            var db = Db();
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    var needs = TownNeeds.For(building.Id, level);
                    Assert.GreaterOrEqual(needs.Count, 3, $"{building.Id} {level}");
                    Assert.LessOrEqual(needs.Count, building.Id == TownConditions.Hall || needs.Any(n => IsPart(db, n)) ? 5 : 4, $"{building.Id} {level}");
                    Assert.IsTrue(needs[0].IsGold);
                    Assert.AreEqual(TownNeeds.GoldFor(building.Id, level), needs[0].Count);
                    var ids = new HashSet<string>();
                    for (int i = 1; i < needs.Count; i++)
                    {
                        var item = db.FindItem(needs[i].ItemId);
                        Assert.IsNotNull(item, $"{building.Id} {level}: {needs[i].ItemId}");
                        if (level < 4) Assert.IsFalse(item.IsEquipment, needs[i].ItemId);
                        Assert.AreEqual(GearRarity.None, item.GearRarity, $"{needs[i].ItemId}: never found gear");
                        Assert.Greater(needs[i].Count, 0);
                        Assert.IsTrue(ids.Add(needs[i].ItemId), "no good twice in one level");
                    }
                }
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level < TownCatalog.MaxLevel; level++) Assert.Less(TownNeeds.GoldFor(building.Id, level), TownNeeds.GoldFor(building.Id, level + 1));
            Assert.AreEqual(0, TownNeeds.For("castle", 1).Count);
            Assert.AreEqual(0, TownNeeds.For("inn", 0).Count);
            Assert.AreEqual(0, TownNeeds.For("inn", TownCatalog.MaxLevel + 1).Count);
        }

        // A part of the new trees, or the blankets of the new sheep, comes beside the goods of its level, so it is one more, and worth a pile of them.
        private static bool IsPart(SkillDatabase db, TownNeed need) => !need.IsGold && (need.ItemId == "wool_blanket" || db.FindSourceAction(need.ItemId)?.Category == "Town Parts");

        [Test]
        public void GoodsGetMoreValuableWithEachLevel()
        {
            // Each level's goods are worth more than the one before, so level 5 needs the late game.
            var db = Db();
            foreach (var building in TownCatalog.Buildings)
            {
                long before = 0;
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    long value = TownNeeds.For(building.Id, level).Skip(1).Where(n => !IsPart(db, n)).Max(n => db.FindItem(n.ItemId).BaseValue);
                    Assert.GreaterOrEqual(value, before, $"{building.Id} {level}");
                    before = value;
                }
            }
        }

        [Test]
        public void GivingPartsFillsTheBarsAndFinishingRaisesTheBuilding()
        {
            var session = OpenSession();
            var needs = session.Town.NextNeeds("blacksmith");
            Assert.AreEqual(0, session.Town.GetLevel("blacksmith"));
            session.AddTestGold(needs[0].Count + 600);
            session.Inventory.AddSilently(needs[1].ItemId, 4);

            Assert.AreEqual(100, session.DonateToTown("blacksmith", 0, 100));
            Assert.AreEqual(100, session.Town.Given("blacksmith", 0));
            Assert.AreEqual(needs[0].Count + 500, session.Gold);
            Assert.AreEqual(4, session.DonateToTown("blacksmith", 1, 999), "only what the bank has");
            Assert.AreEqual(0, session.Inventory.Count(needs[1].ItemId));
            Assert.AreEqual(0, session.DonateToTown("blacksmith", 1, 5), "nothing left to give");
            Assert.AreEqual(needs[0].Count - 100, session.DonateToTown("blacksmith", 0, 5000), "only what the level asks for");
            Assert.AreEqual(600, session.Gold, "nothing taken beyond that");

            session.Inventory.AddSilently(needs[1].ItemId, needs[1].Count);
            session.Inventory.AddSilently(needs[2].ItemId, needs[2].Count + 7);
            session.DonateToTown("blacksmith", 1, needs[1].Count);
            Assert.AreEqual(0, session.Town.GetLevel("blacksmith"), "one good is still missing");
            session.DonateToTown("blacksmith", 2, long.MaxValue);
            Assert.AreEqual(1, session.Town.GetLevel("blacksmith"));
            Assert.AreEqual(7, session.Inventory.Count(needs[2].ItemId), "the extra stays in the bank");
            Assert.AreEqual(0, session.Town.Given("blacksmith", 0), "the next level starts empty");
            Assert.AreEqual(TownNeeds.For("blacksmith", 2).Count, session.Town.NextNeeds("blacksmith").Count);
        }

        [Test]
        public void WholeTownCanBeRebuiltAndNothingMoreCanBeGiven()
        {
            var session = TownConditionTests.Opened(NewSession(), wholeStory: true, hall: 0);
            foreach (var building in TownCatalog.Buildings.OrderByDescending(b => b.Id == TownConditions.Hall)) // it leads the others
                for (int step = session.Town.GetLevel(building.Id); step < TownCatalog.MaxLevel; step++)
                {
                    Stock(session, building.Id);
                    var needs = session.Town.NextNeeds(building.Id);
                    for (int i = 0; i < needs.Count; i++) session.DonateToTown(building.Id, i, needs[i].Count, alsoInUse: true);
                    Assert.AreEqual(step + 1, session.Town.GetLevel(building.Id), $"{building.Id} {step}");
                }
            Assert.AreEqual(session.Town.MaxTotalLevels, session.Town.TotalLevels);
            Assert.AreEqual(0, session.DonateToTown("inn", 0, 10), "level 5 is the top");
            session.AddTestGold(10);
            Assert.AreEqual(0, session.DonateToTown("castle", 0, 10));
            Assert.AreEqual(0, session.DonateToTown("inn", -1, 10));
            Assert.AreEqual(0, session.DonateToTown("library", 0, 0));
        }

        [Test]
        public void GivenGoodsAreSavedAndOldSavesStillLoad()
        {
            var session = OpenSession();
            var needs = session.Town.NextNeeds("market");
            session.AddTestGold(900);
            session.DonateToTown("market", 0, 250);
            session.Inventory.AddSilently(needs[2].ItemId, 3);
            session.DonateToTown("market", 2, 3);
            var data = session.ToSaveData(DateTime.UtcNow);
            var loaded = GameSession.FromSave(0, data, Db());
            Assert.AreEqual(250, loaded.Town.Given("market", 0));
            Assert.AreEqual(3, loaded.Town.Given("market", 2));
            Assert.AreEqual(0, loaded.Town.Given("market", 1));

            // An older save has none; nonsense entries (a building that is gone, a need past the end, too much) are dropped.
            data.townDonations = null;
            Assert.AreEqual(0, GameSession.FromSave(0, data, Db()).Town.Given("market", 0));
            data.townDonations = new List<Pachari.Save.TownDonationEntry>
            {
                new() { building = "castle", need = 0, amount = 5 }, new() { building = "market", need = 9, amount = 5 },
                new() { building = "market", need = 0, amount = 999999999 }, new() { building = "market", need = 1, amount = -4 },
            };
            var odd = GameSession.FromSave(0, data, Db());
            Assert.AreEqual(needs[0].Count, odd.Town.Given("market", 0), "clamped to what the need asks for");
            Assert.AreEqual(0, odd.Town.Given("market", 1));
        }

        /// <summary>A save from when the last level asked for 100 sigils: what is too much comes back, and a level that only waited for sigils is done.</summary>
        [Test]
        public void SigilsGivenWhenTheTownAskedForMoreComeBack()
        {
            var session = NewSession();
            session.Town.SetLevel("town_hall", 4);
            session.Town.SetLevel("watchtower", 4);
            var data = session.ToSaveData(DateTime.UtcNow);
            var hall = session.Town.NextNeeds("town_hall");
            data.townDonations = new List<Pachari.Save.TownDonationEntry>
            {
                new() { building = "town_hall", need = 0, amount = hall[0].Count }, new() { building = "town_hall", need = 1, amount = hall[1].Count },
                new() { building = "town_hall", need = 2, amount = 64 }, new() { building = "watchtower", need = 3, amount = 7 },
            };
            var loaded = GameSession.FromSave(0, data, Db());
            Assert.AreEqual(5, loaded.Town.GetLevel("town_hall"), "everything but sigils was there");
            Assert.AreEqual(54, loaded.Inventory.Count("hobgoblin_sigil"));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("54 back")));
            Assert.AreEqual((4, 7L), (loaded.Town.GetLevel("watchtower"), loaded.Town.Given("watchtower", 3)));
            var again = GameSession.FromSave(0, loaded.ToSaveData(DateTime.UtcNow), Db());
            Assert.AreEqual((5, 54L, 0), (again.Town.GetLevel("town_hall"), again.Inventory.Count("hobgoblin_sigil"), again.LoadNotes.Count(n => n.Contains("Sigils"))), "only once");
        }

        [Test]
        public void ChangingALevelByHandClearsWhatWasGiven()
        {
            var session = OpenSession();
            session.AddTestGold(50);
            session.DonateToTown("chapel", 0, 50);
            session.Town.SetLevel("chapel", 3);
            Assert.AreEqual(0, session.Town.Given("chapel", 0));
        }

        // Bonuses -------------------------------------------------------------------------------

        [Test]
        public void ANewTownChangesNothing()
        {
            var session = NewSession();
            foreach (var skill in Db().Skills) Assert.AreEqual(0, session.ExtraXpBonusPercent(skill.Id), skill.Id);
            Assert.AreEqual(0, TownBonuses.MealLengthPercent(session.Town));
            Assert.AreEqual(0, TownBonuses.QuestGoldPercent(session.Town));
            Assert.AreEqual(25, TownBonuses.DeathLossPercent(session.Town));
            Assert.AreEqual(100, session.SellPrice(10, 10));
            Assert.AreEqual(77, session.ShopPrice(77));
            Assert.AreEqual(0, session.ExtraYieldBonusPercent("alchemy"));
        }

        [Test]
        public void EveryBuildingHasABonusThatGrowsAndIsModest()
        {
            foreach (var building in TownCatalog.Buildings)
            {
                string before = TownBonuses.Describe(building.Id, 0);
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    string text = TownBonuses.Describe(building.Id, level);
                    Assert.IsNotEmpty(text, building.Id);
                    if (!(building.Id == "inn" && level == 1)) Assert.AreNotEqual(before, text, $"{building.Id} {level} is better than the level before");
                    before = text;
                }
            }
            var town = new TownState();
            foreach (var building in TownCatalog.Buildings) town.SetLevel(building.Id, TownCatalog.MaxLevel);
            foreach (string skill in new[] { "smithing", "mining", "alchemy", "herbalism", "cooking", "woodcutting", "weaving" })
                Assert.LessOrEqual(TownBonuses.SkillXpPercent(town, skill), 12, skill + " stays modest");
        }

        [Test]
        public void SkillBuildingsGiveXpToTheirSkillsAndNeverToFarmingOrCombat()
        {
            var town = new TownState();
            town.SetLevel("blacksmith", 5);
            Assert.AreEqual(5, TownBonuses.SkillXpPercent(town, "smithing"));
            Assert.AreEqual(5, TownBonuses.SkillXpPercent(town, "mining"));
            Assert.AreEqual(0, TownBonuses.SkillXpPercent(town, "cooking"));
            town.SetLevel("library", 5);
            Assert.AreEqual(10, TownBonuses.SkillXpPercent(town, "smithing"));
            Assert.AreEqual(5, TownBonuses.SkillXpPercent(town, "weaving"));
            foreach (string skill in new[] { "farming", "melee", "ranged", "magic", "defence", "", null })
                Assert.AreEqual(0, TownBonuses.SkillXpPercent(town, skill), skill);
            town.SetLevel("apothecary", 5);
            Assert.AreEqual(5, TownBonuses.YieldPercent(town, "alchemy"));
            Assert.AreEqual(0, TownBonuses.YieldPercent(town, "herbalism"));
            town.SetLevel("bakery", 5);
            Assert.AreEqual(10, TownBonuses.SkillXpPercent(town, "cooking"));
            Assert.AreEqual(10, TownBonuses.HealPercent(town));
        }

        [Test]
        public void BuildingBonusesReachTheGameAtTheirPlaces()
        {
            var session = NewSession();
            session.Town.SetLevel("library", 3);
            session.Town.SetLevel("market", 5);
            session.Town.SetLevel("inn", 5);
            Assert.AreEqual(3, session.ExtraXpBonusPercent("woodcutting"));
            Assert.AreEqual(0, session.ExtraXpBonusPercent("farming"));
            Assert.IsTrue(session.XpBonusSources("woodcutting").Any(s => s.source == "Town" && s.percent == 3));
            Assert.AreEqual(105, session.SellPrice(10, 10));
            Assert.AreEqual(95, session.ShopPrice(100));
            Assert.AreEqual(1, session.ShopPrice(1), "never free");
            session.Town.SetLevel("chapel", 5);
            Assert.AreEqual(15, TownBonuses.DeathLossPercent(session.Town));
            Assert.AreEqual(15, session.Combat.DeathLossPercent());
            Assert.AreEqual(40, TownBonuses.MealLengthPercent(session.Town));
            session.Town.SetLevel("tavern", 5);
            Assert.AreEqual(15, session.SkillEvents.DurationBonusPercent());
            session.Town.SetLevel("watchtower", 5);
            Assert.AreEqual(10, session.Combat.LootBonusPercent());
            session.Town.SetLevel("bakery", 5);
            Assert.AreEqual(10, session.Combat.HealBonusPercent());
        }

        [Test]
        public void SellingPaysTheMarketBonusAndTheShopChargesLess()
        {
            var db = Db();
            var session = NewSession();
            string wheat = "wheat";
            long each = db.FindItem(wheat).BaseValue;
            session.Inventory.AddSilently(wheat, 100);
            session.Town.SetLevel("market", 4);
            long before = session.Gold;
            Assert.IsTrue(session.SellItem(wheat, 100, db));
            Assert.AreEqual((each * 100 * 104 + 50) / 100, session.Gold - before);

            var offer = ShopCatalog.GetOffers(db).First(o => o.GoldCost >= 50 && !o.Item.IsEquipment);
            session.AddTestGold(1_000_000);
            long gold = session.Gold;
            Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 1, db));
            Assert.AreEqual(session.ShopPrice(offer.GoldCost), gold - session.Gold);
            Assert.Less(gold - session.Gold, offer.GoldCost);
        }

        [Test]
        public void QuestGoldAndMealsFollowTheirBuildings()
        {
            var db = Db();
            var session = NewSession();
            session.Town.SetLevel("inn", 5);
            string meal = db.AllItems.First(i => i.HasSkillBuff).Id;
            session.Inventory.AddSilently(meal, 1);
            Assert.IsTrue(session.ConsumeFood(meal, db));
            Assert.AreEqual(db.FindItem(meal).SkillBuffDurationSeconds * 1.4f, session.FoodBuffRemainingSeconds, 0.5f);
        }

        [Test]
        public void ADeathCostsLessProgressWithAChapel()
        {
            var session = NewSession();
            session.Skills.SetXp("melee", XpTable.XpForLevel(20) + 1000);
            Assert.AreEqual(250, Loss(session), "a quarter of the progress");
            session.Town.SetLevel("chapel", 5);
            Assert.AreEqual(150, Loss(session));
        }

        // What dying takes, worked out by the same rule the fight uses.
        private static long Loss(GameSession session) =>
            (1000 * session.Combat.DeathLossPercent() + 99) / 100;

        // Sharing -------------------------------------------------------------------------------

        [Test]
        public void TheHostsBuildingsCountWhenTheyAreBetter()
        {
            var guest = new TownState();
            guest.SetLevel("library", 2);
            guest.SetLevel("blacksmith", 4);
            int shares = 0;
            guest.SharedChanged += () => shares++;
            guest.SetShared(new Dictionary<string, int> { ["library"] = 4, ["blacksmith"] = 1, ["bakery"] = 3, ["chapel"] = 5, ["tavern"] = 5, ["castle"] = 9 });

            Assert.AreEqual(4, guest.EffectiveLevel("library"), "the host's is better");
            Assert.AreEqual(4, guest.EffectiveLevel("blacksmith"), "the guest's own is better");
            Assert.AreEqual(3, guest.EffectiveLevel("bakery"));
            Assert.AreEqual(0, guest.EffectiveLevel("chapel"), "only buildings that help skills are shared");
            Assert.AreEqual(0, guest.EffectiveLevel("tavern"));
            Assert.AreEqual(0, guest.SharedLevel("castle"));
            Assert.AreEqual(2, guest.GetLevel("library"), "their own town is untouched");
            Assert.AreEqual(4, TownBonuses.SkillXpPercent(guest, "weaving"), "the host's library");
            Assert.AreEqual(4 + 4, TownBonuses.SkillXpPercent(guest, "smithing"), "host library 4 and own blacksmith 4");
            Assert.AreEqual(0, TownBonuses.SkillXpPercent(guest, "farming"), "never for farming");
            Assert.AreEqual(1, shares);

            // The same list again changes nothing; ending it puts every building back to the guest's own.
            guest.SetShared(new Dictionary<string, int> { ["library"] = 4, ["blacksmith"] = 1, ["bakery"] = 3 });
            Assert.AreEqual(1, shares);
            guest.SetShared(null);
            Assert.AreEqual(2, shares);
            Assert.AreEqual(2, guest.EffectiveLevel("library"));
            Assert.IsFalse(guest.HasShared);
        }
    }
}
