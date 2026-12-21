using System;
using System.Collections.Generic;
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
        // One for every enemy: "how long to level 20" (WayToLevel) asks for all of them, again and again.
        private readonly Dictionary<(CombatEnemyDefinition enemy, string style), ((float hit, float every, int evasion, int specials, int level, int health, int mostHealth) of, FightForecast fight)> forecasts = new();

        /// <summary>What one fight with the current enemy takes on average: an archer's quicker shots and the special attacks included.</summary>
        private FightForecast Forecast
        {
            get
            {
                float every = PlayerAttackInterval;
                int evasion = EvasionPercent;
                float hit = PlayerDamage() * LuckyHitsOnAverage(ActiveSkillId);
                var of = (hit, every, evasion, Specials.Version * 2 + (activeDungeon != null ? 1 : 0), skills.GetLevel(ActiveSkillId), health: HealthToBeat(hit / every), PlayerMaximumHealth);
                if (forecasts.TryGetValue((CurrentEnemy, ActiveSkillId), out var kept) && kept.of.Equals(of)) return kept.fight;
                var fight = SpecialForecast.PerEnemy(Specials, activeDungeon != null, ActiveSkillId, skills.GetLevel(ActiveSkillId), hit, every, evasion / 100.0,
                    new CombatEnemyFacts(of.health, CurrentEnemy.AttackInterval, CurrentEnemy.IsBoss), PlayerMaximumHealth);
                forecasts[(CurrentEnemy, ActiveSkillId)] = (of, fight);
                return fight;
            }
        }

        /// <summary>The damage a player adds with their special attacks at this boss, as a factor. For the host of a raid.</summary>
        internal static double MostWithSpecials => 1 + SpecialAttacks.MostShare;
    }
}
