using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The Clockmaker's Cellar, The Frostbound Crypt and the Temple of the Buried Sun.</summary>
    public class ThemeDungeonTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test] public void ItHasItsOwnEnemiesBossSceneChestAndWeapons() => Cases.Run(this);
        [Case("clockwork_cellar", 45)]
        [Case("frostbound_crypt", 65)]
        [Case("buried_sun", 88)]
        private void ItHasItsOwnEnemiesBossSceneChestAndWeapons(string id, int level)
        {
            var db = Database();
            var dungeon = db.Dungeons.Single(d => d.Id == id);
            Assert.AreEqual(level, dungeon.RecommendedLevel);
            Assert.That(dungeon.Waves.Count, Is.InRange(4, 5));
            var others = db.CombatAreas.SelectMany(a => a.Enemies).Concat(db.Dungeons.Where(d => d != dungeon).SelectMany(d => d.Waves.Select(w => w.Enemy))).Select(e => e.Id).ToHashSet();
            foreach (var wave in dungeon.Waves)
            {
                Assert.IsFalse(others.Contains(wave.Enemy.Id), wave.Enemy.Id);
                Assert.IsNotNull(wave.Enemy.Icon, wave.Enemy.Id);
                Assert.AreNotEqual(wave.Enemy.Weakness, wave.Enemy.Resistance, wave.Enemy.Id);
                Assert.AreEqual(wave == dungeon.Waves[^1], wave.Enemy.IsBoss, wave.Enemy.Id);
            }
            Assert.GreaterOrEqual(BossMoves.Of(dungeon.Waves[^1].Enemy.Id).Count, 3);
            Assert.IsNotNull(DungeonScenes.Of(id));
            Assert.IsNotNull(dungeon.Chest.Icon);
            Assert.AreEqual(100, dungeon.ChestDrops.Sum(d => d.ChancePercent));
            var weapons = dungeon.ChestDrops.Select(d => d.Item).Where(i => i.EquipmentSlot == EquipmentSlot.Tool && i.CombatPower > 0).ToList();
            CollectionAssert.AreEquivalent(new[] { "melee", "ranged", "magic" }, weapons.Select(w => w.EquipmentSkillId).Distinct());
            Assert.AreEqual(3, weapons.Count(w => !SecondWeaponsTests.Has(w.Id)), "one for each class, and second ones");
            foreach (var weapon in weapons)
            {
                Assert.AreEqual(level, weapon.RequiredSkillLevel, weapon.Id);
                // A find, but not the new best: the raids of the next tier stay ahead.
                int best = db.AllItems.Where(i => i.EquipmentSlot == EquipmentSlot.Tool && i.EquipmentSkillId == weapon.EquipmentSkillId && i.RequiredSkillLevel <= level + 5).Max(i => i.CombatPower);
                Assert.LessOrEqual(weapon.CombatPower, best, weapon.Id);
            }
        }

        [Test]
        public void TheListGoesUpByLevel() =>
            CollectionAssert.IsOrdered(Database().Dungeons.Select(d => d.RecommendedLevel));
    }
}
