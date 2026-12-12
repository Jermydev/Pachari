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
        public const float EnemyRespawnDelaySeconds = 2.75f;
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private readonly EquipmentLoadout equipment;
        private readonly SkillDatabase database;
        private readonly System.Action<long> awardGold;
        private readonly ActionRunner runner;
        private readonly System.Func<string, int> extraXpBonus;
        private readonly System.Func<string, int> rewardXpBonus;
        private readonly System.Func<string, int> extraActionSpeedBonus;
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
        private float enemyRespawnRemaining;
        private CombatEnemyDefinition queuedRespawnEnemy;

        public event System.Action Changed;
        public event System.Action<string> EnemyDefeated;
        public event System.Action<long, string> Died;
        public CombatEnemyDefinition CurrentEnemy { get; private set; }
        public string ActiveSkillId { get; private set; } = "melee";
        public bool IsActive { get; private set; }
        public bool DungeonChestReady { get; private set; }
        public bool ChestOpened { get; private set; }
        public bool IsDead { get; private set; }
        public long LastDeathXpLoss { get; private set; }
        public string LastDeathSkillId { get; private set; }
        public int PlayerHealth => playerHealth;
        public int PlayerMaximumHealth => 100 + Mathf.Max(0, skills.GetLevel("defence") - 1) * 5;
        public int BlockChancePercent => Mathf.Clamp(5 + skills.GetLevel("defence") / 2 + EquippedGuard * 2, 5, 60);
        public int EnemyHealth => enemyHealth;
        public int EnemyMaximumHealth => CurrentEnemy != null ? CurrentEnemy.MaximumHealth : 0;
        public bool IsEnemyDefeated => CurrentEnemy != null && enemyHealth <= 0;
        public bool IsEnemyRespawning => IsEnemyDefeated && queuedRespawnEnemy != null && enemyRespawnRemaining > 0;
        public float EnemyRespawnSecondsRemaining => Mathf.Max(0, enemyRespawnRemaining);
        public int DungeonWave => activeDungeon != null ? waveIndex + 1 : 0;
        public int DungeonWaveCount => activeDungeon?.Waves.Count ?? 0;
        public int EnemiesLeftInWave => enemiesLeftInWave;
        public DungeonDefinition ActiveDungeon => activeDungeon;
        public string ActiveLocationName => activeDungeon != null ? activeDungeon.DisplayName : activeArea?.DisplayName ?? "";
        public string LastMessage { get; private set; } = "Choose an area and enemy to begin.";
        public IReadOnlyList<CombatLootResult> ChestRewards => chestRewards;
        public IReadOnlyList<CombatLootResult> PendingLoot => pendingLoot;

        public CombatManager(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment, SkillDatabase database,
            System.Action<long> awardGold = null, ActionRunner runner = null, System.Func<string, int> extraXpBonus = null,
            System.Func<string, int> extraActionSpeedBonus = null, System.Func<string, int> rewardXpBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.awardGold = awardGold; this.runner = runner; this.extraXpBonus = extraXpBonus;
            this.extraActionSpeedBonus = extraActionSpeedBonus;
            this.rewardXpBonus = rewardXpBonus;
            playerHealth = PlayerMaximumHealth;
        }

        public string GetEquippedItemId(string skillId, EquipmentSlot slot) => equipment?.GetItemId(skillId, slot);
        public long GetItemCount(string itemId) => inventory?.Count(itemId) ?? 0;
        public int GetSkillLevel(string skillId) => skills?.GetLevel(skillId) ?? 1;

        public bool TryEquipItem(string skillId, EquipmentSlot slot, ItemDefinition item)
        {
            bool isArmour = slot == EquipmentSlot.Helmet || slot == EquipmentSlot.Chest || slot == EquipmentSlot.Legs || slot == EquipmentSlot.Boots;
            string owner = isArmour ? "defence" : slot == EquipmentSlot.Charm || slot == EquipmentSlot.Potion ? "combat" : skillId;
            bool validItem = item != null && (slot == EquipmentSlot.Potion ? item.HealingAmount > 0 : item.Fits(owner, slot));
            if (!validItem || equipment == null || inventory == null || skills == null) return false;
            int level = owner == "combat" ? CombatLevel : skills.GetLevel(owner);
            bool equippedItem = equipment.TryEquip(owner, slot, item, inventory, level);
            LastMessage = equippedItem
                ? $"{item.DisplayName} equipped."
                : $"Reach level {item.RequiredSkillLevel} and keep the item in your bank to equip it.";
            Changed?.Invoke();
            return equippedItem;
        }

        public bool TryUnequipItem(string skillId, EquipmentSlot slot)
        {
            bool isArmour = slot == EquipmentSlot.Helmet || slot == EquipmentSlot.Chest || slot == EquipmentSlot.Legs || slot == EquipmentSlot.Boots;
            string owner = isArmour ? "defence" : slot == EquipmentSlot.Charm || slot == EquipmentSlot.Potion ? "combat" : skillId;
            if (equipment == null || !equipment.Unequip(owner, slot, inventory)) return false;
            LastMessage = slot == EquipmentSlot.Potion ? "Potion unequipped. Auto-healing requires an equipped potion." : $"{slot} unequipped.";
            Changed?.Invoke();
            return true;
        }

        public bool CanEnter(int requiredLevel) => CombatLevel >= requiredLevel;
        public int CombatLevel => Mathf.Max(skills.GetLevel("melee"), skills.GetLevel("ranged"), skills.GetLevel("magic"), skills.GetLevel("defence"));

        /// <summary>Approximate sustained defeat rate against the current enemy, assuming the player stays active.</summary>
        public double EstimatedKillsPerHour
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return 0;
                int hitsToDefeat = Mathf.Max(1, Mathf.CeilToInt(CurrentEnemy.MaximumHealth / (float)PlayerDamage()));
                return 3600.0 / (hitsToDefeat * PlayerAttackInterval + EnemyRespawnDelaySeconds);
            }
        }

        /// <summary>Approximate current combat XP rate, including the same bonuses used by the combat loop.</summary>
        public double EstimatedXpPerHour(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            // Defence earns XP from each blow taken and from each defeat, as in Tick and OnEnemyDefeated.
            if (skillId == "defence")
            {
                int defenceBonus = CombatXpBonusFor("defence");
                double perBlow = BoostXp(Mathf.Max(1, CurrentEnemy.AttackDamage / 3), defenceBonus);
                double perDefeat = BoostXp(Mathf.Max(1, CurrentEnemy.ExperienceReward / 2), defenceBonus);
                return perBlow * 3600.0 / CurrentEnemy.AttackInterval + perDefeat * EstimatedKillsPerHour;
            }
            if (skillId != ActiveSkillId) return 0;
            int bonus = CombatXpBonusPercent;
            double xpPerDefeat = System.Math.Round(CurrentEnemy.ExperienceReward * (100.0 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            return xpPerDefeat * EstimatedKillsPerHour;
        }

        public bool StartAreaCombat(CombatAreaDefinition area, CombatEnemyDefinition enemy, string skillId)
        {
            if (area == null || enemy == null || activeDungeon != null && DungeonChestReady) return false;
            if (!area.Enemies.Contains(enemy)) { LastMessage = "That enemy is not part of this area."; Changed?.Invoke(); return false; }
            if (!CanEnter(area.RequiredLevel)) { LastMessage = $"This area requires combat level {area.RequiredLevel}."; Changed?.Invoke(); return false; }
            if (!CanEnter(enemy.Level)) { LastMessage = $"This enemy requires combat level {enemy.Level}."; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            string style = ValidStyle(skillId);
            if (!HasRequiredWeapon(style)) { LastMessage = $"Equip a {style} weapon in its tool slot before fighting this way."; Changed?.Invoke(); return false; }
            runner?.Stop();
            activeArea = area; activeDungeon = null; ActiveSkillId = ValidStyle(skillId);
            IsDead = false; LastDeathXpLoss = 0; LastDeathSkillId = null; playerHealth = PlayerMaximumHealth;
            queuedRespawnEnemy = null; enemyRespawnRemaining = 0;
            SpawnEnemy(enemy); IsActive = true; LastMessage = $"Fighting {enemy.DisplayName} in {area.DisplayName}.";
            Changed?.Invoke(); return true;
        }

        public bool StartDungeon(DungeonDefinition dungeon, string skillId)
        {
            if (dungeon == null || dungeon.Waves.Count == 0 || DungeonChestReady) return false;
            if (!CanEnter(dungeon.RecommendedLevel)) { LastMessage = $"This dungeon requires combat level {dungeon.RecommendedLevel}."; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            string style = ValidStyle(skillId);
            if (!HasRequiredWeapon(style)) { LastMessage = $"Equip a {style} weapon in its tool slot before entering this way."; Changed?.Invoke(); return false; }
            runner?.Stop();
            activeArea = null; activeDungeon = dungeon; ActiveSkillId = ValidStyle(skillId);
            IsDead = false; LastDeathXpLoss = 0; LastDeathSkillId = null; playerHealth = PlayerMaximumHealth;
            queuedRespawnEnemy = null; enemyRespawnRemaining = 0;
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

        public void Resume()
        {
            if (CurrentEnemy == null || IsDead || playerHealth <= 0 || IsActive || (enemyHealth <= 0 && queuedRespawnEnemy == null)) return;
            runner?.Stop();
            IsActive = true;
            LastMessage = enemyHealth <= 0 ? $"Waiting for {CurrentEnemy.DisplayName} to return." : $"Fighting {CurrentEnemy.DisplayName}.";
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
            if (enemyHealth <= 0)
            {
                if (queuedRespawnEnemy == null) return;
                enemyRespawnRemaining = Mathf.Max(0, enemyRespawnRemaining - deltaSeconds);
                if (enemyRespawnRemaining <= 0)
                {
                    var returningEnemy = queuedRespawnEnemy;
                    queuedRespawnEnemy = null;
                    SpawnEnemy(returningEnemy);
                    LastMessage = $"{returningEnemy.DisplayName} returned. Fight on.";
                    Changed?.Invoke();
                }
                return;
            }
            playerAttackTimer += deltaSeconds;
            enemyAttackTimer += deltaSeconds;
            // Each side gets its own cap on catch-up blows after a long frame, so a burst of
            // player hits can't use up the enemy's turn.
            int playerBlows = 0, enemyBlows = 0;
            while (IsActive && CurrentEnemy != null && enemyHealth > 0 && playerAttackTimer >= PlayerAttackInterval && playerBlows++ < 8)
            {
                playerAttackTimer -= PlayerAttackInterval;
                enemyHealth -= PlayerDamage();
                if (enemyHealth <= 0) { OnEnemyDefeated(); break; }
            }
            while (IsActive && CurrentEnemy != null && enemyHealth > 0 && enemyAttackTimer >= CurrentEnemy.AttackInterval && enemyBlows++ < 8)
            {
                enemyAttackTimer -= CurrentEnemy.AttackInterval;
                if (Random.Range(0, 100) < BlockChancePercent)
                {
                    skills.AddXp("defence", BoostXp(Mathf.Max(1, CurrentEnemy.AttackDamage / 3), CombatXpBonusFor("defence", true)));
                    LastMessage = $"Blocked {CurrentEnemy.DisplayName}'s attack.";
                    continue;
                }
                playerHealth -= Mathf.Max(1, CurrentEnemy.AttackDamage - skills.GetLevel("defence") / 3 - EquippedGuard);
                skills.AddXp("defence", BoostXp(Mathf.Max(1, CurrentEnemy.AttackDamage / 3), CombatXpBonusFor("defence", true)));
                if (playerHealth <= 0)
                {
                    Die(CurrentEnemy.DisplayName);
                    return;
                }
                AutoDrinkPotions();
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

        private bool HasRequiredWeapon(string style)
        {
            if (style == "melee") return true; // unarmed melee is the entry-level fallback
            var weapon = database?.FindItem(equipment?.GetItemId(style, EquipmentSlot.Tool));
            return weapon != null && weapon.Fits(style, EquipmentSlot.Tool) && weapon.CombatPower > 0;
        }

        private void AutoDrinkPotions()
        {
            int threshold = Mathf.CeilToInt(PlayerMaximumHealth * .1f);
            if (playerHealth <= 0 || playerHealth > threshold || database == null || inventory == null) return;
            string potionId = equipment?.GetItemId("combat", EquipmentSlot.Potion);
            var potion = database.FindItem(potionId);
            if (potion == null || potion.HealingAmount <= 0) return;
            int missing = PlayerMaximumHealth - playerHealth;
            long needed = (missing + potion.HealingAmount - 1L) / potion.HealingAmount;
            long used = System.Math.Min(needed, inventory.Count(potion.Id));
            if (used <= 0 || !inventory.TryRemove(potion.Id, used)) return;
            int heal = (int)System.Math.Min(missing, used * potion.HealingAmount);
            playerHealth = Mathf.Min(PlayerMaximumHealth, playerHealth + heal);
            LastMessage = $"Auto-used {used} {potion.DisplayName}{(used == 1 ? "" : "s")} · restored {heal} HP.";
        }

        private void Die(string enemyName)
        {
            playerHealth = 0;
            IsActive = false;
            IsDead = true;
            LastDeathSkillId = ActiveSkillId;
            long currentXp = skills.GetXp(ActiveSkillId);
            LastDeathXpLoss = System.Math.Min(currentXp, System.Math.Max(5L, (long)System.Math.Ceiling(currentXp * .02)));
            if (LastDeathXpLoss > 0) skills.SetXp(ActiveSkillId, currentXp - LastDeathXpLoss);
            LastMessage = $"You were defeated by {enemyName}.";
            Died?.Invoke(LastDeathXpLoss, LastDeathSkillId);
            Changed?.Invoke();
        }
        private float PlayerAttackInterval
        {
            get
            {
                float baseTime = ActiveSkillId == "magic" ? 2.55f : ActiveSkillId == "ranged" ? 2.35f : 2.1f;
                int speed = Mathf.Clamp((equipment?.ActionSpeedBonusPercent(ActiveSkillId, database) ?? 0) +
                    (extraActionSpeedBonus?.Invoke(ActiveSkillId) ?? 0), 0, 80);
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

        /// <summary>XP bonus of the active style's gear (rings included) plus the equipped necklace or charm.</summary>
        private int CombatXpBonusPercent => CombatXpBonusFor(ActiveSkillId);

        private int CombatXpBonusFor(string skillId, bool reward = false)
        {
            int bonus = equipment?.SkillXpBonusPercent(skillId, database) ?? 0;
            if (skillId == ActiveSkillId)
            {
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
                if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) bonus += charm.SkillXpBonusPercent;
            }
            var bonusProvider = reward ? rewardXpBonus ?? extraXpBonus : extraXpBonus;
            return bonus + (bonusProvider?.Invoke(skillId) ?? 0);
        }

        private static long BoostXp(int amount, int bonusPercent) =>
            (long)System.Math.Round(amount * (100.0 + bonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);

        private int EquippedPower
        {
            get
            {
                var weapon = database?.FindItem(equipment?.GetItemId(ActiveSkillId, EquipmentSlot.Tool));
                int power = weapon != null && weapon.Fits(ActiveSkillId, EquipmentSlot.Tool) ? weapon.CombatPower : 0;
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
                if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) power += charm.CombatPower;
                return power;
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
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
                if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) guard += charm.CombatGuard;
                return guard;
            }
        }

        private void SpawnEnemy(CombatEnemyDefinition enemy)
        {
            CurrentEnemy = enemy;
            enemyHealth = enemy != null ? enemy.MaximumHealth : 0;
            enemyRespawnRemaining = 0;
            enemyAttackTimer = playerAttackTimer = 0;
            playerHealth = Mathf.Max(1, playerHealth == 0 ? PlayerMaximumHealth : playerHealth);
        }

        private void OnEnemyDefeated()
        {
            string defeatedEnemyId = CurrentEnemy.Id;
            EnemyDefeated?.Invoke(defeatedEnemyId);
            int bonus = CombatXpBonusFor(ActiveSkillId, true);
            long xp = (long)System.Math.Round(CurrentEnemy.ExperienceReward * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            int gold = Mathf.Max(1, CurrentEnemy.Level * 3 + CurrentEnemy.ExperienceReward / 5);
            if (CurrentEnemy.IsBoss) gold *= 2;
            awardGold?.Invoke(gold);
            skills.AddXp(ActiveSkillId, xp);
            skills.AddXp("defence", BoostXp(Mathf.Max(1, CurrentEnemy.ExperienceReward / 2), CombatXpBonusFor("defence", true)));
            string defeatedName = CurrentEnemy.DisplayName;
            var defeatedEnemy = CurrentEnemy;
            enemyHealth = 0;
            playerAttackTimer = enemyAttackTimer = 0;
            if (activeDungeon != null)
            {
                enemiesLeftInWave--;
                if (enemiesLeftInWave > 0)
                {
                    queuedRespawnEnemy = activeDungeon.Waves[waveIndex].Enemy;
                    enemyRespawnRemaining = EnemyRespawnDelaySeconds;
                    LastMessage = $"Defeated {defeatedName} · +{gold} gold · {enemiesLeftInWave} remain. Respawning soon.";
                }
                else if (++waveIndex < activeDungeon.Waves.Count)
                {
                    enemiesLeftInWave = activeDungeon.Waves[waveIndex].Count;
                    queuedRespawnEnemy = activeDungeon.Waves[waveIndex].Enemy;
                    enemyRespawnRemaining = EnemyRespawnDelaySeconds;
                    LastMessage = $"Wave {waveIndex} cleared · +{gold} gold · wave {waveIndex + 1} begins shortly.";
                }
                else
                {
                    IsActive = false; queuedRespawnEnemy = null; enemyRespawnRemaining = 0; DungeonChestReady = true; ChestOpened = false;
                    chestRewards.Clear(); LastMessage = $"{activeDungeon.DisplayName} cleared! +{gold} gold · your chest is ready.";
                }
            }
            else
            {
                RollEnemyDrops(defeatedEnemy);
                queuedRespawnEnemy = defeatedEnemy;
                enemyRespawnRemaining = EnemyRespawnDelaySeconds;
                LastMessage = $"Defeated {defeatedName} · {xp:N0} {ActiveSkillId} XP · +{gold} gold · returning in a moment.";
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
