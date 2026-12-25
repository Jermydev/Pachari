using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>How hard a blow is and how often it comes, on both sides: weapon, support, ammunition and armour.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>Enemies from level 15 up hit this much harder than their listed attack: with the recovery above, an
        /// enemy of your own level wears you down in minutes while one 15 levels below never does.</summary>
        public const float EnemyDamageScale = 2.1f;
        public float AttackProgress => Mathf.Clamp01((float)(playerAttackTimer / PlayerAttackInterval));
        /// <summary>From one blow of the player to the next.</summary>
        public float AttackSeconds => PlayerAttackInterval;

        private float PlayerAttackInterval
        {
            get
            {
                float baseTime = ActiveSkillId == "magic" ? 2.55f : ActiveSkillId == "ranged" ? 2.35f : 2.1f;
                int speed = Mathf.Clamp((equipment?.ActionSpeedBonusPercent(ActiveSkillId, database) ?? 0) +
                    (extraActionSpeedBonus?.Invoke(ActiveSkillId) ?? 0), 0, 80);
                if (UsingWand) baseTime *= MageWeapons.WandInterval;
                if (UsingGreatsword) baseTime *= ClassBalance.GreatswordInterval;
                if (UsingCrossbow) baseTime *= ItemDefinition.CrossbowIntervalMultiplier;
                if (BitingRule?.Cost == RuleCost.SlowHits) baseTime *= (float)BossRules.SlowTimes;
                return baseTime * (1f - speed / 100f) * (1f - (WornSet?.SpeedPercent ?? 0) / 100f);
            }
        }

        private bool UsingCrossbow => ActiveSkillId == "ranged" &&
            (WornNow("ranged", EquipmentSlot.Tool)?.IsCrossbow ?? false);

        /// <summary>What one enemy blow takes off the player, after armour. Not rolled for block.</summary>
        public int IncomingDamage() => IncomingDamageFrom(CurrentEnemy, ActiveSkillId);

        /// <summary>
        /// The same for any enemy and fighting style, with that style's gear and stance: what the encounter
        /// cards show before a fight starts. The fight itself uses the numbers from here too.
        /// </summary>
        public int IncomingDamageFrom(CombatEnemyDefinition enemy, string styleId)
        {
            int defence = skills.GetLevel("defence");
            float edge = enemy.Level - defence;
            // Enemies above your Defence hit harder; enemies far below it barely scratch you.
            float levelFactor = edge >= 0 ? 1f + Mathf.Min(edge, 35) * .012f : Mathf.Max(.1f, 1f + Mathf.Max(edge, -25) * .05f);
            float style = ClassBalance.Taken(styleId, enemy.Level, ValidStyle(styleId) == "melee" && BothHandsTaken("melee"));
            bool guarding = IsGuarded(styleId);
            float guard = EquippedGuardFor(styleId) * 1.5f + defence * .8f + (guarding ? 6f : 0f) + (UsesShield(styleId) ? 5f : 0f);
            float less = 1f - GearPerkFor(styleId, GearPerk.Guard) / 100f;
            return Mathf.Max(1, Mathf.RoundToInt(enemy.AttackDamage * levelFactor * style * Mathf.Lerp(1f, EnemyDamageScale, enemy.Maturity) * ArmourMultiplier(guard, enemy.Level) * OldArmourOf(enemy, styleId) * less));
        }

        /// <summary>How much harder this enemy hits because the armour worn for the style is too old for it; 1 when it is not.</summary>
        private float OldArmourOf(CombatEnemyDefinition enemy, string style) =>
            OldArmourFactor(enemy.IsBoss ? enemy.Level - BossLevelsAbove : enemy.Level, ArmourLevel(style));

        /// <summary>
        /// Enemies cut through armour that is much too old for them: from two sets behind on, more with every level. The set of
        /// the player's own level and the one before never fall behind like this.
        /// </summary>
        public static float OldArmourFactor(int enemyLevel, float armourLevel) =>
            1f + Mathf.Clamp(enemyLevel - Mathf.Max(armourLevel, FirstArmourLevel) - OldArmourLevels, 0, OldArmourMost) * OldArmourPerLevel;
        /// <summary>That many levels an enemy may be above the armour before it falls behind, and how much harder each level more hits.</summary>
        public const int OldArmourLevels = 19, OldArmourMost = 20;
        /// <summary>The first armour, and none at all, count as made for this level: nobody meets the rule before the enemies of level 26.</summary>
        private const float FirstArmourLevel = 6f;
        /// <summary>A boss is that much above the level of its dungeon. Armour that is right for the dungeon is right for its boss.</summary>
        private const int BossLevelsAbove = 10;
        public const float OldArmourPerLevel = .14f;

        /// <summary>The level the armour worn for a style is made for, all four pieces on average. An empty place counts as level 1.</summary>
        public float ArmourLevel(string style) => 1f + Worn(style, WornSum.Level, armour => armour.RequiredSkillLevel - 1) / (float)ArmourSlots.Length;

        private static float ArmourMultiplier(float guard, int attackerLevel)
        {
            float penetration = 20f + attackerLevel;
            return penetration / (penetration + Mathf.Max(0f, guard));
        }

        /// <summary>What one of the player's hits takes off the current enemy.</summary>
        public int PlayerDamage()
        {
            var type = ActiveSkillId == "magic" ? CombatDamageType.Magic : ActiveSkillId == "ranged" ? CombatDamageType.Ranged : CombatDamageType.Melee;
            int level = skills.GetLevel(ActiveSkillId);
            int defence = type == CombatDamageType.Magic ? CurrentEnemy.MagicWard : CurrentEnemy.Armour;
            float damage = BaseDamage(level, WeaponPower, SupportPower) * ArmourMultiplier(defence, level);
            var ammo = AmmoInUse;
            if (ammo != null) damage *= 1f + ammo.AmmoDamagePercent / 100f;
            if (CurrentEnemy.Weakness == type) damage *= 1.3f;
            if (CurrentEnemy.Resistance == type) damage *= .8f;
            if (Guarding) damage *= 1f - GuardRules.SofterPercent / 100f;
            if (UsingCrossbow) damage *= ItemDefinition.CrossbowDamageMultiplier;
            if (UsingWand) damage *= MageWeapons.WandDamage;
            if (UsingGreatsword) damage *= ClassBalance.GreatswordDamage;
            damage *= ClassBalance.Damage(ActiveSkillId);
            damage *= 1f + (WornSet?.DamagePercent ?? 0) / 100f;
            damage *= 1f + (GearSum(GearPerk.Damage) + (CurrentEnemy.IsBoss ? GearSum(GearPerk.BossDamage) : 0)) / 100f;
            damage *= 1f + (extraDamageBonus?.Invoke(ActiveSkillId) ?? 0) / 100f;
            if (!elsewhere) damage *= 1f + (Brews?.DamageFor(ActiveSkillId) ?? 0) / 100f;
            if (BitingRule?.Cost == RuleCost.WeakHits) damage *= (float)BossRules.HitShare;
            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }

        // A hit is a part that grows with the level, then flattens out, plus the gear's power times a weight that
        // keeps growing. So a high level on a stone weapon is weak, and the best weapon is worth far more than
        // the last ten levels. Gear of the matching tier hits about as hard as it did when level counted for more.
        public const float SupportPowerWeight = .334f;

        /// <summary>The damage of one hit before the enemy's armour, weakness and the other modifiers.</summary>
        public static float BaseDamage(int level, float weaponPower, float supportPower)
        {
            float levelPart = 5.6f + 62.6f * (1f - Mathf.Exp(-(level - 1) / 45f));
            float powerWeight = 1.09f + .031f * level - .00007f * level * level;
            return levelPart + powerWeight * (weaponPower + SupportPowerWeight * supportPower);
        }

        private int WeaponPower
        {
            get
            {
                var weapon = WornNow(ActiveSkillId, EquipmentSlot.Tool);
                return weapon != null && weapon.Fits(ActiveSkillId, EquipmentSlot.Tool) ? weapon.CombatPower : 0;
            }
        }

        // The charm, and cloth armour that strengthens spells (forged and leather armour has no power of its own).
        private int SupportPower
        {
            get
            {
                int power = 0;
                var charm = WornNow("combat", EquipmentSlot.Charm);
                if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) power += charm.CombatPower;
                power += Worn(ActiveSkillId, WornSum.Power, armour => armour.CombatPower);
                power += BookFor(ActiveSkillId)?.CombatPower ?? 0;
                return power;
            }
        }

        /// <summary>The ammo in the Ammo slot if this shot can use it: the right kind for the bow, a high enough
        /// Ranged level, and some left in the bank. Without it the bow works at its normal strength.</summary>
        public ItemDefinition AmmoInUse
        {
            get
            {
                if (ActiveSkillId != "ranged" || inventory == null || withoutArrows) return null;
                var ammo = WornNow("ranged", EquipmentSlot.Ammo);
                if (ammo == null || skills.GetLevel("ranged") < ammo.RequiredSkillLevel || inventory.Count(ammo.Id) < 1) return null;
                return ammo.AmmoFitsWeapon(WornNow("ranged", EquipmentSlot.Tool)) ? ammo : null;
            }
        }

        /// <summary>
        /// Arrows and bolts are picked up again: one is used up for this many shots. So the ammo for an hour of fighting is about a
        /// quarter of an hour of work; with one for every shot it was more than an hour, for a tenth more damage.
        /// </summary>
        public const int ShotsPerAmmo = 5;
        private int shotsWithAmmo;

        private void ConsumeAmmo()
        {
            var ammo = AmmoInUse;
            if (ammo == null || ++shotsWithAmmo < ShotsPerAmmo) return;
            shotsWithAmmo = 0;
            inventory.TryRemove(ammo.Id, 1);
        }

        private static readonly EquipmentSlot[] ArmourSlots =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };

        /// <summary>The defence of everything worn for this style. The more, the less a hit takes off.</summary>
        public int EquippedGuardFor(string style)
        {
            int guard = Worn(style, WornSum.Guard, armour => armour.CombatGuard);
            var charm = WornNow("combat", EquipmentSlot.Charm);
            if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) guard += charm.CombatGuard;
            return guard + (UsesShield(style) ? EquippedShield.CombatGuard : 0) + (SetFor(style)?.Guard ?? 0);
        }
    }
}
