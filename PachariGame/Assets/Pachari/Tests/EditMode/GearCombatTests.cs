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
                    var foe = new CombatEnemyDefinition("x", "X", 90, 1000, 80, 20, 20, CombatDamageType.Melee, CombatDamageType.Neutral, CombatDamageType.Neutral, 2.4f, 0, null);
                    return (session.Combat.RaidHit(foe, style) / session.Combat.RaidHitSeconds(style) * session.Combat.LuckyHitsOnAverage(style), session.Combat.IncomingDamageFrom(foe, style));
                }
                var plain = Numbers(false); var best = Numbers(true);
                UnityEngine.Debug.Log($"[jewels] {style}: damage a second x{best.perSecond / plain.perSecond:0.00}, blow {plain.taken} to {best.taken}");
                Assert.That(best.perSecond / plain.perSecond, Is.InRange(1.05, 1.45), style);
                Assert.That(best.taken, Is.InRange(plain.taken * .75, plain.taken * 1.05), style);
            }
        }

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
