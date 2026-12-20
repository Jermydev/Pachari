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
