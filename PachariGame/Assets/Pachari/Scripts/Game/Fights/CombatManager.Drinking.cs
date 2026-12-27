using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Health potions while fighting, and the health that comes back between two fights.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>Share of maximum health the player gets back while the next enemy is on its way.</summary>
        public const int RecoveryPercent = 6;
        /// <summary>Seconds before another potion can be drunk: one potion per drink, so it has to suit the enemy.</summary>
        public const float PotionCooldownSeconds = 3f;
        private double potionCooldown;
        public const int PotionMilestoneBonus = 4;
        private static readonly int[] PotionMilestones = { 10, 25, 50, 75, 99 };
        public int NextPotionMilestone => System.Array.Find(PotionMilestones, level => level > skills.GetLevel("defence"));
        public int AutoPotionPercent
        {
            get
            {
                int defence = skills.GetLevel("defence");
                int bonus = 0;
                foreach (int level in PotionMilestones)
                    if (defence >= level) bonus += PotionMilestoneBonus;
                var charm = WornNow("combat", EquipmentSlot.Charm);
                return 14 + bonus + (charm?.AutoPotionThresholdBonus ?? 0) + (Upgrades?.PotionLimit ?? 0);
            }
        }
        public int AutoPotionHealth => PlayerMaximumHealth * AutoPotionPercent / 100;
        // A wait that ended before this moment of the step: the potion comes first, also before the hit that beats the enemy. Only steps longer than a frame notice it.
        private void DrinkBefore(double secondsAgo)
        {
            if (potionCooldown + secondsAgo < 0) AutoDrinkPotions(-potionCooldown);
        }

        /// <param name="secondsAgo">How long before the end of this step it is. Away from the game a step is two seconds, and the
        /// wait between two potions has to be as long there as it is live.</param>
        private void AutoDrinkPotions(double secondsAgo)
        {
            if (potionCooldown + secondsAgo > 0 || playerHealth <= 0 || playerHealth > DrinkAt) return;
            if (DrinkOne()) potionCooldown -= System.Math.Max(0, secondsAgo);
        }

        /// <summary>One potion per drink, then a short wait: a weak potion can't keep up with a hard hitter.</summary>
        private bool DrinkOne()
        {
            if (playerHealth <= 0 || playerHealth >= PlayerMaximumHealth || NextPotion is not { } potion) return false;
            int spare = PotionSavePercent(ActiveSkillId);
            int uses = (int)System.Math.Min(PotionsADrink, inventory.Count(potion.Id));
            if (spare > 0 && !unlucky && Random.Range(0, 100) < spare) uses = 0;
            else if (!inventory.TryRemove(potion.Id, uses)) return false;
            else away?.AddPotions(potion, uses);
            int heal = Mathf.Min(PlayerMaximumHealth - playerHealth, PotionHealing(potion));
            playerHealth += heal;
            Healed?.Invoke(heal);
            potionCooldown = PotionCooldownSeconds;
            LastMessage = $"You drank {ItemCatalog.WithArticle(potion.DisplayName)}: +{heal} health." + (uses > 1 ? " A second one boiled away." : "");
            return true;
        }

        /// <summary>The player asks for a potion now. Same potion, same wait as the automatic one. Says what happened.</summary>
        public string DrinkNow()
        {
            if (NextPotion is not { } potion) return "You have no potion ready. Put one in the potion slot on the Combat page.";
            bool resting = !IsActive && !IsDead;
            if (resting) TakeHealthFromRest();
            try { return Drink(potion); }
            finally { if (resting) Rest(); }
        }

        private string Drink(ItemDefinition potion)
        {
            if (playerHealth <= 0) return "You can't drink right now.";
            if (playerHealth >= PlayerMaximumHealth) return "Your health is full.";
            if (potionCooldown > 0) return "Wait a moment before the next potion.";
            int before = playerHealth;
            DrinkOne();
            LastMessage = $"You drank {potion.DisplayName} and got {playerHealth - before} health.";
            Changed?.Invoke();
            return LastMessage;
        }

        private int RecoveryAfterWin => Mathf.Max(1, PlayerMaximumHealth * (RecoveryPercent + GearSum(GearPerk.HealAfterWin)) / 100);

        /// <summary>The player gets some health back while the next enemy is on its way.</summary>
        private void RecoverBetweenFights()
        {
            if (playerHealth <= 0) return;
            playerHealth = Mathf.Min(PlayerMaximumHealth, playerHealth + RecoveryAfterWin);
        }
    }
}
