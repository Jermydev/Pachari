using System;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>A timed, skill-specific surge rolled by the player's local world session.</summary>
    public sealed class ActiveSkillEvent
    {
        public string SkillId { get; }
        public float DurationSeconds { get; }
        public float RemainingSeconds { get; private set; }
        /// <summary>The XP bonus rolled when the surge began; the same for every action until it ends.</summary>
        public int XpBonusPercent { get; }
        public int SpeedBonusPercent { get; }
        /// <summary>Extra damage dealt while fighting with the surging style; 0 for every other skill.</summary>
        public int DamageBonusPercent { get; }

        internal ActiveSkillEvent(string skillId, float durationSeconds, float remainingSeconds,
            int xpBonusPercent, int speedBonusPercent, int damageBonusPercent)
        {
            SkillId = skillId;
            DurationSeconds = Mathf.Max(1f, durationSeconds);
            RemainingSeconds = Mathf.Clamp(remainingSeconds, 0f, DurationSeconds);
            XpBonusPercent = Mathf.Clamp(xpBonusPercent, SkillEventManager.MinimumSurgeXpBonusPercent, SkillEventManager.MaximumSurgeXpBonusPercent);
            SpeedBonusPercent = ClampSpeed(speedBonusPercent);
            DamageBonusPercent = SkillEventManager.IsFightingStyle(skillId)
                ? Mathf.Clamp(damageBonusPercent, SkillEventManager.MinimumDamageBonusPercent, SkillEventManager.MaximumDamageBonusPercent) : 0;
        }

        /// <summary>How many times as fast crops grow in a farming surge: the speed roll spread over 1.5x to 3x.</summary>
        public double GrowthRate => GrowthRateFor(SpeedBonusPercent);
        internal static double GrowthRateFor(int speedBonusPercent)
        {
            double roll = (ClampSpeed(speedBonusPercent) - SkillEventManager.MinimumIntervalReductionPercent) /
                (double)(SkillEventManager.MaximumIntervalReductionPercent - SkillEventManager.MinimumIntervalReductionPercent);
            // Two decimals, so the number on screen is exactly the one used.
            return Math.Round(SkillEventManager.MinimumCropGrowthRate +
                (SkillEventManager.MaximumCropGrowthRate - SkillEventManager.MinimumCropGrowthRate) * roll, 2);
        }
        private static int ClampSpeed(int percent) => Mathf.Clamp(percent, SkillEventManager.MinimumIntervalReductionPercent, SkillEventManager.MaximumIntervalReductionPercent);

        internal void Advance(float seconds) => RemainingSeconds = Mathf.Max(0f, RemainingSeconds - seconds);
    }

    /// <summary>
    /// Rolls one world event about once a minute. A surge comes about every three hours of training, lasts 3 to 8 minutes
    /// and boosts the skill that is trained. It was once every nine hours for 10 to 25 minutes: three times as many, each a
    /// third as long and as strong as ever. So the same share of all training lies in a surge, and XP, speed, damage and
    /// growing crops bring what they brought before (see SurgeRateTests).
    /// </summary>
    public sealed class SkillEventManager
    {
        public const float RollIntervalSeconds = 60f;
        public const float ChancePerRoll = 1f / 180f;
        public const float MinimumDurationSeconds = 200f;
        public const float MaximumDurationSeconds = 500f;
        /// <summary>Extra length in percent for surges that start by themselves (the Tavern), set by the session.</summary>
        public System.Func<int> DurationBonusPercent;
        public const int MinimumSurgeXpBonusPercent = 10;
        public const int MaximumSurgeXpBonusPercent = 40;
        public const int MinimumDamageBonusPercent = 10;
        public const int MaximumDamageBonusPercent = 40;
        // For a surge saved before its XP or damage bonus was rolled once and kept: the middle of the range.
        private const int LegacyBonusPercent = 25;
        public const int MinimumIntervalReductionPercent = 10;
        public const int MaximumIntervalReductionPercent = 50;
        public const double MinimumCropGrowthRate = 1.5;
        public const double MaximumCropGrowthRate = 3;

        private readonly SkillDatabase database;
        private readonly Func<float> random01;
        private float untilNextRoll = RollIntervalSeconds;

        public ActiveSkillEvent Current { get; private set; }
        public event Action Changed;
        public bool IsActive => Current != null && Current.RemainingSeconds > 0f;

        public SkillEventManager(SkillDatabase database, Func<float> random01 = null)
        {
            this.database = database;
            this.random01 = random01 ?? (() => UnityEngine.Random.value);
        }

        public int XpBonusFor(string skillId) => IsActive && Current.SkillId == skillId ? Current.XpBonusPercent : 0;
        public int DamageBonusFor(string skillId) => IsActive && Current.SkillId == skillId ? Current.DamageBonusPercent : 0;
        /// <summary>The skills that deal damage. Defence is a combat skill, but never attacks.</summary>
        internal static bool IsFightingStyle(string skillId) => skillId == "melee" || skillId == "ranged" || skillId == "magic";
        public int SpeedBonusFor(string skillId) => IsActive && Current.SkillId == skillId ? Current.SpeedBonusPercent : 0;

        public void Tick(float deltaSeconds, string activeSkillId = null)
        {
            if (deltaSeconds <= 0f) return;
            if (IsActive)
            {
                Current.Advance(deltaSeconds);
                if (Current.RemainingSeconds > 0f) return;
                Current = null;
                untilNextRoll = RollIntervalSeconds;
                Changed?.Invoke();
                return;
            }

            // A natural event only starts for an activity the player is actually performing.
            // Its timer keeps counting down if the player stops after the event has begun.
            if (string.IsNullOrEmpty(activeSkillId) || database?.Get(activeSkillId) == null) return;
            untilNextRoll -= deltaSeconds;
            if (untilNextRoll > 0f) return;
            // A long frame performs at most one roll; missed intervals don't spawn a burst of events.
            untilNextRoll = RollIntervalSeconds;
            if (random01() >= ChancePerRoll) return;
            Start(activeSkillId, 0f);
        }

        /// <summary>Starts a surge for a validated skill. A zero duration rolls the length.</summary>
        public bool Start(string skillId, float durationSeconds = 0f)
        {
            if (database?.Get(skillId) == null) return false;
            float duration = durationSeconds > 0f
                ? durationSeconds
                : Mathf.Lerp(MinimumDurationSeconds, MaximumDurationSeconds, Mathf.Clamp01(random01()));
            if (durationSeconds <= 0f) duration *= 1f + (DurationBonusPercent?.Invoke() ?? 0) / 100f;
            int intervalReduction = Mathf.RoundToInt(Mathf.Lerp(MinimumIntervalReductionPercent,
                MaximumIntervalReductionPercent, Mathf.Clamp01(random01())));
            int xpBonus = RollPercent(MinimumSurgeXpBonusPercent, MaximumSurgeXpBonusPercent);
            int damageBonus = IsFightingStyle(skillId) ? RollPercent(MinimumDamageBonusPercent, MaximumDamageBonusPercent) : 0;
            Current = new ActiveSkillEvent(skillId, duration, duration, xpBonus, intervalReduction, damageBonus);
            Changed?.Invoke();
            return true;
        }

        /// <summary>A whole percentage, every value from the lowest to the highest equally likely.</summary>
        private int RollPercent(int minimum, int maximum) =>
            Mathf.Min(maximum, minimum + Mathf.FloorToInt(Mathf.Clamp01(random01()) * (maximum - minimum + 1)));

        /// <summary>Restores a saved surge after accounting for time away.</summary>
        public void Restore(string skillId, float savedRemaining, float savedDuration, double timeAwaySeconds, int intervalReductionPercent = 15,
            int xpBonusPercent = 0, int damageBonusPercent = 0)
        {
            Current = null;
            if (database?.Get(skillId) == null || savedRemaining <= 0f) return;
            float remaining = Mathf.Max(0f, savedRemaining - (float)Math.Max(0d, timeAwaySeconds));
            if (remaining <= 0f) return;
            float duration = Mathf.Max(remaining, savedDuration);
            Current = new ActiveSkillEvent(skillId, duration, remaining,
                xpBonusPercent > 0 ? xpBonusPercent : LegacyBonusPercent, intervalReductionPercent,
                damageBonusPercent > 0 ? damageBonusPercent : LegacyBonusPercent);
            Changed?.Invoke();
        }
    }
}
