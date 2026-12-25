using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>What spares a gatherer and crafter clicks: a whole shop set, the spare work gear, gathering for a recipe, and the way to a fighting level.</summary>
    public class CrafterComfortTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Crafter", DateTime.UtcNow, database);
        }

        private void Level(string skillId, int level) => session.Skills.SetXp(skillId, XpTable.XpForLevel(level));
        private ShopTab Tab(string skillId) => ShopTabs.Find(database, skillId);
        private void Have(string itemId, long count) => session.Inventory.Set(itemId, count);

        private void GoldIs(long gold)
        {
            Assert.IsTrue(session.TakeGold(session.Gold));
            session.GiveGold(gold);
            Assert.AreEqual(gold, session.Gold);
        }

        // ---- The shop set ----

        [Test] public void OneClickBuysTheWholeSetAndPutsItOn() => Cases.Run(this);
        [Case("mining")]
        [Case("smithing")]
        [Case("melee")]
        [Case("magic")]
        private void OneClickBuysTheWholeSetAndPutsItOn(string skillId)
        {
            Level(skillId, 20);
            Level("defence", 20);
            var tab = Tab(skillId);
            long price = tab.Gear.Sum(o => (long)session.ShopPrice(o.GoldCost));
            foreach (var slot in tab.Gear.Select(o => o.Item.EquipmentSlot).Distinct()) session.Equipment.Unequip(skillId, slot, session.Inventory);
            GoldIs(price + 5);
            var set = ShopSet.For(session, database, tab);
            Assert.AreEqual((tab.Gear.Count, price), (set.Payable.Count, set.Gold));
            Assert.AreEqual(tab.Gear.Count, set.Buy(session, database, tab.Skill));
            Assert.AreEqual(5, session.Gold);
            foreach (var offer in tab.Gear)
            {
                Assert.AreEqual(offer.Item.Id, session.Equipment.GetItemId(skillId, offer.Item.EquipmentSlot));
                Assert.AreEqual(0, session.Inventory.Count(offer.Item.Id));
            }
            Assert.IsEmpty(ShopSet.For(session, database, tab).Missing);
        }

        [Test]
        public void OnlyWhatIsMissingAndCanBePaidIsBought()
        {
            Level("mining", 20);
            var tab = Tab("mining");
            GoldIs(10_000);
            Assert.IsTrue(session.BuyShopOffer(tab.Gear[0].Item.Id, 1, database), "one lies in the bank already");
            var prices = tab.Gear.Skip(1).Select(o => (long)session.ShopPrice(o.GoldCost)).OrderBy(p => p).ToList();
            GoldIs(prices[0] + prices[1] + prices[2] - 1);
            var set = ShopSet.For(session, database, tab);
            Assert.AreEqual((tab.Gear.Count - 1, 2, prices[0] + prices[1]), (set.Missing.Count, set.Payable.Count, set.Gold));
            Assert.AreEqual(3, set.Buy(session, database, tab.Skill), "the one from the bank is put on, too");
            Assert.AreEqual(prices[2] - 1, session.Gold);
            Assert.IsTrue(session.Equipment.Wears(tab.Gear[0].Item.Id));
            GoldIs(0);
            set = ShopSet.For(session, database, tab);
            Assert.AreEqual((tab.Gear.Count - 3, 0, 0), (set.Missing.Count, set.Payable.Count, set.Lying.Count));
        }

        [Test]
        public void APieceWorseThanTheWornOneIsLeftOut()
        {
            Level("mining", 99);
            var tab = Tab("mining");
            var kit = tab.Gear.First(o => o.Item.EquipmentSlot == EquipmentSlot.Helmet).Item;
            var better = database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == "mining" && i.EquipmentSlot == EquipmentSlot.Helmet).OrderByDescending(SkillGear.Worth).First();
            Have(better.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip("mining", EquipmentSlot.Helmet, better, session.Inventory, 99));
            GoldIs(100000);
            var set = ShopSet.For(session, database, tab);
            Assert.IsFalse(set.Missing.Any(o => o.Item == kit));
            Assert.AreEqual(tab.Gear.Count - 1, set.Buy(session, database, tab.Skill));
            Assert.AreEqual(better.Id, session.Equipment.GetItemId("mining", EquipmentSlot.Helmet));
        }

        [Test]
        public void AFullBankBuysNothing()
        {
            Level("mining", 20);
            GoldIs(20_000);
            foreach (var item in database.AllItems.Where(i => !i.Id.EndsWith("_kit"))) { if (session.Inventory.IsFull) break; session.Inventory.Add(item.Id, 1); }
            Assert.IsTrue(session.Inventory.IsFull);
            Assert.AreEqual(0, ShopSet.For(session, database, Tab("mining")).Buy(session, database, database.Get("mining")));
            Assert.AreEqual(20_000, session.Gold);
        }

        // ---- The spare work gear ----

        private ItemDefinition[] MiningHelmets(GearRarity rarity) => database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == "mining" && i.EquipmentSlot == EquipmentSlot.Helmet && i.GearRarity == rarity && i.BaseValue > 0)
            .OrderByDescending(SkillGear.Worth).ToArray();

        private long SpareOf(string itemId) => SpareGear.Find(session, database).FirstOrDefault(s => s.Item.Id == itemId)?.Count ?? 0;

        /// <summary>Every piece was found once, so all journal sets of gear are done and ask for nothing.</summary>
        private void AllSetsDone()
        {
            foreach (var item in database.AllItems) session.Statistics.RecordFound(item.Id);
            session.ItemSets.Check();
            Assert.IsTrue(session.ItemSets.All.Where(s => s.Kind == SetKind.Items).All(s => session.ItemSets.IsFinished(s.Id)));
        }

        [Test]
        public void TheBestOfASlotStaysAndTheRestIsSpare()
        {
            AllSetsDone();
            Level("mining", 99);
            var rare = MiningHelmets(GearRarity.Rare)[0];
            var plain = MiningHelmets(GearRarity.None).Last();
            Have(rare.Id, 3);
            Have(plain.Id, 4);
            Assert.AreEqual((2L, 4L), (SpareOf(rare.Id), SpareOf(plain.Id)), "one of the best stays");
            Assert.IsTrue(session.Equipment.TryEquip("mining", EquipmentSlot.Helmet, rare, session.Inventory, 99));
            Assert.AreEqual(2, SpareOf(rare.Id), "the worn one is the one that stays");
        }

        [Test]
        public void GearForLaterLevelsStays()
        {
            AllSetsDone();
            var pieces = database.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == "mining" && i.RequiredSkillLevel > 1 && i.BaseValue > 0 && i.GearRarity != GearRarity.Legendary && i.ToolTier == 0)
                .GroupBy(i => (i.EquipmentSlot, i.GearRarity)).Select(g => g.OrderBy(i => i.RequiredSkillLevel).ToArray())
                .First(g => g[^1].RequiredSkillLevel > g[0].RequiredSkillLevel && SkillGear.Worth(g[^1]) > SkillGear.Worth(g[0]) && g[0].GearSetId != g[^1].GearSetId | string.IsNullOrEmpty(g[0].GearSetId));
            var (soon, late) = (pieces[0], pieces[^1]);
            Have(soon.Id, 2);
            Have(late.Id, 2);
            Level("mining", 1);
            Assert.AreEqual((1L, 1L), (SpareOf(soon.Id), SpareOf(late.Id)));
            Level("mining", 99);
            Assert.AreEqual((2L, 1L), (SpareOf(soon.Id), SpareOf(late.Id)));
        }

        [Test]
        public void LockedLegendaryAndSetPiecesStay()
        {
            Level("mining", 99);
            var legendary = database.AllItems.First(i => i.GearRarity == GearRarity.Legendary && database.Get(i.EquipmentSkillId)?.Group is SkillGroup.Gathering or SkillGroup.Crafting && i.IsEquipment);
            Have(legendary.Id, 3);
            Assert.AreEqual(0, SpareOf(legendary.Id), "every legendary stays");

            var best = MiningHelmets(GearRarity.Rare)[0];
            var plain = MiningHelmets(GearRarity.None).Last();
            Have(best.Id, 1);
            Have(plain.Id, 5);
            bool inSet = session.ItemSets.All.Any(s => s.Kind == SetKind.Items && !session.ItemSets.IsFinished(s.Id) && s.Pieces.Contains(plain.Id));
            Assert.AreEqual(inSet ? 4 : 5, SpareOf(plain.Id), "one stays for a journal set that is not complete");
            session.Inventory.Marks.SetLocked(plain.Id, true);
            Assert.AreEqual(0, SpareOf(plain.Id));
        }

        [Test]
        public void OneOfEveryPieceForAnOpenJournalSetStays()
        {
            Level("mining", 99);
            Level("smithing", 99);
            foreach (var set in session.ItemSets.All.Where(s => s.Kind == SetKind.Items))
                foreach (var item in set.Pieces.Select(database.FindItem).Where(i => i.IsEquipment && !i.IsBait && i.GearRarity != GearRarity.Legendary && database.Get(i.EquipmentSkillId)?.Group is SkillGroup.Gathering or SkillGroup.Crafting))
                {
                    Have(item.Id, 2);
                    Assert.LessOrEqual(SpareOf(item.Id), 1, $"{item.Id} for {set.Name}");
                    Have(item.Id, 0);
                }
        }

        [Test]
        public void SellingPaysWhatTheListSaysAndTouchesNothingElse()
        {
            AllSetsDone();
            Level("mining", 99);
            var best = MiningHelmets(GearRarity.Rare)[0];
            var plain = MiningHelmets(GearRarity.None).Last();
            var sword = database.AllItems.First(i => i.IsEquipment && i.EquipmentSkillId == "melee" && i.BaseValue > 0);
            Have(best.Id, 2);
            Have(plain.Id, 3);
            Have(sword.Id, 5);
            Have("coal", 100);
            GoldIs(0);
            var spare = SpareGear.Find(session, database);
            CollectionAssert.AreEquivalent(new[] { best.Id, plain.Id }, spare.Select(s => s.Item.Id));
            var sold = SpareGear.Sell(session, database, spare);
            Assert.AreEqual((4L, spare.Sum(s => s.Gold)), sold);
            Assert.AreEqual(sold.gold, session.Gold);
            Assert.AreEqual((1L, 0L, 5L, 100L), (session.Inventory.Count(best.Id), session.Inventory.Count(plain.Id), session.Inventory.Count(sword.Id), session.Inventory.Count("coal")));
            Assert.AreEqual((0L, 0L), SpareGear.Sell(session, database, spare), "an old list sells nothing twice");
            Assert.AreEqual(2, session.SoldLately.All.Count, "each can be bought back");
        }

        // ---- Gathering for a recipe ----

        [Test]
        public void CoalHasOnePlaceAndIronOreHasMore()
        {
            foreach (var skill in database.Skills) Level(skill.Id, 60);
            Assert.AreEqual("coal", ItemRoutes.OnlyWork(session, database, database.FindItem("coal"))?.Item.Id);
            Assert.IsNull(ItemRoutes.OnlyWork(session, database, database.FindItem("iron_bar")), "what is made at a bench is not gathered");
            foreach (var item in database.AllItems)
                if (ItemRoutes.OnlyWork(session, database, item) is { } work)
                    Assert.AreEqual((SkillGroup.Gathering, item), (work.Skill.Group, work.Item));
        }

        [Test]
        public void AWorkThatIsNotOpenYetIsNoPlace()
        {
            Assert.IsNull(ItemRoutes.OnlyWork(session, database, database.FindItem("coal")));
        }

        // ---- The fighting level a quest waits for ----

        [Test]
        public void ANewFighterIsToldHowShortTheWayIs()
        {
            var way = NextSteps.WayToFight(session, database, "melee", 8);
            Assert.AreEqual(SearchGroup.Areas, way.Value.link.Group);
            StringAssert.StartsWith("Put on a weapon", way.Value.text, "with bare hands it is no use");
            var sword = database.AllItems.Where(i => i.Fits("melee", EquipmentSlot.Tool) && i.CombatPower > 0 && i.GearRarity == GearRarity.None).OrderBy(i => i.CombatPower).First();
            Have(sword.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, sword));
            GoldIs(1000);
            ShopSet.For(session, database, Tab("melee")).Buy(session, database, database.Get("melee"));
            way = NextSteps.WayToFight(session, database, "melee", 8);
            StringAssert.StartsWith("About ", way.Value.text);
            var plan = session.Combat.WayToLevel("melee", 8).Value;
            UnityEngine.Debug.Log($"{way.Value.text}: {plan.enemy.DisplayName}, {plan.seconds:0} s");
            Assert.Less(plan.seconds, 3600);
            Assert.IsFalse(session.Combat.IsActive, "asking starts no fight");
            Assert.IsNull(session.Combat.CurrentEnemy);
            Assert.IsNull(NextSteps.WayToFight(session, database, "mining", 8), "only fights");
            Level("melee", 8);
            Assert.IsNull(session.Combat.WayToLevel("melee", 8), "nothing to do any more");
        }

        [Test]
        public void TheWayOpensInTheStyleItsTimeIsFor()
        {
            foreach (string style in new[] { "ranged", "magic", "melee" })
                Assert.AreEqual(style, NextSteps.WayToFight(session, database, style, 8).Value.link.Style);
        }

        [Test]
        public void AskingForTheWayDoesNotTouchARunningFight()
        {
            var area = database.CombatAreas.First(a => a.Id == "goblin_forest");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            var before = (session.Combat.CurrentEnemy, session.Combat.PlayerHealth, session.Combat.ActiveSkillId, session.Combat.IsActive, session.Combat.EstimatedKillsPerHour);
            Assert.IsNotNull(session.Combat.WayToLevel("ranged", 5) ?? session.Combat.WayToLevel("melee", 5));
            Assert.AreEqual(before, (session.Combat.CurrentEnemy, session.Combat.PlayerHealth, session.Combat.ActiveSkillId, session.Combat.IsActive, session.Combat.EstimatedKillsPerHour));
        }

        [Test] public void ATimeIsSaidInWords() => Cases.Run(this);
        [Case(20, "1 minute")]
        [Case(601, "11 minutes")]
        [Case(7000, "2 hours")]
        private void ATimeIsSaidInWords(double seconds, string words) => Assert.AreEqual(words, NextSteps.InWords(seconds));

        // ---- Asking friends ----

        [Test]
        public void SomebodyWhoNeverMetAnybodyKnowsNobody()
        {
            Assert.IsFalse(session.Requests.KnowsSomebody);
            session.Friends.Remember(FriendCard.Of(session, database), DateTime.UtcNow);
            Assert.IsFalse(session.Requests.KnowsSomebody, "the own card is no friend");
            var friend = GameSession.CreateNew(1, "Friend", DateTime.UtcNow, database);
            session.Friends.Remember(FriendCard.Of(friend, database), DateTime.UtcNow);
            Assert.IsTrue(session.Requests.KnowsSomebody);
        }
    }
}
