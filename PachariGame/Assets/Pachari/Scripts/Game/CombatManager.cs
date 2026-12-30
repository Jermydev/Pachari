using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>Idle combat loop for selectable area enemies and multi-wave dungeons.</summary>
    public sealed partial class CombatManager
    {
        public const float EnemyRespawnDelaySeconds = 2.75f;
        /// <summary>Below this level in the style, death can't destroy a worn item.</summary>
        public const int ItemSafeLevel = 15;
        private readonly PlayerSkills skills;
        private readonly Inventory inventory;
        private EquipmentLoadout equipment; // only WithNext ever puts another one in, for as long as it reads
        private readonly SkillDatabase database;
        private readonly System.Action<long> awardGold;
        private readonly ActionRunner runner;
        private readonly System.Func<string, int> extraXpBonus;
        private readonly System.Func<string, int> rewardXpBonus;
        private readonly System.Func<string, int> extraActionSpeedBonus;
        private readonly System.Func<string, int> extraDamageBonus;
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
        /// <summary>A potion gave the player this much health back in a fight. For showing it.</summary>
        public event System.Action<int> Healed;
        /// <summary>A blow landed: true when the player hit the enemy, false when the enemy hit the player. For sounds.</summary>
        public event System.Action<bool> Hit;
        public event System.Action<string> EnemyDefeated;
        internal event System.Action<string> EnemyEncountered;
        internal event System.Action<string> LootDiscovered;
        internal event System.Action DefenceTrained;
        public event System.Action<long, string> Died;
        /// <summary>Town bonuses, set by the session: how much of the progress to the next level a death takes (25 normally), how many percent more a potion heals, and the chance of an extra drop.</summary>
        public System.Func<int> DeathLossPercent, HealBonusPercent, LootBonusPercent;
        /// <summary>The brews that work. A trial fight and a question about another place have none, so no warning counts on them.</summary>
        internal ActiveBrews Brews;
        /// <summary>The shop's upgrades, set by the session. They are comfort only: never damage, defence or health.</summary>
        public ToolUpgrades Upgrades;
        /// <summary>"Stop after" goals, set by the session.</summary>
        public WorkGoals Goals;
        private void StopAtGoal(string enemyId)
        {
            LastMessage = "Your goal is reached. The fight is over.";
            EndFight();
            Goals.Finish(WorkGoals.FightId(enemyId));
        }
        private int UpgradeSum(string skillId, UpgradeKind kind) => Upgrades?.Sum(skillId, kind) ?? 0;
        /// <summary>Seconds until the next enemy, with the upgrades of the style in use.</summary>
        public float RespawnDelaySeconds => EnemyRespawnDelaySeconds - UpgradeSum(ActiveSkillId, UpgradeKind.Respawn) / 100f;
        /// <summary>The monster book's gold bonus for an enemy (by id), in percent. The part of a gold piece it adds is carried over to the next kill.</summary>
        public System.Func<string, int> GoldBonusPercent;
        private static readonly System.Func<int, int> rollBelow = most => Random.Range(0, most); // kept, so a hit costs no garbage
        public CombatEnemyDefinition CurrentEnemy { get; private set; }
        public string ActiveSkillId { get; private set; } = "melee";
        public bool IsActive { get; private set; }
        public bool IsDead { get; private set; }
        /// <summary>Health lost to enemy blows since this manager was made, before recovery and potions.</summary>
        public long DamageTaken { get; private set; }
        public int PlayerMaximumHealth => 100 + Mathf.Max(0, skills.GetLevel("defence") - 1) * 5;
        public int EnemyHealth => enemyHealth;
        public int EnemyMaximumHealth => CurrentEnemy != null ? CurrentEnemy.MaximumHealth : 0;
        public bool IsEnemyDefeated => CurrentEnemy != null && enemyHealth <= 0;
        public bool IsEnemyRespawning => IsEnemyDefeated && queuedRespawnEnemy != null && enemyRespawnRemaining > 0;
        public float EnemyRespawnSecondsRemaining => Mathf.Max(0, enemyRespawnRemaining);
        public int DungeonWave => activeDungeon != null ? waveIndex + 1 : 0;
        public int DungeonWaveCount => activeDungeon?.Waves.Count ?? 0;
        public int EnemiesLeftInWave => enemiesLeftInWave;
        public string ActiveDungeonId => activeDungeon?.Id ?? "";
        public string ActiveLocationName => activeDungeon != null ? activeDungeon.DisplayName : activeArea?.DisplayName ?? "";
        public const string NothingYet = "Choose a fight to begin.";
        public string LastMessage { get; private set; } = NothingYet;

        /// <summary>A saved set was put on: that is the news now, not the last single piece. A running fight keeps its own words.</summary>
        internal void TellOutfit(string text) { if (!IsActive) LastMessage = text; }
        public CombatManager(PlayerSkills skills, Inventory inventory, EquipmentLoadout equipment, SkillDatabase database,
            System.Action<long> awardGold = null, ActionRunner runner = null, System.Func<string, int> extraXpBonus = null,
            System.Func<string, int> extraActionSpeedBonus = null, System.Func<string, int> rewardXpBonus = null,
            System.Func<string, int> extraDamageBonus = null)
        {
            this.skills = skills; this.inventory = inventory; this.equipment = equipment; this.database = database;
            this.awardGold = awardGold; this.runner = runner; this.extraXpBonus = extraXpBonus;
            this.extraActionSpeedBonus = style => (extraActionSpeedBonus?.Invoke(style) ?? 0) + MealSpeed(style);
            this.rewardXpBonus = rewardXpBonus;
            this.extraDamageBonus = extraDamageBonus;
        }

        public string GetEquippedItemId(string skillId, EquipmentSlot slot) => equipment?.GetItemId(skillId, slot);
        public bool WearsOnOtherFinger(string owner, EquipmentSlot slot, ItemDefinition item) => equipment?.WearsOnOtherFinger(owner, slot, item?.Id) == true;
        public long GetItemCount(string itemId) => inventory?.Count(itemId) ?? 0;

        public static string EquipmentOwner(EquipmentSlot slot, string style) =>
            slot == EquipmentSlot.Charm || slot == EquipmentSlot.Potion ? "combat" :
            slot == EquipmentSlot.Ammo ? style == "magic" ? "magic" : "ranged" :
            style == "defence" && ItemDefinition.IsBodyArmour(slot) ? "melee" : style;

        public SmithingArmourSet SetFor(string style) => equipment?.ArmourSetFor(style);
        private SmithingArmourSet WornSet => SetFor(ActiveSkillId);

        /// <summary>Armour asks for the level in its own fighting style, a shield for Melee, all else for the skill that wears it.</summary>
        public static string EquipmentLevelSkill(string owner, ItemDefinition item) => item?.WearStyle ?? owner;

        public int EquipLevel(string owner, ItemDefinition item)
        {
            string levelSkill = EquipmentLevelSkill(owner, item);
            int level = levelSkill == "combat" ? CombatLevel : skills.GetLevel(levelSkill);
            return item != null && level < item.RequiredSkillLevel && skills.MayGoOnWearing(item.Id) ? item.RequiredSkillLevel : level;
        }

        /// <summary>The same for a piece that is worn already: armour once asked for Defence, and what was put on then stays on. A shield always does, because
        /// the levels of the shields can move (see <see cref="Shields"/>).</summary>
        public int WornLevel(string owner, ItemDefinition item) =>
            item?.WearStyle == null ? EquipLevel(owner, item) : item.IsShield ? XpTable.MaxLevel : Mathf.Max(EquipLevel(owner, item), skills.GetLevel("defence"));

        /// <summary>For a save from before the shields got their levels: who wears one too early (the Bulwark Shield asked for level 1) may put it on again for good.</summary>
        internal void KeepWornShield()
        {
            if (database?.FindItem(equipment.GetItemId("defence", EquipmentSlot.Tool)) is { IsShield: true } shield && EquipLevel("defence", shield) < shield.RequiredSkillLevel) skills.KeepWearing(shield.Id);
        }

        /// <summary>Something is worn that could not be put on again now (see <see cref="WornLevel"/>).</summary>
        internal bool WearsAboveLevel => equipment.All.Any(e => database?.FindItem(e.itemId) is { WearStyle: not null } item && EquipLevel(e.skillId, item) < item.RequiredSkillLevel);

        /// <summary>Full health, for a player who does not fight.</summary>
        public void FillHealth()
        {
            if (!IsActive && !IsDead) Heal();
        }

        public bool TryEquipItem(string skillId, EquipmentSlot slot, ItemDefinition item)
        {
            if (item is { IsRune: true }) return ChooseType(item.RuneElement); // runes are not put on: the element says which are used
            string owner = EquipmentOwner(slot, skillId);
            bool validItem = item != null && (slot == EquipmentSlot.Potion ? item.HealingAmount > 0 : item.Fits(owner, slot));
            if (!validItem || equipment == null || inventory == null || skills == null) return false;
            if (IsInTheFight(owner, slot)) return WaitWith(owner, item);
            bool isOn = PutOn(owner, slot, item);
            Changed?.Invoke();
            return isOn;
        }

        // The message says what came of it.
        private bool PutOn(string owner, EquipmentSlot slot, ItemDefinition item)
        {
            int level = EquipLevel(owner, item);
            if (!MakeRoomInHands(item, out var putAway)) return false;
            bool freesAHand = owner == "melee" && slot == EquipmentSlot.Tool && EquippedBlade.IsTwoHanded() && !item.IsTwoHanded();
            bool equippedItem = equipment.TryEquip(owner, slot, item, inventory, level);
            if (!equippedItem && putAway != null) TakeBack(putAway);
            var shield = equippedItem && freesAHand ? TakeShield() : null;
            LastMessage = equippedItem
                ? shield != null ? $"{item.DisplayName} equipped, and your {shield.DisplayName} with it." : putAway == null ? $"{item.DisplayName} equipped." : $"{item.DisplayName} equipped. It needs both hands, so your {putAway.DisplayName} is in the bank."
                : equipment.WearsOnOtherFinger(owner, slot, item.Id) ? $"You wear {item.DisplayName} already. Each ring is worn once."
                : level < item.RequiredSkillLevel ? $"{item.DisplayName} needs {LevelName(EquipmentLevelSkill(owner, item))} level {item.RequiredSkillLevel}. You are level {level}."
                : inventory.Count(item.Id) > 0 && database?.FindItem(GetEquippedItemId(owner, slot)) is { } worn ? $"Your bank is full, so you keep your {worn.DisplayName} on."
                : $"{item.DisplayName} has to be in your bank before you can put it on.";
            if (equippedItem && UsesAmmo(owner) && slot == EquipmentSlot.Tool) TookWeapon?.Invoke(owner);
            return equippedItem;
        }

        /// <summary>An archer or a mage took a weapon: the first one comes with arrows or runes (GameSession.Ammo).</summary>
        internal System.Action<string> TookWeapon;

        private string LevelName(string skillId) => skillId == "combat" ? "Combat" : database?.Get(skillId)?.DisplayName ?? skillId;

        public bool TryUnequipItem(string skillId, EquipmentSlot slot)
        {
            string owner = EquipmentOwner(slot, skillId);
            if (IsInTheFight(owner, slot)) { LastMessage = TakeOffLaterText; Changed?.Invoke(); return false; }
            string worn = database?.FindItem(GetEquippedItemId(owner, slot))?.DisplayName;
            if (equipment == null || !equipment.Unequip(owner, slot, inventory)) return false;
            LastMessage = slot == EquipmentSlot.Potion ? "Your potion slot is empty, so you won't drink when your health gets low." : $"Back in your bank: {worn}.";
            Changed?.Invoke();
            return true;
        }

        public int StyleLevel(string style) => skills.GetLevel(ValidStyle(style));
        /// <summary>The three classes a player fights as: their ids are melee, ranged and magic, as in every save.</summary>
        public static bool IsStyle(string id) => id is "melee" or "ranged" or "magic";
        /// <summary>"in Fishing", but "as a Knight".</summary>
        public static string InSkill(SkillDefinition skill) => skill == null ? "" : IsStyle(skill.Id) ? $"as a {skill.DisplayName}" : $"in {skill.DisplayName}";
        /// <summary>"Knight", "Ranger" or "Mage". Damage has its own words: <see cref="DamageWords"/>.</summary>
        public static string StyleName(string style) => ItemDefinition.ClassName(style) is { Length: > 0 } name ? name : "Knight";
        /// <summary>The highest of the combat skills. Charms, quests and the merchant still go by this.</summary>
        public int CombatLevel => CombatLevelFor(skills);

        public static int CombatLevelFor(PlayerSkills skills) => Mathf.Max(skills.GetLevel("melee"), skills.GetLevel("ranged"), skills.GetLevel("magic"), skills.GetLevel("defence"));

        /// <summary>What a potion heals, with the Bakery's bonus and the gear of the style: the one number for drinking, alone and with others, and for every estimate.</summary>
        internal int PotionHealing(ItemDefinition potion, string style) => potion.HealingAmount + potion.HealingAmount * ((HealBonusPercent?.Invoke() ?? 0) + GearPerkFor(style, GearPerk.PotionHeal)) / 100;
        private int PotionHealing(ItemDefinition potion) => PotionHealing(potion, ActiveSkillId);

        public void Tick(float deltaSeconds)
        {
            bool waitingForSpace = pendingLoot.Count > 0;
            if (waitingForSpace && !FlushPendingLoot())
            {
                if (IsActive) { LastMessage = "Your bank is full, so the fight is over. Free a slot for what you found, then fight again."; EndFight(); Changed?.Invoke(); }
                return;
            }
            if (waitingForSpace)
            {
                LastMessage = "What you found in the fight is in your bank now.";
                Changed?.Invoke();
            }
            if (!IsActive || CurrentEnemy == null || deltaSeconds <= 0) return;
            if (IsStandingStill(ref deltaSeconds)) return;
            foughtSeconds += deltaSeconds;
            supplySeconds += deltaSeconds;
            // Counted to the end of this step: below zero means that the wait ended that long before it.
            potionCooldown = System.Math.Max(0, potionCooldown) - deltaSeconds;
            if (enemyHealth <= 0)
            {
                if (queuedRespawnEnemy == null) return;
                float waited = enemyRespawnRemaining;
                enemyRespawnRemaining = Mathf.Max(0, enemyRespawnRemaining - deltaSeconds);
                if (enemyRespawnRemaining > 0) return;
                string taken = TakeNext(); // before anything of the next enemy is worked out
                var returningEnemy = queuedRespawnEnemy;
                queuedRespawnEnemy = null;
                SpawnEnemy(returningEnemy);
                LastMessage = RuleHere is { } rule ? $"{returningEnemy.DisplayName} is here. {rule.Name}: {rule.Text}" : $"{returningEnemy.DisplayName} returned. Fight on.";
                if (taken.Length > 0) LastMessage = $"{taken} {LastMessage}";
                Changed?.Invoke();
                // The time left over after the wait goes to the fight, so a long step loses nothing.
                deltaSeconds -= waited;
                if (deltaSeconds <= 0) return;
                potionCooldown = System.Math.Max(potionCooldown, -deltaSeconds); // nothing was drunk while nobody was there
            }
            if (!HasRequiredWeapon(ActiveSkillId)) { LastMessage = WeaponPlaces.Needed(database, ActiveSkillId); EndFight(); Changed?.Invoke(); return; }
            playerAttackTimer += deltaSeconds;
            enemyAttackTimer += deltaSeconds;
            barrier.Recover(deltaSeconds);
            Special.Wait(deltaSeconds);
            Moves.Wait(deltaSeconds);
            Regrow(deltaSeconds);
            // Each side gets its own cap on catch-up blows after a long frame, so a burst of
            // player hits can't use up the enemy's turn.
            int playerBlows = 0, enemyBlows = 0, bites = 0;
            while (IsActive && CurrentEnemy != null && enemyHealth > 0)
            {
                LookForSecondForm();
                float interval = PlayerAttackInterval;
                double playerDue = playerAttackTimer - interval;
                double enemyDue = enemyAttackTimer - CurrentEnemy.AttackInterval;
                bool playerReady = playerDue >= 0 && playerBlows < 8;
                bool enemyReady = enemyDue >= 0 && enemyBlows < 8;
                double woundDue = Special.WoundDue;
                double cloudDue = Moves.CloudDue;
                if (!playerReady && !enemyReady && woundDue < 0 && cloudDue < 0) break;
                if (cloudDue >= 0 && cloudDue >= woundDue && (!playerReady || cloudDue >= playerDue) && (!enemyReady || cloudDue >= enemyDue))
                {
                    // A boss's cloud hurts once a second.
                    bites++;
                    DrinkBefore(cloudDue);
                    SufferCloud();
                    if (playerHealth <= 0) { Die(EnemyName); return; }
                    AutoDrinkPotions(cloudDue);
                    continue;
                }
                if (woundDue >= 0 && (!playerReady || woundDue >= playerDue) && (!enemyReady || woundDue >= enemyDue))
                {
                    bites++;
                    DrinkBefore(woundDue);
                    enemyHealth -= Special.Bite();
                    GrowHeads();
                    if (enemyHealth > 0) continue;
                    FinishEnemy((float)woundDue);
                    break;
                }
                if (playerReady && (!enemyReady || playerDue >= enemyDue))
                {
                    playerAttackTimer -= interval;
                    playerBlows++;
                    DrinkBefore(playerDue);
                    // A hit that a special attack goes off with never misses.
                    if (HitLuckNow.Hits(HitChance(CurrentEnemy, ActiveSkillId), Special.IsReadyIn(ActiveSkillId, skills.GetLevel(ActiveSkillId), interval)))
                    {
                        int hit = NextHit() * LuckyHits(ActiveSkillId, unlucky ? neverLucky : rollBelow);
                        enemyHealth -= LastHit = Moves.IsHard ? Mathf.Max(1, Mathf.RoundToInt((float)(hit * Moves.HitThrough()))) : hit;
                        Hit?.Invoke(true);
                    }
                    else Missed?.Invoke();
                    ConsumeAmmo();
                    StrikeSpecials(interval, playerDue);
                    GrowHeads();
                    if (enemyHealth > 0) continue;
                    FinishEnemy((float)playerAttackTimer);
                    break;
                }
                DrinkBefore(enemyDue);
                enemyBlows++;
                enemyAttackTimer -= CurrentEnemy.AttackInterval;
                bool avoided = TakeTurn(enemyDue);
                skills.AddXp("defence", BoostXp(DefenceXpPerEnemyAttack, CombatXpBonusFor("defence", true)));
                DefenceTrained?.Invoke();
                if (enemyHealth <= 0 && playerHealth > 0) // the hit back was the last one
                {
                    FinishEnemy((float)enemyDue);
                    break;
                }
                if (avoided) continue;
                if (playerHealth <= 0)
                {
                    Die(EnemyName);
                    return;
                }
                AutoDrinkPotions(enemyDue);
            }
            // The cooldown may end while health is still low and no blow lands: drink then too.
            if (IsActive && enemyHealth > 0 && playerHealth > 0 && potionCooldown <= 0) AutoDrinkPotions(-potionCooldown);
            // Health only moves when a blow lands: the panel is redrawn then, not every frame.
            if (playerBlows + enemyBlows + bites > 0) Changed?.Invoke();

            // What is left of this step belongs to the wait for the next enemy. Away from the game a step is two seconds: without
            // this a fight there would be slower than the same fight played live.
            void FinishEnemy(float since)
            {
                float left = Mathf.Min(deltaSeconds, since);
                OnEnemyDefeated();
                if (IsActive) AutoDrinkPotions(since); // at this moment or with the next enemy, also in a long step
                if (queuedRespawnEnemy != null) enemyRespawnRemaining = Mathf.Max(.001f, enemyRespawnRemaining - left);
            }
        }

        // ---- Fighting while the game is closed ----

        /// <summary>What the fight simulated for the time away is adding up, or null when nobody is away.</summary>
        private CombatAwayReport away;
        private bool awayDied;

        public const float AwayStepSeconds = 2f;

        private void SpawnEnemy(CombatEnemyDefinition enemy, bool trackEncounter = true)
        {
            EndForm();
            CurrentEnemy = enemy;
            enemyHealth = enemy != null ? enemy.MaximumHealth : 0;
            enemyRespawnRemaining = 0;
            enemyAttackTimer = playerAttackTimer = 0;
            barrier.Fill(); // it takes the first damage of every fight
            lastStandUsed = false;
            Special.NewEnemy();
            SpreadHits();
            Moves.Start(enemy);
            StartRule();
            ShowGolden(enemy);
            playerHealth = Mathf.Max(1, playerHealth == 0 ? PlayerMaximumHealth : playerHealth);
            if (trackEncounter && enemy != null) EnemyEncountered?.Invoke(CountsAs(enemy.Id));
        }
    }
}
