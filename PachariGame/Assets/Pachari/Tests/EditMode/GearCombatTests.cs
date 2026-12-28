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
    /// <summary>The special rings, charms and cloaks: each effect does what it says, in fights and in raids, and fights stay fair.</summary>
    public class GearCombatTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static List<ItemDefinition> Pieces() => Database().AllItems.Where(i => i.GearRarity != GearRarity.None && i.EquipmentSkillId == GearFinds.Fighters).ToList();

        private static void Wear(GameSession session, string style, ItemDefinition piece, EquipmentSlot? slot = null)
        {
            session.Inventory.AddSilently(piece.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(style, slot ?? piece.EquipmentSlot, piece), $"{piece.DisplayName} on {style}: {session.Combat.LastMessage}");
        }

        /// <summary>The strongest legendary pieces a fighter could wear at once: two rings, a charm and a cloak.</summary>
        private static void WearTheBest(GameSession session, string style)
        {
            int Worth(ItemDefinition i) => i.GearPerks.Where(p => p.perk is GearPerk.Damage or GearPerk.Critical or GearPerk.StrikeTwice or GearPerk.BossDamage or GearPerk.Speed).Sum(p => p.amount) * 10
                + (int)i.GearRarity + i.CombatPower * 10;
            var rings = Pieces().Where(i => ItemDefinition.IsRingSlot(i.EquipmentSlot)).OrderByDescending(Worth).Take(2).ToList();
            Wear(session, style, rings[0], EquipmentSlot.Ring1);
            Wear(session, style, rings[1], EquipmentSlot.Ring2);
            Wear(session, style, Pieces().Where(i => i.EquipmentSlot == EquipmentSlot.Charm).OrderByDescending(Worth).First());
            Wear(session, style, Pieces().Where(i => i.EquipmentSlot == EquipmentSlot.Accessory).OrderByDescending(Worth).First());
        }

        [Test]
        public void EveryPieceFitsAFighterAtItsLevelAndNotAWorker()
        {
            var pieces = Pieces();
            Assert.AreEqual(24, pieces.Count);
            foreach (var piece in pieces)
            {
                Assert.IsTrue(ItemDefinition.IsRingSlot(piece.EquipmentSlot) || piece.EquipmentSlot is EquipmentSlot.Charm or EquipmentSlot.Accessory, piece.DisplayName);
                foreach (string skill in new[] { "mining", "cooking", "fishing" })
                    foreach (var slot in EquipmentLoadout.AllSlots) Assert.IsFalse(piece.Fits(skill, slot), $"{piece.DisplayName} is for fights");
                if (piece.RequiredSkillLevel < 2) continue;
                var weak = RaidSimulation.Crafted(Database(), piece.RequiredSkillLevel - 1);
                weak.Inventory.AddSilently(piece.Id, 1);
                Assert.IsFalse(weak.Combat.TryEquipItem("melee", ItemDefinition.IsRingSlot(piece.EquipmentSlot) ? EquipmentSlot.Ring1 : piece.EquipmentSlot, piece), $"{piece.DisplayName} keeps its level");
            }
        }

        [Test]
        public void EachEffectIsReadFromTheStyleItIsWornIn()
        {
            foreach (var piece in Pieces().Where(p => p.GearPerks.Count > 0))
            {
                var session = RaidSimulation.Crafted(Database(), 99);
                Wear(session, "melee", piece, ItemDefinition.IsRingSlot(piece.EquipmentSlot) ? EquipmentSlot.Ring1 : null);
                foreach (var part in piece.GearPerks)
                {
                    Assert.AreEqual(part.amount, session.Combat.GearPerkFor("melee", part.perk), $"{piece.DisplayName} {part.perk}");
                    Assert.AreEqual(piece.EquipmentSlot == EquipmentSlot.Charm ? part.amount : 0, session.Combat.GearPerkFor("magic", part.perk), "a charm works in every style, the rest where it is worn");
                }
            }
        }

        [Test]
        public void TheBestJewelleryHelpsWithoutMakingFightsEasy()
        {
            var db = Database();
            foreach (string style in RaidFighter.Styles)
            {
                var enemy = db.CombatAreas.SelectMany(a => a.Enemies).OrderBy(e => Math.Abs(e.Level - 90)).First();
                var area = db.CombatAreas.First(a => a.Enemies.Contains(enemy));
                (double perSecond, int taken) Numbers(bool dressed)
                {
                    var session = RaidSimulation.Crafted(db, 99);
                    if (dressed) WearTheBest(session, style);
                    var foe = new CombatEnemyDefinition("x", "X", 90, 1000, 80, 20, 20, CombatDamageType.Melee, 2.4f, 0, null);
                    return (session.Combat.RaidHit(foe, style) / session.Combat.RaidHitSeconds(style) * session.Combat.LuckyHitsOnAverage(style), session.Combat.IncomingDamageFrom(foe, style));
                }
                var plain = Numbers(false); var best = Numbers(true);
                UnityEngine.Debug.Log($"[jewels] {style}: damage a second x{best.perSecond / plain.perSecond:0.00}, blow {plain.taken} to {best.taken}");
                Assert.That(best.perSecond / plain.perSecond, Is.InRange(1.05, 1.45), style);
                Assert.That(best.taken, Is.InRange(plain.taken * .75, plain.taken * 1.05), style);
            }
        }

        /// <summary>A charm is worn for all three classes, so its speed counts in all three, alone and in a raid, and the host knows it.</summary>
        [Test] public void ACharmThatSaysItIsFasterMakesEveryClassFaster() => Cases.Run(this);
        private void ACharmThatSaysItIsFasterMakesEveryClassFaster([ValueSource(nameof(Styles))] string style)
        {
            var db = Database();
            var boss = RaidCatalog.Bosses.First(b => !b.IsGiant);
            var charms = db.AllItems.Where(i => i.EquipmentSlot == EquipmentSlot.Charm && i.IsEquipment && i.ActionSpeedBonusPercent > 0).ToList();
            CollectionAssert.IsSupersetOf(charms.Select(c => c.Id), new[] { "sunstone_pendant", "sealkeepers_lantern" });
            var area = db.CombatAreas[0];
            (float alone, float raid, double most, double done) With(ItemDefinition charm)
            {
                var session = RaidSimulation.Crafted(db, 99);
                session.Equipment.Unequip("combat", EquipmentSlot.Charm, session.Inventory);
                if (charm != null) Wear(session, style, charm);
                Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], style), session.Combat.LastMessage);
                float alone = session.Combat.AttackSeconds;
                session.Combat.Stop();
                var fighter = new RaidFighter(session, db, boss, 1, style, new Random(1));
                for (float t = 0; t < 600; t += .25f) fighter.Tick(.25f, new RaidMoment(boss.Foe(0, 99), 1, 0));
                return (alone, session.Combat.RaidHitSeconds(style), RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(db, boss), fighter.Damage / fighter.SecondsStanding);
            }
            var bare = With(null);
            foreach (var charm in charms)
            {
                var worn = With(charm);
                var plain = RaidSimulation.Crafted(db, 99);
                int gear = plain.Equipment.ActionSpeedBonusPercent(style, db), extra = plain.ExtraActionSpeedBonusPercent(style), more = charm.ActionSpeedBonusPercent;
                // The percents of everything add up before they shorten the wait. In a raid only the gear counts.
                Assert.AreEqual(bare.alone * (100 - gear - extra - more) / (100 - gear - extra), worn.alone, .001f, $"{charm.DisplayName}, alone");
                Assert.AreEqual(bare.raid * (100 - gear - more) / (100 - gear), worn.raid, .001f, $"{charm.DisplayName}, in a raid");
                Assert.Greater(worn.most, bare.most * (100 - gear) / (100 - gear - more) * .999, $"{charm.DisplayName}: the host lets it through");
                Assert.Less(worn.done, worn.most, $"{charm.DisplayName}: an honest player is never cut");
            }
        }

        private static readonly string[] Styles = { "melee", "ranged", "magic" };

        [Test]
        public void TheHostNeverCutsTheDamageOfLuckyRings()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses.First(b => !b.IsGiant);
            foreach (string style in RaidFighter.Styles)
            {
                var session = RaidSimulation.Crafted(db, 99);
                WearTheBest(session, style);
                double most = RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(db, boss);
                for (int seed = 0; seed < 5; seed++)
                {
                    var fighter = new RaidFighter(session, db, boss, 1, style, new Random(seed));
                    for (float t = 0; t < 600 && !fighter.IsDown; t += 1) fighter.Tick(1, new RaidMoment(boss.Foe(0, 99), 1, .01));
                    Assert.Less(fighter.Damage / fighter.SecondsStanding, most, $"{style} {seed}");
                }
            }
        }

        [Test]
        public void ADeadlyBlowIsSurvivedOncePerEnemyWithTheLastStand()
        {
            var db = Database();
            var piece = Pieces().FirstOrDefault(p => p.GearPerks.Any(g => g.perk == GearPerk.LastStand));
            Assert.IsNotNull(piece);
            var boss = RaidCatalog.Bosses.First(b => !b.IsGiant);
            var foe = db.CombatAreas[0].Enemies[0]; // one without moves, so every deadly blow is one blow
            int Blows(bool worn)
            {
                var session = RaidSimulation.Crafted(db, 99, potions: 0);
                if (worn) Wear(session, "melee", piece, ItemDefinition.IsRingSlot(piece.EquipmentSlot) ? EquipmentSlot.Ring1 : null);
                var fighter = new RaidFighter(session, db, boss, 1, "melee", new Random(1));
                int blows = 0;
                fighter.Struck += (what, _) => { if (what == RaidStrike.Blow) blows++; };
                for (float t = 0; t < 600 && !fighter.IsDown; t += .25f) fighter.Tick(.25f, new RaidMoment(foe, 1, 100000));
                Assert.IsTrue(fighter.IsDown, "only once");
                return blows;
            }
            Assert.AreEqual(1, Blows(false));
            Assert.AreEqual(2, Blows(true));
        }

        /// <summary>The ring says what it does: in a climb of the Endless Tower it catches its wearer once, however many floors it goes on.</summary>
        [Test]
        public void TheLastStandSaysHowOftenItHelps()
        {
            var db = Database();
            var ring = Pieces().First(p => p.GearPerks.Any(g => g.perk == GearPerk.LastStand));
            var session = RaidSimulation.Crafted(db, 99, potions: 0);
            Wear(session, "melee", ring, EquipmentSlot.Ring1);
            var tower = new EndlessTower(session, db, _ => { }, new Random(5)) { Clock = new TowerSimulation.Clock() };
            tower.UseStyle("melee");
            Assert.IsTrue(tower.Enter(), tower.WhyNot());
            var me = tower.Fighter;
            int caught = 0, floors = 0;
            me.Struck += (what, _) => { if (what == RaidStrike.Blow && me.Health == 1) caught++; };
            for (int i = 0; i < 400000 && tower.IsRunning; i++) { floors = tower.Floor.Number; tower.Tick(.25f); }
            Assert.IsFalse(tower.IsRunning, "without potions a climb ends");
            Assert.Greater(floors, 5, "over many floors");
            Assert.AreEqual(1, caught, "once for the whole climb");
            string said = GearPerks.Sentence(GearPerk.LastStand, 1, "combat");
            StringAssert.Contains("once per enemy", said.ToLowerInvariant());
            StringAssert.Contains("once per climb in the Endless Tower", said);
        }

        [Test]
        public void GoldRingsRaiseTheGoldOfRealFights()
        {
            var db = Database();
            double GoldPerKill(bool worn)
            {
                var session = RaidSimulation.Crafted(db, 99);
                foreach (var piece in worn ? Pieces().Where(i => ItemDefinition.IsRingSlot(i.EquipmentSlot) && i.GearPerks.Any(p => p.perk is GearPerk.TripleGold or GearPerk.DoubleGold or GearPerk.EnemyGold)).OrderByDescending(i => i.GearRarity).Take(1) : Enumerable.Empty<ItemDefinition>())
                    Wear(session, "melee", piece, EquipmentSlot.Ring1);
                var area = db.CombatAreas[0];
                long kills = 0, before = session.Gold;
                session.Combat.EnemyDefeated += _ => kills++;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
                while (kills < 2000 && session.Combat.IsActive) session.Combat.Tick(2);
                Assert.GreaterOrEqual(kills, 2000);
                return (session.Gold - before) / (double)kills;
            }
            Assert.Greater(GoldPerKill(true), GoldPerKill(false) * 1.03);
        }

        /// <summary>No enemy and no chest gives more for it, so no page promises more items for a sword or armour. The seven relics wait for a decision.</summary>
        [Test]
        public void GearForFightersPromisesNoMoreItems()
        {
            var db = Database();
            bool ForFights(ItemDefinition i) => i.EquipmentSkillId == GearFinds.Fighters || CombatSkills.Contains(i.EquipmentSkillId);
            string Said(ItemDefinition i) => string.Join(" | ", ItemCatalog.Stats(i), string.Join(" · ", GearPerks.Of(i).Select(p => GearPerks.Sentence(p.perk, p.amount, i.EquipmentSkillId))),
                Pachari.UI.EquipmentCompare.Difference(default, Pachari.UI.GearStats.Of(i)));
            var written = db.AllItems.Where(i => i.IsEquipment && i.YieldBonusPercent > 0).ToList();
            var relics = written.Where(i => ForFights(i) && i.Id.StartsWith("elite_")).Select(i => i.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "elite_boglight_wand", "elite_briarstring", "elite_cinderknife", "elite_nightthread", "elite_rimecaller", "elite_rootwall", "elite_wyrmshield" }, relics);
            Assert.Greater(written.Count(i => ForFights(i)), 70, "they still carry the number");
            foreach (var item in written)
                Assert.AreEqual(!ForFights(item) || relics.Contains(item.Id), Said(item).Contains(" items"), $"{item.DisplayName}: {Said(item)}");
        }

        /// <summary>The Bakery and Slow Sips help wherever a potion is drunk: a raid, the giant, a dungeon together and the tower all drink like this.</summary>
        [Test]
        public void TheBakeryAndSlowSipsCountInARaidToo()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses.First(b => !b.IsGiant);
            var potion = db.FindItem("minor_health_potion"); // weak enough that none of it is wasted
            (int heal, double used, int drunk) Drinks(int bakery, bool slowSips)
            {
                var session = RaidSimulation.Crafted(db, 99, 0);
                session.Inventory.Set(potion.Id, 100000);
                Assert.IsTrue(session.Equipment.TryEquip("combat", EquipmentSlot.Potion, potion, session.Inventory));
                if (bakery > 0) session.Town.SetLevel("bakery", bakery);
                if (slowSips) foreach (var step in ToolUpgrades.All(db).Where(u => u.Effects.Any(e => e.kind == UpgradeKind.PotionSave))) session.Tools.Grant(step, db);
                var dice = new Random(4);
                int heal = 0, drunk = 0, used = 0;
                for (int fight = 0; fight < 5000; fight++)
                {
                    // Comes in hurt, so the first thing is a potion.
                    var fighter = new RaidFighter(session, db, boss, 1, "melee", dice, (session.Combat.PlayerMaximumHealth / 10, 0));
                    fighter.Struck += (what, amount) => { if (what == RaidStrike.Healed) { heal = Math.Max(heal, amount); drunk++; } };
                    fighter.Tick(.25f, new RaidMoment(boss.Foe(0, 99), 1, 1));
                    used += fighter.PotionsUsed;
                }
                Assert.AreEqual(5000, drunk);
                Assert.AreEqual(100000 - session.Inventory.Count(potion.Id), used, "a potion that is not used up is not counted as used");
                Assert.AreEqual(session.Combat.PotionHealing(potion, "melee"), heal, "the forecast reckons with what a potion really heals");
                return (heal, (100000 - session.Inventory.Count(potion.Id)) / (double)drunk, drunk);
            }
            var plain = Drinks(0, false);
            Assert.AreEqual((potion.HealingAmount, 1.0), (plain.heal, plain.used));
            var baked = Drinks(5, false);
            Assert.AreEqual(potion.HealingAmount * 110 / 100, baked.heal, "the Bakery at its last level");
            var slow = Drinks(0, true);
            Assert.AreEqual(.88, slow.used, .02, "12% of the potions are not used up");
        }

        /// <summary>The same dungeon alone and as it is paid together: the gold of the ring, the upgrades and the goals of the player is in both.</summary>
        [Test]
        public void ADungeonTogetherPaysTheGoldBonusesOfThePlayerAsAlone()
        {
            var db = Database();
            var dungeon = db.Dungeons.OrderBy(d => d.RecommendedLevel).First();
            GameSession Player(GearPerk perk)
            {
                var session = RaidSimulation.Crafted(db, 99);
                if (Pieces().Where(i => ItemDefinition.IsRingSlot(i.EquipmentSlot) && i.GearPerks.Any(p => p.perk == perk) && (perk != GearPerk.EnemyGold || !i.GearPerks.Any(p => p.perk is GearPerk.DoubleGold or GearPerk.TripleGold)))
                    .OrderByDescending(i => i.GearRarity).FirstOrDefault() is { } ring)
                    Wear(session, "melee", ring, EquipmentSlot.Ring1);
                return session;
            }
            long Together(GameSession session, double share = 1)
            {
                var result = new RaidResult { Won = true };
                session.Combat.RollDungeon(result, dungeon, dungeon.Waves.Count, share, style => style == "melee" ? 1 : 0, (_, stance) => stance == Stance.Attack ? 1 : 0);
                return result.Gold;
            }
            long plain = dungeon.Waves.Sum(w => (long)w.Count * CombatManager.GoldFor(w.Enemy));

            var alone = Player(GearPerk.EnemyGold);
            Assert.Greater(alone.Combat.GearPerkFor("melee", GearPerk.EnemyGold), 0, "it wears a ring with gold from enemies");
            long before = alone.Gold;
            Assert.IsTrue(alone.Combat.StartDungeon(dungeon, "melee"), alone.Combat.LastMessage);
            for (int i = 0; i < 100000 && alone.Combat.IsActive; i++) alone.Combat.Tick(.25f);
            long earned = alone.Gold - before;
            Assert.Greater(earned, plain, "the bonus counts alone");
            Assert.AreEqual(earned, Together(Player(GearPerk.EnemyGold)), "and together");
            Assert.AreEqual(earned * .5, Together(Player(GearPerk.EnemyGold), .5), 1, "half of the part, half of the gold");

            var lucky = Player(GearPerk.TripleGold);
            if (lucky.Combat.GearPerkFor("melee", GearPerk.TripleGold) == 0) lucky = Player(GearPerk.DoubleGold);
            Assert.Greater(Enumerable.Range(0, 400).Average(_ => Together(lucky)), Together(Player(GearPerk.LastStand)) * 1.02, "a ring that sometimes doubles or triples it");
        }

        /// <summary>The gear that softens blows for somebody who is nearly beaten softens the cloud of a boss as well, alone as in a raid.</summary>
        [Test]
        public void GearForTheNearlyBeatenHelpsAgainstACloudToo()
        {
            var db = Database();
            var guard = db.AllItems.First(i => i.GearPerks.Any(p => p.perk == GearPerk.LastGuard));
            int less = guard.GearPerks.First(p => p.perk == GearPerk.LastGuard).amount;
            var (area, foe) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(p => BossMoves.Of(p.e.Id).Any(m => m.Kind == MoveKind.Cloud));
            // The health a cloud takes with one bite, from a player with much health left and from one with little.
            (int much, int little) Bites(bool worn)
            {
                int much = 0, little = 0;
                for (int fight = 0; fight < 30; fight++)
                {
                    var session = FightClimb.Fighter(db, 99, 99); // somebody new each time, because a fall takes gear; no potions, and every place is open
                    session.Equipment.DestroyEquipped("melee", EquipmentSlot.Tool); // with bare hands a fight goes on until the player falls
                    if (worn) Wear(session, "melee", guard, ItemDefinition.IsRingSlot(guard.EquipmentSlot) ? EquipmentSlot.Ring1 : null);
                    session.Combat.CloudHurt += hurt =>
                    {
                        if ((session.Combat.PlayerHealth + hurt) * 3 < session.Combat.PlayerMaximumHealth) little = Math.Max(little, hurt); else much = Math.Max(much, hurt);
                    };
                    Assert.IsTrue(session.Combat.StartAreaCombat(area, foe, "melee"), session.Combat.LastMessage);
                    for (int i = 0; i < 4000 && session.Combat.IsActive; i++) session.Combat.Tick(.1f);
                }
                Assert.IsTrue(much > 0 && little > 0, $"{foe.DisplayName}: the cloud was met with much health ({much}) and with little ({little})");
                return (much, little);
            }
            var bare = Bites(false);
            Assert.AreEqual(bare.much, bare.little, "without it the cloud bites everybody alike");
            var dressed = Bites(true);
            Assert.AreEqual(Math.Max(1, dressed.much * (100 - less) / 100.0), dressed.little, 1.01, $"{guard.DisplayName}: {less}% less");
            Assert.Less(dressed.little, dressed.much);
        }

        [Test]
        public void AFallNeverTakesALegendaryPiece()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 99);
            var legendary = Pieces().Where(i => i.GearRarity == GearRarity.Legendary).ToList();
            var rings = legendary.Where(i => ItemDefinition.IsRingSlot(i.EquipmentSlot)).ToList();
            Wear(session, "melee", rings[0], EquipmentSlot.Ring1);
            Wear(session, "melee", rings[1], EquipmentSlot.Ring2);
            Wear(session, "melee", legendary.First(i => i.EquipmentSlot == EquipmentSlot.Charm));
            Wear(session, "melee", legendary.First(i => i.EquipmentSlot == EquipmentSlot.Accessory));
            string[] Legendaries() => session.Equipment.All.Where(e => db.FindItem(e.itemId).GearRarity == GearRarity.Legendary).Select(e => e.itemId).OrderBy(id => id).ToArray();
            var worn = Legendaries();
            Assert.AreEqual(4, worn.Length);
            var die = typeof(CombatManager).GetMethod("Die", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int others = 0;
            for (int i = 0; i < 400; i++)
            {
                session.Skills.SetXp("melee", XpTable.XpForLevel(99));
                Assert.IsTrue(session.Combat.StartAreaCombat(db.CombatAreas[0], db.CombatAreas[0].Enemies[0], "melee"));
                die.Invoke(session.Combat, new object[] { "Test" });
                if (session.Combat.LastDeathItemId != null) others++;
                session.Combat.Respawn();
            }
            CollectionAssert.AreEqual(worn, Legendaries());
            Assert.Greater(others, 0, "other gear is still at risk");
        }

        [Test]
        public void WorkGearIsNeverFighterGear()
        {
            foreach (var item in Database().AllItems.Where(i => i.GearRarity != GearRarity.None))
                Assert.AreEqual(item.EquipmentSkillId == GearFinds.Fighters && item.EquipmentSlot != EquipmentSlot.Charm, item.IsFighterGear, item.DisplayName);
        }
    }
}
