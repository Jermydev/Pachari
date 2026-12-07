using System;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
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

        public SkillAction Current { get; private set; }
        public double Elapsed { get; private set; }
        public float CurrentDuration => Current == null ? 0 : Mathf.Max(0.1f, Current.Duration *
            (1f - Mathf.Clamp((equipment?.ActionSpeedBonusPercent(Current.Skill.Id, database) ?? 0) +
                              (foodActionSpeedBonus?.Invoke(Current.Skill.Id) ?? 0), 0, 80) / 100f));
        public float Progress => Current == null ? 0f : Mathf.Clamp01((float)(Elapsed / CurrentDuration));
        public event System.Action<SkillAction> CurrentChanged;
        public event System.Action<SkillAction, int> Completed;
        public event System.Action<SkillAction> BankFull;
        public event System.Action<SkillAction> MaterialsMissing;

        public ActionRunner(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment = null, SkillDatabase database = null,
            System.Action beforeStart = null, Func<string, int> foodXpBonus = null, Func<string, int> foodActionSpeedBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.beforeStart = beforeStart; this.foodXpBonus = foodXpBonus; this.foodActionSpeedBonus = foodActionSpeedBonus;
        }

        public bool HasRoomFor(SkillAction action) => action == null || action.Item == null || inventory.CanAdd(action.Item.Id);
        public bool HasMaterials(SkillAction action)
        {
            if (action == null) return false;
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item == null || inventory.Count(ingredient.item.Id) < Mathf.Max(1, ingredient.quantity)) return false;
            return true;
        }

        public bool TryStart(SkillAction action)
        {
            if (action == null || !HasRoomFor(action) || !HasMaterials(action)) return false;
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
            if (!HasRoomFor(Current)) { var blocked = Current; Stop(); BankFull?.Invoke(blocked); return 0; }

            var action = Current;
            long completions = (long)System.Math.Floor(Elapsed / duration);
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null)
                    completions = System.Math.Min(completions, inventory.Count(ingredient.item.Id) / System.Math.Max(1, ingredient.quantity));
            if (completions <= 0) { var blocked = Current; Stop(); MaterialsMissing?.Invoke(blocked); return 0; }

            Elapsed = System.Math.Max(0, Elapsed - completions * duration);
            foreach (var ingredient in action.Ingredients)
                if (ingredient.item != null) inventory.TryRemove(ingredient.item.Id, completions * System.Math.Max(1, ingredient.quantity));

            int xpPercent = (equipment?.SkillXpBonusPercent(action.Skill.Id, database) ?? 0) +
                            (foodXpBonus?.Invoke(action.Skill.Id) ?? 0);
            skills.AddXp(action.Skill.Id, BoostedAmount(completions, action.Xp, xpPercent));
            if (action.SecondaryXpSkill != null)
            {
                int secondaryBonus = (equipment?.SkillXpBonusPercent(action.SecondaryXpSkill.Id, database) ?? 0) +
                                     (foodXpBonus?.Invoke(action.SecondaryXpSkill.Id) ?? 0);
                skills.AddXp(action.SecondaryXpSkill.Id, BoostedAmount(completions, action.SecondaryXp, secondaryBonus));
            }

            if (action.Item != null)
            {
                int yieldPercent = equipment?.YieldBonusPercent(action.Skill.Id, database) ?? 0;
                long baseOutput = completions * action.Quantity;
                long output = baseOutput + baseOutput * yieldPercent / 100;
                inventory.Add(action.Item.Id, output);
            }
            Completed?.Invoke(action, (int)completions);

            if (!HasMaterials(action)) { Stop(); MaterialsMissing?.Invoke(action); }
            return (int)completions;
        }

        private static long BoostedAmount(long completions, int xpPerCompletion, int bonusPercent) =>
            (long)System.Math.Round(completions * (double)xpPerCompletion * (100 + bonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);
    }
}
