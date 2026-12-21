using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The special attacks in the normal fight: areas and dungeons, open or away.</summary>
    public sealed partial class CombatManager
    {
        private SpecialLoadout specials;
        private SpecialFight special;

        /// <summary>Which special attacks the player brings.</summary>
        public SpecialLoadout Specials => specials ??= new SpecialLoadout(skills);
        /// <summary>The ones in this fight, and how full they are.</summary>
        public SpecialFight Special => special ??= new SpecialFight(Specials, false) { IsBig = () => activeDungeon != null };

        /// <summary>How full a special attack is now, from 0 to 1. Only the style that fights charges.</summary>
        public double SpecialCharge(SpecialAttack attack) =>
            attack?.Style == ActiveSkillId && IsActive && !IsEnemyDefeated ? Special.ShownCharge(attack, Math.Min(playerAttackTimer, PlayerAttackInterval)) : Special.ChargeOf(attack);

        private float HitsPerSecondDamage(float interval) => PlayerDamage() * LuckyHitsOnAverage(ActiveSkillId) / interval;

        /// <summary>The special attacks that go off with this hit.</summary>
        private void StrikeSpecials(float interval, double sinceHit)
        {
            enemyHealth -= Special.Strike(ActiveSkillId, skills.GetLevel(ActiveSkillId), interval, HitsPerSecondDamage(interval), CurrentEnemy.IsBoss,
                enemyHealth, PlayerMaximumHealth, sinceHit, out int heal);
            if (heal > 0 && playerHealth > 0) playerHealth = Math.Min(PlayerMaximumHealth, playerHealth + heal);
        }

        // Asked for with every redraw of the fight, so kept until something in it changes.
        private (CombatEnemyDefinition enemy, float hit, float every, int evasion, int specials, int level, int health) forecastFor;
        private FightForecast forecast;

        /// <summary>What one fight with the current enemy takes on average: an archer's quicker shots and the special attacks included.</summary>
        private FightForecast Forecast
        {
            get
            {
                float every = PlayerAttackInterval;
                int evasion = EvasionPercent;
                float hit = PlayerDamage() * LuckyHitsOnAverage(ActiveSkillId);
                var key = (CurrentEnemy, hit, every, evasion, Specials.Version * 2 + (activeDungeon != null ? 1 : 0), skills.GetLevel(ActiveSkillId), HealthToBeat(hit / every));
                if (key.Equals(forecastFor)) return forecast;
                forecastFor = key;
                return forecast = SpecialForecast.PerEnemy(Specials, activeDungeon != null, ActiveSkillId, forecastFor.level, forecastFor.hit, every, evasion / 100.0,
                    new CombatEnemyFacts(forecastFor.health, CurrentEnemy.AttackInterval, CurrentEnemy.IsBoss), PlayerMaximumHealth);
            }
        }

        /// <summary>The damage a player adds with their special attacks at this boss, as a factor. For the host of a raid.</summary>
        internal static double MostWithSpecials => 1 + SpecialAttacks.MostShare;
    }
}
