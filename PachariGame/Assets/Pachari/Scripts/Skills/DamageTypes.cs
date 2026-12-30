using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>How a kind of damage suits an enemy.</summary>
    public enum TypeMatch { Wrong = -1, Plain = 0, Right = 1 }

    /// <summary>
    /// What is right and wrong for one enemy, or for one part of a boss, how well it dodges, and one short line why. One without misses (see
    /// <see cref="EnemiesDodge"/>) has nothing wrong and an own percent for everything that is right.
    /// </summary>
    public sealed class WeakSpot
    {
        public static readonly WeakSpot None = new(0, Array.Empty<CombatDamageType>(), Array.Empty<CombatDamageType>());

        /// <summary>Of a hundred hits of a kind that is neither right nor wrong it dodges so many.</summary>
        public readonly int Dodge;
        public readonly IReadOnlyList<CombatDamageType> Right, Wrong;
        /// <summary>"Thick hide.", and why the wrong kinds are wrong: "It lives in water."</summary>
        public readonly string Why, WhyWrong;
        /// <summary>What the enemy, or this part of a boss, is made of. None for a boss that everything is good against, and without misses.</summary>
        public readonly CombatDamageType? Element;
        private readonly int[] more; // without misses: how much more damage each of the right kinds does, in percent

        public WeakSpot(int dodge, IReadOnlyList<CombatDamageType> right, IReadOnlyList<CombatDamageType> wrong, string why = "", string whyWrong = "")
        {
            (Dodge, Right, Wrong, Why, WhyWrong) = (dodge, right, wrong, why, whyWrong);
        }

        /// <summary>
        /// One with an element: the one that beats it is right, its own and the one it beats are wrong, and the other three are plain. The kinds of hit are its own.
        /// </summary>
        internal static WeakSpot With(CombatDamageType element, int dodge, CombatDamageType[] hits, CombatDamageType[] wrongHits, string why = "", string whyWrong = "") =>
            new(element, dodge, hits.Append(DamageTypes.WhatBeats(element)).ToArray(), wrongHits.Append(element).Append(DamageTypes.WhatItBeats(element)).ToArray(), why, whyWrong);

        private WeakSpot(CombatDamageType element, int dodge, CombatDamageType[] right, CombatDamageType[] wrong, string why, string whyWrong)
            : this(dodge, right, wrong, why, whyWrong) => Element = element;

        /// <summary>One without misses.</summary>
        internal WeakSpot(IReadOnlyList<(CombatDamageType type, int percent)> weakTo, string why = "")
            : this(0, weakTo.Select(w => w.type).ToArray(), Array.Empty<CombatDamageType>(), why) => more = weakTo.Select(w => w.percent).ToArray();

        /// <summary>Hits can miss it, and kinds can be wrong.</summary>
        public bool CanBeMissed => more == null && (Dodge > 0 || Wrong.Count > 0);

        public TypeMatch MatchOf(CombatDamageType type) => Has(Right, type) ? TypeMatch.Right : Has(Wrong, type) ? TypeMatch.Wrong : TypeMatch.Plain;
        /// <summary>Of a hundred hits with this kind so many hit.</summary>
        public int HitChance(CombatDamageType type) => more != null ? 100 : DamageTypes.HitChance(Dodge, MatchOf(type));

        /// <summary>So many percent more damage this kind does, or less when it is wrong.</summary>
        public int Bonus(CombatDamageType type)
        {
            if (more == null) return (int)MatchOf(type) * DamageTypes.DamagePercent;
            for (int i = 0; i < more.Length; i++) if (Right[i] == type) return more[i];
            return 0;
        }

        private static bool Has(IReadOnlyList<CombatDamageType> all, CombatDamageType type)
        {
            for (int i = 0; i < all.Count; i++) if (all[i] == type) return true;
            return false;
        }
    }

    /// <summary>
    /// The kinds of damage a player does: a weapon slashes, pierces or is blunt, a spell has one of six elements. With the right kind the player hits more often
    /// and a little harder, with the wrong one less often and a little softer. All other kinds meet the enemy's plain dodge chance.
    /// Enemies hit with Melee, Ranged, Magic, Fire or Earth: that says only how they come at the player.
    /// </summary>
    public static class DamageTypes
    {
        /// <summary>The right kind hits so many times more in a hundred and so many percent harder; the wrong one as much less.</summary>
        public const int HitPoints = 15, DamagePercent = 10;

        /// <summary>
        /// Because of the misses enemies have less health than before December 27, 2026, so no fight became longer: with the right kind it lasts as long as it did
        /// with the old bonus (100% at 1.1 against 130%), and with a plain one never longer than before.
        /// </summary>
        public static float HealthShare(int dodge) => dodge <= 0 ? 1 : Math.Min(.85f, 1 - dodge / 100f);

        public static int HitChance(int dodge, TypeMatch match) => Math.Clamp(100 - dodge + (int)match * HitPoints, 0, 100);

        public static readonly IReadOnlyList<CombatDamageType> Hits = new[] { CombatDamageType.Slashing, CombatDamageType.Piercing, CombatDamageType.Blunt };
        /// <summary>In the order of the buttons on the class page.</summary>
        public static readonly IReadOnlyList<CombatDamageType> Elements = new[]
            { CombatDamageType.Fire, CombatDamageType.Water, CombatDamageType.Ice, CombatDamageType.Earth, CombatDamageType.Lightning, CombatDamageType.Wind };

        /// <summary>The circle: each one beats the next, and the last one the first.</summary>
        public static readonly IReadOnlyList<CombatDamageType> Circle = new[]
            { CombatDamageType.Water, CombatDamageType.Fire, CombatDamageType.Ice, CombatDamageType.Wind, CombatDamageType.Earth, CombatDamageType.Lightning };
        public static CombatDamageType WhatBeats(CombatDamageType element) => InTheCircle(element, 5);
        public static CombatDamageType WhatItBeats(CombatDamageType element) => InTheCircle(element, 1);
        private static CombatDamageType InTheCircle(CombatDamageType element, int steps)
        {
            for (int i = 0; i < Circle.Count; i++) if (Circle[i] == element) return Circle[(i + steps) % Circle.Count];
            throw new ArgumentException($"{element} is no element.");
        }

        public static bool IsHit(CombatDamageType type) => type is CombatDamageType.Slashing or CombatDamageType.Piercing or CombatDamageType.Blunt;
        public static bool IsElement(CombatDamageType type) => type is CombatDamageType.Fire or CombatDamageType.Water or CombatDamageType.Ice
            or CombatDamageType.Earth or CombatDamageType.Lightning or CombatDamageType.Wind;

        /// <summary>The kinds this class can do: a Mage the elements, a Knight and a Ranger the three hits.</summary>
        public static IReadOnlyList<CombatDamageType> Of(string style) => style == "magic" ? Elements : Hits;
    }

    /// <summary>
    /// Which hits miss. Each one is luck, but not each on its own: what was missed too often comes back, so over any stretch of hits the misses are never
    /// more than one or two away from what the chance says. Nobody loses a fight because five hits in a row went wrong.
    /// </summary>
    public sealed class HitLuck
    {
        private double due;
        private double? next; // rolled with the first hit that can miss: where nothing misses, nothing is rolled
        private readonly Func<double> roll;

        /// <param name="roll">A number from 0 to 1 for every miss: when the next one comes. Always 0 is the worst luck there is, a miss as soon as one can be.</param>
        /// <param name="due">What is left of the hits before, from -1 to 1: at 1 the next miss comes at once.</param>
        public HitLuck(Func<double> roll, double due = 0) => (this.roll, this.due) = (roll, due);

        /// <summary>One hit with this chance, from 0 to 100. A sure one can not miss; the miss that was due comes with a later hit.</summary>
        public bool Hits(int chance, bool isSure = false)
        {
            if (chance >= 100) return true;
            due += 1 - chance / 100.0;
            next ??= roll();
            if (isSure || due <= next) return true;
            due -= 1;
            next = roll();
            return false;
        }

        /// <summary>The luck of a forecast: the same for the same question, and spread evenly.</summary>
        public static HitLuck Even()
        {
            double at = .5;
            return new HitLuck(() => at = (at + .6180339887) % 1);
        }
    }
}
