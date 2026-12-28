using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Pachari.Game
{
    /// <summary>
    /// What a dungeon asks and gives, in one place for both ways in: alone (the normal fight) and together with campmates
    /// (Raids.Dungeons.cs). So both always have the same requirements, drops and chest.
    /// </summary>
    public sealed partial class CombatManager
    {
        /// <summary>Why the player can't enter this dungeon with that style; empty when they can.</summary>
        internal string WhyNotDungeon(DungeonDefinition dungeon, string styleId)
        {
            string style = ValidStyle(styleId);
            if (!CanEnter(dungeon.RecommendedLevel, style)) return $"This dungeon needs {StyleName(style)} level {dungeon.RecommendedLevel}.";
            if (Gate(dungeon.Id) is { Length: > 0 } gate) return gate;
            if (!PendingLootFits()) return "Free a bank slot to collect your pending combat loot first.";
            return HasRequiredWeapon(style) ? "" : WeaponPlaces.Needed(database, style);
        }

        // Only looks: asking why not must not move anything.
        private bool PendingLootFits()
        {
            if (pendingLoot.Count == 0) return true;
            var kinds = new HashSet<string>();
            foreach (var loot in pendingLoot) if (inventory.NeedsNewSlot(loot.item.Id)) kinds.Add(loot.item.Id);
            return inventory.HasSlotsFor(kinds.Count);
        }

        /// <summary>The gold for defeating this enemy.</summary>
        internal static int GoldFor(CombatEnemyDefinition enemy) =>
            Mathf.Max(1, (int)Math.Round((enemy.Level * 3 + enemy.BaseReward / 5) * FightPay.GoldShare(enemy.Level) * (enemy.IsBoss ? BossGoldTimes : 1)));
        private const double BossGoldTimes = 1.5;

        private List<(ItemDefinition item, int count)> RollDrops(CombatEnemyDefinition enemy)
        {
            var found = new List<(ItemDefinition, int)>();
            foreach (var drop in enemy.Drops)
                if (drop?.Item != null && Random.Range(0f, 100f) < DropChance(goldenLoot ? GoldenEnemies.DropChance(drop.ChancePercent) : drop.ChancePercent))
                {
                    int extra = Random.Range(0, 100) < (LootBonusPercent?.Invoke() ?? 0) + UpgradeSum(ActiveSkillId, UpgradeKind.EnemyLoot) ? 1 : 0;
                    found.Add((drop.Item, Random.Range(drop.MinimumQuantity, drop.MaximumQuantity + 1) + extra));
                }
            return found;
        }

        /// <summary>Counts a cleared dungeon. True when the Starfall Summit map was in it.</summary>
        private const string SummitName = "Starfall Summit";

        private bool RecordCleared(DungeonDefinition dungeon)
        {
            if (!string.IsNullOrEmpty(dungeon.Id)) Records[dungeon.Id] = Record(dungeon.Id) + 1;
            bool foundMap = dungeon.Id == "void_citadel" && Record("summit_map") == 0 &&
                (Record("void_citadel") >= 4 || Random.value < .25f);
            if (foundMap) Records["summit_map"] = 1;
            DungeonCleared?.Invoke(dungeon.Id);
            if (foundMap) TellMap("starfall_summit", SummitName);
            return foundMap;
        }

        /// <summary>
        /// What a dungeon done together gives this player: for every enemy of the waves that were beaten the same gold, XP
        /// and drops as alone, with all of their own bonuses, and the chest for the last one. With less than a whole share there is only that part of the
        /// gold and XP. The XP is shared by how the player stood while they did their damage, and a meal counts for the hits it was there for. The caller pays what is in the result.
        /// </summary>
        internal void RollDungeon(RaidResult result, DungeonDefinition dungeon, int waves, double share, Func<string, double> damageWith, Func<string, Stance, double> partStanding,
            Func<string, double> mealXp = null)
        {
            double all = RaidFighter.Styles.Sum(damageWith);
            if (all <= 0 || share <= 0) return;
            string mainStyle = RaidFighter.Styles.OrderByDescending(damageWith).First();
            double gold = 0;
            var xp = new Dictionary<string, double>();
            void Train(string skillId, double amount) => xp[skillId] = (xp.TryGetValue(skillId, out double had) ? had : 0) + amount;
            foreach (var wave in dungeon.Waves.Take(waves))
                for (int i = 0; i < wave.Count; i++)
                {
                    var enemy = wave.Enemy;
                    foreach (string style in RaidFighter.Styles)
                        foreach (var stance in GuardRules.Ways)
                        {
                            double part = damageWith(style) / all * partStanding(style, stance);
                            if (part <= 0) continue;
                            Train(style, As(enemy, style, () => StyleXpFor(stance) * (100 + CombatXpBonusFor(style, true, false) + (mealXp?.Invoke(style) ?? 0)) / 100.0) * part);
                            Train("defence", As(enemy, mainStyle, () => (double)BoostXp(DefenceXpFor(stance), CombatXpBonusFor("defence", true))) * part);
                        }
                    string counted = CountsAs(enemy.Id);
                    if (share < 1)
                    {
                        gold += As(enemy, mainStyle, () => GoldOf(enemy, counted));
                        continue;
                    }
                    As(enemy, mainStyle, () =>
                    {
                        // Quests, bounties and the records count it like any other enemy.
                        Records[counted] = Record(counted) + 1;
                        EnemyEncountered?.Invoke(counted);
                        EnemyDefeated?.Invoke(counted);
                        gold += GoldOf(enemy, counted); // after the record, as alone: this one can finish a page of the monster book
                        foreach (var (item, count) in RollDrops(enemy)) Found(item, count);
                        return 0;
                    });
                }
            result.Gold += (long)Math.Round(gold * share);
            foreach (string skillId in RaidFighter.Styles.Append("defence"))
                if (xp.TryGetValue(skillId, out double amount) && (long)Math.Round(amount * share) is var whole and > 0) result.Xp.Add((skillId, whole));
            if (!result.Won || share < 1) return;
            result.FoundMap = RecordCleared(dungeon);
            if (dungeon.Chest != null) As(CurrentEnemy, mainStyle, () => { Found(dungeon.Chest, 1); return 0; });

            void Found(ItemDefinition item, int count)
            {
                RaidRewards.AddLoot(result, item, count);
                LootDiscovered?.Invoke(item.Id);
            }
        }
    }
}
