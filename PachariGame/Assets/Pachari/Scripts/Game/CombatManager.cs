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
        private readonly System.Func<string, int> extraDamageBonus;
        private readonly List<CombatLootResult> pendingLoot = new();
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
        public event System.Action AttackBlocked;
        public event System.Action<string> EnemyDefeated;
        public event System.Action<long, string> Died;
        public CombatEnemyDefinition CurrentEnemy { get; private set; }
        public string ActiveSkillId { get; private set; } = "melee";
        public bool IsActive { get; private set; }
        public bool IsDead { get; private set; }
        public long LastDeathXpLoss { get; private set; }
        public string LastDeathSkillId { get; private set; }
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
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
                return 14 + bonus + (charm?.AutoPotionThresholdBonus ?? 0);
            }
        }
        public int AutoPotionHealth => PlayerMaximumHealth * AutoPotionPercent / 100;
        public int PlayerHealth => playerHealth;
        public int PlayerMaximumHealth => 100 + Mathf.Max(0, skills.GetLevel("defence") - 1) * 5;
        private readonly System.Collections.Generic.HashSet<string> guardedStyles = new();
        public bool IsGuarded(string style) => guardedStyles.Contains(style);
        public void ToggleStance(string style)
        {
            if (!guardedStyles.Remove(style)) guardedStyles.Add(style);
            Changed?.Invoke();
        }
        private ItemDefinition EquippedShield => database?.FindItem(equipment?.GetItemId("defence", EquipmentSlot.Tool));
        public bool ShieldEquipped => EquippedShield?.EquipmentSkillId == "defence" && EquippedShield.EquipmentSlot == EquipmentSlot.Tool;
        private bool Guarding => IsGuarded(ActiveSkillId);
        public int BlockChancePercent => Mathf.Clamp(5 + skills.GetLevel("defence") / 4 + EquippedGuard / 2 +
            (Guarding ? 10 : 0) + (ShieldEquipped ? 6 : 0), 5, 55);
        public int EnemyHealth => enemyHealth;
        public int EnemyMaximumHealth => CurrentEnemy != null ? CurrentEnemy.MaximumHealth : 0;
        public bool IsEnemyDefeated => CurrentEnemy != null && enemyHealth <= 0;
        public bool IsEnemyRespawning => IsEnemyDefeated && queuedRespawnEnemy != null && enemyRespawnRemaining > 0;
        public float EnemyRespawnSecondsRemaining => Mathf.Max(0, enemyRespawnRemaining);
        public int DungeonWave => activeDungeon != null ? waveIndex + 1 : 0;
        public int DungeonWaveCount => activeDungeon?.Waves.Count ?? 0;
        public int EnemiesLeftInWave => enemiesLeftInWave;
        public string ActiveLocationName => activeDungeon != null ? activeDungeon.DisplayName : activeArea?.DisplayName ?? "";
        public string LastMessage { get; private set; } = "Choose an area and enemy to begin.";
        public IReadOnlyList<CombatLootResult> PendingLoot => pendingLoot;

        public CombatManager(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment, SkillDatabase database,
            System.Action<long> awardGold = null, ActionRunner runner = null, System.Func<string, int> extraXpBonus = null,
            System.Func<string, int> extraActionSpeedBonus = null, System.Func<string, int> rewardXpBonus = null,
            System.Func<string, int> extraDamageBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.awardGold = awardGold; this.runner = runner; this.extraXpBonus = extraXpBonus;
            this.extraActionSpeedBonus = extraActionSpeedBonus;
            this.rewardXpBonus = rewardXpBonus;
            this.extraDamageBonus = extraDamageBonus;
            playerHealth = PlayerMaximumHealth;
        }

        public string GetEquippedItemId(string skillId, EquipmentSlot slot) => equipment?.GetItemId(skillId, slot);
        public long GetItemCount(string itemId) => inventory?.Count(itemId) ?? 0;

        public static string EquipmentOwner(EquipmentSlot slot, string style) =>
            slot == EquipmentSlot.Charm || slot == EquipmentSlot.Potion ? "combat" :
            style == "defence" && ItemDefinition.IsBodyArmour(slot) ? "melee" : style;

        public SmithingArmourSet SetFor(string style) => equipment?.ArmourSetFor(style);
        private SmithingArmourSet WornSet => SetFor(ActiveSkillId);

        public static string EquipmentLevelSkill(string owner, ItemDefinition item) =>
            item?.ArmourStyle != null || item?.EquipmentSkillId == "defence" ? "defence" : owner;

        public int EquipLevel(string owner, ItemDefinition item)
        {
            string levelSkill = EquipmentLevelSkill(owner, item);
            return levelSkill == "combat" ? CombatLevel : skills.GetLevel(levelSkill);
        }

        public bool TryEquipItem(string skillId, EquipmentSlot slot, ItemDefinition item)
        {
            string owner = EquipmentOwner(slot, skillId);
            bool validItem = item != null && (slot == EquipmentSlot.Potion ? item.HealingAmount > 0 : item.Fits(owner, slot));
            if (!validItem || equipment == null || inventory == null || skills == null) return false;
            int level = EquipLevel(owner, item);
            bool equippedItem = equipment.TryEquip(owner, slot, item, inventory, level);
            LastMessage = equippedItem
                ? $"{item.DisplayName} equipped."
                : $"Reach level {item.RequiredSkillLevel} and keep the item in your bank to equip it.";
            Changed?.Invoke();
            return equippedItem;
        }

        public bool TryUnequipItem(string skillId, EquipmentSlot slot)
        {
            string owner = EquipmentOwner(slot, skillId);
            if (equipment == null || !equipment.Unequip(owner, slot, inventory)) return false;
            LastMessage = slot == EquipmentSlot.Potion ? "Potion unequipped. Auto-healing requires an equipped potion." : $"{slot} unequipped.";
            Changed?.Invoke();
            return true;
        }

        internal readonly Dictionary<string,long> Records = new();
        private long Record(string key) => Records.TryGetValue(key, out long count) ? count : 0;
        public string Gate(string id)
        {
            string Need(string key, int goal, string action) =>
                Record(key) >= goal ? "" : $"{action}  {Record(key)}/{goal}";
            return id switch
            {
                "blight_acres" => Need("goblin_scout", 3, "Goblin Scouts"),
                "bandit_trail" => Need("goblin_scout", 5, "Goblin Scouts"),
                "misty_marsh" => Need("bandit_scout", 8, "Bandit Scouts"),
                "ancient_caves" => Need("hobgoblin_camp", 1, "Clear Hobgoblin Camp"),
                "ember_crater" => Need("sunken_mine", 1, "Clear Sunken Mine"),
                "sunken_ruins" => Need("ash_drake", 20, "Ash Drakes"),
                "spiritwood" => Need("tidal_court", 1, "Clear Tidal Court"),
                "obsidian_citadel" => Need("moon_stag", 30, "Moonlit Stags"),
                "voidreach" => Need("spiritwood_hollow", 1, "Clear Spiritwood Hollow"),
                "starfall_summit" => Record("summit_map") > 0 ? "" : $"Void Citadel map · 25% (clear {Record("void_citadel")}/4)",
                "sunken_mine" => Need("marsh_wolf", 10, "Marsh Wolves"),
                "ashen_sanctum" => Need("crystal_golem", 15, "Crystal Golems"),
                "tidal_court" => Need("ashen_sanctum", 1, "Clear Ashen Sanctum"),
                "spiritwood_hollow" => Need("thorn_treant", 25, "Thorn Treants"),
                "void_citadel" => Need("blackguard", 35, "Blackguards"),
                "starfall_raid" => Need("night_drake", 50, "Night Drakes"),
                _ => ""
            };
        }
        public bool CanEnter(int requiredLevel) => CombatLevel >= requiredLevel;
        public int CombatLevel => CombatLevelFor(skills);

        public static int CombatLevelFor(PlayerSkills skills) => Mathf.Max(skills.GetLevel("melee"), skills.GetLevel("ranged"), skills.GetLevel("magic"), skills.GetLevel("defence"));

        /// <summary>Approximate sustained defeat rate against the current enemy, assuming the player stays active.</summary>
        public double EstimatedKillsPerHour => IsActive && CurrentEnemy != null
            ? 3600.0 / (EstimatedFightSeconds + EnemyRespawnDelaySeconds)
            : 0;

        private float EstimatedFightSeconds =>
            Mathf.Max(1, Mathf.CeilToInt(CurrentEnemy.MaximumHealth / (float)PlayerDamage())) * PlayerAttackInterval;

        /// <summary>Approximate current combat XP rate, including the same bonuses used by the combat loop.</summary>
        public double EstimatedXpPerHour(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            if (skillId == "defence")
            {
                int defenceBonus = CombatXpBonusFor("defence");
                int attacksBeforeDefeat = Mathf.Max(0, Mathf.CeilToInt(EstimatedFightSeconds / CurrentEnemy.AttackInterval) - 1);
                long perAttack = BoostXp(DefenceXpPerEnemyAttack, defenceBonus);
                long perDefeat = BoostXp(DefenceXpPerDefeat, defenceBonus);
                return (perAttack * attacksBeforeDefeat + perDefeat) * EstimatedKillsPerHour;
            }
            if (skillId != ActiveSkillId) return 0;
            int bonus = CombatXpBonusPercent;
            double xpPerDefeat = System.Math.Round(CurrentEnemy.ExperienceReward * (100.0 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            return xpPerDefeat * EstimatedKillsPerHour;
        }

        public bool StartAreaCombat(CombatAreaDefinition area, CombatEnemyDefinition enemy, string skillId)
        {
            if (area == null || enemy == null) return false;
            if (!area.Enemies.Contains(enemy)) { LastMessage = "That enemy is not part of this area."; Changed?.Invoke(); return false; }
            if (Gate(area.Id) is { Length: > 0 } gate) { LastMessage = gate; Changed?.Invoke(); return false; }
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
            if (dungeon == null || dungeon.Waves.Count == 0 || dungeon.Chest == null) return false;
            if (Gate(dungeon.Id) is { Length: > 0 } gate) { LastMessage = gate; Changed?.Invoke(); return false; }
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
            if (!HasRequiredWeapon(ActiveSkillId)) { LastMessage = $"Equip a {ActiveSkillId} weapon to resume."; Changed?.Invoke(); return; }
            runner?.Stop();
            IsActive = true;
            LastMessage = enemyHealth <= 0 ? $"Waiting for {CurrentEnemy.DisplayName} to return." : $"Fighting {CurrentEnemy.DisplayName}.";
            Changed?.Invoke();
        }

        public void Tick(float deltaSeconds)
        {
            bool waitingForSpace = pendingLoot.Count > 0;
            if (waitingForSpace && !FlushPendingLoot())
            {
                if (IsActive) { IsActive = false; LastMessage = "Bank full · free a slot to collect combat loot and resume."; Changed?.Invoke(); }
                return;
            }
            if (waitingForSpace)
            {
                LastMessage = CurrentEnemy == null ? "Combat loot delivered to your bank." : "Combat loot delivered. Ready to resume.";
                Changed?.Invoke();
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
            if (!HasRequiredWeapon(ActiveSkillId)) { Stop(); return; }
            playerAttackTimer += deltaSeconds;
            enemyAttackTimer += deltaSeconds;
            // Each side gets its own cap on catch-up blows after a long frame, so a burst of
            // player hits can't use up the enemy's turn.
            int playerBlows = 0, enemyBlows = 0;
            while (IsActive && CurrentEnemy != null && enemyHealth > 0)
            {
                float interval = PlayerAttackInterval;
                double playerDue = playerAttackTimer - interval;
                double enemyDue = enemyAttackTimer - CurrentEnemy.AttackInterval;
                bool playerReady = playerDue >= 0 && playerBlows < 8;
                bool enemyReady = enemyDue >= 0 && enemyBlows < 8;
                if (!playerReady && !enemyReady) break;
                if (playerReady && (!enemyReady || playerDue >= enemyDue))
                {
                    playerAttackTimer -= interval;
                    playerBlows++;
                    enemyHealth -= PlayerDamage();
                    if (enemyHealth <= 0) { OnEnemyDefeated(); break; }
                    continue;
                }
                enemyBlows++;
                enemyAttackTimer -= CurrentEnemy.AttackInterval;
                bool blocked = Random.Range(0, 100) < BlockChancePercent;
                if (!blocked) playerHealth -= IncomingDamage();
                skills.AddXp("defence", BoostXp(DefenceXpPerEnemyAttack, CombatXpBonusFor("defence", true)));
                if (blocked)
                {
                    LastMessage = $"Blocked {CurrentEnemy.DisplayName}'s attack.";
                    AttackBlocked?.Invoke();
                    continue;
                }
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

        internal void RestoreLoot(ItemDefinition item, int quantity)
        {
            if (item != null && quantity > 0) pendingLoot.Add(new CombatLootResult(item, quantity));
        }

        private string ValidStyle(string id) => id == "ranged" || id == "magic" ? id : "melee";

        private bool HasRequiredWeapon(string style)
        {
            if (style == "melee") return true; // unarmed melee is the entry-level fallback
            var weapon = database?.FindItem(equipment?.GetItemId(style, EquipmentSlot.Tool));
            return weapon != null && weapon.Fits(style, EquipmentSlot.Tool) && weapon.CombatPower > 0
                && (style != "magic" || weapon.EquipmentSkillId == "magic");
        }

        private void AutoDrinkPotions()
        {
            int threshold = AutoPotionHealth;
            if (playerHealth > 0 && playerHealth <= threshold) DrinkToFull();
        }

        private void DrinkToFull()
        {
            if (playerHealth <= 0 || playerHealth >= PlayerMaximumHealth || database == null || inventory == null) return;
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

        public string LastDeathItemId { get; private set; }

        public void Respawn()
        {
            if (!IsDead) return;
            IsDead = false;
            playerHealth = PlayerMaximumHealth;
            CurrentEnemy = queuedRespawnEnemy = null;
            activeDungeon = null;
            activeArea = null;
            playerAttackTimer = enemyAttackTimer = enemyRespawnRemaining = 0;
            LastMessage = "Respawned. Choose an encounter when ready.";
            Changed?.Invoke();
        }

        private void Die(string enemyName)
        {
            if (IsDead) return;
            playerHealth = 0;
            IsActive = false;
            IsDead = true;
            LastDeathSkillId = ActiveSkillId;
            long currentXp = skills.GetXp(ActiveSkillId);
            long levelProgress = currentXp - XpTable.XpForLevel(skills.GetLevel(ActiveSkillId));
            LastDeathXpLoss = (System.Math.Max(0L, levelProgress) + 3) / 4;
            LastDeathItemId = null;
            if (equipment != null && Random.Range(0, 5) == 0)
            {
                var candidates = equipment.All.Where(entry => entry.slot != EquipmentSlot.Potion &&
                    (entry.skillId == ActiveSkillId || entry.skillId == "combat" || (entry.skillId == "defence" && entry.slot == EquipmentSlot.Tool))).ToList();
                if (candidates.Count > 0)
                {
                    var lost = candidates[Random.Range(0, candidates.Count)];
                    LastDeathItemId = lost.itemId;
                    equipment.DestroyEquipped(lost.skillId, lost.slot);
                }
            }
            if (LastDeathXpLoss > 0) skills.SetXp(ActiveSkillId, currentXp - LastDeathXpLoss);
            LastMessage = $"You were defeated by {enemyName}.";
            Died?.Invoke(LastDeathXpLoss, LastDeathSkillId);
            Changed?.Invoke();
        }
        public float AttackProgress => Mathf.Clamp01((float)(playerAttackTimer / PlayerAttackInterval));

        private float PlayerAttackInterval
        {
            get
            {
                float baseTime = ActiveSkillId == "magic" ? 2.55f : ActiveSkillId == "ranged" ? 2.35f : 2.1f;
                int speed = Mathf.Clamp((equipment?.ActionSpeedBonusPercent(ActiveSkillId, database) ?? 0) +
                    (extraActionSpeedBonus?.Invoke(ActiveSkillId) ?? 0), 0, 80);
                if (ActiveSkillId == "magic" && (equipment?.GetItemId("magic", EquipmentSlot.Tool)?.EndsWith("_wand") ?? false)) baseTime *= .85f;
                if (UsingCrossbow) baseTime *= ItemDefinition.CrossbowIntervalMultiplier;
                return baseTime * (1f - speed / 100f) * (1f - (WornSet?.SpeedPercent ?? 0) / 100f);
            }
        }

        private bool UsingCrossbow => ActiveSkillId == "ranged" &&
            (database?.FindItem(equipment?.GetItemId("ranged", EquipmentSlot.Tool))?.IsCrossbow ?? false);

        private static float ArmourMultiplier(float guard, int attackerLevel)
        {
            float penetration = 20f + attackerLevel;
            return penetration / (penetration + Mathf.Max(0f, guard));
        }

        private int IncomingDamage()
        {
            int defenceLevel = skills.GetLevel("defence");
            float levelPenalty = 1f + Mathf.Clamp(CurrentEnemy.Level - defenceLevel, 0, 35) * .012f;
            float guard = EquippedGuard * 1.5f + defenceLevel * .8f + (Guarding ? 6f : 0f) + (ShieldEquipped ? 5f : 0f);
            return Mathf.Max(1, Mathf.RoundToInt(CurrentEnemy.AttackDamage * levelPenalty * ArmourMultiplier(guard, CurrentEnemy.Level)));
        }

        private int DefenceStanceXpMultiplier => Guarding ? 2 : 1;
        private int DefenceXpPerEnemyAttack =>
            Mathf.Max(1, CurrentEnemy.AttackDamage / 3) * DefenceStanceXpMultiplier + (ShieldEquipped ? 1 : 0);
        private int DefenceXpPerDefeat =>
            Mathf.Max(1, CurrentEnemy.ExperienceReward / 2) * DefenceStanceXpMultiplier;

        /// <summary>What one of the player's hits takes off the current enemy.</summary>
        public int PlayerDamage()
        {
            var type = ActiveSkillId == "magic" ? CombatDamageType.Magic : ActiveSkillId == "ranged" ? CombatDamageType.Ranged : CombatDamageType.Melee;
            int level = skills.GetLevel(ActiveSkillId);
            int defence = type == CombatDamageType.Magic ? CurrentEnemy.MagicWard : CurrentEnemy.Armour;
            float damage = (5f + level * 1.6f + EquippedPower * .8f) * ArmourMultiplier(defence, level);
            if (CurrentEnemy.Weakness == type) damage *= 1.3f;
            if (CurrentEnemy.Resistance == type) damage *= .8f;
            if (Guarding) damage *= .92f;
            if (UsingCrossbow) damage *= ItemDefinition.CrossbowDamageMultiplier;
            damage *= 1f + (WornSet?.DamagePercent ?? 0) / 100f;
            damage *= 1f + (extraDamageBonus?.Invoke(ActiveSkillId) ?? 0) / 100f;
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
            return bonus + (WornSet?.XpPercent ?? 0) + (bonusProvider?.Invoke(skillId) ?? 0);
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
                // Cloth armour strengthens spells; forged and leather armour has no power of its own.
                foreach (var slot in ArmourSlots)
                {
                    var armour = database?.FindItem(equipment?.GetItemId(ActiveSkillId, slot));
                    if (armour != null && armour.Fits(ActiveSkillId, slot)) power += armour.CombatPower;
                }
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
                    var armour = database?.FindItem(equipment?.GetItemId(ActiveSkillId, slot));
                    if (armour != null && armour.Fits(ActiveSkillId, slot)) guard += armour.CombatGuard;
                }
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
                if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) guard += charm.CombatGuard;
                return guard + (ShieldEquipped ? EquippedShield.CombatGuard : 0) + (WornSet?.Guard ?? 0);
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
            if (!string.IsNullOrEmpty(defeatedEnemyId)) Records[defeatedEnemyId] = Record(defeatedEnemyId) + 1;
            EnemyDefeated?.Invoke(defeatedEnemyId);
            int bonus = CombatXpBonusFor(ActiveSkillId, true);
            long xp = (long)System.Math.Round(CurrentEnemy.ExperienceReward * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            int gold = Mathf.Max(1, CurrentEnemy.Level * 3 + CurrentEnemy.BaseReward / 5);
            if (CurrentEnemy.IsBoss) gold *= 2;
            awardGold?.Invoke(gold);
            skills.AddXp(ActiveSkillId, xp);
            skills.AddXp("defence", BoostXp(DefenceXpPerDefeat, CombatXpBonusFor("defence", true)));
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
                    if (!string.IsNullOrEmpty(activeDungeon.Id)) Records[activeDungeon.Id] = Record(activeDungeon.Id) + 1;
                    bool foundMap = activeDungeon.Id == "void_citadel" && Record("summit_map") == 0 &&
                        (Record("void_citadel") >= 4 || UnityEngine.Random.value < .25f);
                    if (foundMap) Records["summit_map"] = 1;
                    var chest = activeDungeon.Chest;
                    IsActive = false;
                    queuedRespawnEnemy = null;
                    enemyRespawnRemaining = 0;
                    activeDungeon = null;
                    CurrentEnemy = null;
                    pendingLoot.Add(new CombatLootResult(chest, 1));
                    LastMessage = FlushPendingLoot()
                        ? $"{defeatedName} defeated! +{gold} gold · {chest.DisplayName} sent to your bank."
                        : $"Bank full · free one slot to collect {chest.DisplayName}.";
                    if (foundMap) LastMessage += " Discovered the Starfall Summit map!";
                }
            }
            else
            {
                queuedRespawnEnemy = defeatedEnemy;
                enemyRespawnRemaining = EnemyRespawnDelaySeconds;
                LastMessage = $"Defeated {defeatedName} · {xp:N0} {ActiveSkillId} XP · +{gold} gold · returning in a moment.";
                RollEnemyDrops(defeatedEnemy);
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
