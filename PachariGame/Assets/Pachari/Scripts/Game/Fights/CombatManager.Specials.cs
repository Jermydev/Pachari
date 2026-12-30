using System;
using System.Collections.Generic;
using Pachari.Items;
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

        // With the misses on average: a special attack never misses, so it is worth that much less against an enemy that dodges well.
        private float HitsPerSecondDamage(float interval) => PlayerDamage() * LuckyHitsOnAverage(ActiveSkillId) / interval * (HitChance(CurrentEnemy, ActiveSkillId) / 100f);

        /// <summary>The special attacks that go off with this hit.</summary>
        private void StrikeSpecials(float interval, double sinceHit)
        {
            int level = skills.GetLevel(ActiveSkillId);
            double perSecond = Special.IsReadyIn(ActiveSkillId, level, interval) ? HitsPerSecondDamage(interval) : 0;
            enemyHealth -= Special.Strike(ActiveSkillId, level, interval, perSecond, CurrentEnemy.IsBoss,
                enemyHealth, PlayerMaximumHealth, sinceHit, out int heal);
            if (heal > 0 && playerHealth > 0) playerHealth = Math.Min(PlayerMaximumHealth, playerHealth + heal);
        }

        // Asked for with every redraw of the fight, so kept until something in it changes.
        // One for every enemy: "how long to level 20" (WayToLevel) asks for all of them, again and again. And one for every kind of arrows: an archer with several is told how
        // long all of them last, so every look asks for one kind after the other, and none may push the last one out.
        private readonly Dictionary<(CombatEnemyDefinition enemy, string style, ItemDefinition arrows), ((float hit, int chance, float every, int evasion, int specials, int level, int health, int mostHealth) of, FightForecast fight)> forecasts = new();

        private const int KeptFights = 800;
        private (CombatEnemyDefinition, string, ItemDefinition) FoughtWith => (CurrentEnemy, ActiveSkillId, AmmoInUse);

        /// <summary>What one fight with the current enemy takes on average: an archer's quicker shots and the special attacks included.</summary>
        private FightForecast Forecast
        {
            get
            {
                float every = LastingAttackInterval;
                int evasion = EvasionPercent;
                float hit = PlayerDamage() * LuckyHitsOnAverage(ActiveSkillId);
                int chance = HitChance(CurrentEnemy, ActiveSkillId);
                var of = (hit, chance, every, evasion, Specials.Version * 2 + (activeDungeon != null ? 1 : 0), skills.GetLevel(ActiveSkillId), health: HealthToBeat(hit / every * (chance / 100f)), PlayerMaximumHealth);
                if (forecasts.TryGetValue(FoughtWith, out var kept) && kept.of.Equals(of)) return kept.fight;
                var fight = SpecialForecast.PerEnemy(Specials, activeDungeon != null, ActiveSkillId, skills.GetLevel(ActiveSkillId), hit, chance, every, evasion / 100.0,
                    new CombatEnemyFacts(of.health, CurrentEnemy.AttackInterval, CurrentEnemy.IsBoss), PlayerMaximumHealth);
                if (forecasts.Count >= KeptFights) forecasts.Clear();
                forecasts[FoughtWith] = (of, fight);
                return fight;
            }
        }

        private readonly Dictionary<(CombatEnemyDefinition enemy, string style, ItemDefinition arrows), ((int hit, int chance, float perSecond, float every, int specials, int level, int health, int mostHealth) of, FightShape[] fights)> shapes = new();

        /// <summary>The current enemy again and again, as it is really fought: for the chance to fall.</summary>
        private FightShape[] FightsOneByOne
        {
            get
            {
                float every = LastingAttackInterval, perSecond = HitsPerSecondDamage(every);
                int chance = HitChance(CurrentEnemy, ActiveSkillId);
                var of = (PlayerDamage(), chance, perSecond, every, Specials.Version * 2 + (activeDungeon != null ? 1 : 0), skills.GetLevel(ActiveSkillId), health: HealthToBeat(perSecond), PlayerMaximumHealth);
                if (shapes.TryGetValue(FoughtWith, out var kept) && kept.of.Equals(of)) return kept.fights;
                var fights = SpecialForecast.OneByOne(Specials, activeDungeon != null, ActiveSkillId, skills.GetLevel(ActiveSkillId), PlayerDamage(), chance, perSecond, every,
                    new CombatEnemyFacts(of.health, CurrentEnemy.AttackInterval, CurrentEnemy.IsBoss), PlayerMaximumHealth);
                if (shapes.Count >= KeptFights) shapes.Clear();
                shapes[FoughtWith] = (of, fights);
                return fights;
            }
        }

        /// <summary>The damage a player adds with their special attacks at this boss, as a factor. For the host of a raid.</summary>
        internal static double MostWithSpecials => 1 + SpecialAttacks.MostShare;
    }
}
