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
    /// <summary>
    /// Where uncommon, rare and legendary gear comes from and how often. The targets for a busy player: an uncommon piece
    /// every 1 to 2 hours, a rare one about every 10 hours, a legendary one about every 60 to 100 hours.
    /// </summary>
    public class GearFindTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static GameSession Player(int level = 99)
        {
            var session = GameSession.CreateNew(0, "Finder", DateTime.UtcNow, Database()).WithoutPetLuck();
            foreach (var skill in Database().Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            session.GearDice = new Random(11);
            session.Runner.Random = new Random(11);
            return session;
        }

        [Test]
        public void EveryPieceHasAPlaceItComesFromAndThePlacesSayIt()
        {
            var db = Database();
            var player = Player();
            var recipes = new HashSet<ItemDefinition>(db.Skills.SelectMany(s => s.Actions).Where(a => a.MakesSpecialGear).Select(a => a.Item));
            foreach (var piece in db.AllItems.Where(i => i.GearRarity != GearRarity.None))
            {
                if (!GearFinds.IsFound(piece)) { Assert.IsTrue(recipes.Contains(piece), $"{piece.DisplayName} has a recipe"); continue; }
                Assert.IsFalse(recipes.Contains(piece), $"{piece.DisplayName} is found, not made");
                if (GearFinds.IsOnlyFromFights(piece)) IsWonInFightsAndNowhereElse(db, piece);
                else CollectionAssert.Contains(GearFinds.Pool(db, piece.EquipmentSkillId, piece.GearRarity), piece);
                var places = GearFinds.PlacesOf(piece, db);
                Assert.GreaterOrEqual(places.Count, 3, piece.DisplayName);
                foreach (var (_, detail) in places) Assert.IsNotEmpty(detail);
                Assert.IsNotNull(ItemPlaces.Find(player, db, piece.Id), $"{piece.DisplayName} is in the item's place list");
            }
        }

        // It is in no pool of work, it really comes out of a fight, a treasure map and the Peddler's bag, and the item page names those three and no work.
        private static void IsWonInFightsAndNowhereElse(SkillDatabase db, ItemDefinition piece)
        {
            foreach (string owner in new[] { piece.EquipmentSkillId, GearFinds.AnyWork, GearFinds.Fighters })
                CollectionAssert.DoesNotContain(GearFinds.Pool(db, owner, piece.GearRarity), piece, $"{piece.DisplayName}, {owner}");
            var random = new Random(7);
            bool Has(ItemDefinition other) => other != piece; // the only one that is missing
            var odds = new GearOdds(0, 100, 0);
            Assert.IsTrue(Enumerable.Range(0, 100).Any(_ => GearFinds.Roll(odds, GearFinds.AnyWork, db, random, true, Has) == piece), $"{piece.DisplayName} drops in a fight");
            Assert.IsTrue(Enumerable.Range(0, 100).Any(_ => GearFinds.Roll(odds, GearFinds.AnyWork, db, random, false, Has) == piece), $"{piece.DisplayName} lies in a treasure chest");
            Assert.IsTrue(Enumerable.Range(0, 1000).Any(_ => GearFinds.MerchantPiece(db, random.Next, Has) == piece), $"{piece.DisplayName} is in the Peddler's bag");
            var places = GearFinds.PlacesOf(piece, db).Select(p => p.place).ToList();
            CollectionAssert.IsSubsetOf(new[] { "Dungeon chests", "Golden enemies", "Raid bosses", "Endless Tower", "Treasure maps", "Gloam Peddler" }, places, piece.DisplayName);
            CollectionAssert.IsEmpty(places.Intersect(db.Skills.Select(s => s.DisplayName).Append("Geodes").Append("Hollow Logs")), piece.DisplayName);
        }

        /// <summary>A hunter finds as much as a herbalist in the same time, and more once there are more kinds for him (NewWorkGear): nine small ones instead of six, and seven rare and legendary ones.</summary>
        [Test]
        public void HuntingFindsItsGearWhileWorking()
        {
            var db = Database();
            GearOdds AnHour(string skill) { var action = db.Get(skill).Actions.First(a => a != null && !a.IsOneOff); return GearFinds.WithLater(GearFinds.ForAction(action), skill, db).Times(3600 / action.Duration); }
            foreach (var (rarity, more) in new[] { (GearRarity.Uncommon, 9 / 6.0), (GearRarity.Rare, 7 / 6.0), (GearRarity.Legendary, 7 / 6.0) })
            {
                Assert.AreEqual(AnHour("herbalism").Of(rarity) * (NewWorkGear.IsOn ? more : 1), AnHour("hunting").Of(rarity), 1e-6, rarity.ToString());
                CollectionAssert.Contains(GearFinds.PlacesOf(GearFinds.Pool(db, "hunting", rarity)[0], db).Select(p => p.place), "Hunting");
            }
        }

        /// <summary>Half of the gear in a geode is for Mining and half of that in a hollow log for Woodcutting. The other half is for any skill, those two as well.
        /// Later kinds come on top (NewWorkGear), and more of those are for their own skill.</summary>
        [Test]
        public void HalfOfTheGearInGeodesAndHollowLogsIsForTheirOwnSkill()
        {
            foreach (string id in new[] { "starlit_geode", "glowing_hollow_log" })
            {
                var session = Player(); // a new bank each time: the gear of so many fills every slot
                Assert.IsTrue(session.Inventory.AddSilently(id, 20_000), id);
                var opening = session.Open(id, 20_000);
                Assert.AreEqual(20_000, opening.Count, id);
                var gear = opening.Gear;
                double own = gear.Count(g => g.EquipmentSkillId == GearFinds.WorkFindOf(id).SkillId) / (double)gear.Count;
                Assert.AreEqual(NewWorkGear.IsOn ? .61 : .5 + .5 / 13, own, .05, id);
                Assert.AreEqual(13, gear.Select(g => g.EquipmentSkillId).Distinct().Count(), id);
                Assert.AreEqual(GearFinds.OpeningNow(GearFinds.WorkFindOf(id).SkillId, Database()).Total * 200, gear.Count, 200, "as many as the page says");
            }
        }

        [Test]
        public void MiningAndWoodcuttingTurnUpSomethingToOpenOncePerHundredRounds()
        {
            var db = Database();
            foreach (string skill in new[] { "mining", "woodcutting" })
                foreach (var action in db.Get(skill).Actions.Where(a => a != null && !a.IsSupply))
                {
                    var find = GearFinds.WorkFindFor(skill, action.RequiredLevel);
                    var drop = action.ChanceDrops.Single(d => GearFinds.WorkFindOf(d.item?.Id) != null);
                    Assert.AreEqual(find.Id, drop.item.Id, action.DisplayName);
                    Assert.AreEqual(1f, drop.chancePercent, .001f, action.DisplayName);
                }
        }

        [Test]
        public void OnlyDeepWatersGiveGearAndLowOnesNoLegendary()
        {
            var waters = Database().Get("fishing").Actions.Where(a => a.CatchesFromTool).ToList();
            Assert.IsTrue(waters.Any(w => !GearFinds.ForWater(w).IsNone));
            foreach (var water in waters)
            {
                var odds = GearFinds.ForWater(water);
                if (!water.IsDeepSpot) Assert.IsTrue(odds.IsNone, water.DisplayName);
                if (water.RequiredLevel < 50) Assert.AreEqual(0, odds.Legendary, water.DisplayName);
            }
            Assert.IsTrue(waters.Any(w => GearFinds.ForWater(w).Legendary > 0));
        }

        /// <summary>Plays hours of one action and counts what turns up, geodes and logs opened at once.</summary>
        internal static double[] PerHour(SkillAction action, int hours, int level = 99, Action<ItemDefinition> found = null)
        {
            var db = Database();
            var session = Player(level);
            var counts = new double[4];
            session.GearFound += piece => { counts[(int)piece.GearRarity]++; found?.Invoke(piece); };
            if (action.CatchesFromTool)
            {
                var rod = db.Get("fishing").EquipmentItems.Where(i => i.IsFishingRod && i.RequiredSkillLevel <= level).OrderByDescending(i => i.ToolTier).First();
                session.Inventory.AddSilently(rod.Id, 1);
                Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, session.Inventory, 99));
            }
            foreach (var input in action.Ingredients) session.Inventory.AddSilently(input.item.Id, 1_000_000_000);
            Assert.IsTrue(session.Runner.TryStart(action), action.DisplayName);
            for (int minute = 0; minute < hours * 60; minute++)
            {
                session.Runner.Tick(60);
                if (session.Runner.Current == null) Assert.Fail($"{action.DisplayName} stopped");
                if (minute % 60 != 0) continue;
                foreach (var find in GearFinds.WorkFinds) session.Open(find.Id, 1000);
                foreach (var pair in session.Inventory.All.ToList()) // sells everything, as the bank would fill up
                    if (action.Ingredients.All(i => i.item.Id != pair.Key) && db.FindItem(pair.Key) is { IsFishingRod: false }) session.Inventory.Set(pair.Key, 0);
            }
            return counts.Select(c => c / hours).ToArray();
        }

        [Test] public void FindRatesStayNearTheTargets() => Cases.Run(this);
        private void FindRatesStayNearTheTargets([Values("mining", "woodcutting", "hunting", "fishing", "herbalism", "smithing", "cooking")] string skill)
        {
            var actions = Database().Get(skill).Actions.Where(a => a != null && a.Category != "Relics" && !a.MakesSpecialGear && a.RequiredLevel <= 90 && a.Ingredients.All(i => i.fishTier <= 0));
            var action = (skill == "fishing" ? actions.Where(a => a.CatchesFromTool && a.IsDeepSpot) : actions.Where(a => !a.IsOneOff)).OrderByDescending(a => a.RequiredLevel).First();
            const int hours = 3000;
            var rate = PerHour(action, hours);
            string numbers = $"{skill} ({action.DisplayName}): uncommon every {1 / rate[1]:0.0} h, rare every {1 / rate[2]:0.0} h, legendary every {1 / Math.Max(1e-9, rate[3]):0} h";
            UnityEngine.Debug.Log("[rates] " + numbers);
            // These two have more kinds to find and find them faster. The limits lie around the hours of the plan, as wide as those below.
            if (NewWorkGear.IsOn && (skill is "hunting" or "fishing"))
            {
                var (small, rare, legendary) = skill == "hunting" ? (1.1, 9.5, 71.0) : (.93, 8.6, 67.0);
                Assert.That(1 / rate[1], Is.InRange(small * .7, small * 1.5), numbers);
                Assert.That(1 / rate[2], Is.InRange(rare * .7, rare * 1.5), numbers);
                Assert.That(1 / Math.Max(1e-9, rate[3]), Is.InRange(legendary * .65, legendary * 1.8), numbers);
                return;
            }
            // Geodes and hollow logs hold the new kinds on top of the old ones (NewWorkGear), so a miner sees a third more small pieces.
            Assert.That(1 / rate[1], Is.InRange(NewWorkGear.IsOn && skill is ("mining" or "woodcutting") ? .8 : 1.0, 2.2), numbers);
            Assert.That(1 / rate[2], Is.InRange(6, 15), numbers);
            Assert.That(1 / Math.Max(1e-9, rate[3]), Is.InRange(50, 140), numbers);
        }

        [Test]
        public void GearIsFoundAwayFromTheGameAsWell()
        {
            var session = Player();
            int found = 0;
            session.GearFound += _ => found++;
            var action = Database().Get("herbalism").Actions.First(a => a != null);
            Assert.IsTrue(session.Runner.TryStart(action));
            session.Runner.Tick(48 * 3600);
            Assert.Greater(found, 8, "48 hours in one step");
        }

        // ---- Opening ----

        [Test]
        public void OpeningOneOrAllGivesLootGoldAndGearAndStopsWhenNoneAreLeft()
        {
            var session = Player();
            session.Inventory.AddSilently("starlit_geode", 500);
            long gold = session.Gold;
            var one = session.Open("starlit_geode");
            Assert.AreEqual(1, one.Count);
            Assert.AreEqual(499, session.Inventory.Count("starlit_geode"));
            Assert.That(session.Gold - gold, Is.InRange(400, 1200));
            Assert.IsNotEmpty(one.Finds);
            var rest = session.Open("starlit_geode", 1000);
            Assert.AreEqual(499, rest.Count);
            Assert.AreEqual(0, session.Inventory.Count("starlit_geode"));
            Assert.That(rest.Gear.Count, Is.InRange(15, 60), "about one in fifteen");
            StringAssert.Contains("499 × Starlit Geode opened", rest.Summary());
            var best = rest.BestFirst();
            Assert.AreEqual(rest.Gear.Count + rest.Finds.Sum(f => f.count), best.Sum(f => f.count), "nothing is left out of the window");
            CollectionAssert.AreEqual(best.Select(f => WelcomeSummary.RankOf(f.item)).OrderByDescending(r => r), best.Select(f => WelcomeSummary.RankOf(f.item)), "the rarest first");
            StringAssert.EndsWith($"gold, and {best.Count - 5} more kinds", rest.Summary());
            Assert.Less(rest.Summary().Length, 260, "two lines in the bank");
            Assert.IsNull(session.Open("starlit_geode"));
            Assert.IsNull(session.Open("stone"), "not a chest");
            Assert.Greater(rest.Gear.Select(g => g.EquipmentSkillId).Distinct().Count(), 5, "gear of any skill");
        }

        [Test]
        public void OneGeodeInAThousandHoldsALegendary()
        {
            var random = new Random(5);
            int legendary = 0, rare = 0;
            const int tries = 400_000;
            for (int i = 0; i < tries; i++)
                switch (GearFinds.Roll(GearFinds.Opening, GearFinds.AnyWork, Database(), random)?.GearRarity) { case GearRarity.Legendary: legendary++; break; case GearRarity.Rare: rare++; break; }
            Assert.AreEqual(.1, 100.0 * legendary / tries, .02);
            Assert.AreEqual(.8 * (NewWorkGear.IsOn ? 82 : 78) / 72, 100.0 * rare / tries, .05); // the kinds that came later are on top
        }

        [Test]
        public void AFindIsNeverLostWhenTheBankIsFull()
        {
            var session = Player();
            foreach (var item in Database().AllItems)
            {
                if (session.Inventory.IsFull) break;
                if (item.GearRarity == GearRarity.None) session.Inventory.AddSilently(item.Id, 1);
            }
            Assert.IsTrue(session.Inventory.IsFull);
            var piece = GearFinds.Pool(Database(), "mining", GearRarity.Legendary)[0];
            session.GiveFoundGear(piece);
            Assert.AreEqual(1, session.Inventory.Count(piece.Id) + session.Trade.WaitingCount(piece.Id));
            Assert.AreEqual(piece, session.TakeUnseenFind());
        }

        [Test]
        public void ADungeonChestCanHoldGearOfFightersAndWorkers()
        {
            var session = Player();
            var dungeon = Database().Dungeons[0];
            var chest = dungeon.Chest;
            session.Inventory.AddSilently(chest.Id, 4000);
            var opening = session.Open(chest.Id, 4000);
            Assert.AreEqual(4000, opening.Count);
            double expected = 40 * GearFinds.ChestOf(dungeon, session.FightLevel).Total;
            Assert.That(opening.Gear.Count, Is.InRange(expected * .4, expected * 1.8));
            Assert.IsTrue(opening.Gear.Any(g => g.EquipmentSkillId == GearFinds.Fighters));
            Assert.IsTrue(opening.Gear.Any(g => g.EquipmentSkillId != GearFinds.Fighters));
        }

        /// <summary>Dungeons run again by themselves, so their chests keep the pace of all other work: a rare piece in some 10 hours, a legendary one in 60 to 100.</summary>
        [Test] public void RunningADungeonAllDayFindsNoMoreThanOtherWork() => Cases.Run(this);
        [Case(20, 40, 40)] [Case(95, 99, 40)] [Case(8, 99, 150)]
        private void RunningADungeonAllDayFindsNoMoreThanOtherWork(int dungeonLevel, int fightLevel, int runsAnHour)
        {
            var dungeon = Database().Dungeons.OrderBy(d => Math.Abs(d.RecommendedLevel - dungeonLevel)).First();
            var hour = GearFinds.ChestOf(dungeon, fightLevel).Times(runsAnHour / 100.0);
            Assert.That(1 / hour.Rare, Is.InRange(8, 25), "hours for a rare piece");
            Assert.That(1 / hour.Legendary, Is.InRange(50, 150), "hours for a legendary piece");
        }

        // ---- The merchant ----

        [Test]
        public void TheMerchantSometimesBringsARarePieceAndSeldomALegendaryOne()
        {
            var random = new Random(3);
            int rare = 0, legendary = 0;
            for (int i = 0; i < 20_000; i++)
                switch (GearFinds.MerchantPiece(Database(), random.Next)?.GearRarity) { case GearRarity.Rare: rare++; break; case GearRarity.Legendary: legendary++; break; case GearRarity.Uncommon: Assert.Fail("never an uncommon one"); break; }
            Assert.That(rare / 200.0, Is.InRange(31, 35)); // 30, and what the later kinds add
            Assert.That(legendary / 200.0, Is.InRange(2.4, 3.6));

            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(4);
                var session = Player(30);
                session.AddTestGold(100_000_000);
                for (int visit = 0; visit < 400; visit++)
                {
                    session.Merchant.ForceAppear();
                    var special = session.Merchant.Offers.Where(o => o.Item.GearRarity != GearRarity.None).ToList();
                    Assert.LessOrEqual(special.Count, 1);
                    if (special.Count == 0 || special[0].Item.GearRarity != GearRarity.Rare) continue;
                    Assert.AreEqual(3_000_000, special[0].GoldCost);
                    long gold = session.Gold;
                    Assert.IsTrue(session.Merchant.TryPurchase(special[0].Item.Id, session));
                    Assert.AreEqual(gold - 3_000_000, session.Gold);
                    Assert.AreEqual(1, session.Inventory.Count(special[0].Item.Id));
                    return;
                }
                Assert.Fail("no rare piece in 400 visits");
            }
            finally { UnityEngine.Random.state = state; }
        }
    }
}
