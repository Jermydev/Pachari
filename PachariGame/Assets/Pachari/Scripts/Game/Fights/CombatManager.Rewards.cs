using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>What a win brings: XP, gold and loot, and the loot that waits for a free place in the bank.</summary>
    public sealed partial class CombatManager
    {
        private readonly List<CombatLootResult> pendingLoot = new();
        private int goldCarry;
        public IReadOnlyList<CombatLootResult> PendingLoot => pendingLoot;

        internal void RestoreLoot(ItemDefinition item, int quantity)
        {
            if (item != null && quantity > 0) pendingLoot.Add(new CombatLootResult(item, quantity));
        }

        private Dictionary<CombatEnemyDefinition, int> landLevels;

        /// <summary>
        /// The part of its XP that this enemy pays a fighter of that style now (FightPay.XpLeft). In a dungeon the level of the dungeon counts for all its
        /// enemies. Raids, the giant and the tower are not among these: they always pay all.
        /// </summary>
        public double XpLeft(CombatEnemyDefinition enemy, string style)
        {
            if (landLevels == null)
            {
                landLevels = new Dictionary<CombatEnemyDefinition, int>();
                if (database == null) return 1;
                foreach (var foe in database.CombatAreas.Where(a => a != null).SelectMany(a => a.Enemies))
                    if (foe != null) landLevels[foe] = foe.Level;
                foreach (var dungeon in database.Dungeons.Where(d => d != null))
                    foreach (var wave in dungeon.Waves)
                        if (wave?.Enemy != null) landLevels[wave.Enemy] = dungeon.RecommendedLevel;
            }
            return enemy != null && landLevels.TryGetValue(enemy, out int level) ? FightPay.XpLeft(StyleLevel(style), level) : 1;
        }

        /// <summary>The XP for a win against this enemy in that style, without bonuses and before the stance.</summary>
        public int XpOf(CombatEnemyDefinition enemy, string style) => Mathf.Max(1, Mathf.RoundToInt((float)(enemy.ExperienceReward * XpLeft(enemy, style))));

        private int DefenceXpPerEnemyAttack => XpOfABlow(CurrentEnemy, ActiveSkillId) * (Guarding ? 2 : 1) + (UsesShield(ActiveSkillId) ? 1 : 0);
        private int DefenceXpPerDefeat => DefenceXpFor(StanceOf(ActiveSkillId));
        private int StyleXpPerDefeat => StyleXpFor(StanceOf(ActiveSkillId));
        private int DefenceXpFor(Stance stance) => Mathf.Max(1, XpOf(CurrentEnemy, ActiveSkillId) * GuardRules.DefenceXpPercent(stance) / 100);
        private int StyleXpFor(Stance stance) => Mathf.Max(1, XpOf(CurrentEnemy, ActiveSkillId) * GuardRules.StyleXpPercent(stance) / 100);

        /// <summary>More XP by Mastery, companions, upgrades, the camp and a meal. Gear gives none in a fight.</summary>
        private int CombatXpBonusPercent => CombatXpBonusFor(ActiveSkillId);

        private int CombatXpBonusFor(string skillId, bool reward = false, bool withMeal = true) =>
            ((reward ? rewardXpBonus ?? extraXpBonus : extraXpBonus)?.Invoke(skillId) ?? 0) + (withMeal ? MealXp(skillId) : 0);

        private static long BoostXp(int amount, int bonusPercent) =>
            (long)System.Math.Round(amount * (100.0 + bonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);

        /// <summary>The gold this player gets for an enemy, alone or in a dungeon with others: with the monster book, the upgrades and goals, the gear and its luck.</summary>
        private int GoldOf(CombatEnemyDefinition enemy, string countedAs)
        {
            int gold = GoldFor(enemy);
            int bonus = (GoldBonusPercent?.Invoke(countedAs) ?? 0) + (Upgrades?.EnemyGoldFor(ActiveSkillId) ?? 0) + GearSum(GearPerk.EnemyGold);
            if (bonus > 0)
            {
                goldCarry += gold * bonus;
                gold += goldCarry / 100;
                goldCarry %= 100;
            }
            return WithGoldLuck(gold);
        }

        private void OnEnemyDefeated()
        {
            string defeatedEnemyId = CountsAs(CurrentEnemy.Id);
            if (!string.IsNullOrEmpty(defeatedEnemyId)) Records[defeatedEnemyId] = Record(defeatedEnemyId) + 1;
            EnemyDefeated?.Invoke(defeatedEnemyId);
            int bonus = CombatXpBonusFor(ActiveSkillId, true);
            long xp = (long)System.Math.Round(StyleXpPerDefeat * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            int gold = GoldOf(CurrentEnemy, defeatedEnemyId);
            if (IsGolden) gold *= GoldenEnemies.GoldTimes;
            awardGold?.Invoke(gold);
            if (away != null) away.Gold += gold;
            skills.AddXp(ActiveSkillId, xp);
            skills.AddXp("defence", BoostXp(DefenceXpPerDefeat, CombatXpBonusFor("defence", true)));
            if (activeDungeon != null) CountHaul(gold);
            string defeatedName = CurrentEnemy.DisplayName;
            var defeatedEnemy = CurrentEnemy;
            EndForm();
            WorkGoal runsOver = null;
            enemyHealth = 0;
            playerAttackTimer = enemyAttackTimer = 0;
            RecoverBetweenFights();
            barrier.Fill();
            if (activeDungeon != null)
            {
                enemiesLeftInWave--;
                if (enemiesLeftInWave > 0)
                {
                    queuedRespawnEnemy = activeDungeon.Waves[waveIndex].Enemy;
                    enemyRespawnRemaining = RespawnDelaySeconds;
                    LastMessage = $"Defeated {defeatedName} · +{gold:N0} gold · {enemiesLeftInWave} remain. Respawning soon.";
                }
                else if (++waveIndex < activeDungeon.Waves.Count)
                {
                    enemiesLeftInWave = activeDungeon.Waves[waveIndex].Count;
                    queuedRespawnEnemy = activeDungeon.Waves[waveIndex].Enemy;
                    enemyRespawnRemaining = RespawnDelaySeconds;
                    LastMessage = $"Wave {waveIndex} cleared · +{gold:N0} gold · wave {waveIndex + 1} begins shortly.";
                }
                else
                {
                    bool foundMap = RecordCleared(activeDungeon);
                    var chest = activeDungeon.Chest;
                    bool again = RunsAgain(activeDungeon, out runsOver);
                    if (again) QueueNextRun(activeDungeon);
                    else
                    {
                        EndFight();
                        waitAfterWin = RespawnDelaySeconds;
                        isCleared = true;
                    }
                    QueueLoot(chest, 1);
                    if (Haul != null) { Haul.runs++; Haul.chests++; if (foundMap) Haul.map = SummitName; }
                    LastMessage = FlushPendingLoot()
                        ? $"{defeatedName} defeated! +{gold:N0} gold · {chest.DisplayName} sent to your bank."
                        : $"Bank full · free one slot to collect {chest.DisplayName}.";
                    if (foundMap) LastMessage += " Discovered the Starfall Summit map!";
                    if (again) LastMessage += " The next run begins shortly.";
                }
            }
            else
            {
                queuedRespawnEnemy = defeatedEnemy;
                enemyRespawnRemaining = RespawnDelaySeconds;
                LastMessage = $"Defeated {defeatedName} · {xp:N0} {StyleName(ActiveSkillId)} XP · +{gold:N0} gold";
            }
            // Dungeon enemies drop what their card lists too, as in the areas. The chest comes on top.
            goldenLoot = IsGolden;
            foreach (var (item, count) in RollDrops(defeatedEnemy)) QueueLoot(item, count);
            bool isFull = !FlushPendingLoot() && IsActive;
            if (isFull) LastMessage = "Your bank is full, so the fight is over. Free a slot for what you found, then fight again.";
            if (goldenLoot) BeatGolden(defeatedEnemy, gold);
            goldenLoot = false;
            if (activeArea != null) RollGolden(defeatedEnemy);
            if (activeArea != null) LastMessage += DiscoverDungeonMap(defeatedEnemy);
            bool isGoal = activeArea != null && Goals?.Count(WorkGoals.FightId(defeatedEnemyId), 1) == true;
            if (isFull) EndFight(); // last: the map and the goal still ask where the fight was
            if (isGoal) StopAtGoal(defeatedEnemyId);
            if (runsOver != null) Goals.Finish(runsOver.id);
            Changed?.Invoke();
        }

        // The last fight ended because its dungeon was cleared.
        private bool isCleared;

        private void QueueLoot(ItemDefinition item, int count)
        {
            pendingLoot.Add(new CombatLootResult(item, count));
            LootDiscovered?.Invoke(item.Id);
        }

        private bool FlushPendingLoot()
        {
            for (int i = pendingLoot.Count - 1; i >= 0; i--)
            {
                var reward = pendingLoot[i];
                if (reward.item == null || !inventory.CanAdd(reward.item.Id)) continue;
                inventory.Add(reward.item.Id, reward.quantity);
                away?.AddLoot(reward.item, reward.quantity);
                pendingLoot.RemoveAt(i);
            }
            return pendingLoot.Count == 0;
        }
    }
}
