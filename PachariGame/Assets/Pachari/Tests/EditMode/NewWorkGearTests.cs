using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Pachari.Tests
{
    /// <summary>The 24 pieces of work gear that are only found and their three sets, which wait behind <see cref="NewWorkGear"/>.</summary>
    public class NewWorkGearTests
    {
        private static readonly string[] Skills = { "mining", "woodcutting", "hunting", "fishing" };
        private static readonly GearRarity[] Rarities = { GearRarity.Uncommon, GearRarity.Rare, GearRarity.Legendary };
        // What makes the way to 99 shorter, besides XP and speed that are the same as before.
        private static readonly GearPerk[] Faster = { GearPerk.Xp, GearPerk.Speed, GearPerk.Yield, GearPerk.Double, GearPerk.Save, GearPerk.Better, GearPerk.Again, GearPerk.Insight, GearPerk.Gold };

        private SkillDatabase db;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewWorkGear.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            NewWorkGear.IsOn = true;
        }

        [TearDown] public void TearDown() => NewWorkGear.IsOn = before;

        private T Off<T>(Func<T> ask)
        {
            NewWorkGear.IsOn = false;
            try { return ask(); }
            finally { NewWorkGear.IsOn = true; }
        }

        private GameSession Player()
        {
            var session = GameSession.CreateNew(0, "Finder", DateTime.UtcNow, db).WithoutPetLuck();
            foreach (var skill in db.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            session.GearDice = new Random(11);
            return session;
        }

        private static GearOdds AnHour(SkillAction action) => GearFinds.ForAction(action).Times(3600 / action.Duration);
        private SkillAction Action(string skill) => db.Get(skill).Actions.Where(a => a != null && !a.IsOneOff && !a.IsSupply && (skill != "fishing" || a.CatchesFromTool && a.IsDeepSpot))
            .OrderByDescending(a => a.RequiredLevel).First();

        // ---- The switch ----

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            var later = db.LaterItems.ToList();
            NewWorkGear.IsOn = false;
            Assert.AreEqual(24, later.Count);
            var known = db.AllItems.ToHashSet();
            foreach (var piece in later)
            {
                Assert.IsFalse(known.Contains(piece), piece.Id);
                Assert.IsNull(db.FindItem(piece.Id), piece.Id);
                CollectionAssert.DoesNotContain(GearFinds.Pool(db, GearFinds.AnyWork, piece.GearRarity), piece);
                CollectionAssert.DoesNotContain(GearFinds.Pool(db, piece.EquipmentSkillId, piece.GearRarity), piece);
            }
            Assert.AreEqual(26, SkillSets.All.Count);
            foreach (var (skill, small, rare, legendary) in new[] { ("hunting", 60, 9, 1.2), ("herbalism", 60, 9, 1.2), ("fishing", 70, 10, 1.3) })
                foreach (var (rarity, wanted) in Rarities.Zip(new[] { small, rare, legendary }, (r, w) => (r, w)))
                    Assert.AreEqual(wanted, AnHour(Action(skill)).Of(rarity), .001, $"{skill} {rarity}");
            foreach (var rarity in Rarities) Assert.AreEqual(78, GearFinds.Pool(db, GearFinds.AnyWork, rarity).Count);
        }

        /// <summary>
        /// Every place that gives gear, played with the switch off and on: all pieces that were there before turn up as often as they did, the new ones come on top.
        /// Somebody who misses the pieces that are only won meets those on top as well.
        /// </summary>
        [Test] public void NoOlderPieceGetsRarerThroughTheNewOnes() => Cases.Run(this);
        [Case("a geode", "mining", 0, 1.33)]
        [Case("a hollow log", "woodcutting", 0, 1.33)]
        [Case("an animal", "hunting", 0, 1.5)]
        [Case("deep water", "fishing", 0, 1.5)]
        [Case("a win in a fight", GearFinds.AnyWork, 1, 1.08)]
        [Case("a treasure map", GearFinds.AnyWork, 2, 1.17)]
        [Case("the Gloam Peddler", GearFinds.AnyWork, 3, 0)]
        private void NoOlderPieceGetsRarerThroughTheNewOnes(string place, string owner, int kind, double small)
        {
            const int tries = 600_000;
            var odds = new GearOdds(30, 20, 10);
            var newest = db.LaterItems.ToHashSet();
            (Dictionary<GearRarity, int> old, Dictionary<GearRarity, int> all, int won) Play()
            {
                var dice = new Random(17);
                Dictionary<GearRarity, int> old = Rarities.ToDictionary(r => r, _ => 0), all = Rarities.ToDictionary(r => r, _ => 0);
                int won = 0;
                var find = GearFinds.WorkFindFor(owner, 99);
                for (int i = 0; i < tries; i++)
                {
                    var piece = kind == 3 ? GearFinds.MerchantPiece(db, dice.Next, _ => false)
                        : GearFinds.Roll(odds, find != null ? GearFinds.OwnerIn(find, dice) : owner, db, dice, kind == 1, kind > 0 ? _ => false : null);
                    if (piece == null) continue;
                    all[piece.GearRarity]++;
                    if (GearFinds.IsOnlyFromFights(piece)) won++;
                    if (!newest.Contains(piece)) old[piece.GearRarity]++;
                }
                return (old, all, won);
            }
            var before = Off(Play);
            var now = Play();
            foreach (var rarity in Rarities.Where(r => before.old[r] > 0))
            {
                Assert.AreEqual(before.old[rarity], before.all[rarity]);
                Assert.AreEqual(1, now.old[rarity] / (double)before.old[rarity], .03, $"{place}, {rarity}: {before.old[rarity]} before, {now.old[rarity]} now");
                Assert.Greater(now.all[rarity], before.all[rarity], $"{place}, {rarity}: the new ones on top");
            }
            if (small > 0) Assert.AreEqual(small, now.all[GearRarity.Uncommon] / (double)before.all[GearRarity.Uncommon], .03, place);
            Assert.AreEqual(kind > 0, now.won > 0, place);
        }

        /// <summary>The chance on the page of an item, a geode or a chest is the one that is rolled.</summary>
        [Test]
        public void ThePagesSayTheChancesThatAreRolled()
        {
            var geode = GearFinds.OpeningNow("mining", db);
            Assert.AreEqual(8.25, geode.Uncommon, .01);
            Assert.AreEqual(6.25, Off(() => GearFinds.OpeningNow("mining", db)).Uncommon, 1e-9);
            var small = GearFinds.Pool(db, "mining", GearRarity.Uncommon)[0];
            StringAssert.Contains("has a 8.25% chance", GearFinds.PlacesOf(small, db).Single(p => p.place == "Geodes").detail);
            StringAssert.Contains("8.3% chance", ItemRoutes.GearInside(db, db.FindItem("starlit_geode")).Single(r => r.Rarity == GearRarity.Uncommon).Note);
            var won = db.LaterItems.First(GearFinds.IsOnlyFromFights);
            double inChest = GearFinds.WithLater(GearFinds.DungeonChest, GearFinds.AnyWork, db, fight: true, misses: true).Rare;
            Assert.AreEqual(GearFinds.DungeonChest.Rare * (.5 + .5 * 82 / 72 + .25), inChest, 1e-9);
            StringAssert.Contains($"{inChest:0.##}%", GearFinds.PlacesOf(won, db).Single(p => p.place == "Dungeon chests").detail);
        }

        /// <summary>The same dice give the same finds as before, also when somebody asks what the player has.</summary>
        [Test]
        public void WhileTheSwitchIsOffTheDiceFallAsBefore()
        {
            var odds = new GearOdds(40, 40, 20);
            List<string> Rolls(Func<ItemDefinition, bool> has)
            { var dice = new Random(3); return Enumerable.Range(0, 500).Select(_ => GearFinds.Roll(odds, GearFinds.AnyWork, db, dice, true, has)?.Id).ToList(); }
            CollectionAssert.AreEqual(Off(() => Rolls(null)), Off(() => Rolls(_ => false)));
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = db.LaterItems.Where(i => i.Icon == null).Select(i => i.DisplayName).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewWorkGear.InThisVersion) Assert.IsEmpty(missing);
        }

        // ---- The pieces ----

        [Test]
        public void EachSkillGetsASecondPieceForEverySlotWithTheXpAndSpeedOfTheOldOne()
        {
            var made = db.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a?.Item != null).Select(a => a.Item).ToHashSet();
            CollectionAssert.AreEquivalent(Skills.SelectMany(s => Enumerable.Repeat(s, 6)), db.LaterItems.Select(i => i.EquipmentSkillId));
            foreach (string skill in Skills)
            {
                var mine = db.LaterItems.Where(i => i.EquipmentSkillId == skill).ToList();
                CollectionAssert.AllItemsAreUnique(mine.Select(i => i.EquipmentSlot));
                CollectionAssert.AreEquivalent(new[] { 3, 2, 1 }, Rarities.Select(r => mine.Count(i => i.GearRarity == r)));
                Assert.AreEqual(1, mine.Count(GearFinds.IsOnlyFromFights), skill);
                foreach (var piece in mine)
                {
                    var old = db.AllItems.Single(i => GearFinds.IsFound(i) && !db.LaterItems.Contains(i) && i.EquipmentSkillId == skill && i.EquipmentSlot == piece.EquipmentSlot && i.GearRarity == piece.GearRarity);
                    Assert.AreEqual((old.SkillXpBonusPercent, old.ActionSpeedBonusPercent, old.YieldBonusPercent, old.RequiredSkillLevel, old.ToolTier, old.BaseValue, old.Rarity),
                        (piece.SkillXpBonusPercent, piece.ActionSpeedBonusPercent, piece.YieldBonusPercent, piece.RequiredSkillLevel, piece.ToolTier, piece.BaseValue, piece.Rarity), piece.DisplayName);
                    CollectionAssert.AreNotEquivalent(old.GearPerks.Select(p => (p.perk, p.amount)), piece.GearPerks.Select(p => (p.perk, p.amount)), $"{piece.DisplayName} is something else than {old.DisplayName}");
                    Assert.IsNotEmpty(piece.GearPerks, piece.DisplayName);
                    Assert.IsFalse(piece.GearPerks.Any(p => Faster.Contains(p.perk)), $"{piece.DisplayName} helps to find things, not to level");
                    Assert.IsTrue(GearFinds.IsFound(piece) && !made.Contains(piece), $"{piece.DisplayName} is found, never made");
                }
            }
            var everything = db.AllItems.Where(i => i.GearRarity != GearRarity.None).ToList();
            CollectionAssert.AllItemsAreUnique(everything.Select(i => i.DisplayName));
            CollectionAssert.AllItemsAreUnique(everything.Select(i => i.Description));
            foreach (var piece in db.LaterItems)
            {
                Assert.That(piece.Description.Length, Is.InRange(15, 140), piece.DisplayName);
                foreach (string dash in new[] { "\u2014", "\u2013", " - " }) StringAssert.DoesNotContain(dash, piece.Description, piece.DisplayName);
            }
            Assert.IsFalse(SkillSets.All.Where(s => s.IsOfFinds).SelectMany(s => s.Steps).SelectMany(s => s.bonus).Any(b => Faster.Contains(b.perk)));
        }

        [Test]
        public void ThreePiecesMakeASetAndTwoDoNot()
        {
            var sets = SkillSets.All.Where(s => s.IsOfFinds).ToList();
            CollectionAssert.AreEquivalent(new[] { "mining", "woodcutting", "hunting" }, sets.Select(s => s.SkillId));
            foreach (var set in sets)
            {
                var pieces = db.LaterItems.Where(i => i.GearSetId == set.Id).ToList();
                CollectionAssert.AreEquivalent(new[] { GearRarity.Uncommon, GearRarity.Rare, GearRarity.Rare }, pieces.Select(p => p.GearRarity), set.Name);
                Assert.AreEqual(1, pieces.Count(GearFinds.IsOnlyFromFights), "one is won in a fight");
                var session = Player();
                int Of(GearPerk perk) => session.Equipment.Perk(set.SkillId, perk, db) - pieces.Where(p => session.Equipment.Wears(p.Id)).SelectMany(p => p.GearPerks).Where(p => p.perk == perk).Sum(p => p.amount);
                for (int i = 0; i < 3; i++)
                {
                    foreach (var part in set.Steps[0].bonus) Assert.AreEqual(0, Of(part.perk), $"{set.Name}, {i} worn");
                    session.Equipment.Restore(set.SkillId, pieces[i].EquipmentSlot, pieces[i].Id, db, 99);
                }
                foreach (var part in set.Steps[0].bonus) Assert.AreEqual(part.amount, Of(part.perk), set.Name);
                Assert.AreEqual("3 of 3 worn", set.Progress(set.CountWorn(session.Equipment, db)));
            }
        }

        // ---- The way to 99 ----

        /// <summary>
        /// Tries every mix of pieces a skill can wear, with and without the new ones: the best XP an hour is the same. In Fishing it
        /// counts what comes up, too, since a big or a rare fish gives more XP. "What is worn besides" are meals, upgrades and the rest.
        /// </summary>
        [Test] public void TheFastestWayTo99StaysTheSame() => Cases.Run(this);
        private void TheFastestWayTo99StaysTheSame([Values("mining", "woodcutting", "hunting", "fishing")] string skill)
        {
            var slots = db.AllItems.Where(i => i.IsEquipment && i.EquipmentSkillId == skill && i.GearRarity != GearRarity.None).GroupBy(i => i.EquipmentSlot).Select(g => g.ToList()).ToList();
            var sets = SkillSets.All.Where(s => s.SkillId == skill).ToList();
            var tables = skill == "fishing"
                ? db.Get("fishing").Actions.Where(a => a.CatchesFromTool).Select(a => (a.DisplayName, table: a.CatchTableFor(db.AllItems.Where(i => i.IsFishingRod).Max(r => r.ToolTier)))).ToList()
                : new List<(string DisplayName, IReadOnlyList<CatchEntry> table)> { (skill, null) };
            var best = tables.Select(_ => new double[2]).ToList();
            var newest = db.LaterItems.ToHashSet();
            var sum = new int[GearPerks.Count];
            foreach (var worn in Mixes(slots, 0, new ItemDefinition[slots.Count]))
            {
                Array.Clear(sum, 0, sum.Length);
                foreach (var piece in worn)
                {
                    sum[(int)GearPerk.Xp] += piece.SkillXpBonusPercent;
                    sum[(int)GearPerk.Speed] += piece.ActionSpeedBonusPercent;
                    foreach (var part in piece.GearPerks) sum[(int)part.perk] += part.amount;
                }
                foreach (var set in sets)
                {
                    int count = worn.Count(p => p.GearSetId == set.Id);
                    foreach (var (pieces, bonus) in set.Steps) if (count >= pieces) foreach (var part in bonus) sum[(int)part.perk] += part.amount;
                }
                double pace = (160.0 + sum[(int)GearPerk.Xp]) / (70 - sum[(int)GearPerk.Speed]) * (100 + sum[(int)GearPerk.Again] + sum[(int)GearPerk.Insight]);
                int with = worn.Any(newest.Contains) ? 1 : 0;
                for (int t = 0; t < tables.Count; t++) best[t][with] = Math.Max(best[t][with], pace * XpACast(tables[t].table, sum));
            }
            for (int t = 0; t < tables.Count; t++)
            {
                Debug.Log($"[newgear] {tables[t].DisplayName}: best with a new piece {best[t][1] / best[t][0] * 100:0.00}% of the best without");
                Assert.LessOrEqual(best[t][1], best[t][0] * 1.000001, tables[t].DisplayName);
            }
        }

        private static IEnumerable<ItemDefinition[]> Mixes(List<List<ItemDefinition>> slots, int at, ItemDefinition[] worn)
        {
            if (at == slots.Count) { yield return worn; yield break; }
            foreach (var piece in slots[at])
            {
                worn[at] = piece;
                foreach (var mix in Mixes(slots, at + 1, worn)) yield return mix;
            }
        }

        // As the runner weighs the catches of a cast.
        private static double XpACast(IReadOnlyList<CatchEntry> table, int[] sum)
        {
            if (table == null) return 1;
            double total = 0, xp = 0;
            for (int i = 0; i < table.Count; i++)
            {
                double weight = table[i].weight * (table[i].rare ? 100 + sum[(int)GearPerk.LuckyFinds] : table[i].junk ? 100 - Math.Min(90, sum[(int)GearPerk.LessJunk])
                    : CatchOdds.IsBestFish(table, i) ? 100 + sum[(int)GearPerk.BigFish] : 100);
                total += weight; xp += weight * table[i].xp;
            }
            return xp / total;
        }

        // ---- Where they come from ----

        [Test]
        public void OnePieceOfEachSkillIsOnlyWonAndOnlyByWhoDoesNotHaveIt()
        {
            var won = db.LaterItems.Where(GearFinds.IsOnlyFromFights).ToList();
            Assert.AreEqual(4, won.Count);
            foreach (var piece in won)
            {
                Assert.AreEqual(GearRarity.Rare, piece.GearRarity);
                foreach (string owner in new[] { GearFinds.AnyWork, piece.EquipmentSkillId }) CollectionAssert.DoesNotContain(GearFinds.Pool(db, owner, GearRarity.Rare), piece);
                var places = GearFinds.PlacesOf(piece, db).Select(p => p.place).ToList();
                foreach (string work in new[] { "Geodes", "Hollow Logs", db.Get(piece.EquipmentSkillId).DisplayName }) CollectionAssert.DoesNotContain(places, work);
                CollectionAssert.Contains(places, "Dungeon chests");
                Assert.IsNotNull(ItemPlaces.Find(Player(), db, piece.Id), piece.DisplayName);
            }
            foreach (var piece in db.LaterItems.Except(won)) CollectionAssert.Contains(GearFinds.Pool(db, piece.EquipmentSkillId, piece.GearRarity), piece);

            var session = Player();
            var sure = new GearOdds(0, 100, 0);
            for (int i = 0; i < 400; i++) Assert.IsFalse(GearFinds.IsOnlyFromFights(session.FindGear(sure, GearFinds.AnyWork)), "a geode never holds one");
            var order = new List<int>();
            for (int i = 0; i < 400; i++)
                if (session.FindGear(sure, GearFinds.AnyWork, fight: true) is var piece && GearFinds.IsOnlyFromFights(piece)) order.Add(i);
            Assert.AreEqual(4, order.Count, "each of them once, and never a second one");
            Assert.Less(order[3], 60);
            Assert.IsTrue(won.All(session.HasGear));
            // Sold or lost, it can come again. Worn is as good as in the bank.
            session.Inventory.Set(won[0].Id, 0);
            Assert.IsTrue(Enumerable.Range(0, 100).Any(_ => session.FindGear(sure, GearFinds.AnyWork, outThere: true) == won[0]), "a treasure map can hold it, too");
            Assert.IsTrue(session.Equipment.TryEquip(won[0].EquipmentSkillId, won[0].EquipmentSlot, won[0], session.Inventory, 99));
            Assert.IsFalse(Enumerable.Range(0, 100).Any(_ => session.FindGear(sure, GearFinds.AnyWork, fight: true) == won[0]));
        }

        [Test]
        public void ThePeddlerSellsOneThatIsMissing()
        {
            var dice = new Random(4);
            Assert.IsTrue(Enumerable.Range(0, 400).Any(_ => GearFinds.IsOnlyFromFights(GearFinds.MerchantPiece(db, dice.Next, _ => false))));
            Assert.IsFalse(Enumerable.Range(0, 400).Any(_ => GearFinds.IsOnlyFromFights(GearFinds.MerchantPiece(db, dice.Next, _ => true))));
        }

        /// <summary>Dungeons run 20 to 65 times an hour by themselves (GearFinds.DungeonChest).</summary>
        [Test]
        public void ADungeonGivesOneOfThemInTwentyFiveToEightyHours()
        {
            double perChest = GearFinds.DungeonChest.Rare / 100 / 2 / 2; // half is for fighters, and half as much as the rest comes on top for one of these
            Assert.That(1 / (perChest * 65), Is.InRange(20, 30));
            Assert.That(1 / (perChest * 20), Is.InRange(70, 90));
        }

        // ---- How often ----

        /// <summary>
        /// Plays 3,000 hours of each work and compares with the table of the plan: hours for a small, a rare and a legendary piece of that skill. In Mining and
        /// Woodcutting the plan said 2.6, 19 and 154: there the new kinds would have made the old ones rarer, so they come on top now.
        /// </summary>
        [Test] public void ThreeThousandHoursOfWorkGiveWhatThePlanSays() => Cases.Run(this);
        [Case("hunting", 1.1, 9.5, 71)]
        [Case("fishing", .93, 8.6, 67)]
        [Case("mining", 1.8, 16.4, 133)]
        [Case("woodcutting", 1.8, 16.4, 133)]
        private void ThreeThousandHoursOfWorkGiveWhatThePlanSays(string skill, double small, double rare, double legendary)
        {
            const int hours = 3000;
            var own = new int[4];
            var kinds = new Dictionary<string, int>();
            int all = 0;
            GearFindTests.PerHour(Action(skill), hours, 99, piece =>
            {
                all++;
                Assert.IsFalse(GearFinds.IsOnlyFromFights(piece), piece.DisplayName);
                if (piece.EquipmentSkillId != skill) return;
                own[(int)piece.GearRarity]++;
                kinds[piece.Id] = kinds.GetValueOrDefault(piece.Id) + 1;
            });
            string text = $"{skill}: small every {hours / (double)own[1]:0.00} h (plan {small}), rare every {hours / (double)Math.Max(1, own[2]):0.0} h (plan {rare}), "
                + $"legendary every {hours / (double)Math.Max(1, own[3]):0} h (plan {legendary}), {kinds.Count} kinds of its own, {all} pieces for all skills";
            Debug.Log("[newgear] " + text);
            // Actions run a little faster than their plain time at level 99, so everything comes a little sooner. Legendary ones are few, so luck counts.
            Assert.That(hours / (double)own[1], Is.InRange(small * .7, small * 1.1), text);
            Assert.That(hours / (double)own[2], Is.InRange(rare * .65, rare * 1.25), text);
            Assert.That(hours / (double)Math.Max(1, own[3]), Is.InRange(legendary * .45, legendary * 1.9), text);
            Assert.AreEqual(9 + 7, kinds.Keys.Count(id => db.FindItem(id).GearRarity != GearRarity.Legendary), text);
        }
    }
}
