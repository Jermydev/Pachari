using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// What the special rings, charms and cloaks do in a fight. They are small helps: the enemies are balanced without them
    /// (RaidBalanceTests, CombatRebalanceTests), and the effects count the same alone, with friends and in the tower.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>Loot that drops this seldom, in percent, counts as rare for the gear that finds more of it.</summary>
        public const int RareLootPercent = 10;
        /// <summary>Below this part of the full health, some gear protects the player more.</summary>
        public const float LowHealth = 1f / 3;

        private bool lastStandUsed;

        // An enemy of the player's level to judge armour by. Its numbers are so big that no point of defence is lost by rounding.
        private CombatEnemyDefinition judge;
        private CombatEnemyDefinition JudgeFor(int level) => judge?.Level == level ? judge
            : judge = new CombatEnemyDefinition("armour_judge", "", level, 1000000, 20000, 10, 10, CombatDamageType.Neutral, 3, 0, null, null, false);

        /// <summary>
        /// How good these four pieces (helmet, chest, legs, boots) are together, with the bonus of a set: the XP a fighter makes, by the
        /// damage they do, times the root of how little gets through to them. Only for comparing.
        /// </summary>
        internal double OutfitWorth(string styleId, IReadOnlyList<ItemDefinition> armour)
        {
            string style = ValidStyle(styleId);
            var worn = new EquipmentLoadout();
            foreach (var entry in equipment.All)
                if (entry.skillId == style && !ItemDefinition.IsBodyArmour(entry.slot) || entry.skillId is "combat" or "defence")
                    worn.Restore(entry.skillId, entry.slot, entry.itemId, database, XpTable.MaxLevel);
            for (int i = 0; i < ArmourSlots.Length; i++)
                if (armour[i] != null) worn.Restore(style, ArmourSlots[i], armour[i].Id, database, XpTable.MaxLevel);
            var enemy = JudgeFor(StyleLevel(style));
            var fighter = new CombatManager(skills, inventory, worn, database) { ActiveSkillId = style, CurrentEnemy = enemy };
            double xp = fighter.PlayerDamage() / fighter.PlayerAttackInterval * fighter.LuckyHitsOnAverage(style) * (100 + fighter.CombatXpBonusPercent);
            double hurt = fighter.IncomingDamage() * (1 - (fighter.BlockChancePercent + fighter.EvasionPercent) / 100.0) / (1 + fighter.MaximumBarrier / (double)fighter.PlayerMaximumHealth);
            return xp / Math.Sqrt(hurt) / (1 + fighter.CrushingChance(enemy, style));
        }

        /// <summary>The whole set that is worn, when it is worth more than this one piece would be: a set gives its bonus only with all four. Else null.</summary>
        public SmithingArmourSet BetterSetThan(string styleId, ItemDefinition item)
        {
            string style = ValidStyle(styleId);
            int place = item == null ? -1 : Array.IndexOf(ArmourSlots, item.EquipmentSlot);
            if (place < 0 || !item.Fits(style, item.EquipmentSlot) || SetFor(style) is not { } set || equipment.GetItemId(style, item.EquipmentSlot) == item.Id) return null;
            var worn = Array.ConvertAll(ArmourSlots, slot => database.FindItem(equipment.GetItemId(style, slot)));
            var with = (ItemDefinition[])worn.Clone();
            with[place] = item;
            return OutfitWorth(style, with) > OutfitWorth(style, worn) ? null : set;
        }

        /// <summary>The sum of one special effect of the gear worn in a style, with the shared charm.</summary>
        public int GearPerkFor(string style, GearPerk perk) => equipment == null ? 0
            : equipment.Perk(ValidStyle(style), perk, database) + equipment.Perk(GearFinds.Fighters, perk, database);

        private int GearSum(GearPerk perk) => GearPerkFor(ActiveSkillId, perk);

        /// <summary>How much faster the attacks come with the gear worn in a style, with the shared charm, in percent.</summary>
        internal int GearSpeed(string style) => equipment == null ? 0
            : equipment.ActionSpeedBonusPercent(ValidStyle(style), database) + equipment.ActionSpeedBonusPercent(GearFinds.Fighters, database);

        /// <summary>How many times one hit lands with luck: 2 for a critical hit, and the same again when it strikes twice.</summary>
        internal int LuckyHits(string style, Func<int, int> roll)
        {
            int critical = GearPerkFor(style, GearPerk.Critical), twice = GearPerkFor(style, GearPerk.StrikeTwice);
            int one = critical > 0 && roll(100) < critical ? 2 : 1;
            return twice > 0 && roll(100) < twice ? one * 2 : one;
        }

        /// <summary>The same on average over many hits.</summary>
        internal float LuckyHitsOnAverage(string style) =>
            (1 + GearPerkFor(style, GearPerk.Critical) / 100f) * (1 + GearPerkFor(style, GearPerk.StrikeTwice) / 100f);

        /// <summary>The part of a blow that some gear takes away when the player is nearly beaten.</summary>
        internal int AtLowHealth(int blow, string style, int health)
        {
            int less = health < PlayerMaximumHealth * LowHealth ? GearPerkFor(style, GearPerk.LastGuard) : 0;
            return less <= 0 ? blow : Math.Max(1, Mathf.RoundToInt(blow * (100 - less) / 100f));
        }

        /// <summary>Whether a deadly blow leaves the player standing with 1 health. Only once for each enemy.</summary>
        private bool LastStand()
        {
            if (lastStandUsed || GearSum(GearPerk.LastStand) <= 0) return false;
            lastStandUsed = true;
            return true;
        }

        /// <summary>The chance that a potion is not used up: the upgrade and the gear.</summary>
        internal int PotionSavePercent(string style) =>
            Math.Min(GearPerks.MostChance, UpgradeSum("defence", UpgradeKind.PotionSave) + GearPerkFor(style, GearPerk.PotionSave));

        /// <summary>Gold from an enemy, with the luck of a ring that sometimes doubles or triples it.</summary>
        private int WithGoldLuck(int gold)
        {
            if (GearSum(GearPerk.TripleGold) is > 0 and var triple && UnityEngine.Random.Range(0, 100) < triple) return gold * 3;
            return GearSum(GearPerk.DoubleGold) is > 0 and var twice && UnityEngine.Random.Range(0, 100) < twice ? gold * 2 : gold;
        }

        /// <summary>The chance of a drop, in percent, with gear that finds more of the rare ones.</summary>
        private float DropChance(float percent) =>
            percent <= RareLootPercent ? percent * (100 + GearSum(GearPerk.RareLoot)) / 100f : percent;
    }
}
