using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;

namespace Pachari.Editor
{
    /// <summary>
    /// How strong the crafted weapons are. Weapons from chests and crafted ones take turns: every new one is a small step up, wherever it comes from (WeaponStepTests).
    /// So a crafted weapon is a little better than what the chests gave before its level, and the next chest a little better than that.
    /// </summary>
    public static class WeaponSteps
    {
        public static readonly IReadOnlyDictionary<string, (int level, int power, int speed)[]> All = new Dictionary<string, (int, int, int)[]>
        {
            // The mace has the numbers of the sword, and the greatsword too (it strikes slower and harder).
            ["sword"] = new[] { (1, 5, 1), (10, 10, 5), (20, 15, 3), (30, 17, 4), (40, 20, 4), (50, 23, 5), (60, 27, 5), (70, 34, 6), (80, 40, 6), (90, 45, 7), (95, 50, 7) },
            // Takes both hands and is as quick as a sword: over time it does as much as the greatsword of its level.
            ["spear"] = new[] { (1, 5, 1), (10, 11, 5), (20, 16, 3), (30, 19, 3), (40, 22, 4), (50, 26, 5), (60, 31, 5), (70, 38, 6), (80, 45, 6), (90, 49, 7), (95, 55, 7) },
            ["bow"] = new[] { (1, 2, 2), (10, 7, 4), (20, 12, 3), (30, 16, 3), (40, 20, 4), (50, 25, 6), (60, 27, 6), (70, 30, 6), (80, 32, 6), (90, 35, 7), (95, 37, 7) },
            ["crossbow"] = new[] { (1, 3, 1), (10, 8, 3), (20, 13, 3), (30, 17, 3), (40, 21, 4), (50, 25, 5), (60, 28, 6), (70, 31, 6), (80, 33, 6), (90, 36, 7), (95, 38, 7) },
            // The wand has the numbers of the staff, whose blows are 5% stronger over time. A new wand is better than every older staff all the same.
            ["staff"] = new[] { (1, 2, 1), (10, 6, 2), (20, 13, 4), (30, 16, 4), (40, 23, 4), (50, 26, 5), (60, 31, 5), (70, 35, 6), (80, 40, 6), (90, 45, 7), (95, 50, 7) },
        };

        public static (int level, int power, int speed) Of(string kind, int level) => All[kind].Last(s => s.level <= Math.Max(1, level));

        /// <summary>Gives a crafted weapon the strength of its level.</summary>
        public static ItemDefinition Put(ItemDefinition weapon, string kind, int level)
        {
            var step = Of(kind, level);
            weapon.EditorSetCombatStats(step.power, 0);
            weapon.EditorSetActionSpeed(step.speed);
            return weapon;
        }
    }
}
