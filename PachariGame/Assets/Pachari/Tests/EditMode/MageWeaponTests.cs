using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A staff casts slowly and hard for two runes, a wand quickly and lightly for one, and the staff of a level does 5% more over time. A mage holds nothing beside them.</summary>
    public class MageWeaponTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private static readonly int[] Steps = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95, 99 };

        /// <summary>A mage of this level in crafted robes, with the staff or the wand of the level.</summary>
        public static GameSession Mage(SkillDatabase database, int level, bool wand, int potions = 0)
        {
            var session = RaidSimulation.Crafted(database, level, potions);
            session.Equipment.DestroyEquipped("magic", EquipmentSlot.Tool);
            ItemDefinition Best(Func<ItemDefinition, bool> kind) => database.Skills.Where(s => s.Group == SkillGroup.Crafting).SelectMany(s => s.Actions)
                .Where(a => a.Item != null && a.Category != "Relics" && a.Item.RequiredSkillLevel <= level && kind(a.Item)).Select(a => a.Item)
                .OrderByDescending(i => i.RequiredSkillLevel).First();
            session.Equipment.Restore("magic", EquipmentSlot.Tool, Best(i => wand ? i.IsWand() : i.IsStaff()).Id, database, level);
            return session;
        }

        /// <summary>Damage a second in a long fight; enemies beaten and health lost in an hour, really fought, against the strongest one a mage of this level meets; and floors climbed.</summary>
        public static (double damage, double kills, double lost, double floors) Measure(SkillDatabase database, int level, bool wand, bool tower = true)
        {
            var session = Mage(database, level, wand, 1000000);
            foreach (string gate in database.CombatAreas.Select(a => a.Id).Concat(database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(database.Dungeons.Select(d => d.Id)))
                session.Combat.Records[gate] = 1000;
            session.Combat.Note("summit_map");
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(p => !p.e.IsBoss && Math.Max(p.a.RequiredLevel, p.e.Level) <= level)
                .OrderByDescending(p => p.e.Level).First();
            double damage = session.Combat.RaidHit(enemy, "magic") / session.Combat.RaidHitSeconds("magic");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "magic"), session.Combat.LastMessage);
            int kills = 0;
            session.Combat.EnemyDefeated += _ => kills++;
            UnityEngine.Random.InitState(7);
            long before = session.Combat.DamageTaken;
            for (int i = 0; i < 3600 * 4 && session.Combat.IsActive; i++)
            {
                session.Skills.SetXp("magic", XpTable.XpForLevel(level)); session.Skills.SetXp("defence", XpTable.XpForLevel(level));
                session.Combat.Tick(.25f);
            }
            Assert.IsTrue(session.Combat.IsActive, "with potions a mage never falls here");
            double lost = session.Combat.DamageTaken - before;
            double floors = 0;
            if (tower && level >= TowerCatalog.MinimumLevel)
                for (int i = 0; i < 12; i++)
                {
                    var climber = Mage(database, level, wand, 1000);
                    var clock = new TowerSimulation.Clock();
                    clock.LocalNow = clock.LocalNow.AddDays(7 * i);
                    var climb = new EndlessTower(climber, database, _ => { }, new Random(level * 1000 + i)) { Clock = clock };
                    climb.Restore(new Pachari.Save.SaveData { towerPaidFloor = 100000 });
                    climb.UseStyle("magic");
                    Assert.IsTrue(climb.Enter(), climb.WhyNot());
                    while (climb.IsRunning) climb.Tick(.5f);
                    floors += climb.Result.Floors / 12.0;
                }
            return (damage, kills, lost, floors);
        }


        // Every level at which there is a new staff and a new wand.
        private static readonly int[] WeaponSteps = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };

        private ItemDefinition Made(int level, bool wand) => database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null).Select(a => a.Item)
            .First(i => i.RequiredSkillLevel == level && !i.Id.StartsWith("elite_") && (wand ? i.IsWand() : i.IsStaff()));

        /// <summary>
        /// The damage a second of a mage of this level with this weapon in a long fight, special attacks and luck counted, against enemies of many different wards: a hit does whole points,
        /// and one enemy alone would show the rounding.
        /// </summary>
        private double DamagePerSecond(int level, ItemDefinition weapon, bool runes)
        {
            var session = Mage(database, level, false);
            session.Equipment.DestroyEquipped("magic", EquipmentSlot.Tool);
            Assert.IsTrue(session.Equipment.Restore("magic", EquipmentSlot.Tool, weapon.Id, database, level), weapon.Id);
            if (!runes) foreach (var rune in database.AllItems.Where(i => i.IsRune)) session.Inventory.Set(rune.Id, 0);
            var combat = session.Combat;
            const int health = 1_000_000, wards = 40;
            return Enumerable.Range(0, wards).Average(ward =>
            {
                var foe = new CombatEnemyDefinition("even", "Even", level, health, 10, ward, ward, CombatDamageType.Neutral, 3, 1, null);
                return health / SpecialForecast.PerEnemy(combat.Specials, false, "magic", level, combat.RaidHit(foe, "magic") * combat.LuckyHitsOnAverage("magic"), 100, combat.RaidHitSeconds("magic"),
                    0, new CombatEnemyFacts(health, 3, false), combat.PlayerMaximumHealth).Seconds;
            });
        }

        [Test]
        public void ThereIsAWandForEveryStaffThatCanBeCarved()
        {
            var made = database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null && !a.Item.Id.StartsWith("elite_")).OrderBy(a => a.RequiredLevel).ToList();
            var staves = made.Where(a => a.Item.IsStaff()).ToList();
            var wands = made.Where(a => a.Item.IsWand()).ToList();
            CollectionAssert.AreEqual(WeaponSteps, staves.Select(a => a.Item.RequiredSkillLevel));
            CollectionAssert.AreEqual(WeaponSteps, wands.Select(a => a.Item.RequiredSkillLevel));
            foreach (var (staff, wand) in staves.Zip(wands, (s, w) => (s, w)))
            {
                Assert.That(wand.RequiredLevel - staff.RequiredLevel, Is.InRange(2, 5), $"{wand.Id}: the staff comes first");
                Assert.AreEqual(staff.Item.CombatPower, wand.Item.CombatPower, $"{wand.Id}: what tells them apart is in MageWeapons");
            }
        }

        /// <summary>The owner's rule: staffs hit bigger and slower, wands smaller and faster, and over time a staff does about 5% more.</summary>
        [Test]
        public void AStaffDoesFivePercentMoreThanTheWandOfItsLevel()
        {
            foreach (int level in WeaponSteps)
                foreach (bool runes in new[] { true, false })
                {
                    // Whole points: at level 1 a hit is under ten of them.
                    double ahead = DamagePerSecond(level, Made(level, false), runes) / DamagePerSecond(level, Made(level, true), runes);
                    Assert.That(ahead, Is.EqualTo(MageWeapons.StaffAhead).Within(level < 10 ? .08 : level < 30 ? .03 : .01), $"level {level}{(runes ? "" : ", without runes")}");
                }
        }

        [Test]
        public void TheNewWeaponIsBetterThanTheOldOneWhateverItIs()
        {
            for (int i = 1; i < WeaponSteps.Length; i++)
            {
                int level = WeaponSteps[i];
                Assert.Greater(DamagePerSecond(level, Made(level, true), true), DamagePerSecond(level, Made(WeaponSteps[i - 1], false), true), $"the wand of level {level} beside the staff of level {WeaponSteps[i - 1]}");
            }
        }

        /// <summary>The same really fought: enemies beaten, health lost and floors of the tower.</summary>
        [Test]
        public void InRealFightsTheStaffIsAsLittleAhead()
        {
            double killsStaff = 0, killsWand = 0, lostStaff = 0, lostWand = 0, floorsStaff = 0, floorsWand = 0;
            foreach (int level in Steps)
            {
                var staff = Measure(database, level, false);
                var wand = Measure(database, level, true);
                killsStaff += staff.kills; killsWand += wand.kills;
                lostStaff += staff.lost; lostWand += wand.lost;
                floorsStaff += staff.floors; floorsWand += wand.floors;
            }
            Assert.That(killsStaff / killsWand, Is.InRange(1, 1.07), "enemies beaten");
            Assert.That(lostStaff / lostWand, Is.InRange(.7, 1.3), "health lost"); // a special attack that ends a fight early counts for more with the slower one
            Assert.That(floorsStaff / floorsWand, Is.InRange(.98, 1.07), "tower floors");
        }

        [Test]
        public void AWandIsQuickAndLightAndAStaffSlowAndHard()
        {
            GameSession staff = Mage(database, 60, false), wand = Mage(database, 60, true);
            var foe = database.CombatAreas[0].Enemies[0];
            Assert.Less(wand.Combat.RaidHitSeconds("magic"), staff.Combat.RaidHitSeconds("magic") * .8f);
            Assert.Less(wand.Combat.RaidHit(foe, "magic"), staff.Combat.RaidHit(foe, "magic") * .8);
            Assert.AreEqual(wand.Combat.MaximumBarrierFor("magic"), staff.Combat.MaximumBarrierFor("magic"), "the barrier is in the robes");
            Assert.AreEqual((1, 2), (MageWeapons.RunesFor(Made(60, true)), MageWeapons.RunesFor(Made(60, false))));
        }

        /// <summary>A whole set of robes gives what robes and the spell book of the level gave together.</summary>
        [Test]
        public void TheRobesHoldTheBarrierOfTheBooks() =>
            CollectionAssert.AreEqual(new[] { 3, 4, 7, 8, 9, 11, 12, 13, 15, 17, 19 }, WeaponSteps.Select(ClassDefence.SetBarrier));

        [Test]
        public void ArchersNeedBothHands()
        {
            var session = GameSession.CreateNew(0, "Hands", DateTime.UtcNow, database);
            session.Skills.SetXp("ranged", XpTable.XpForLevel(50));
            session.Inventory.Add("yew_bow", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, database.FindItem("yew_bow")));
            Assert.IsTrue(session.Combat.BothHandsTaken("ranged"));
            Assert.IsTrue(database.AllItems.Where(i => i.EquipmentSkillId == "ranged" && i.EquipmentSlot == EquipmentSlot.Tool).All(i => i.IsTwoHanded()));
        }

        // ---- No second hand, and the books of old saves ----

        [Test]
        public void AMageHoldsNothingBesideTheWeapon()
        {
            Assert.IsFalse(database.AllItems.Any(i => i != null && i.EquipmentSlot == EquipmentSlot.Book));
            Assert.IsFalse(GearSets.SlotsOf("magic").Any(s => s.slot == EquipmentSlot.Book || s.owner == "defence"));
            Assert.AreEqual((10, 11), (Cells("magic"), Cells("melee")), "one place less than a knight has: the shield");
            int Cells(string style) => Pachari.UI.CombatPanel.CellsFor(style).Count(c => c.slot != null && c.slot != EquipmentSlot.Ammo || c.shield);
            var session = Mage(database, 60, false);
            string shield = session.Equipment.GetItemId("defence", EquipmentSlot.Tool);
            Assert.IsNotEmpty(shield, "the shield stays for the knight");
            session.Inventory.Add("redwood_wand", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("redwood_wand")));
            Assert.AreEqual((shield, "Redwood Wand equipped."), (session.Equipment.GetItemId("defence", EquipmentSlot.Tool), session.Combat.LastMessage));
        }

        /// <summary>Worn, banked, in a trade that waits, and the gold of their set: all of it is paid, told in one sentence, and only once.</summary>
        [Test]
        public void TheSpellBooksOfAnOldSaveArePaidInFull()
        {
            var session = GameSession.CreateNew(0, "Old", DateTime.UtcNow, database);
            session.Skills.SetXp("magic", XpTable.XpForLevel(50));
            session.Inventory.Add("oak_wand", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("oak_wand")));
            var set = session.GearSets.SaveNew("magic", "Light");
            var data = session.ToSaveData(DateTime.UtcNow);
            var worn = new Pachari.Save.EquipmentEntry { skillId = "magic", slot = EquipmentSlot.Book, itemId = "frostbound_tome" };
            data.equipment.Add(worn);
            data.gearSets[0].pieces.Add(worn);
            data.items.Add(new Pachari.Save.ItemCountEntry { id = "frostbound_tome", count = 2 });
            data.items.Add(new Pachari.Save.ItemCountEntry { id = "worldheart_codex", count = 1 });
            data.tradeHeldItems.Add(new Pachari.Save.ItemCountEntry { id = "book_of_sparks", count = 3 });
            data.itemSetsReady.Add(RetiredItems.BookSet);
            data.lockedItemIds = new List<string> { "worldheart_codex" };
            const long gold = 3 * 63 + 953 + 3 * 32 + 63_900;
            var loaded = GameSession.FromSave(0, data, database);
            for (int load = 0; load < 2; load++)
            {
                Assert.AreEqual(session.Gold + gold, loaded.Gold, $"load {load}");
                Assert.AreEqual(load == 0 ? 1 : 0, loaded.LoadNotes.Count(n => n == RetiredItems.BooksNote(gold)));
                Assert.AreEqual("oak_wand", loaded.Equipment.GetItemId("magic", EquipmentSlot.Tool));
                Assert.IsTrue(string.IsNullOrEmpty(loaded.Equipment.GetItemId("magic", EquipmentSlot.Book)));
                Assert.IsFalse(loaded.Inventory.Slots.Any(RetiredItems.IsSpellBook));
                Assert.IsTrue(loaded.GearSets.Wear(loaded.GearSets.All[0]).Complete, "a saved set goes on without its book");
                loaded = GameSession.FromSave(0, loaded.ToSaveData(DateTime.UtcNow), database);
            }
            StringAssert.Contains("65,138 gold", RetiredItems.BooksNote(gold));
        }

        /// <summary>Hit, seconds, damage a second and runes an hour of both weapons at every step, for reports.</summary>
        public static string Table(SkillDatabase database)
        {
            database.ClearIndex();
            var tests = new MageWeaponTests { database = database };
            var text = new StringBuilder();
            foreach (int level in WeaponSteps)
            {
                text.Append($"level {level}:");
                foreach (bool wand in new[] { true, false })
                {
                    var session = Mage(database, level, wand);
                    var foe = new CombatEnemyDefinition("even", "Even", level, 1000000, 10, level / 3, level / 3, CombatDamageType.Neutral, 3, 1, null);
                    double seconds = session.Combat.RaidHitSeconds("magic");
                    var weapon = tests.Made(level, wand);
                    text.Append($" {(wand ? "wand" : "| staff")} power {weapon.CombatPower}, hit {session.Combat.RaidHit(foe, "magic")}, {seconds:0.00} s, {tests.DamagePerSecond(level, weapon, true):0.0} a second ({tests.DamagePerSecond(level, weapon, false):0.0} without runes), {3600 / seconds * MageWeapons.RunesFor(weapon):0} runes an hour");
                }
                int at = Array.IndexOf(WeaponSteps, level);
                double wands = tests.DamagePerSecond(level, tests.Made(level, true), true);
                text.Append($" | staff {100 * (tests.DamagePerSecond(level, tests.Made(level, false), true) / wands - 1):+0.0;-0.0}%, without runes {100 * (tests.DamagePerSecond(level, tests.Made(level, false), false) / tests.DamagePerSecond(level, tests.Made(level, true), false) - 1):+0.0;-0.0}%");
                if (at > 0) text.Append($", new wand beside the staff before {100 * (wands / tests.DamagePerSecond(level, tests.Made(WeaponSteps[at - 1], false), true) - 1):+0.0;-0.0}%");
                var (staff, light) = (Measure(database, level, false, false), Measure(database, level, true, false));
                text.AppendLine($" | beaten an hour {staff.kills:0} / {light.kills:0}, health lost {staff.lost:0} / {light.lost:0} (staff / wand)");
            }
            return text.ToString();
        }
    }
}
