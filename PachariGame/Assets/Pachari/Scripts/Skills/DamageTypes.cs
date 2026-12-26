using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>One thing an enemy is weak to, and how much more damage it takes from it in percent.</summary>
    public readonly struct DamageWeakness
    {
        public readonly CombatDamageType Type;
        public readonly int Percent;
        public DamageWeakness(CombatDamageType type, int percent) { Type = type; Percent = percent; }
    }

    /// <summary>
    /// The kinds of damage a player does: a weapon slashes, pierces or is blunt, a spell has one of six elements. The wrong kind costs nothing, the right one
    /// does more. Enemies hit with Melee, Ranged, Magic, Fire or Earth: that says only how they come at the player.
    /// </summary>
    public static class DamageTypes
    {
        /// <summary>How much more the right kind does: on the weak spot an enemy always had, and on the new ones.</summary>
        public const int Strong = 30, Small = 20;

        public static readonly IReadOnlyList<CombatDamageType> Hits = new[] { CombatDamageType.Slashing, CombatDamageType.Piercing, CombatDamageType.Blunt };
        /// <summary>In the order of the buttons on the class page.</summary>
        public static readonly IReadOnlyList<CombatDamageType> Elements = new[]
            { CombatDamageType.Fire, CombatDamageType.Water, CombatDamageType.Ice, CombatDamageType.Earth, CombatDamageType.Lightning, CombatDamageType.Wind };

        public static bool IsHit(CombatDamageType type) => type is CombatDamageType.Slashing or CombatDamageType.Piercing or CombatDamageType.Blunt;
        public static bool IsElement(CombatDamageType type) => type is CombatDamageType.Fire or CombatDamageType.Water or CombatDamageType.Ice
            or CombatDamageType.Earth or CombatDamageType.Lightning or CombatDamageType.Wind;

        /// <summary>The kinds this class can do: a Mage the elements, a Knight and a Ranger the three hits.</summary>
        public static IReadOnlyList<CombatDamageType> Of(string style) => style == "magic" ? Elements : Hits;

        public static DamageWeakness[] Weak(int percent, params CombatDamageType[] types) => types.Select(t => new DamageWeakness(t, percent)).ToArray();
        /// <summary>Weak to all of it alike, as the last part of the Duskwyrm.</summary>
        public static DamageWeakness[] Everything(int percent) => Weak(percent, Hits.Concat(Elements).ToArray());

        /// <summary>How much more damage this kind does here, in percent; 0 for the wrong one.</summary>
        public static int Bonus(IReadOnlyList<DamageWeakness> weakTo, CombatDamageType type)
        {
            for (int i = 0; i < weakTo.Count; i++) if (weakTo[i].Type == type) return weakTo[i].Percent;
            return 0;
        }

        /// <summary>All six elements do the same more here.</summary>
        public static bool IsAnyMagic(IReadOnlyList<DamageWeakness> weakTo) =>
            Bonus(weakTo, CombatDamageType.Fire) is > 0 and var first && Elements.All(e => Bonus(weakTo, e) == first);
    }
}
