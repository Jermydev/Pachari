using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What the raids ask of the fighting rules: the same hits, blocks and potions as in any fight, for a boss
    /// and a style that are not the ones the normal fight is on (that fight is paused, not changed).
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>One hit on this boss with that style's gear. A skill surge is one player's luck, so it doesn't count in a raid.</summary>
        internal double RaidHit(CombatEnemyDefinition boss, string style) =>
            As(boss, style, () => PlayerDamage() / (1.0 + (extraDamageBonus?.Invoke(ActiveSkillId) ?? 0) / 100.0));

        /// <summary>Seconds between the player's hits with that style, also without a surge.</summary>
        internal float RaidHitSeconds(string style) => As(CurrentEnemy, style, () =>
        {
            int gear = Math.Clamp(equipment?.ActionSpeedBonusPercent(ActiveSkillId, database) ?? 0, 0, 80);
            int all = Math.Clamp(gear + (extraActionSpeedBonus?.Invoke(ActiveSkillId) ?? 0), 0, 80);
            return PlayerAttackInterval * (100f - gear) / (100f - all);
        });

        internal int RaidBlockChance(string style) => As(CurrentEnemy, style, () => BlockChancePercent);

        /// <summary>Whether the player has a weapon for this style (melee also works bare-handed).</summary>
        internal bool CanFightWith(string style) => HasRequiredWeapon(ValidStyle(style));

        /// <summary>Uses one arrow or bolt, if the loaded ammo suits the bow.</summary>
        internal void UseRaidAmmo(string style)
        {
            if (style == "ranged") As(CurrentEnemy, style, () => { ConsumeAmmo(); return 0; });
        }

        // The formulas read the fight's enemy and style, so they are swapped in for one question and put back.
        private T As<T>(CombatEnemyDefinition enemy, string style, Func<T> read)
        {
            var (enemyBefore, styleBefore) = (CurrentEnemy, ActiveSkillId);
            (CurrentEnemy, ActiveSkillId) = (enemy, ValidStyle(style));
            try { return read(); }
            finally { (CurrentEnemy, ActiveSkillId) = (enemyBefore, styleBefore); }
        }
    }
}
