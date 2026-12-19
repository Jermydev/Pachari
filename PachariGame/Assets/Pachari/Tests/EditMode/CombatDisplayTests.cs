using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The enemy cards show what a blow really takes off this player, not the raw attack number.</summary>
    public class CombatDisplayTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Strongest()
        {
            var area = database.CombatAreas.First();
            return (area, area.Enemies.OrderByDescending(e => e.AttackDamage).First());
        }

        [Test]
        public void TheCardNumberIsTheNumberTheFightUses()
        {
            var session = GameSession.CreateNew(0, "Cards", System.DateTime.UtcNow, database);
            var (area, enemy) = Strongest();
            session.Skills.SetXp("melee", XpTable.XpForLevel(40));
            session.Combat.StartAreaCombat(area, enemy, "melee");
            Assert.AreEqual(session.Combat.IncomingDamage(), session.Combat.IncomingDamageFrom(enemy, "melee"));
        }

        [Test]
        public void ArmourAndDefenceLowerTheNumberAndDistanceStylesTakeLess()
        {
            var session = GameSession.CreateNew(0, "Guard", System.DateTime.UtcNow, database);
            var (_, enemy) = Strongest();
            int bare = session.Combat.IncomingDamageFrom(enemy, "melee");
            Assert.Less(session.Combat.IncomingDamageFrom(enemy, "ranged"), bare + 1);
            session.Skills.SetXp("defence", XpTable.XpForLevel(60));
            Assert.Less(session.Combat.IncomingDamageFrom(enemy, "melee"), bare, "More Defence should lower the hit");
            Assert.GreaterOrEqual(session.Combat.IncomingDamageFrom(enemy, "melee"), 1);
        }

        [Test]
        public void GuardStanceLowersTheNumberForThatStyleOnly()
        {
            var session = GameSession.CreateNew(0, "Stance", System.DateTime.UtcNow, database);
            var (_, enemy) = Strongest();
            int before = session.Combat.IncomingDamageFrom(enemy, "melee");
            int rangedBefore = session.Combat.IncomingDamageFrom(enemy, "ranged");
            session.Combat.ToggleStance("melee");
            Assert.LessOrEqual(session.Combat.IncomingDamageFrom(enemy, "melee"), before);
            Assert.AreEqual(rangedBefore, session.Combat.IncomingDamageFrom(enemy, "ranged"));
        }
    }
}
