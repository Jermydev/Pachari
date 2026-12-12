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
        /// <summary>Expected XP bonus, exposed for forecasts; each real reward gets its own roll.</summary>
        public int XpBonusPercent { get; }
        public int MinimumXpBonusPercent { get; }
        public int MaximumXpBonusPercent { get; }
        public int LastXpBonusPercent { get; private set; }
        public int SpeedBonusPercent { get; }

        internal ActiveSkillEvent(string skillId, float durationSeconds, float remainingSeconds,
            int minimumXpBonusPercent, int maximumXpBonusPercent, int speedBonusPercent)
        {
            SkillId = skillId;
            DurationSeconds = Mathf.Max(1f, durationSeconds);
            RemainingSeconds = Mathf.Clamp(remainingSeconds, 0f, DurationSeconds);
            MinimumXpBonusPercent = Mathf.Max(0, minimumXpBonusPercent);
            MaximumXpBonusPercent = Mathf.Max(MinimumXpBonusPercent, maximumXpBonusPercent);
            XpBonusPercent = Mathf.RoundToInt((MinimumXpBonusPercent + MaximumXpBonusPercent) * 0.5f);
            SpeedBonusPercent = Mathf.Clamp(speedBonusPercent, 10, 50);
        }

        internal void RecordXpBonusRoll(int bonusPercent) =>
            LastXpBonusPercent = Mathf.Clamp(bonusPercent, MinimumXpBonusPercent, MaximumXpBonusPercent);

        internal void Advance(float seconds) => RemainingSeconds = Mathf.Max(0f, RemainingSeconds - seconds);
    }

    /// <summary>
    /// Rolls one world event about once a minute. A surge lasts 10–25 minutes and boosts one
    /// randomly chosen skill, so it changes the active skill without interrupting other systems.
    /// </summary>
    public sealed class SkillEventManager
    {
        public const float RollIntervalSeconds = 60f;
        public const float ChancePerRoll = 0.06f;
        public const float MinimumDurationSeconds = 10f * 60f;
        public const float MaximumDurationSeconds = 25f * 60f;
        public const int MinimumSurgeXpBonusPercent = 10;
        public const int MaximumSurgeXpBonusPercent = 40;
        public const int MinimumIntervalReductionPercent = 10;
        public const int MaximumIntervalReductionPercent = 50;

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
        public int SpeedBonusFor(string skillId) => IsActive && Current.SkillId == skillId ? Current.SpeedBonusPercent : 0;

        /// <summary>Rolls the per-action surge boost. The expected bonus above remains stable for forecasts.</summary>
        public int RollXpBonusFor(string skillId)
        {
            if (!IsActive || Current.SkillId != skillId) return 0;
            int width = Current.MaximumXpBonusPercent - Current.MinimumXpBonusPercent + 1;
            int offset = Mathf.Min(width - 1, Mathf.FloorToInt(Mathf.Clamp01(random01()) * width));
            int roll = Current.MinimumXpBonusPercent + offset;
            Current.RecordXpBonusRoll(roll);
            return roll;
        }

        public void Tick(float deltaSeconds, string activeSkillId = null)
        {
            if (deltaSeconds <= 0f) return;
            if (IsActive)
            {
                Current.Advance(deltaSeconds);
                if (Current.RemainingSeconds > 0f) return;
                Current = null;
                Changed?.Invoke();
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

        /// <summary>Starts a surge for a validated skill. A zero duration rolls a 10–25 minute length.</summary>
        public bool Start(string skillId, float durationSeconds = 0f)
        {
            if (database?.Get(skillId) == null) return false;
            float duration = durationSeconds > 0f
                ? durationSeconds
                : Mathf.Lerp(MinimumDurationSeconds, MaximumDurationSeconds, Mathf.Clamp01(random01()));
            int intervalReduction = Mathf.RoundToInt(Mathf.Lerp(MinimumIntervalReductionPercent,
                MaximumIntervalReductionPercent, Mathf.Clamp01(random01())));
            Current = new ActiveSkillEvent(skillId, duration, duration,
                MinimumSurgeXpBonusPercent, MaximumSurgeXpBonusPercent, intervalReduction);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Restores a saved surge after accounting for time away.</summary>
        public void Restore(string skillId, float savedRemaining, float savedDuration, double timeAwaySeconds, int intervalReductionPercent = 15)
        {
            Current = null;
            if (database?.Get(skillId) == null || savedRemaining <= 0f) return;
            float remaining = Mathf.Max(0f, savedRemaining - (float)Math.Max(0d, timeAwaySeconds));
            if (remaining <= 0f) return;
            float duration = Mathf.Max(remaining, savedDuration);
            Current = new ActiveSkillEvent(skillId, duration, remaining,
                MinimumSurgeXpBonusPercent, MaximumSurgeXpBonusPercent, intervalReductionPercent);
            Changed?.Invoke();
        }
    }
}
