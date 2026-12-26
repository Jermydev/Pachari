using System.Linq;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>What a player does who looks at the enemy first: the right points and element before the fight, the right class in it.</summary>
    internal static class RightType
    {
        /// <summary>The class that brings what this enemy is weak to; another one only when none does.</summary>
        public static string StyleFor(CombatManager combat, CombatEnemyDefinition foe, string otherwise = "melee") =>
            RaidFighter.Styles.OrderByDescending(s => combat.CanFightWith(s) ? combat.WeakBonus(foe, s) : -1).First() is var best && combat.WeakBonus(foe, best) > 0 ? best : otherwise;

        /// <summary>The points and the element that do the most against this enemy.</summary>
        public static void Take(CombatManager combat, CombatEnemyDefinition foe)
        {
            combat.TakeType(DamageTypes.Hits.OrderByDescending(t => DamageTypes.Bonus(foe.WeakTo, t)).First());
            combat.TakeType(DamageTypes.Elements.OrderByDescending(t => DamageTypes.Bonus(foe.WeakTo, t)).First());
        }

        /// <summary>Before a raid or a dungeon together: the points and the element with which one of the three classes is right in as many parts as can be.</summary>
        public static void Prepare(CombatManager combat, RaidBoss boss)
        {
            var best = (from points in new[] { CombatDamageType.Piercing, CombatDamageType.Slashing, CombatDamageType.Blunt }
                        from element in DamageTypes.Elements
                        select (points, element)).OrderByDescending(kit => Enumerable.Range(0, boss.Phases).Count(phase =>
                        {
                            var weak = boss.WeakIn(phase);
                            return DamageTypes.Bonus(weak, combat.DamageTypeOf("melee")) > 0 || DamageTypes.Bonus(weak, kit.points) > 0 || DamageTypes.Bonus(weak, kit.element) > 0;
                        })).First();
            combat.TakeType(best.points);
            combat.TakeType(best.element);
        }
    }
}
