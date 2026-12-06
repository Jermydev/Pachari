using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Idle combat loop for selectable area enemies and multi-wave dungeons.</summary>
    public sealed class CombatManager
    {
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly EquipmentLoadout equipment;
        private readonly SkillDatabase database;
        private readonly System.Action<long> awardGold;
        private readonly List<CombatLootResult> pendingLoot = new();
        private readonly List<CombatLootResult> chestRewards = new();
        private CombatAreaDefinition activeArea;
        private DungeonDefinition activeDungeon;
        private int waveIndex;
        private int enemiesLeftInWave;
        private double playerAttackTimer;
        private double enemyAttackTimer;
        private int playerHealth;
        private int enemyHealth;

        public event System.Action Changed;
        public event System.Action<string> EnemyDefeated;
        public CombatEnemyDefinition CurrentEnemy { get; private set; }
        public string ActiveSkillId { get; private set; } = "melee";
        public bool IsActive { get; private set; }
        public bool DungeonChestReady { get; private set; }
        public bool ChestOpened { get; private set; }
        public int PlayerHealth => playerHealth;
        public int PlayerMaximumHealth => 100 + skills.GetLevel("defence") * 5;
        public int EnemyHealth => enemyHealth;
        public int EnemyMaximumHealth => CurrentEnemy != null ? CurrentEnemy.MaximumHealth : 0;
        public int DungeonWave => activeDungeon != null ? waveIndex + 1 : 0;
        public int DungeonWaveCount => activeDungeon?.Waves.Count ?? 0;
        public int EnemiesLeftInWave => enemiesLeftInWave;
        public string ActiveLocationName => activeDungeon != null ? activeDungeon.DisplayName : activeArea?.DisplayName ?? "";
        public string LastMessage { get; private set; } = "Choose an area and enemy to begin.";
        public IReadOnlyList<CombatLootResult> ChestRewards => chestRewards;
        public IReadOnlyList<CombatLootResult> PendingLoot => pendingLoot;

        public CombatManager(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment, SkillDatabase database,
            System.Action<long> awardGold = null)
        { this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database; this.awardGold = awardGold; }

        public bool CanEnter(int requiredLevel) => CombatLevel >= requiredLevel;
        public int CombatLevel => Mathf.Max(skills.GetLevel("melee"), skills.GetLevel("ranged"), skills.GetLevel("magic"), skills.GetLevel("defence"));

        /// <summary>Approximate sustained defeat rate against the current enemy, assuming the player stays active.</summary>
        public double EstimatedKillsPerHour
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return 0;
                int hitsToDefeat = Mathf.Max(1, Mathf.CeilToInt(CurrentEnemy.MaximumHealth / (float)PlayerDamage()));
                return 3600.0 / (hitsToDefeat * PlayerAttackInterval);
            }
        }

        /// <summary>Approximate current combat XP rate, including the same bonuses used by the combat loop.</summary>
        public double EstimatedXpPerHour(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            // Defence earns XP from each blow taken and from each defeat, as in Tick and OnEnemyDefeated.
            if (skillId == "defence")
                return Mathf.Max(1, CurrentEnemy.AttackDamage / 3) * 3600.0 / CurrentEnemy.AttackInterval
                    + Mathf.Max(1, CurrentEnemy.ExperienceReward / 2) * EstimatedKillsPerHour;
            if (skillId != ActiveSkillId) return 0;
            int bonus = equipment?.SkillXpBonusPercent(ActiveSkillId, database) ?? 0;
            double xpPerDefeat = System.Math.Round(CurrentEnemy.ExperienceReward * (100.0 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            return xpPerDefeat * EstimatedKillsPerHour;
        }

        public bool StartAreaCombat(CombatAreaDefinition area, CombatEnemyDefinition enemy, string skillId)
        {
            if (area == null || enemy == null || activeDungeon != null && DungeonChestReady) return false;
            if (!CanEnter(area.RequiredLevel)) { LastMessage = $"This area requires combat level {area.RequiredLevel}."; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            activeArea = area; activeDungeon = null; ActiveSkillId = ValidStyle(skillId);
            playerHealth = PlayerMaximumHealth;
            SpawnEnemy(enemy); IsActive = true; LastMessage = $"Fighting {enemy.DisplayName} in {area.DisplayName}.";
            Changed?.Invoke(); return true;
        }

        public bool StartDungeon(DungeonDefinition dungeon, string skillId)
        {
            if (dungeon == null || dungeon.Waves.Count == 0 || DungeonChestReady) return false;
            if (!CanEnter(dungeon.RecommendedLevel)) { LastMessage = $"This dungeon requires combat level {dungeon.RecommendedLevel}."; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            activeArea = null; activeDungeon = dungeon; ActiveSkillId = ValidStyle(skillId);
            playerHealth = PlayerMaximumHealth;
            waveIndex = 0; enemiesLeftInWave = dungeon.Waves[0].Count;
            SpawnEnemy(dungeon.Waves[0].Enemy); IsActive = true;
            LastMessage = $"Entered {dungeon.DisplayName} · wave 1 of {dungeon.Waves.Count}.";
            Changed?.Invoke(); return true;
        }

        public void Stop()
        {
            if (!IsActive) return;
            IsActive = false;
            LastMessage = "Combat paused.";
            Changed?.Invoke();
        }

        public void Tick(float deltaSeconds)
        {
            if (!FlushPendingLoot())
            {
                if (IsActive) { IsActive = false; LastMessage = "Bank full · free a slot to collect combat loot and resume."; Changed?.Invoke(); }
                return;
            }
            if (!IsActive || CurrentEnemy == null || deltaSeconds <= 0) return;
            playerAttackTimer += deltaSeconds;
            enemyAttackTimer += deltaSeconds;
            // Each side gets its own cap on catch-up blows after a long frame, so a burst of
            // player hits can't use up the enemy's turn.
            int playerBlows = 0, enemyBlows = 0;
            while (IsActive && CurrentEnemy != null && playerAttackTimer >= PlayerAttackInterval && playerBlows++ < 8)
            {
                playerAttackTimer -= PlayerAttackInterval;
                enemyHealth -= PlayerDamage();
                if (enemyHealth <= 0) { OnEnemyDefeated(); break; }
            }
            while (IsActive && CurrentEnemy != null && enemyAttackTimer >= CurrentEnemy.AttackInterval && enemyBlows++ < 8)
            {
                enemyAttackTimer -= CurrentEnemy.AttackInterval;
                playerHealth -= Mathf.Max(1, CurrentEnemy.AttackDamage - skills.GetLevel("defence") / 3 - EquippedGuard);
                skills.AddXp("defence", Mathf.Max(1, CurrentEnemy.AttackDamage / 3));
                if (playerHealth <= 0)
                {
                    playerHealth = 0; IsActive = false;
                    LastMessage = $"You were knocked out by {CurrentEnemy.DisplayName}. Rest, then fight again.";
                    Changed?.Invoke(); return;
                }
            }
            // Health only moves when a blow lands: the panel is redrawn then, not every frame.
            if (playerBlows + enemyBlows > 0) Changed?.Invoke();
        }

        public bool TryOpenDungeonChest()
        {
            if (!DungeonChestReady || activeDungeon == null) return false;
            if (chestRewards.Count == 0)
                foreach (var drop in activeDungeon.ChestDrops)
                    if (drop?.Item != null && Random.Range(0, 100) < drop.ChancePercent)
                        chestRewards.Add(new CombatLootResult(drop.Item, Random.Range(drop.MinimumQuantity, drop.MaximumQuantity + 1)));

            int newSlots = chestRewards.Where(r => r.item != null && inventory.Count(r.item.Id) == 0).Select(r => r.item.Id).Distinct().Count();
            if (inventory.UsedSlots + newSlots > inventory.Capacity)
            {
                LastMessage = $"The chest is ready, but you need {inventory.UsedSlots + newSlots - inventory.Capacity} more bank slot(s).";
                Changed?.Invoke(); return false;
            }
            foreach (var reward in chestRewards)
                if (reward.item != null) inventory.Add(reward.item.Id, reward.quantity);
            ChestOpened = true;
            LastMessage = "The dungeon chest is open. Rewards were added to your bank.";
            Changed?.Invoke(); return true;
        }

        public void CloseDungeonChest()
        {
            if (!ChestOpened) return;
            DungeonChestReady = false; ChestOpened = false; activeDungeon = null;
            chestRewards.Clear(); CurrentEnemy = null;
            LastMessage = "Choose another area or dungeon.";
            Changed?.Invoke();
        }

        private string ValidStyle(string id) => id == "ranged" || id == "magic" ? id : "melee";
        private float PlayerAttackInterval
        {
            get
            {
                float baseTime = ActiveSkillId == "magic" ? 2.55f : ActiveSkillId == "ranged" ? 2.35f : 2.1f;
                int speed = Mathf.Clamp(equipment?.ActionSpeedBonusPercent(ActiveSkillId, database) ?? 0, 0, 80);
                return baseTime * (1f - speed / 100f);
            }
        }

        private int PlayerDamage()
        {
            var type = ActiveSkillId == "magic" ? CombatDamageType.Magic : ActiveSkillId == "ranged" ? CombatDamageType.Ranged : CombatDamageType.Melee;
            int level = skills.GetLevel(ActiveSkillId);
            int defence = type == CombatDamageType.Magic ? CurrentEnemy.MagicWard : CurrentEnemy.Armour;
            float damage = Mathf.Max(1f, 4f + level * 2.3f + EquippedPower - defence * 0.35f);
            if (CurrentEnemy.Weakness == type) damage *= 1.65f;
            if (CurrentEnemy.Resistance == type) damage *= 0.55f;
            return Mathf.Max(1, Mathf.RoundToInt(damage));
        }

        private int EquippedPower
        {
            get
            {
                var weapon = database?.FindItem(equipment?.GetItemId(ActiveSkillId, EquipmentSlot.Tool));
                return weapon != null && weapon.Fits(ActiveSkillId, EquipmentSlot.Tool) ? weapon.CombatPower : 0;
            }
        }

        private static readonly EquipmentSlot[] ArmourSlots =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };

        private int EquippedGuard
        {
            get
            {
                int guard = 0;
                foreach (var slot in ArmourSlots)
                {
                    var armour = database?.FindItem(equipment?.GetItemId("defence", slot));
                    if (armour != null && armour.Fits("defence", slot)) guard += armour.CombatGuard;
                }
                return guard;
            }
        }

        private void SpawnEnemy(CombatEnemyDefinition enemy)
        {
            CurrentEnemy = enemy;
            enemyHealth = enemy != null ? enemy.MaximumHealth : 0;
            enemyAttackTimer = playerAttackTimer = 0;
            playerHealth = Mathf.Max(1, playerHealth == 0 ? PlayerMaximumHealth : playerHealth);
        }

        private void OnEnemyDefeated()
        {
            string defeatedEnemyId = CurrentEnemy.Id;
            EnemyDefeated?.Invoke(defeatedEnemyId);
            int bonus = equipment?.SkillXpBonusPercent(ActiveSkillId, database) ?? 0;
            long xp = (long)System.Math.Round(CurrentEnemy.ExperienceReward * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            int gold = Mathf.Max(1, CurrentEnemy.Level * 3 + CurrentEnemy.ExperienceReward / 5);
            if (CurrentEnemy.IsBoss) gold *= 2;
            awardGold?.Invoke(gold);
            skills.AddXp(ActiveSkillId, xp);
            skills.AddXp("defence", Mathf.Max(1, CurrentEnemy.ExperienceReward / 2));
            string defeatedName = CurrentEnemy.DisplayName;
            if (activeDungeon != null)
            {
                // A short breather between dungeon opponents keeps the first camp clearable before iron gear.
                playerHealth = Mathf.Min(PlayerMaximumHealth, playerHealth + 18);
                enemiesLeftInWave--;
                if (enemiesLeftInWave > 0)
                {
                    SpawnEnemy(activeDungeon.Waves[waveIndex].Enemy);
                    LastMessage = $"Defeated {defeatedName} · +{gold} gold · {enemiesLeftInWave} remain in this wave.";
                }
                else if (++waveIndex < activeDungeon.Waves.Count)
                {
                    enemiesLeftInWave = activeDungeon.Waves[waveIndex].Count;
                    SpawnEnemy(activeDungeon.Waves[waveIndex].Enemy);
                    LastMessage = $"Wave {waveIndex} cleared · +{gold} gold · wave {waveIndex + 1} begins.";
                }
                else
                {
                    IsActive = false; CurrentEnemy = null; DungeonChestReady = true; ChestOpened = false;
                    chestRewards.Clear(); LastMessage = $"{activeDungeon.DisplayName} cleared! +{gold} gold · your chest is ready.";
                }
            }
            else
            {
                RollEnemyDrops(CurrentEnemy);
                if (IsActive)
                {
                    SpawnEnemy(CurrentEnemy);
                    LastMessage = $"Defeated {defeatedName} · {xp:N0} {ActiveSkillId} XP · +{gold} gold · fighting again.";
                }
            }
            Changed?.Invoke();
        }

        private void RollEnemyDrops(CombatEnemyDefinition enemy)
        {
            foreach (var drop in enemy.Drops)
                if (drop?.Item != null && Random.Range(0, 100) < drop.ChancePercent)
                    pendingLoot.Add(new CombatLootResult(drop.Item, Random.Range(drop.MinimumQuantity, drop.MaximumQuantity + 1)));
            if (!FlushPendingLoot() && IsActive)
            {
                IsActive = false;
                LastMessage = "Bank full · combat loot is waiting. Free a slot, then resume.";
            }
        }

        private bool FlushPendingLoot()
        {
            for (int i = pendingLoot.Count - 1; i >= 0; i--)
            {
                var reward = pendingLoot[i];
                if (reward.item == null || !inventory.CanAdd(reward.item.Id)) continue;
                inventory.Add(reward.item.Id, reward.quantity);
                pendingLoot.RemoveAt(i);
            }
            return pendingLoot.Count == 0;
        }
    }
}
