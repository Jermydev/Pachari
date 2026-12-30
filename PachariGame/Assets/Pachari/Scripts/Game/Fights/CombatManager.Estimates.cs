using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>What a fight will be like before it begins: how long the player lasts, and how many wins and how much XP an hour brings.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>
        /// How long the player can keep fighting the current enemy before falling, on average: what gets past block,
        /// evasion and barrier, the health got back between fights, and the potions in the bank. Infinity when the fight can be held for good.
        /// </summary>
        public double EstimatedSecondsToFall => WithNext(() => SecondsToFall);
        private double SecondsToFall
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return double.PositiveInfinity;
                var fight = (CurrentEnemy, activeDungeon, ActiveSkillId, playerHealth, assumesAmmo, assumedAmmo, elsewhere);
                if (readsAtOnce && fallAtOnce is { } known && fight.Equals(fallFor)) return known;
                double crushes = CrushesPerHour(CurrentEnemy, ActiveSkillId, activeDungeon);
                double byPotions = SecondsWithAllThere(playerHealth);
                double seconds = crushes > 0 ? System.Math.Min(byPotions, 3600 / crushes) : byPotions;
                if (readsAtOnce) (fallFor, fallAtOnce) = (fight, seconds);
                return seconds;
            }
        }

        private bool readsAtOnce;
        private double? fallAtOnce;
        private (CombatEnemyDefinition, DungeonDefinition, string, int, bool, ItemDefinition, bool) fallFor;

        /// <summary>
        /// For a line that needs several of these numbers: wins, XP and words all go by the time to the fall, and in here it is worked out once and not for each of them.
        /// Nothing may change in the fight meanwhile.
        /// </summary>
        public T ReadAtOnce<T>(System.Func<T> read)
        {
            if (readsAtOnce) return read();
            (readsAtOnce, fallAtOnce) = (true, null);
            try { return read(); }
            finally { readsAtOnce = false; }
        }

        /// <summary>How long the potions and the arrows of now last, for the fight itself and for the list of enemies.</summary>
        private double SecondsWithAllThere(int health)
        {
            if (!UsesAmmo(ActiveSkillId) || IsOldRule(ActiveSkillId) && AmmoInUse == null) return SecondsByPotions(health);
            // One kind of arrows or runes after the other, and then makeshift ones. The potions that are left when a kind is gone have to do for the longer fights without it.
            double seconds = 0, left = 1;
            foreach (var (kind, count) in AmmoInOrder(ActiveSkillId))
            {
                double shooting = SecondsWith(kind, count), byPotions = WithAmmo(kind, () => SecondsByPotions(health));
                if (shooting >= System.Math.Min(left * byPotions, HeldSeconds - seconds)) return seconds + left * byPotions;
                seconds += shooting;
                left -= shooting / byPotions;
                health = PlayerMaximumHealth;
            }
            return seconds + left * WithAmmo(null, () => SecondsByPotions(health));
        }

        // The same without crushing blows.
        private double SecondsByPotions(int health)
        {
            // Without a potion the boss at the end decides, and the luck of the blocks and dodges.
            if (activeDungeon != null && NextPotion == null) return SecondsByBareRuns();
            double fightSeconds = EstimatedFightSeconds;
            double damagePerFight = EstimatedDamagePerFight;
            double lossPerSecond = (damagePerFight - EstimatedRecoveryPerFight) / (fightSeconds + RespawnDelaySeconds);
            if (lossPerSecond <= 0.0001)
            {
                // It holds on average. Without a potion, or with a weak one, a row of blows that get through can still be the end.
                return SecondsByLuck();
            }

            double seconds = SecondsWithPotions(System.Math.Max(1, health), lossPerSecond);
            // Where blows and healing are nearly worth the same, the health runs out on average only after days. Without a potion the luck ends it long before.
            return NextPotion == null && seconds >= AWhile ? System.Math.Min(seconds, SecondsByLuck()) : seconds;
        }

        private double SecondsByLuck()
        {
            double falls = activeDungeon != null ? 0 : FallsPerHour(NextPotion, CurrentEnemy, ActiveSkillId);
            return falls > RiskAnHour ? 3600 / falls : double.PositiveInfinity;
        }

        /// <summary>A fight that lasts this long is called held.</summary>
        private const double HeldSeconds = 24 * 3600;

        /// <summary>The health one fight gives back: the rest after a win and what special attacks heal.</summary>
        private double EstimatedRecoveryPerFight =>
            RecoveryAfterWin + Forecast.Healed;

        /// <summary>How long a player holds out: about a night, some hours, and hardly any time. The color of a card and the warnings go by it, but nobody is told the time.</summary>
        private const double NightHeld = 9 * 3600, AWhile = 3600, NotLong = 300;

        /// <summary>The running fight is lost within a few minutes, and there is no potion to drink.</summary>
        public bool IsLostSoon => WithNext(() => IsActive && CurrentEnemy != null && NextPotion == null && EstimatedSecondsToFall < NotLong);
        /// <summary>What is said about it.</summary>
        public string TooStrongNow => activeDungeon != null ? TooStrongDungeonText : TooStrongText;

        /// <summary>A short plain line on what is wrong here, for the pace estimate. Empty when nothing is: how long the potions and the arrows last stands beside it (<see cref="SuppliesNow"/>).</summary>
        public string SurvivalText => WithNext(() => SurvivalLine);
        private string SurvivalLine
        {
            get
            {
                if (CanBeCrushedHere) return CrushingText;
                bool makeshift = IsActive && IsMakeshift(ActiveSkillId); // then the first thing that is missing are arrows or runes
                if (!makeshift && PotionTooWeak) return TooWeakNow();
                double seconds = EstimatedSecondsToFall;
                if (seconds >= NotLong && activeDungeon == null && IsTooHurtFor(CurrentEnemy, ActiveSkillId)) return HurtText;
                string guard = GuardAdvice(ActiveSkillId, CurrentEnemy);
                if (makeshift) return $"{MakeshiftText(ActiveSkillId)} {WhatIsWrong(seconds, TooStrongNow, guard)}".TrimEnd();
                if (IsActive && activeDungeon != null && UsesAmmo(ActiveSkillId) && !IsOldRule(ActiveSkillId) && RunAmmo(activeDungeon, ActiveSkillId, true) == null) return $"Your {AmmoWord(ActiveSkillId)} will not last for this run. {ThenHalf}";
                bool old = seconds < AWhile && NextPotion == null && (activeDungeon != null ? IsLostByOldArmour(activeDungeon, ActiveSkillId) : IsLostByOldArmour(CurrentEnemy, ActiveSkillId));
                return WhatIsWrong(seconds, TooStrongNow, guard, old);
            }
        }

        /// <summary>Share of the next hour the player is expected to still be standing, from 0 to 1.</summary>
        private double HourShareStanding => System.Math.Min(1.0, EstimatedSecondsToFall / 3600.0);

        /// <summary>Approximate defeats in the next hour against the current enemy, counting only the time the player lasts.</summary>
        public double EstimatedKillsPerHour => WithNext(() => WinsAtThisPace * HourShareStanding);

        /// <summary>The pace of now, as the player reads it: what an hour of this fight brings, whether everything lasts that long or not.</summary>
        public double WinsAtThisPace => WithNext(() => !IsActive || CurrentEnemy == null ? 0 : 3600.0 * Pace.wins / Pace.seconds);
        /// <summary>The same for the XP.</summary>
        public double XpAtThisPace(string skillId) => WithNext(() => WinsAtThisPace * XpPerKill(skillId));

        /// <summary>The XP of the next hour, including the same bonuses used by the combat loop, counting only the time the player lasts.</summary>
        public double EstimatedXpPerHour(string skillId) => WithNext(() => EstimatedKillsPerHour * XpPerKill(skillId));

        private double XpPerKill(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            var pace = Pace;
            return (skillId == "defence" ? pace.defence : skillId == ActiveSkillId ? pace.style : 0) / pace.wins;
        }

        private (DungeonDefinition dungeon, string style, (int, int) hit, float every, int evasion, int specials, int level, int bonus, int defenceBonus, bool rule, Stance stance) paceFor;
        private (int wins, double seconds, double style, double defence) pace;

        /// <summary>Wins, seconds and XP of what repeats here: one enemy in an area, a whole run in a dungeon, or its boss alone would promise far too much.</summary>
        private (int wins, double seconds, double style, double defence) Pace
        {
            get
            {
                if (activeDungeon == null) return (1, EstimatedFightSeconds + RespawnDelaySeconds, StyleXpPerWin, DefenceXpPerWin);
                var fought = CurrentEnemy;
                try
                {
                    CurrentEnemy = activeDungeon.Waves[0].Enemy;
                    var key = (activeDungeon, ActiveSkillId, (PlayerDamage(), HitChance(CurrentEnemy, ActiveSkillId)), LastingAttackInterval, EvasionPercent, Specials.Version, skills.GetLevel(ActiveSkillId), CombatXpBonusPercent, CombatXpBonusFor("defence"),
                        Biting(BossRules.Of(activeDungeon), ActiveSkillId) != null, StanceOf(ActiveSkillId));
                    if (key.Equals(paceFor)) return pace;
                    paceFor = key;
                    pace = default;
                    foreach (var wave in activeDungeon.Waves)
                    {
                        CurrentEnemy = wave.Enemy; // the estimates are about the current enemy
                        pace.wins += wave.Count;
                        pace.seconds += wave.Count * (EstimatedFightSeconds + RespawnDelaySeconds);
                        pace.style += wave.Count * StyleXpPerWin;
                        pace.defence += wave.Count * DefenceXpPerWin;
                    }
                    return pace;
                }
                finally { CurrentEnemy = fought; }
            }
        }

        private double StyleXpPerWin => System.Math.Round(StyleXpPerDefeat * (100.0 + CombatXpBonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);

        private double DefenceXpPerWin
        {
            get
            {
                int bonus = CombatXpBonusFor("defence");
                int attacksBeforeDefeat = Mathf.Max(0, Mathf.CeilToInt(EstimatedFightSeconds / CurrentEnemy.AttackInterval) - 1);
                return BoostXp(DefenceXpPerEnemyAttack, bonus) * attacksBeforeDefeat + BoostXp(DefenceXpPerDefeat, bonus)
                    + BoostXp(XpForWithstanding(CurrentEnemy, ActiveSkillId), bonus) * BossMoves.HeavyBlows(CurrentEnemy, attacksBeforeDefeat);
            }
        }
    }
}
