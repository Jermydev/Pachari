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
    /// <summary>No weapon falls behind those of its place: what each does over time in the hands of the same fighter. The long measurement was made outside of the tests;
    /// here only the damage counts, not the blows a shield takes, so weapons for one hand are compared with weapons for one hand.</summary>
    public class WeaponPeersTests
    {
        private SkillDatabase database;
        private HashSet<string> crafted;
        private readonly Dictionary<(string, int), GameSession> fighters = new();

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex();
            crafted = database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null).Select(a => a.Item.Id).ToHashSet();
        }

        private IEnumerable<ItemDefinition> Weapons => database.AllItems.Where(i => i != null && i.EquipmentSlot == EquipmentSlot.Tool && RaidFighter.Styles.Contains(i.EquipmentSkillId) && i.CombatPower > 0);
        private static bool IsRaid(ItemDefinition item) => RaidCatalog.ForGear(item.Id) != null;
        private static string Hands(ItemDefinition item) => item.EquipmentSkillId == "melee" ? item.IsTwoHanded() ? "both hands" : "one hand" : item.EquipmentSkillId;

        private double DamagePerSecond(ItemDefinition weapon, int level)
        {
            string style = weapon.EquipmentSkillId;
            if (!fighters.TryGetValue((style, level), out var session)) fighters[(style, level)] = session = RaidSimulation.Crafted(database, level, 0);
            session.Equipment.Unequip(style, EquipmentSlot.Tool, session.Inventory);
            Assert.IsTrue(session.Equipment.Restore(style, EquipmentSlot.Tool, weapon.Id, database, level), weapon.Id);
            session.Equipment.Unequip("ranged", EquipmentSlot.Ammo, session.Inventory); // arrows fit no crossbow
            session.Equipment.Unequip("magic", EquipmentSlot.Book, session.Inventory);
            if (weapon.IsWand()) // a wand is as good as a staff only with a book in the other hand
            {
                var book = database.AllItems.Where(i => i.IsSpellBook() && i.RequiredSkillLevel <= level && crafted.Contains(i.Id)).OrderByDescending(i => i.RequiredSkillLevel).First();
                Assert.IsTrue(session.Equipment.Restore("magic", EquipmentSlot.Book, book.Id, database, level), book.Id);
            }
            var foe = RaidCatalog.Bosses[0].With(1000000, 1).Foe(0, level);
            // The boss may be weak to one kind of damage: that is luck of the place and says nothing about the weapon.
            return session.Combat.RaidHit(foe, style) / (1 + session.Combat.WeakBonus(foe, style) / 100.0) / session.Combat.RaidHitSeconds(style);
        }

        [Test]
        public void NoRaidWeaponIsWeakerThanOneThatIsFoundOrMadeAlone()
        {
            foreach (var raid in Weapons.Where(IsRaid))
                foreach (var alone in Weapons.Where(w => !IsRaid(w) && !w.Id.StartsWith("elite_") && Hands(w) == Hands(raid) && w.RequiredSkillLevel <= raid.RequiredSkillLevel))
                    Assert.Greater(DamagePerSecond(raid, 99) / DamagePerSecond(alone, 99), .975, $"{raid.Id} beside {alone.Id}");
        }

        [Test]
        public void FoundWeaponsOfOnePlaceAreAboutAsGood()
        {
            // The Coral Bow is older than the others and a little too good since then: the owner knows.
            var found = Weapons.Where(w => !IsRaid(w) && !crafted.Contains(w.Id) && !w.Id.StartsWith("elite_") && w.Id != "coral_bow").ToList();
            foreach (var one in found)
                foreach (var other in found.Where(w => w != one && Hands(w) == Hands(one) && Math.Abs(w.RequiredSkillLevel - one.RequiredSkillLevel) <= 2))
                    Assert.That(DamagePerSecond(one, 99) / DamagePerSecond(other, 99), Is.InRange(.94, 1.065), $"{one.Id} beside {other.Id}");
        }

        [Test]
        public void ASpearIsAsGoodAsTheGreatswordOfItsLevel()
        {
            // Whole numbers count at the low levels, so the band is a little wider than in the fights that were measured (2 % at most).
            foreach (var spear in Weapons.Where(w => w.IsSpear() && crafted.Contains(w.Id)))
            {
                var great = Weapons.Where(w => w.IsGreatsword() && crafted.Contains(w.Id) && w.RequiredSkillLevel <= spear.RequiredSkillLevel).OrderByDescending(w => w.RequiredSkillLevel).FirstOrDefault();
                if (great != null) Assert.That(DamagePerSecond(spear, spear.RequiredSkillLevel) / DamagePerSecond(great, spear.RequiredSkillLevel), Is.InRange(.92, 1.08), $"{spear.Id} beside {great.Id}");
            }
        }
    }
}
