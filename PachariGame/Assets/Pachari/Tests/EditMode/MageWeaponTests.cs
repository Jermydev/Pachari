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
    /// <summary>Staffs take both hands, a wand leaves one for a spell book, and the two ways are worth the same.</summary>
    public class MageWeaponTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private IEnumerable<ItemDefinition> Books => database.AllItems.Where(i => i.IsSpellBook()).OrderBy(i => i.RequiredSkillLevel);
        private static readonly int[] Steps = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95, 99 };

        /// <summary>A mage of this level in crafted robes, with the staff or with the wand and the book of the level.</summary>
        public static GameSession Mage(SkillDatabase database, int level, bool wand, bool book = true, int potions = 0)
        {
            var session = RaidSimulation.Crafted(database, level, potions);
            session.Equipment.DestroyEquipped("magic", EquipmentSlot.Tool);
            session.Equipment.DestroyEquipped("magic", EquipmentSlot.Book);
            ItemDefinition Best(Func<ItemDefinition, bool> kind) => database.Skills.Where(s => s.Group == SkillGroup.Crafting).SelectMany(s => s.Actions)
                .Where(a => a.Item != null && a.Category != "Relics" && a.Item.RequiredSkillLevel <= level && kind(a.Item)).Select(a => a.Item)
                .OrderByDescending(i => i.RequiredSkillLevel).First();
            session.Equipment.Restore("magic", EquipmentSlot.Tool, Best(i => wand ? i.IsWand() : i.IsStaff()).Id, database, level);
            if (wand && book) session.Equipment.Restore("magic", EquipmentSlot.Book, Best(i => i.IsSpellBook()).Id, database, level);
            return session;
        }

        /// <summary>Damage a second in a long fight; enemies beaten and health lost in an hour, really fought, against the strongest one a mage of this level meets; and floors climbed.</summary>
        public static (double damage, double kills, double lost, double floors) Measure(SkillDatabase database, int level, bool wand, bool book = true)
        {
            var session = Mage(database, level, wand, book, 1000000);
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
            if (level >= TowerCatalog.MinimumLevel)
                for (int i = 0; i < 12; i++)
                {
                    var climber = Mage(database, level, wand, book, 1000);
                    var clock = new TowerSimulation.Clock();
                    clock.LocalNow = clock.LocalNow.AddDays(7 * i);
                    var tower = new EndlessTower(climber, database, _ => { }, new Random(level * 1000 + i)) { Clock = clock };
                    tower.Restore(new Pachari.Save.SaveData { towerPaidFloor = 100000 });
                    tower.UseStyle("magic");
                    Assert.IsTrue(tower.Enter(), tower.WhyNot());
                    while (tower.IsRunning) tower.Tick(.5f);
                    floors += tower.Result.Floors / 12.0;
                }
            return (damage, kills, lost, floors);
        }



        [Test]
        public void ThereIsAWandForEveryStaffThatCanBeCarvedAndTenBooks()
        {
            var staves = database.Get("woodworking").Actions.Where(a => a.Item.IsStaff()).OrderBy(a => a.RequiredLevel).ToList();
            var wands = database.Get("woodworking").Actions.Where(a => a.Item.IsWand()).OrderBy(a => a.RequiredLevel).ToList();
            CollectionAssert.AreEqual(staves.Select(a => a.Item.RequiredSkillLevel), wands.Select(a => a.Item.RequiredSkillLevel));
            foreach (var (staff, wand) in staves.Zip(wands, (s, w) => (s, w))) Assert.That(wand.RequiredLevel - staff.RequiredLevel, Is.InRange(2, 5), $"{wand.Id}: the staff comes first");
            CollectionAssert.AreEqual(new[] { 1, 10, 20, 30, 40, 50, 60, 70, 85, 95 }, Books.Select(b => b.RequiredSkillLevel));
            int power = 0, barrier = 0;
            foreach (var book in Books)
            {
                var recipe = database.FindSourceAction(book.Id);
                Assert.AreEqual("weaving", recipe.Skill.Id, book.Id);
                Assert.AreEqual(book.RequiredSkillLevel, recipe.RequiredLevel, "worn as soon as it can be made");
                Assert.IsNotNull(book.Icon, book.Id);
                Assert.Greater(book.CombatPower, power, book.Id);
                Assert.GreaterOrEqual(ClassDefence.BarrierOf(book), Math.Max(1, barrier), book.Id);
                (power, barrier) = (book.CombatPower, ClassDefence.BarrierOf(book));
            }
        }

        [Test]
        public void WandAndBookAreWorthTheStaff()
        {
            double killsStaff = 0, killsBoth = 0, lostStaff = 0, lostBoth = 0, floorsStaff = 0, floorsBoth = 0;
            foreach (int level in Steps)
            {
                var staff = Measure(database, level, false);
                var both = Measure(database, level, true);
                Assert.That(both.damage, Is.EqualTo(staff.damage).Within(level == 1 ? 12 : 5).Percent, $"damage a second at level {level}: the first hits are so small that a point is a tenth");
                Assert.Less(Measure(database, level, true, false).damage, staff.damage * .93, $"a wand alone is weaker at level {level}");
                killsStaff += staff.kills; killsBoth += both.kills;
                lostStaff += staff.lost; lostBoth += both.lost;
                floorsStaff += staff.floors; floorsBoth += both.floors;
            }
            Assert.That(killsBoth, Is.EqualTo(killsStaff).Within(5).Percent, "enemies beaten");
            Assert.That(lostBoth, Is.EqualTo(lostStaff).Within(30).Percent, "health lost: the barrier of the book makes the wand the safer one"); // a special attack that ends a fight early counts for more with the slower one
            Assert.That(floorsBoth, Is.EqualTo(floorsStaff).Within(5).Percent, "tower floors");
        }

        [Test]
        public void AWandIsQuickAndLightAndAStaffSlowAndHard()
        {
            GameSession staff = Mage(database, 60, false), wand = Mage(database, 60, true);
            var foe = database.CombatAreas[0].Enemies[0];
            Assert.Less(wand.Combat.RaidHitSeconds("magic"), staff.Combat.RaidHitSeconds("magic") * .8f);
            Assert.Less(wand.Combat.RaidHit(foe, "magic"), staff.Combat.RaidHit(foe, "magic") * .8);
            Assert.Greater(wand.Combat.MaximumBarrierFor("magic"), staff.Combat.MaximumBarrierFor("magic"));
        }

        private GameSession WithBook(string weapon, string book)
        {
            var session = GameSession.CreateNew(0, "Hands", DateTime.UtcNow, database);
            session.Skills.SetXp("magic", XpTable.XpForLevel(50));
            foreach (string id in new[] { "oak_wand", "oak_staff", "frostbound_tome", "yew_bow" }) session.Inventory.Add(id, 1);
            if (weapon != null) Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem(weapon)));
            if (book != null) Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Book, database.FindItem(book)), session.Combat.LastMessage);
            return session;
        }

        [Test]
        public void AStaffPutsTheBookBackAndKeepsItOut()
        {
            var session = WithBook("oak_wand", "frostbound_tome");
            Assert.IsFalse(session.Combat.BothHandsTaken("magic"));
            Assert.AreEqual(0, session.Inventory.Count("frostbound_tome"));
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("oak_staff")));
            Assert.IsNull(session.Equipment.GetItemId("magic", EquipmentSlot.Book));
            Assert.AreEqual(1, session.Inventory.Count("frostbound_tome"), "the book is in the bank");
            StringAssert.Contains("both hands", session.Combat.LastMessage);
            Assert.IsTrue(session.Combat.BothHandsTaken("magic"));
            Assert.IsFalse(session.Combat.TryEquipItem("magic", EquipmentSlot.Book, database.FindItem("frostbound_tome")));
            StringAssert.Contains("both hands", session.Combat.LastMessage);
            Assert.AreEqual(1, session.Inventory.Count("frostbound_tome"));
        }

        [Test]
        public void AStaffAboveYourLevelLeavesTheBookInYourHand()
        {
            var session = WithBook("oak_wand", "frostbound_tome");
            session.Inventory.Add("starwood_staff", 1);
            Assert.IsFalse(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("starwood_staff")));
            Assert.AreEqual("frostbound_tome", session.Equipment.GetItemId("magic", EquipmentSlot.Book));
            Assert.AreEqual("oak_wand", session.Equipment.GetItemId("magic", EquipmentSlot.Tool));
        }

        [Test]
        public void ArchersNeedBothHands()
        {
            var session = WithBook(null, null);
            session.Skills.SetXp("ranged", XpTable.XpForLevel(50));
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, database.FindItem("yew_bow")));
            Assert.IsTrue(session.Combat.BothHandsTaken("ranged"));
            Assert.IsTrue(database.AllItems.Where(i => i.EquipmentSkillId == "ranged" && i.EquipmentSlot == EquipmentSlot.Tool).All(i => i.IsTwoHanded()));
            Assert.IsFalse(database.FindItem("copper_shield").Fits("ranged", EquipmentSlot.Book));
        }

        [Test]
        public void ASaveWithAStaffAndABookGetsTheBookBackInTheBank()
        {
            var data = WithBook("oak_wand", "frostbound_tome").ToSaveData(DateTime.UtcNow);
            var kept = GameSession.FromSave(0, data, database);
            Assert.AreEqual("frostbound_tome", kept.Equipment.GetItemId("magic", EquipmentSlot.Book), "a wand and a book stay as they were");
            int at = data.equipment.FindIndex(e => e.itemId == "oak_wand");
            data.equipment[at] = new Pachari.Save.EquipmentEntry { skillId = "magic", slot = EquipmentSlot.Tool, itemId = "maple_staff" };
            var loaded = GameSession.FromSave(0, data, database);
            Assert.IsNull(loaded.Equipment.GetItemId("magic", EquipmentSlot.Book));
            Assert.AreEqual(1, loaded.Inventory.Count("frostbound_tome"));
            Assert.IsTrue(loaded.LoadNotes.Any(n => n.Contains("Frostbound Tome")));
            Assert.AreEqual("maple_staff", loaded.Equipment.GetItemId("magic", EquipmentSlot.Tool));
        }

        [Test]
        public void ASavedSetKeepsTheBookWithItsWand()
        {
            var session = WithBook("oak_wand", "frostbound_tome");
            var light = session.GearSets.SaveNew("magic", "Light");
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("oak_staff")));
            var heavy = session.GearSets.SaveNew("magic", "Heavy");
            Assert.IsTrue(session.GearSets.Wear(light).Complete);
            Assert.AreEqual("frostbound_tome", session.Equipment.GetItemId("magic", EquipmentSlot.Book));
            Assert.IsTrue(session.GearSets.Wear(heavy).Complete);
            Assert.IsNull(session.Equipment.GetItemId("magic", EquipmentSlot.Book));
            Assert.AreEqual(1, session.Inventory.Count("frostbound_tome"));
        }

        /// <summary>The same for a book beside a staff: with a full bank, and when the wand of the set is gone.</summary>
        [Test]
        public void ASavedSetNeverLeavesTheBookBesideAStaff()
        {
            var session = WithBook("oak_wand", "frostbound_tome");
            var light = session.GearSets.SaveNew("magic", "Light");
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, database.FindItem("oak_staff")));
            var heavy = session.GearSets.SaveNew("magic", "Heavy");
            (string, string) Hands() => (session.Equipment.GetItemId("magic", EquipmentSlot.Tool), session.Equipment.GetItemId("magic", EquipmentSlot.Book));

            long wands = session.Inventory.Count("oak_wand");
            session.Inventory.Set("oak_wand", 0);
            var report = session.GearSets.Wear(light);
            Assert.AreEqual(("oak_staff", (string)null), Hands(), report.Text);
            Assert.AreEqual(1, session.Inventory.Count("frostbound_tome"));
            StringAssert.EndsWith("A staff needs both hands. Put on a wand first.", report.Text);

            session.Inventory.Set("oak_wand", wands);
            Assert.IsTrue(session.GearSets.Wear(light).Complete);
            foreach (var item in database.AllItems.Where(i => i != null && session.Inventory.Count(i.Id) == 0 && !session.Equipment.Wears(i.Id)))
                if (session.Inventory.UsedSlots < session.Inventory.Capacity) session.Inventory.Add(item.Id, 1);
            report = session.GearSets.Wear(heavy);
            Assert.AreEqual(("oak_wand", "frostbound_tome"), Hands(), report.Text);
            StringAssert.EndsWith("A staff needs both hands, and your bank has no room for your Frostbound Tome.", report.Text);
        }

        public static string Table(SkillDatabase database)
        {
            var text = new StringBuilder();
            foreach (int level in Steps)
            {
                var staff = Measure(database, level, false); var both = Measure(database, level, true); var bare = Measure(database, level, true, false);
                text.AppendLine($"level {level}: damage a second staff {staff.damage:0.0}, wand+book {both.damage:0.0} ({100 * both.damage / staff.damage:0}%), wand alone {100 * bare.damage / staff.damage:0}%" +
                    $" | beaten an hour {staff.kills:0}, {both.kills:0}, alone {bare.kills:0} | health lost {staff.lost:0}, {both.lost:0}, alone {bare.lost:0} | tower floors {staff.floors:0.0}, {both.floors:0.0}, alone {bare.floors:0.0}");
            }
            return text.ToString();
        }
    }
}
