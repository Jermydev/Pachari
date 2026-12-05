using System;
using Pachari.Items;

namespace Pachari.Skills
{
    /// <summary>
    /// Runs the player's one active action. Call <see cref="Tick"/> with elapsed time; each full
    /// duration that passes completes the action once, giving XP and items. A large elapsed time
    /// completes many times at once, which is how offline progress will be applied.
    /// </summary>
    public class ActionRunner
    {
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;

        public SkillAction Current { get; private set; }
        public float Elapsed { get; private set; }

        /// <summary>0 to 1 through the current completion.</summary>
        public float Progress => Current == null ? 0f : Math.Min(1f, Elapsed / Current.Duration);

        /// <summary>Raised after Current starts or stops.</summary>
        public event Action<SkillAction> CurrentChanged;

        /// <summary>Raised once per completion.</summary>
        public event Action<SkillAction> Completed;

        public ActionRunner(PlayerSkills skills, Inventory inventory)
        {
            this.skills = skills;
            this.inventory = inventory;
        }

        /// <summary>Starts an action if the player has the level for it. Replaces any running action.</summary>
        public bool TryStart(SkillAction action)
        {
            if (action == null || action.Skill == null || !action.IsUnlocked(skills)) return false;
            Current = action;
            Elapsed = 0f;
            CurrentChanged?.Invoke(Current);
            return true;
        }

        public void Stop()
        {
            if (Current == null) return;
            Current = null;
            Elapsed = 0f;
            CurrentChanged?.Invoke(null);
        }

        /// <summary>Advances time. Returns how many completions happened.</summary>
        public int Tick(float deltaSeconds)
        {
            if (Current == null || deltaSeconds <= 0f) return 0;
            Elapsed += deltaSeconds;

            int completions = 0;
            while (Current != null && Elapsed >= Current.Duration)
            {
                Elapsed -= Current.Duration;
                completions++;
                skills.AddXp(Current.Skill.Id, Current.Xp);
                if (Current.Item != null)
                    inventory.Add(Current.Item.Id, Current.Quantity);
                Completed?.Invoke(Current);
            }
            return completions;
        }
    }
}
