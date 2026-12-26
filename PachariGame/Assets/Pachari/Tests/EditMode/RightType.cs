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

        /// <summary>
        /// Before a raid or a dungeon together, where nothing changes any more after the start: the kind for this class with which it is done soonest.
        /// </summary>
        public static void PrepareAs(CombatManager combat, RaidBoss boss, string style, int level)
        {
            if (style == "melee") return; // the weapon decides
            combat.TakeType(DamageTypes.Of(style).OrderBy(type => { combat.TakeType(type); return SecondsWith(combat, boss, style, level); }).First());
        }

        /// <summary>The class to go in with, ready with its kind: the one that is done soonest.</summary>
        public static string ClassFor(CombatManager combat, RaidBoss boss, int level)
        {
            foreach (string style in RaidFighter.Styles) PrepareAs(combat, boss, style, level);
            return RaidFighter.Styles.Where(combat.CanFightWith).OrderBy(style => SecondsWith(combat, boss, style, level)).First();
        }

        private static double SecondsWith(CombatManager combat, RaidBoss boss, string style, int level) =>
            Enumerable.Range(0, boss.Phases).Sum(p => (boss.IsDungeon ? boss.Foe(p, level).MaximumHealth : 1.0) / combat.RaidHit(boss.Foe(p, level), style)) * combat.RaidHitSeconds(style);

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
