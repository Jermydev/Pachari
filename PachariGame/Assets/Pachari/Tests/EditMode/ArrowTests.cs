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
    /// Stone arrows are what a bow does, every better kind adds 2%, and without any an archer shoots makeshift ones for half the damage. An archer with the arrows of
    /// their level is never weaker than before that, and nothing is called safe that is only safe while the arrows last.
    /// </summary>
    public class ArrowTests
    {
        private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<string> DungeonIds => Database().Dungeons.Select(d => d.Id);
        private static CombatEnemyDefinition Foe(int level, int armour = 5) => new("even", "Even", level, 1000, 10, 10, 10, CombatDamageType.Neutral, 3, armour, null);
        private static readonly string[] Arrows = "wood_arrow birch_arrows oak_arrows yew_arrows maple_arrows ash_arrows redwood_arrows cedar_arrows ironwood_arrows elderwood_arrows worldheart_arrows".Split(' ');
        private static readonly string[] Bolts = "pine_bolts birch_bolts oak_bolts yew_bolts maple_bolts ash_bolts redwood_bolts cedar_bolts ironwood_bolts elderwood_bolts worldheart_bolts".Split(' ');

        private static GameSession Archer(int level, string ammo, long count, bool crossbow = false)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (string old in session.Inventory.Slots.Where(id => db.FindItem(id)?.IsAmmo == true).ToList()) session.Inventory.Set(old, 0);
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            if (crossbow)
            {
                var weapon = db.GearFor("ranged", EquipmentSlot.Tool).Where(i => i.IsCrossbow && i.RequiredSkillLevel <= level && db.Get("woodworking").Actions.Any(a => a?.Item == i)).OrderByDescending(i => i.CombatPower).First();
                session.Equipment.Unequip("ranged", EquipmentSlot.Tool, session.Inventory);
                Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Tool, weapon.Id, db, level));
            }
            if (ammo == null) return session;
            Assert.IsTrue(session.Equipment.Restore("ranged", EquipmentSlot.Ammo, ammo, db, 99), ammo);
            session.Inventory.Set(ammo, count);
            return session;
        }

        // ---- The damage ----

        [Test]
        public void StoneAddsNothingAndEveryBetterKindTwoPercent()
        {
            var db = Database();
            for (int i = 0; i < Arrows.Length; i++)
                foreach (string id in new[] { Arrows[i], Bolts[i] }) Assert.AreEqual(2 * i, db.FindItem(id).AmmoDamagePercent, id);
            foreach (string first in new[] { Arrows[0], Bolts[0] }) Assert.AreEqual(1, db.FindItem(first).RequiredSkillLevel, "for the first bow and the first crossbow");
        }

        /// <summary>At every level, with the arrows or bolts that can be used then: at least as hard a hit as before, and none weaker with a level more.</summary>
        [Test]
        public void NoArcherHitsWeakerThanBefore()
        {
            var db = Database();
            foreach (bool crossbow in new[] { false, true })
                for (int level = 1; level <= 99; level++)
                {
                    string ammo = (crossbow ? Bolts : Arrows).Last(id => db.FindItem(id).RequiredSkillLevel <= level);
                    var session = Archer(level, ammo, 100, crossbow);
                    foreach (int armour in new[] { 0, 3, 10, 30 })
                    {
                        double now = session.Combat.RaidHit(Foe(level, armour), "ranged");
                        session.Combat.OldArrowRule = true;
                        double before = session.Combat.RaidHit(Foe(level, armour), "ranged");
                        session.Combat.OldArrowRule = false;
                        Assert.GreaterOrEqual(now, before, $"level {level}, {ammo}, armour {armour}");
                        Assert.LessOrEqual(now, before * 1.06 + 1, $"level {level}, {ammo}, armour {armour}: not much more either");
                        if (level == 99) continue;
                        session.Skills.SetXp("ranged", XpTable.XpForLevel(level + 1));
                        Assert.GreaterOrEqual(session.Combat.RaidHit(Foe(level, armour), "ranged"), now, $"from level {level} to the next, armour {armour}");
                        session.Skills.SetXp("ranged", XpTable.XpForLevel(level));
                    }
                }
        }

        [TestCase(false, "maple_arrows", "maple_bolts", "Makeshift Arrows")]
        [TestCase(true, "maple_bolts", "maple_arrows", "Makeshift Bolts")]
        public void WithoutFittingOnesTheyAreMakeshiftForHalfTheDamage(bool crossbow, string right, string wrong, string name)
        {
            string stone = crossbow ? "pine_bolts" : "wood_arrow";
            double full = Archer(40, stone, 5, crossbow).Combat.RaidHit(Foe(40), "ranged");
            Assert.AreEqual(1.08, Archer(40, right, 5, crossbow).Combat.RaidHit(Foe(40), "ranged") / full, .015);
            foreach (var (what, session) in new[]
                     {
                         ("an empty slot", Archer(40, null, 0, crossbow)), ("none left", Archer(40, right, 0, crossbow)), ("the wrong kind", Archer(40, wrong, 500, crossbow)),
                         ("a level too low", Archer(40, crossbow ? "worldheart_bolts" : "worldheart_arrows", 500, crossbow)),
                     })
            {
                var combat = session.Combat;
                combat.TakeType(CombatDamageType.Slashing);
                Assert.AreEqual(full / 2, combat.RaidHit(Foe(40), "ranged"), 1, what);
                Assert.IsTrue(combat.IsMakeshift("ranged"), what);
                Assert.AreEqual((name, CombatDamageType.Piercing, false), (combat.MakeshiftName, combat.DamageTypeOf("ranged"), combat.UsesPoints), what);
                Assert.IsFalse(combat.IsMakeshift("melee") || combat.IsMakeshift("magic"), "only an archer needs them");
            }
        }

        [Test]
        public void WhenOneKindIsGoneTheBestOfTheOthersGoesOn()
        {
            var session = Archer(40, "oak_arrows", 5);
            var combat = session.Combat;
            foreach (string id in new[] { "wood_arrow", "yew_arrows", "maple_arrows", "maple_bolts", "worldheart_arrows" }) session.Inventory.Set(id, 7);
            string InOrder() => string.Join(" ", combat.ArrowsInOrder().Select(a => a.ammo.Id));
            Assert.AreEqual("oak_arrows maple_arrows yew_arrows wood_arrow", InOrder(), "the slot first, then the best, and none that does not fit");
            Assert.AreEqual(26, combat.ArrowsHeld);
            session.Inventory.Set("oak_arrows", 0);
            Assert.AreEqual("maple_arrows", combat.AmmoFor("ranged").Id);
            session.Inventory.Marks.SetLocked("maple_arrows", true);
            Assert.AreEqual("yew_arrows wood_arrow", InOrder(), "locked ones are kept");
            combat.IsAskedFor = id => id == "yew_arrows";
            Assert.AreEqual("wood_arrow", InOrder(), "and those a quest asks for");
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory);
            Assert.AreEqual("", InOrder(), "an empty slot means none, as with the potions");
        }

        [Test]
        public void ArrowsForARunningQuestAreNotShot()
        {
            var session = Archer(40, "oak_arrows", 0);
            session.Inventory.Set("birch_arrows", 100);
            Assert.AreEqual("birch_arrows", session.Combat.AmmoFor("ranged")?.Id);
            Assert.IsFalse(session.Quests.WantsArrows("birch_arrows"));
            Assert.AreEqual(session.Quests.Wants("birch_arrows"), session.Quests.WantsArrows("birch_arrows"));
        }

        // ---- Forecasts ----

        /// <summary>Potions for days but arrows for a few runs: the runs end when the arrows run low, and none is lost.</summary>
        [Test] public void NoRunThatBeginsByItselfIsLostForLackOfArrows() => Cases.Run(this);
        private void NoRunThatBeginsByItselfIsLostForLackOfArrows([ValueSource(nameof(DungeonIds))] string id)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == id);
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            for (int night = 0; night < 4; night++)
            {
                var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
                DungeonSimulation.Open(session, id);
                Assert.IsTrue(session.Combat.PlayOut(dungeon, "ranged", db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), null, out long worst).CanFinish);
                session.Inventory.Set(ammo, worst * 4 + night * 7);
                Assert.IsTrue(session.Combat.StartDungeon(dungeon, "ranged"), session.Combat.LastMessage);
                session.WorkGoals.SetRunsUntilPotionsLow(WorkGoals.DungeonId(id), "ranged");
                UnityEngine.Random.InitState(night);
                var fight = session.ApplyOfflineProgress(T0, T0.AddHours(12)).Fight;
                Assert.AreNotEqual(CombatAwayStop.Defeated, fight.Stop, $"night {night} after {fight.Runs} runs with {session.Inventory.Count(ammo)} arrows left");
                Assert.GreaterOrEqual(fight.Runs, 2, "some runs were done");
                if (fight.Stop == CombatAwayStop.PotionsLow && fight.Goal.why != null) Assert.AreEqual("Your arrows run low, and the next run could go wrong.", fight.Goal.why);
            }
        }

        [Test]
        public void TheCardNamesTheArrowsThatAreMissing()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            (string text, bool isReady) Card(long arrows)
            {
                var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
                DungeonSimulation.Open(session, dungeon.Id);
                // Just enough potions for whoever has arrows.
                session.Inventory.Set(session.Equipment.GetItemId("combat", EquipmentSlot.Potion), session.Combat.NeedOf(dungeon, "ranged").Potions);
                session.Inventory.Set(ammo, arrows);
                return session.Combat.WhatToBring(dungeon, "ranged");
            }
            Assert.IsTrue(Card(1_000_000).isReady, Card(1_000_000).text);
            Assert.AreEqual(("Your arrows will not last for this dungeon. Bring more: without them you do half the damage.", false), Card(3));
            Assert.AreEqual(("Do not go in there like this: you have no arrows, so you do half the damage.", false), Card(0));
        }

        [Test]
        public void ARunOnTheWayOnlyNeedsArrowsForItsRest()
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == "frostbound_crypt");
            string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= dungeon.RecommendedLevel);
            var session = Archer(dungeon.RecommendedLevel, ammo, 1_000_000);
            DungeonSimulation.Open(session, dungeon.Id);
            session.Combat.PlayOut(dungeon, "ranged", db.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Potion)), null, out long worst);
            session.Inventory.Set(ammo, worst * 12 / 10 + 3);
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "ranged"), session.Combat.LastMessage);
            while (session.Combat.IsActive)
            {
                StringAssert.DoesNotContain("will not last", session.Combat.SurvivalText, $"with {session.Inventory.Count(ammo)} arrows left");
                for (int i = 0; i < 20 && session.Combat.IsActive; i++) session.Combat.Tick(.25f);
            }
            Assert.AreEqual(1, session.Combat.DefeatedCount(dungeon.Id));
        }

        // ---- The time away ----

        [Test]
        public void WhatIsUsedAndWhenTheArrowsRanOutIsToldAfterwards()
        {
            var db = Database();
            var session = Archer(60, "redwood_arrows", 100);
            session.Inventory.Set("oak_arrows", 60);
            var area = db.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "goblin_scout"), "ranged"));
            var report = session.ApplyOfflineProgress(T0, T0.AddHours(6));
            CollectionAssert.AreEqual(new[] { ("redwood_arrows", 100L), ("oak_arrows", 60L) }, report.Fight.AmmoUsed.Select(a => (a.item.Id, a.quantity)));
            Assert.That(report.Fight.ArrowsOutAfter, Is.InRange(1600 * 2, 1600 * 8), "1,600 shots");
            Assert.AreEqual(CombatAwayStop.StillFighting, report.Fight.Stop, "a weak enemy is beaten without them too");
            Assert.IsTrue(session.Combat.IsMakeshift("ranged"));
        }

        // ---- Beginning and update ----

        [TestCase("rough_bow", "wood_arrow")]
        [TestCase("pine_crossbow", "pine_bolts")]
        public void TheFirstBowComesWithArrowsOnce(string bow, string ammo)
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "New", T0, db);
            session.Inventory.Add(bow, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem(bow)));
            Assert.AreEqual((ammo, (long)GameSession.FirstArrows), (session.Combat.AmmoFor("ranged")?.Id, session.Inventory.Count(ammo)), "loaded, from the first fight on");
            // About the first hour of shooting.
            Assert.That(GameSession.FirstArrows * CombatManager.ShotsPerAmmo, Is.InRange(1200, 1600));
            session.Inventory.Set(ammo, 0);
            var again = GameSession.FromSave(0, session.ToSaveData(T0), db);
            Assert.IsTrue(again.Combat.TryUnequipItem("ranged", EquipmentSlot.Tool));
            Assert.IsTrue(again.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem(bow)));
            Assert.AreEqual(0, again.Inventory.Count(ammo), "only once");
        }

        // An archer in a fight without arrows, as the game before the update wrote it down.
        private static SaveData FromBefore(GameSession session)
        {
            var data = session.ToSaveData(T0);
            data.version = 34;
            data.arrowRuleTold = data.firstArrowsGiven = false;
            return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        }

        [Test]
        public void TheTimeAwayFromBeforeTheUpdateIsPaidByTheOldRule()
        {
            var db = Database();
            var area = db.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "cave_troll"));
            int Kills(bool old, out GameSession session)
            {
                var archer = Archer(40, null, 0);
                foreach (var place in db.CombatAreas) archer.Combat.Records[place.Id] = 1000;
                foreach (var dungeon in db.Dungeons) archer.Combat.Records[dungeon.Id] = 1000;
                Assert.IsTrue(archer.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == "cave_troll"), "ranged"), archer.Combat.LastMessage);
                var data = old ? FromBefore(archer) : JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(archer.ToSaveData(T0)));
                session = GameSession.FromSave(0, data, db);
                Assert.AreEqual(old, session.LoadNotes.Contains(GameSession.ArrowsNote));
                UnityEngine.Random.InitState(3);
                return session.ApplyOfflineProgress(T0, T0.AddHours(2)).Fight.Kills;
            }
            int before = Kills(true, out var updated), now = Kills(false, out _);
            Assert.Greater(before, now * 1.4, "a bow without arrows shot at full strength then");
            Assert.IsFalse(updated.Combat.OldArrowRule, "from now on it is the new rule");
            Assert.IsTrue(updated.Combat.IsMakeshift("ranged"), "and nothing is given");
            Assert.AreEqual(0, updated.Inventory.Slots.Count(id => db.FindItem(id)?.IsAmmo == true));
            var next = GameSession.FromSave(0, updated.ToSaveData(T0.AddHours(2)), db);
            Assert.IsFalse(next.LoadNotes.Contains(GameSession.ArrowsNote), "told once");
        }

        [Test]
        public void WhoNeverShotIsNotToldAndStillGetsTheFirstArrows()
        {
            var db = Database();
            var knight = GameSession.CreateNew(0, "Knight", T0, db);
            knight.Skills.SetXp("melee", XpTable.XpForLevel(30));
            var session = GameSession.FromSave(0, FromBefore(knight), db);
            Assert.IsFalse(session.LoadNotes.Contains(GameSession.ArrowsNote));
            session.Inventory.Add("rough_bow", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, db.FindItem("rough_bow")));
            Assert.AreEqual(GameSession.FirstArrows, session.Inventory.Count("wood_arrow"));
        }

        [Test]
        public void TheShopSellsTheFirstArrowsAndBolts()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Buyer", T0, db);
            CollectionAssert.AreEquivalent(new[] { "wood_arrow", "pine_bolts" }, ShopTabs.Find(db, "ranged").Ammo.Select(o => o.Item.Id));
            foreach (var offer in ShopTabs.Find(db, "ranged").Ammo)
            {
                Assert.Greater(offer.GoldCost, offer.UnitsPerPurchase * offer.Item.BaseValue, "no gold is made with it");
                session.GiveGold(offer.GoldCost * 11);
                Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 10, db));
                Assert.IsTrue(session.BuyShopOffer(offer.Item.Id, 1, db), "also with some in the bank");
                Assert.AreEqual(11 * offer.UnitsPerPurchase, session.Inventory.Count(offer.Item.Id));
            }
        }

        // ---- With friends ----

        [Test]
        public void TheHostKnowsWhoHasNoArrows()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[2];
            var session = Archer(boss.Level, "ash_arrows", 50);
            session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory);
            session.Equipment.Unequip("magic", EquipmentSlot.Tool, session.Inventory);
            double loaded = RaidKit.Of(session).MostDamagePerSecond(db, boss);
            session.Inventory.Set("ash_arrows", 0);
            Assert.AreEqual(.5 / 1.1 * loaded, RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .02);
            session.Inventory.Set("maple_arrows", 50);
            Assert.AreEqual(1.08 / 1.1 * loaded, RaidKit.Of(session).MostDamagePerSecond(db, boss), loaded * .02, "another kind goes on");
        }

        [Test]
        public void ArrowsThatRunOutInARaidAreMakeshiftAndThePageSaysThatTheyAreTooFew()
        {
            var db = Database();
            foreach (var boss in RaidCatalog.Bosses)
            {
                string ammo = Arrows.Last(a => db.FindItem(a).RequiredSkillLevel <= boss.Level);
                var session = Archer(boss.Level, ammo, 100_000);
                Assert.IsTrue(session.Combat.CanDoAShare(boss, "ranged"), $"{boss.Id} with enough arrows");
                Assert.AreEqual(session.Combat.SecondsForShare(boss, "ranged") * 1.8 < boss.Minutes * 60, Archer(boss.Level, ammo, 0).Combat.CanDoAShare(boss, "ranged"), $"{boss.Id} without");
                var me = new RaidFighter(session, db, boss, 1, "ranged", new System.Random(1));
                session.Inventory.Set(ammo, 1);
                var now = new RaidMoment(boss.Foe(0, boss.Level), 1, 0);
                var hits = new List<int>();
                me.Struck += (strike, damage) => { if (strike == RaidStrike.Hit) hits.Add(damage); };
                for (int i = 0; i < 400; i++) me.Tick(.25f, now);
                Assert.Greater(hits.Count, CombatManager.ShotsPerAmmo + 3);
                Assert.Less(hits.Skip(CombatManager.ShotsPerAmmo).Average(), hits.Take(CombatManager.ShotsPerAmmo).Average() * .75, boss.Id);
            }
        }
    }
}
