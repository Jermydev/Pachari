using System;
using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>Exact item quantities consumed and produced by one completed action batch.</summary>
    public readonly struct ActionResourceDelta
    {
        public long Consumed { get; }
        public long Gained { get; }

        public ActionResourceDelta(long consumed, long gained)
        { Consumed = consumed; Gained = gained; }
    }

    /// <summary>Runs the active action, applying its recipe and the selected skill's equipment bonuses.</summary>
    public class ActionRunner
    {
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly EquipmentLoadout equipment;
        private readonly SkillDatabase database;
        private readonly System.Action beforeStart;
        private readonly Func<string, int> foodXpBonus;
        private readonly Func<string, int> foodActionSpeedBonus;
        private readonly Func<string, int> extraXpBonus;
        private readonly Func<string, int> rewardXpBonus;
        private readonly Func<string, int> extraActionSpeedBonus;
        private readonly Func<string, int> extraYieldBonus;

        public SkillAction Current { get; private set; }
        public double Elapsed { get; private set; }
        public float CurrentDuration => DurationFor(Current);
        public float Progress => Current == null ? 0f : Mathf.Clamp01((float)(Elapsed / CurrentDuration));
        public event System.Action<SkillAction> CurrentChanged;
        public event System.Action<SkillAction, int> Completed;
        public event System.Action<SkillAction, int, System.Collections.Generic.IReadOnlyDictionary<string, ActionResourceDelta>> ResourcesChanged;
        public event System.Action<SkillAction> BankFull;
        public event System.Action<SkillAction> MaterialsMissing;
        public event System.Action<SkillAction> ToolMissing;

        public ActionRunner(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment = null, SkillDatabase database = null,
            System.Action beforeStart = null, Func<string, int> foodXpBonus = null, Func<string, int> foodActionSpeedBonus = null,
            Func<string, int> extraXpBonus = null, Func<string, int> extraActionSpeedBonus = null, Func<string, int> extraYieldBonus = null,
            Func<string, int> rewardXpBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.beforeStart = beforeStart; this.foodXpBonus = foodXpBonus; this.foodActionSpeedBonus = foodActionSpeedBonus;
            this.extraXpBonus = extraXpBonus; this.extraActionSpeedBonus = extraActionSpeedBonus; this.extraYieldBonus = extraYieldBonus;
            this.rewardXpBonus = rewardXpBonus;
        }

        /// <summary>The effective interval for an action with the player's current bonuses.</summary>
        public float DurationFor(SkillAction action)
        {
            if (action?.Skill == null) return 0;
            int speed = (equipment?.ActionSpeedBonusPercent(action.Skill.Id, database) ?? 0) +
                        (foodActionSpeedBonus?.Invoke(action.Skill.Id) ?? 0) +
                        (extraActionSpeedBonus?.Invoke(action.Skill.Id) ?? 0);
            return Mathf.Max(0.1f, action.Duration * (1f - Mathf.Clamp(speed, 0, 80) / 100f));
        }

        /// <summary>Expected XP for one or more completions, used by forecasts.</summary>
        public long ExperienceFor(SkillAction action, long completions = 1)
            => ExperienceFor(action, completions, extraXpBonus);

        private long ExperienceForReward(SkillAction action, long completions) =>
            ExperienceFor(action, completions, rewardXpBonus ?? extraXpBonus);

        private long ExperienceFor(SkillAction action, long completions, Func<string, int> bonusProvider)
        {
            if (action?.Skill == null || completions <= 0) return 0;
            int bonus = (equipment?.SkillXpBonusPercent(action.Skill.Id, database) ?? 0) +
                        (foodXpBonus?.Invoke(action.Skill.Id) ?? 0) +
                        (bonusProvider?.Invoke(action.Skill.Id) ?? 0);
            return BoostedAmount(completions, action.Xp, bonus);
        }

        /// <summary>Output quantity for one action, including the currently equipped yield bonus.</summary>
        public long OutputQuantityFor(SkillAction action, int quantity)
        {
            if (action?.Skill == null || quantity <= 0) return 0;
            int yield = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) +
                        (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
            return WithYield(quantity, yield);
        }

        /// <summary>True if the bank can take everything one completion gives: the item and any byproducts.</summary>
        public bool HasRoomFor(SkillAction action)
        {
            if (action == null) return true;
            if (action.Byproducts.Count == 0) return action.Item == null || inventory.CanAdd(action.Item.Id);
            // Each output the bank doesn't hold yet needs a free slot of its own.
            int newSlots = 0;
            if (action.Item != null && inventory.Count(action.Item.Id) == 0) newSlots++;
            for (int i = 0; i < action.Byproducts.Count; i++)
            {
                var drop = action.Byproducts[i].item;
                if (drop == null || drop == action.Item || inventory.Count(drop.Id) > 0) continue;
                bool counted = false;
                for (int j = 0; j < i; j++) counted |= action.Byproducts[j].item == drop;
                if (!counted) newSlots++;
            }
            return newSlots <= inventory.Capacity - inventory.UsedSlots;
        }
        public bool HasMaterials(SkillAction action)
        {
            if (action == null) return false;
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item == null || inventory.Count(ingredient.item.Id) < Mathf.Max(1, ingredient.quantity)) return false;
            return true;
        }

        /// <summary>True if the action needs no tool, or the skill's Tool slot holds one of a high enough tier.</summary>
        public bool HasTool(SkillAction action)
        {
            if (action == null || action.RequiredToolTier <= 0) return true;
            if (equipment == null || database == null || action.Skill == null) return false;
            var tool = database.FindItem(equipment.GetItemId(action.Skill.Id, EquipmentSlot.Tool));
            return tool != null && tool.ToolTier >= action.RequiredToolTier;
        }

        public bool TryStart(SkillAction action)
        {
            if (action == null || !HasRoomFor(action) || !HasMaterials(action) || !HasTool(action)) return false;
            return Begin(action, 0);
        }
        public bool TryResume(SkillAction action, double elapsed) => action != null && Begin(action, System.Math.Clamp(elapsed, 0, action.Duration));

        private bool Begin(SkillAction action, double elapsed)
        {
            if (action == null || action.Skill == null || !action.IsUnlocked(skills)) return false;
            beforeStart?.Invoke();
            Current = action; Elapsed = elapsed; CurrentChanged?.Invoke(Current); return true;
        }
        public void Stop()
        {
            if (Current == null) return;
            Current = null; Elapsed = 0; CurrentChanged?.Invoke(null);
        }

        public int Tick(double deltaSeconds)
        {
            if (Current == null || deltaSeconds <= 0) return 0;
            Elapsed += deltaSeconds;
            double duration = CurrentDuration;
            if (Elapsed < duration) return 0;
            if (!HasTool(Current)) { var blocked = Current; Stop(); ToolMissing?.Invoke(blocked); return 0; }
            if (!HasRoomFor(Current)) { var blocked = Current; Stop(); BankFull?.Invoke(blocked); return 0; }

            var action = Current;
            long completions = (long)System.Math.Floor(Elapsed / duration);
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null)
                    completions = System.Math.Min(completions, inventory.Count(ingredient.item.Id) / System.Math.Max(1, ingredient.quantity));
            if (completions <= 0) { var blocked = Current; Stop(); MaterialsMissing?.Invoke(blocked); return 0; }

            Elapsed = System.Math.Max(0, Elapsed - completions * duration);
            var resourceDeltas = new Dictionary<string, ActionResourceDelta>();
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null)
                {
                    long consumed = completions * System.Math.Max(1, ingredient.quantity);
                    if (inventory.TryRemove(ingredient.item.Id, consumed))
                        AddConsumed(resourceDeltas, ingredient.item.Id, consumed);
                }

            skills.AddXp(action.Skill.Id, ExperienceForReward(action, completions));
            if (action.SecondaryXpSkill != null)
            {
                var rewardBonusProvider = rewardXpBonus ?? extraXpBonus;
                int secondaryBonus = (equipment?.SkillXpBonusPercent(action.SecondaryXpSkill.Id, database) ?? 0) +
                                     (foodXpBonus?.Invoke(action.SecondaryXpSkill.Id) ?? 0) +
                                     (rewardBonusProvider?.Invoke(action.SecondaryXpSkill.Id) ?? 0);
                skills.AddXp(action.SecondaryXpSkill.Id, BoostedAmount(completions, action.SecondaryXp, secondaryBonus));
            }

            int yieldPercent = (equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0) +
                               (extraYieldBonus?.Invoke(action.Skill.Id) ?? 0);
            if (action.Item != null)
            {
                long gained = WithYield(completions * action.Quantity, yieldPercent);
                if (inventory.Add(action.Item.Id, gained)) AddGained(resourceDeltas, action.Item.Id, gained);
            }
            foreach (var drop in action.Byproducts)
                if (drop.item != null)
                {
                    long gained = WithYield(completions * System.Math.Max(1, drop.quantity), yieldPercent);
                    if (inventory.Add(drop.item.Id, gained)) AddGained(resourceDeltas, drop.item.Id, gained);
                }
            Completed?.Invoke(action, (int)completions);
            if (resourceDeltas.Count > 0) ResourcesChanged?.Invoke(action, (int)completions, resourceDeltas);

            if (!HasMaterials(action)) { Stop(); MaterialsMissing?.Invoke(action); }
            return (int)completions;
        }

        private static long WithYield(long baseOutput, int yieldPercent) => baseOutput + baseOutput * yieldPercent / 100;

        private static void AddConsumed(Dictionary<string, ActionResourceDelta> changes, string itemId, long amount)
        {
            changes.TryGetValue(itemId, out var current);
            changes[itemId] = new ActionResourceDelta(current.Consumed + amount, current.Gained);
        }

        private static void AddGained(Dictionary<string, ActionResourceDelta> changes, string itemId, long amount)
        {
            changes.TryGetValue(itemId, out var current);
            changes[itemId] = new ActionResourceDelta(current.Consumed, current.Gained + amount);
        }

        private static long BoostedAmount(long completions, int xpPerCompletion, int bonusPercent) =>
            (long)System.Math.Round(completions * (double)xpPerCompletion * (100 + bonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);
    }
}
