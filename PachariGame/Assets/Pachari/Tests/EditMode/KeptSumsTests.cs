using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    // Sums that are kept between blows must follow every change of gear and level at once.
    public class KeptSumsTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void ArmourCountsAsSoonAsItIsWornAndStopsWhenItIsTakenOff()
        {
            var database = Database;
            var session = GameSession.CreateNew(0, "Guard", System.DateTime.UtcNow, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.MaxXp);
            var helmet = database.AllItems.First(i => i != null && i.IsEquipment && i.EquipmentSlot == EquipmentSlot.Helmet
                                                   && i.CombatGuard > 0 && i.Fits("melee", EquipmentSlot.Helmet));
            session.Inventory.Add(helmet.Id, 1);
            int bare = session.Combat.EquippedGuardFor("melee");
            Assert.IsTrue(session.Equipment.TryEquip("melee", EquipmentSlot.Helmet, helmet, session.Inventory, XpTable.MaxLevel));
            Assert.GreaterOrEqual(session.Combat.EquippedGuardFor("melee"), bare + helmet.CombatGuard);
            session.Equipment.Unequip("melee", EquipmentSlot.Helmet, session.Inventory);
            Assert.AreEqual(bare, session.Combat.EquippedGuardFor("melee"));
        }

        [Test]
        public void TheForecastOfEveryEnemyFollowsLevelGearAndPotions()
        {
            var database = Database;
            GameSession New() => GameSession.CreateNew(0, "Way", System.DateTime.UtcNow, database);
            var asked = New();
            var sword = database.FindItem("iron_sword");
            var potion = database.AllItems.First(i => i != null && i.HealingAmount > 0);
            var steps = new System.Action<GameSession>[]
            {
                s => { },
                s => { s.Skills.SetXp("melee", XpTable.XpForLevel(20)); s.Skills.SetXp("defence", XpTable.XpForLevel(20)); },
                s => { s.Inventory.Set(sword.Id, 1); Assert.IsTrue(s.Combat.TryEquipItem("melee", EquipmentSlot.Tool, sword)); },
                s => { s.Inventory.Set(potion.Id, 500); s.Combat.TryEquipItem("melee", EquipmentSlot.Potion, potion); },
                s => s.Skills.SetXp("defence", XpTable.XpForLevel(45)),
                s => s.Skills.SetXp("melee", XpTable.XpForLevel(45)),
            };
            for (int done = 1; done <= steps.Length; done++)
            {
                steps[done - 1](asked);
                var fresh = New();
                foreach (var step in steps.Take(done)) step(fresh);
                foreach (string style in RaidFighter.Styles) Assert.AreEqual(fresh.Combat.WayToLevel(style, 60), asked.Combat.WayToLevel(style, 60), $"step {done}, {style}");
            }
        }

        [Test]
        public void TheRelicGrowsWithTheLevels()
        {
            var database = Database;
            var session = GameSession.CreateNew(0, "Relic", System.DateTime.UtcNow, database);
            int before = session.ExtraXpBonusPercent("mining");
            foreach (var skill in database.Skills)
                if (skill.Id != "mining") session.Skills.AddXp(skill.Id, XpTable.MaxXp);
            Assert.AreEqual(PachariRelic.Bonus(session.Skills, database), session.ExtraXpBonusPercent("mining") - before);
        }
    }
}
