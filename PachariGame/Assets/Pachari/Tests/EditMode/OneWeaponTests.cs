using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>What is in the hands stays there through a fight, on every way that puts gear on. A stopped fight begins anew with another weapon.</summary>
    public class OneWeaponTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New()
        {
            var session = RaidSimulation.Crafted(database, 60);
            foreach (var enemy in database.CombatAreas.SelectMany(x => x.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            return session;
        }

        private ItemDefinition Other(GameSession session, string owner, EquipmentSlot slot, Func<ItemDefinition, bool> suits = null) =>
            database.AllItems.First(i => i != null && i.Fits(owner, slot) && i.EquipmentSkillId == owner && i.RequiredSkillLevel <= 60 && (owner == "defence" || slot != EquipmentSlot.Tool || i.CombatPower > 0) && suits?.Invoke(i) != false && !session.Equipment.Wears(i.Id));

        private void Start(GameSession session, string style)
        {
            var area = database.CombatAreas.First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(), style), session.Combat.LastMessage);
        }

        [Test] public void NothingInTheHandsChangesInAFight() => Cases.Run(this);
        private void NothingInTheHandsChangesInAFight([Values("melee", "ranged", "magic")] string style)
        {
            var session = New();
            var combat = session.Combat;
            var weapon = Other(session, style, EquipmentSlot.Tool, i => !i.IsTwoHanded() || style == "ranged");
            session.Inventory.Set(weapon.Id, 1);
            string before = combat.GetEquippedItemId(style, EquipmentSlot.Tool);
            Start(session, style);
            Assert.IsFalse(combat.TryEquipItem(style, EquipmentSlot.Tool, weapon));
            Assert.AreEqual("Stop the fight to change your weapon.", combat.LastMessage);
            Assert.IsFalse(combat.TryUnequipItem(style, EquipmentSlot.Tool));
            Assert.AreEqual(0, BetterGear.Wear(session, new[] { new GearSwap { Skill = database.Get(style), Slot = EquipmentSlot.Tool, New = weapon } }));
            Assert.AreEqual(before, combat.GetEquippedItemId(style, EquipmentSlot.Tool));
            Assert.AreEqual(1, session.Inventory.Count(weapon.Id));
            if (style == "melee")
            {
                var shield = Other(session, "defence", EquipmentSlot.Tool, i => i.IsShield);
                session.Inventory.Set(shield.Id, 1);
                Assert.IsFalse(combat.TryEquipItem("defence", EquipmentSlot.Tool, shield));
            }
            if (style == "magic")
            {
                var book = Other(session, "magic", EquipmentSlot.Book);
                session.Inventory.Set(book.Id, 1);
                Assert.IsFalse(combat.TryEquipItem("magic", EquipmentSlot.Book, book));
                Assert.AreEqual(CombatManager.StopToChangeText, combat.LastMessage);
            }
            // Armour, jewelry and potions as ever, and the weapon of another class.
            var helmet = Other(session, style, EquipmentSlot.Helmet);
            session.Inventory.Set(helmet.Id, 1);
            Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Helmet, helmet), combat.LastMessage);
            var potion = database.HealingItems.First(i => i.Id != combat.GetEquippedItemId("combat", EquipmentSlot.Potion));
            session.Inventory.Set(potion.Id, 5);
            Assert.IsTrue(combat.TryEquipItem("combat", EquipmentSlot.Potion, potion), combat.LastMessage);
            string another = style == "ranged" ? "melee" : "ranged";
            var spare = Other(session, another, EquipmentSlot.Tool);
            session.Inventory.Set(spare.Id, 1);
            Assert.IsTrue(combat.TryEquipItem(another, EquipmentSlot.Tool, spare), combat.LastMessage);
            Assert.IsTrue(combat.IsActive, "the fight went on");
            combat.Stop();
            Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Tool, weapon), combat.LastMessage);
        }

        [Test]
        public void AGearSetLeavesTheWeaponInTheFightAndPutsTheRestOn()
        {
            var session = New();
            var combat = session.Combat;
            string sword = combat.GetEquippedItemId("melee", EquipmentSlot.Tool), shield = combat.GetEquippedItemId("defence", EquipmentSlot.Tool);
            var great = Other(session, "melee", EquipmentSlot.Tool, i => i.IsGreatsword());
            var helmet = Other(session, "melee", EquipmentSlot.Helmet);
            var first = session.GearSets.SaveNew("melee");
            foreach (var piece in new[] { great, helmet }) { session.Inventory.Set(piece.Id, 1); Assert.IsTrue(combat.TryEquipItem("melee", piece.EquipmentSlot, piece), combat.LastMessage); }
            var second = session.GearSets.SaveNew("melee");
            Assert.IsTrue(session.GearSets.Wear(first).Complete);
            Start(session, "melee");
            var report = session.GearSets.Wear(second);
            Assert.AreEqual(1, report.Problems.Count, report.Text);
            StringAssert.Contains(CombatManager.StopToChangeText, report.Text);
            Assert.AreEqual((sword, shield, helmet.Id), (combat.GetEquippedItemId("melee", EquipmentSlot.Tool), combat.GetEquippedItemId("defence", EquipmentSlot.Tool), combat.GetEquippedItemId("melee", EquipmentSlot.Helmet)));
            combat.Stop();
            Assert.IsTrue(session.GearSets.Wear(second).Complete);
            Assert.AreEqual((great.Id, (string)null), (combat.GetEquippedItemId("melee", EquipmentSlot.Tool), combat.GetEquippedItemId("defence", EquipmentSlot.Tool)));
        }

        [Test]
        public void AStoppedFightBeginsAnewWithAnotherWeapon()
        {
            var session = New();
            var combat = session.Combat;
            var weapon = Other(session, "melee", EquipmentSlot.Tool, i => !i.IsTwoHanded());
            session.Inventory.Set(weapon.Id, 1);
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Level is > 20 and <= 45 && !e.IsBoss).OrderByDescending(e => e.MaximumHealth).First();
            Assert.IsTrue(combat.StartAreaCombat(database.CombatAreas.First(a => a.Enemies.Contains(enemy)), enemy, "melee"), combat.LastMessage);
            for (int i = 0; i < 200 && combat.EnemyHealth == enemy.MaximumHealth; i++) combat.Tick(.5f);
            int left = combat.EnemyHealth;
            Assert.That(left, Is.InRange(1, enemy.MaximumHealth - 1));
            combat.Stop(); combat.Resume();
            Assert.AreEqual(left, combat.EnemyHealth, "the same weapon goes on where it stopped");
            combat.Stop();
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, weapon));
            StringAssert.Contains("will be whole again", combat.LastMessage);
            combat.Resume();
            Assert.AreEqual((true, enemy.MaximumHealth), (combat.IsActive, combat.EnemyHealth));

            // A dungeon is one run: it begins at its first wave.
            var dungeon = database.Dungeons.First(d => d.RecommendedLevel <= 40 && d.Waves.Count > 1);
            combat.Stop();
            Assert.IsTrue(combat.StartDungeon(dungeon, "melee"), combat.LastMessage);
            for (int i = 0; i < 4000 && combat.DungeonWave < 2; i++) combat.Tick(.5f);
            Assert.AreEqual(2, combat.DungeonWave);
            combat.Stop(); combat.Resume();
            Assert.AreEqual(2, combat.DungeonWave);
            combat.Stop();
            var old = Other(session, "melee", EquipmentSlot.Tool, i => !i.IsTwoHanded() && session.Inventory.Count(i.Id) > 0);
            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Tool, old), combat.LastMessage);
            StringAssert.Contains("begins again at the first wave", combat.LastMessage);
            combat.Resume();
            Assert.AreEqual((true, 1), (combat.IsActive, combat.DungeonWave));
        }

        [Test]
        public void InTheTowerTheClassChangesAsBeforeButNoWeapon()
        {
            var session = New();
            session.Tower.UseStyle("melee");
            Assert.IsTrue(session.Tower.Enter());
            foreach (string style in RaidFighter.Styles)
            {
                var weapon = Other(session, style, EquipmentSlot.Tool);
                session.Inventory.Set(weapon.Id, 1);
                Assert.IsFalse(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, weapon), style);
                Assert.AreEqual("You can change your weapon after this fight.", session.Combat.LastMessage);
            }
            Assert.IsTrue(session.Tower.UseStyle("ranged"));
            Assert.AreEqual("ranged", session.Tower.Fighter.Style);
            session.Tower.Leave();
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, Other(session, "ranged", EquipmentSlot.Tool, i => session.Inventory.Count(i.Id) > 0)), session.Combat.LastMessage);
        }
    }
}
