using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Gear for fights is there for the fight: it gives no XP. Bonus XP comes from Mastery, meals, companions and friends.</summary>
    public sealed class GearWithoutXpTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private SkillDatabase database;

        [OneTimeSetUp]
        public void Open() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void NoWeaponArmorBookNecklaceCloakOrRingOfAFighterGivesXp()
        {
            var gear = database.AllItems.Where(i => i != null && i.IsForFights).ToList();
            Assert.Greater(gear.Count, 300);
            CollectionAssert.IsEmpty(gear.Where(i => i.SkillXpBonusPercent != 0).Select(i => i.Id));
            foreach (var item in gear)
            {
                StringAssert.DoesNotContain("XP", ItemCatalog.Stats(item), item.Id);
                StringAssert.DoesNotContain("XP", SmithingArmourSet.ForPiece(item.Id)?.Effect ?? "", item.Id);
            }
            Assert.Greater(database.EquipmentFor("mining").Count(i => i.SkillXpBonusPercent > 0), 5, "gear for work keeps it");
        }

        [Test] public void AFighterGetsTheXpOfTheEnemyWhateverTheyWear() => Cases.Run(this);
        private void AFighterGetsTheXpOfTheEnemyWhateverTheyWear([ValueSource(nameof(Styles))] string style)
        {
            var session = FightClimb.Fighter(database, 95, 90);
            var (ring, other) = (database.FindItem("diamond_ring"), database.FindItem("ruby_ring"));
            foreach (var (owner, slot) in new[] { (style, EquipmentSlot.Ring1), (style, EquipmentSlot.Ring2), ("combat", EquipmentSlot.Charm) })
                if (session.Equipment.GetItemId(owner, slot) is { Length: > 0 }) session.Equipment.DestroyEquipped(owner, slot);
            Assert.IsTrue(session.Equipment.Restore(style, EquipmentSlot.Ring1, ring.Id, database, 99) && session.Equipment.Restore(style, EquipmentSlot.Ring2, other.Id, database, 99));
            Assert.IsTrue(session.Equipment.Restore("combat", EquipmentSlot.Charm, "sealkeepers_lantern", database, 99));
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(x => x.e.Id == "star_sentinel");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
            int lands = session.ExtraXpBonusPercent(style);
            double each = session.Combat.EstimatedXpPerHour(style) / session.Combat.EstimatedKillsPerHour;
            Assert.AreEqual(enemy.ExperienceReward * (100 + lands) / 100.0, each, enemy.ExperienceReward * .001);
            foreach (string id in new[] { style, "defence" }) Assert.AreEqual(0, session.Equipment.SkillXpBonusPercent(id, database), id);
            CollectionAssert.DoesNotContain(session.XpBonusSources(style).Select(s => s.source), "Gear");
            var parts = BonusOverview.For(session, database, style).Where(l => l.Kind == GearPerk.Xp).SelectMany(l => l.Parts).Select(p => p.source).ToList();
            CollectionAssert.DoesNotContain(parts, ring.DisplayName);
            Assert.IsFalse(parts.Any(p => p.EndsWith(" set")));
        }

        [Test]
        public void SetsGetBetter()
        {
            foreach (string style in Styles)
            {
                double before = 1;
                foreach (var set in database.AllItems.Where(i => i != null).OrderBy(i => i.RequiredSkillLevel).Select(i => SmithingArmourSet.ForPiece(i.Id)).Where(s => s?.Style == style).Distinct())
                {
                    double quicker = (1 + set.DamagePercent / 100.0) / (1 - set.SpeedPercent / 100.0);
                    Assert.Greater(quicker, before, set.Name);
                    before = quicker;
                }
            }
        }

        [Test]
        public void ARingForAnySkillSaysThatItsXpIsForWork()
        {
            var ring = database.FindItem("diamond_ring");
            StringAssert.Contains($"+{ring.SkillXpBonusPercent}% XP at work", ItemCatalog.Stats(ring));
            Assert.AreEqual("No change", GearLook.Difference(null, ring, inFights: true), "nothing in a fight");
            Assert.IsFalse(GearLook.IsUpgrade(null, ring, inFights: true));
            Assert.IsTrue(GearLook.IsUpgrade(null, ring), "but at work");
        }
    }
}
