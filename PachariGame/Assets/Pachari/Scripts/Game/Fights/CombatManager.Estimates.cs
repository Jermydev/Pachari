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
        public double EstimatedSecondsToFall
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return double.PositiveInfinity;
                double crushes = CrushesPerHour(CurrentEnemy, ActiveSkillId, activeDungeon);
                double byPotions = SecondsByPotions(playerHealth);
                if (SecondsWithArrows is var shooting && shooting < System.Math.Min(byPotions, HeldSeconds))
                {
                    // The arrows run out first. The potions that are left then have to do for the longer fights without them.
                    double left = 1 - shooting / byPotions;
                    withoutArrows = true;
                    try { byPotions = shooting + left * SecondsByPotions(PlayerMaximumHealth); }
                    finally { withoutArrows = false; }
                }
                return crushes > 0 ? System.Math.Min(byPotions, 3600 / crushes) : byPotions;
            }
        }

        private bool withoutArrows;

        /// <summary>How long the arrows in the slot last in an area; infinite when none are shot.</summary>
        private double SecondsWithArrows => activeDungeon != null || AmmoInUse is not { } ammo ? double.PositiveInfinity
            : inventory.Count(ammo.Id) * (double)ShotsPerAmmo * PlayerAttackInterval * (1 + RespawnDelaySeconds / EstimatedFightSeconds);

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
                double falls = activeDungeon != null ? 0 : FallsPerHour(NextPotion, CurrentEnemy, ActiveSkillId);
                return falls > RiskAnHour ? 3600 / falls : double.PositiveInfinity;
            }

            return SecondsWithPotions(System.Math.Max(1, health), lossPerSecond);
        }

        /// <summary>A fight that lasts this long is called held.</summary>
        private const double HeldSeconds = 24 * 3600;

        /// <summary>The health one fight gives back: the rest after a win and what special attacks heal.</summary>
        private double EstimatedRecoveryPerFight =>
            RecoveryAfterWin + Forecast.Healed;

        /// <summary>The words for how long potions last here: about a night, some hours, and hardly any time.</summary>
        private const double NightHeld = 9 * 3600, AWhile = 3600, NotLong = 300;

        /// <summary>A short plain line on how long the player would last here, for the pace estimate. In words: how many potions a fight takes is for the player to find out.</summary>
        public string SurvivalText
        {
            get
            {
                if (CanBeCrushedHere) return CrushingText;
                if (PotionTooWeak) return TooWeakNow();
                double seconds = EstimatedSecondsToFall;
                if (seconds >= NotLong && activeDungeon == null && IsTooHurtFor(CurrentEnemy, ActiveSkillId)) return HurtText;
                if (double.IsInfinity(seconds) || seconds >= HeldSeconds) return "You can hold out here.";
                bool withPotions = NextPotion != null;
                bool old = !withPotions && (activeDungeon != null ? IsLostByOldArmour(activeDungeon, ActiveSkillId) : IsLostByOldArmour(CurrentEnemy, ActiveSkillId));
                if (seconds >= NightHeld) return withPotions ? "Your potions should last you a night here." : "You can hold out here for a night.";
                if (seconds >= AWhile) return withPotions ? "Your potions last a good while here, but not for a night." : "You can hold out here for a while.";
                string soon = seconds < NotLong ? "You won't last long here." : withPotions ? "Your potions will soon run out here." : "You won't last an hour here.";
                string guard = GuardAdvice(ActiveSkillId, CurrentEnemy);
                return $"{(old ? OldArmourText + " " : "")}{soon}{(withPotions || old ? "" : " You have no potions ready.")}{(guard.Length > 0 ? " " + guard : "")}";
            }
        }

        /// <summary>Share of the next hour the player is expected to still be standing, from 0 to 1.</summary>
        private double HourShareStanding => System.Math.Min(1.0, EstimatedSecondsToFall / 3600.0);

        /// <summary>Approximate defeats in the next hour against the current enemy, counting only the time the player lasts.</summary>
        public double EstimatedKillsPerHour
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return 0;
                return 3600.0 * Pace.wins / Pace.seconds * HourShareStanding;
            }
        }

        /// <summary>Approximate current combat XP rate, including the same bonuses used by the combat loop.</summary>
        public double EstimatedXpPerHour(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            var pace = Pace;
            return (skillId == "defence" ? pace.defence : skillId == ActiveSkillId ? pace.style : 0) / pace.wins * EstimatedKillsPerHour;
        }

        private (DungeonDefinition dungeon, string style, int hit, float every, int evasion, int specials, int level, int bonus, int defenceBonus, bool rule, Stance stance) paceFor;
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
                    var key = (activeDungeon, ActiveSkillId, PlayerDamage(), PlayerAttackInterval, EvasionPercent, Specials.Version, skills.GetLevel(ActiveSkillId), CombatXpBonusPercent, CombatXpBonusFor("defence"),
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
