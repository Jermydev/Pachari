using System;
using Pachari.Items;

namespace Pachari.Skills
{
    /// <summary>
    /// Runs the player's one active action. Call <see cref="Tick"/> with elapsed time; each full
    /// duration that passes completes the action once, giving XP and items. A large elapsed time
    /// (such as hours of offline progress) is applied in one batch.
    /// </summary>
    public class ActionRunner
    {
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;

        public SkillAction Current { get; private set; }
        public double Elapsed { get; private set; }

        /// <summary>0 to 1 through the current completion.</summary>
        public float Progress => Current == null ? 0f : (float)Math.Min(1.0, Elapsed / Current.Duration);

        /// <summary>Raised after Current starts or stops.</summary>
        public event Action<SkillAction> CurrentChanged;

        /// <summary>Raised after completions: (action, how many completed in this tick).</summary>
        public event Action<SkillAction, int> Completed;

        public ActionRunner(PlayerSkills skills, Inventory inventory)
        {
            this.skills = skills;
            this.inventory = inventory;
        }

        /// <summary>Raised when an action stops because the bank has no slot for its item.</summary>
        public event Action<SkillAction> BankFull;

        /// <summary>True if the bank has room for what this action gives.</summary>
        public bool HasRoomFor(SkillAction action) =>
            action == null || action.Item == null || inventory.CanAdd(action.Item.Id);

        /// <summary>
        /// Starts an action if the player has the level for it and the bank has room for its item.
        /// Replaces any running action.
        /// </summary>
        public bool TryStart(SkillAction action)
        {
            if (!HasRoomFor(action)) return false;
            return Begin(action, 0);
        }

        /// <summary>
        /// Starts an action part-way through a completion, as when loading a save. Skips the bank
        /// check so a full bank is reported by the next <see cref="Tick"/> rather than hidden.
        /// </summary>
        public bool TryResume(SkillAction action, double elapsed) =>
            action != null && Begin(action, Math.Clamp(elapsed, 0, action.Duration));

        private bool Begin(SkillAction action, double elapsed)
        {
            if (action == null || action.Skill == null || !action.IsUnlocked(skills)) return false;
            Current = action;
            Elapsed = elapsed;
            CurrentChanged?.Invoke(Current);
            return true;
        }

        public void Stop()
        {
            if (Current == null) return;
            Current = null;
            Elapsed = 0;
            CurrentChanged?.Invoke(null);
        }

        /// <summary>Advances time. Returns how many completions happened.</summary>
        public int Tick(double deltaSeconds)
        {
            if (Current == null || deltaSeconds <= 0) return 0;
            Elapsed += deltaSeconds;

            double duration = Current.Duration;
            if (Elapsed < duration) return 0;

            if (!HasRoomFor(Current))
            {
                var blocked = Current;
                Stop();
                BankFull?.Invoke(blocked);
                return 0;
            }

            long completions = (long)Math.Floor(Elapsed / duration);
            Elapsed = Math.Max(0, Elapsed - completions * duration);

            skills.AddXp(Current.Skill.Id, completions * Current.Xp);
            if (Current.Item != null)
                inventory.Add(Current.Item.Id, completions * Current.Quantity);
            Completed?.Invoke(Current, (int)completions);
            return (int)completions;
        }
    }
}
