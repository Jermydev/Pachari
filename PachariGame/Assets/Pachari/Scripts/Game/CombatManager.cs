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
        /// <summary>Share of maximum health the player gets back while the next enemy is on its way.</summary>
        public const int RecoveryPercent = 6;
        /// <summary>Enemies from level 15 up hit this much harder than their listed attack: with the recovery above, an
        /// enemy of your own level wears you down in minutes while one 15 levels below never does.</summary>
        public const float EnemyDamageScale = 2.1f;
        /// <summary>Seconds before another potion can be drunk: one potion per drink, so it has to suit the enemy.</summary>
        public const float PotionCooldownSeconds = 3f;
        /// <summary>Below this level in the style, death can't destroy a worn item.</summary>
        public const int ItemSafeLevel = 15;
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
        private double potionCooldown;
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
            IsActive = false;
            LastMessage = "Your goal is reached. The fight is over.";
            Goals.Finish(WorkGoals.FightId(enemyId));
        }
        private int UpgradeSum(string skillId, UpgradeKind kind) => Upgrades?.Sum(skillId, kind) ?? 0;
        /// <summary>Seconds until the next enemy, with the upgrades of the style in use.</summary>
        public float RespawnDelaySeconds => EnemyRespawnDelaySeconds - UpgradeSum(ActiveSkillId, UpgradeKind.Respawn) / 100f;
        /// <summary>The monster book's gold bonus for an enemy (by id), in percent. The part of a gold piece it adds is carried over to the next kill.</summary>
        public System.Func<string, int> GoldBonusPercent;
        private int goldCarry;
        private static readonly System.Func<int, int> rollBelow = most => Random.Range(0, most); // kept, so a hit costs no garbage
        public CombatEnemyDefinition CurrentEnemy { get; private set; }
        public string ActiveSkillId { get; private set; } = "melee";
        public bool IsActive { get; private set; }
        public bool IsDead { get; private set; }
        public long LastDeathXpLoss { get; private set; }
        /// <summary>Health lost to enemy blows since this manager was made, before recovery and potions.</summary>
        public long DamageTaken { get; private set; }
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
                return 14 + bonus + (charm?.AutoPotionThresholdBonus ?? 0) + (Upgrades?.PotionLimit ?? 0);
            }
        }
        public int AutoPotionHealth => PlayerMaximumHealth * AutoPotionPercent / 100;
        public int PlayerHealth => playerHealth;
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
        /// <summary>The id of the land the fight is in; null in a dungeon or with no fight.</summary>
        public string ActiveAreaId => activeDungeon != null ? null : activeArea?.Id;
        public const string NothingYet = "Choose a fight to begin.";
        public string LastMessage { get; private set; } = NothingYet;

        /// <summary>A saved set was put on: that is the news now, not the last single piece. A running fight keeps its own words.</summary>
        internal void TellOutfit(string text) { if (!IsActive) LastMessage = text; }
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
            slot == EquipmentSlot.Ammo ? "ranged" :
            style == "defence" && ItemDefinition.IsBodyArmour(slot) ? "melee" : style;

        public SmithingArmourSet SetFor(string style) => equipment?.ArmourSetFor(style);
        private SmithingArmourSet WornSet => SetFor(ActiveSkillId);

        /// <summary>Armour asks for the level in its own fighting style, a shield for Melee, all else for the skill that wears it.</summary>
        public static string EquipmentLevelSkill(string owner, ItemDefinition item) => item?.WearStyle ?? owner;

        public int EquipLevel(string owner, ItemDefinition item)
        {
            string levelSkill = EquipmentLevelSkill(owner, item);
            return levelSkill == "combat" ? CombatLevel : skills.GetLevel(levelSkill);
        }

        /// <summary>The same for a piece that is worn already: armour once asked for Defence, and what was put on then stays on.</summary>
        public int WornLevel(string owner, ItemDefinition item) =>
            item?.WearStyle == null ? EquipLevel(owner, item) : Mathf.Max(EquipLevel(owner, item), skills.GetLevel("defence"));

        /// <summary>Something is worn that could not be put on again now (see <see cref="WornLevel"/>).</summary>
        internal bool WearsAboveLevel => equipment.All.Any(e => database?.FindItem(e.itemId) is { WearStyle: not null } item && EquipLevel(e.skillId, item) < item.RequiredSkillLevel);

        /// <summary>At rest the hero is whole. Asked once a save has its levels, which decide how much that is.</summary>
        public void FillHealth()
        {
            if (!IsActive && !IsDead) playerHealth = PlayerMaximumHealth;
        }

        public bool TryEquipItem(string skillId, EquipmentSlot slot, ItemDefinition item)
        {
            string owner = EquipmentOwner(slot, skillId);
            bool validItem = item != null && (slot == EquipmentSlot.Potion ? item.HealingAmount > 0 : item.Fits(owner, slot));
            if (!validItem || equipment == null || inventory == null || skills == null) return false;
            int level = EquipLevel(owner, item);
            if (!MakeRoomInHands(item, out var putAway)) { Changed?.Invoke(); return false; }
            bool freesAHand = owner == "melee" && slot == EquipmentSlot.Tool && EquippedBlade.IsGreatsword() && !item.IsTwoHanded();
            bool equippedItem = equipment.TryEquip(owner, slot, item, inventory, level);
            if (!equippedItem && putAway != null) TakeBack(putAway);
            var shield = equippedItem && freesAHand ? TakeShield() : null;
            LastMessage = equippedItem
                ? shield != null ? $"{item.DisplayName} equipped, and your {shield.DisplayName} with it." : putAway == null ? $"{item.DisplayName} equipped." : $"{item.DisplayName} equipped. It needs both hands, so your {putAway.DisplayName} is in the bank."
                : level < item.RequiredSkillLevel ? $"{item.DisplayName} needs {LevelName(EquipmentLevelSkill(owner, item))} level {item.RequiredSkillLevel}. You are level {level}."
                : $"{item.DisplayName} has to be in your bank before you can put it on.";
            Changed?.Invoke();
            return equippedItem;
        }

        private string LevelName(string skillId) => skillId == "combat" ? "Combat" : database?.Get(skillId)?.DisplayName ?? skillId;

        public bool TryUnequipItem(string skillId, EquipmentSlot slot)
        {
            string owner = EquipmentOwner(slot, skillId);
            if (equipment == null || !equipment.Unequip(owner, slot, inventory)) return false;
            LastMessage = slot == EquipmentSlot.Potion ? "Potion unequipped. Auto-healing requires an equipped potion." : $"{slot} unequipped.";
            Changed?.Invoke();
            return true;
        }

        private const int DungeonMapRollSize = 1000;
        private const string DungeonMapOdds = "0.1%";
        /// <summary>Whoever beat its enemy this often gets the map with the next win. Without this one player in ten was still without it
        /// after 2,300 wins, and one in a hundred after 4,600.</summary>
        public const int MapForSure = 1000;
        private string MapWins(string enemyId) => $"for sure after {MapForSure:N0} wins, {System.Math.Min(Record(enemyId), MapForSure):N0} done";
        private static readonly (string DungeonId, string DungeonName, string EnemyId, string EnemyName)[] DungeonMaps =
        {
            ("ashen_sanctum", "Ashen Sanctum", "cave_troll", "Cave Troll"),
            ("tidal_court", "Tidal Court", "veil_jelly", "Veil Jelly"),
            ("clockwork_cellar", "The Clockmaker's Cellar", "reef_marauder", "Reef Marauder"),
            ("spiritwood_hollow", "Spiritwood Hollow", "frost_owl", "Frostveil Owl"),
            ("frostbound_crypt", "The Frostbound Crypt", "basalt_gargoyle", "Basalt Gargoyle"),
            ("void_citadel", "Citadel of the Black Sun", "dusk_wraith", "Dusk Wraith"),
            ("buried_sun", "Temple of the Buried Sun", "night_drake", "Night Drake"),
            ("starfall_raid", "Starfall Nest", "void_weaver", "Abyss Weaver")
        };

        // What opens an area or a dungeon: so many wins over an enemy, or one clear of a dungeon.
        private static readonly Dictionary<string, (string key, int goal, string names)> GateNeeds = new()
        {
            ["blight_acres"] = ("goblin_scout", 3, "Goblin Scouts"),
            ["bandit_trail"] = ("goblin_scout", 5, "Goblin Scouts"),
            ["misty_marsh"] = ("bandit_scout", 8, "Bandit Scouts"),
            ["ancient_caves"] = ("hobgoblin_camp", 1, "Ghelbak's Camp"),
            ["ember_crater"] = ("sunken_mine", 1, "Sunken Mine"),
            ["sunken_ruins"] = ("ash_drake", 20, "Ash Drakes"),
            ["spiritwood"] = ("tidal_court", 1, "Tidal Court"),
            ["obsidian_citadel"] = ("moon_stag", 30, "Moonlit Stags"),
            ["voidreach"] = ("spiritwood_hollow", 1, "Spiritwood Hollow"),
            ["sunken_mine"] = ("marsh_wolf", 10, "Marsh Wolves"),
            ["ashen_sanctum"] = ("crystal_golem", 15, "Crystal Golems"),
            ["tidal_court"] = ("ashen_sanctum", 1, "Ashen Sanctum"),
            ["clockwork_cellar"] = ("bell_crab", 20, "Bell Tower Crabs"),
            ["spiritwood_hollow"] = ("thorn_treant", 25, "Thorn Treants"),
            ["frostbound_crypt"] = ("obsidian_golem", 30, "Obsidian Golems"),
            ["void_citadel"] = ("blackguard", 35, "Veyra's Blackguards"),
            ["buried_sun"] = ("veil_magus", 45, "Veil Magi"),
            ["starfall_raid"] = ("night_drake", 50, "Night Drakes"),
        };

        internal readonly Dictionary<string,long> Records = new();
        /// <summary>How many times this enemy was defeated, or this dungeon cleared.</summary>
        /// <summary>
        /// The name a win is counted under everywhere: records, quests, gates, bounties, contracts and the monster book. The white stag stands in
        /// Spiritwood Hollow where one of his herd stood before the story was written anew, so he counts as one of them.
        /// </summary>
        public static string CountsAs(string enemyId) => enemyId == WhiteStag ? "moon_stag" : enemyId;
        internal const string WhiteStag = "white_stag";
        public long DefeatedCount(string id) => Record(CountsAs(id));
        /// <summary>Notes that a story step has been taken, which some dungeon gates wait for.</summary>
        public void Note(string key) => Records[key] = 1;
        private long Record(string key) => Records.TryGetValue(key, out long count) ? count : 0;
        public string Gate(string id)
        {
            string progressGate = GateNeeds.TryGetValue(id ?? "", out var need) ? Record(need.key) >= need.goal ? "" : need.goal == 1 ? $"Clear {need.names}" : $"Beat {need.goal} {need.names}: {Record(need.key)} done"
            : id switch
            {
                "starfall_summit" => Record("summit_map") > 0 ? "" : $"Find its map in the Citadel of the Black Sun: 25% each time, for sure on the 4th ({Record("void_citadel")} of 4 done)",
                "hollow_throne" => Record(LastAct.DungeonOpenRecord) > 0 ? "" : "Reach the last quest of the story",
                _ => ""
            };

            foreach (var map in DungeonMaps)
            {
                if (map.DungeonId != id) continue;
                // Existing profiles that completed this dungeon already earned access.
                if (Record(id) > 0) return "";
                if (Record(MapRecordId(id)) > 0) break;
                string mapGate = $"Find its map: {map.EnemyName} drops it ({DungeonMapOdds}, {MapWins(map.EnemyId)})";
                return progressGate.Length == 0 ? mapGate : $"{progressGate} · {mapGate}";
            }
            return progressGate;
        }

        /// <summary>
        /// The one thing to do now for a place that is still closed: what to beat, or who carries its map, with the id of the enemy
        /// or dungeon to go to. When that one is closed too, what opens it comes first. Null when the place is open, or when only
        /// the story opens it.
        /// </summary>
        public (string text, string targetId)? StepTo(string id)
        {
            for (int depth = 0; depth < 12; depth++) // deeper than any chain of the game
            {
                if (Gate(id).Length == 0) return null;
                (string text, string targetId) step;
                if (GateNeeds.TryGetValue(id, out var need) && Record(need.key) < need.goal)
                    step = (need.goal == 1 ? $"First clear {need.names}" : $"First beat {need.goal} {need.names}: {Record(need.key)} of {need.goal}", need.key);
                else if (System.Array.Find(DungeonMaps, m => m.DungeonId == id) is { DungeonId: not null } map)
                    step = ($"Find the map of {map.DungeonName}: the {map.EnemyName} carries it, for sure after {MapForSure:N0} wins ({System.Math.Min(Record(map.EnemyId), MapForSure):N0} done)", map.EnemyId);
                else if (id == "starfall_summit") step = ("Find the map of the summit in the Citadel of the Black Sun", "void_citadel");
                else return null;
                string place = PlaceOf(step.targetId);
                if (place == null || Gate(place).Length == 0) return step;
                id = place;
            }
            return null;
        }

        // The area an enemy lives in, or the dungeon itself.
        private string PlaceOf(string targetId) => database == null ? null
            : database.Dungeons.Any(d => d != null && d.Id == targetId) ? targetId
            : database.CombatAreas.FirstOrDefault(a => a != null && a.Enemies.Any(e => e != null && e.Id == targetId))?.Id;

        /// <summary>Gives the map of the dungeon where this enemy is the boss, if it has one.</summary>
        public void ShowTheWayTo(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId)) return;
            foreach (var map in DungeonMaps)
                if (database.Dungeons.Any(d => d != null && d.Id == map.DungeonId && d.Waves.LastOrDefault()?.Enemy?.Id == enemyId)) Records[MapRecordId(map.DungeonId)] = 1;
        }

        private static string MapRecordId(string dungeonId) => dungeonId + "_map";

        private bool IsMapMissing(string dungeonId) => Record(dungeonId) <= 0 && Record(MapRecordId(dungeonId)) <= 0;

        /// <summary>The map this area enemy can still drop, or an empty string when none is needed.</summary>
        public string MapHint(CombatEnemyDefinition enemy)
        {
            if (enemy == null) return "";
            foreach (var map in DungeonMaps)
                if (map.EnemyId == enemy.Id && IsMapMissing(map.DungeonId))
                    return $"{map.DungeonName} map · {DungeonMapOdds} each win, {MapWins(enemy.Id)}";
            return "";
        }

        /// <summary>A dungeon's map was found: its id and its name.</summary>
        public event System.Action<string, string> MapFound;

        private void TellMap(string dungeonId, string dungeonName)
        {
            away?.Maps.Add(dungeonName);
            MapFound?.Invoke(dungeonId, dungeonName);
        }

        private string DiscoverDungeonMap(CombatEnemyDefinition enemy)
        {
            foreach (var map in DungeonMaps)
            {
                if (map.EnemyId != enemy.Id || !IsMapMissing(map.DungeonId)) continue;
                if (Record(enemy.Id) < MapForSure && Random.Range(0, DungeonMapRollSize) != 0) break;
                Records[MapRecordId(map.DungeonId)] = 1;
                TellMap(map.DungeonId, map.DungeonName);
                return $" Discovered the {map.DungeonName} map!";
            }
            return "";
        }

        /// <summary>Areas, enemies and dungeons check the level of the style used, so Defence 90 with Ranged 1 gets nowhere.</summary>
        public bool CanEnter(int requiredLevel, string style) => StyleLevel(style) >= requiredLevel;
        public int StyleLevel(string style) => skills.GetLevel(ValidStyle(style));
        public static string StyleName(string style) => style == "ranged" ? "Ranged" : style == "magic" ? "Magic" : "Melee";
        /// <summary>The highest of the combat skills. Charms, quests and the merchant still go by this.</summary>
        public int CombatLevel => CombatLevelFor(skills);

        public static int CombatLevelFor(PlayerSkills skills) => Mathf.Max(skills.GetLevel("melee"), skills.GetLevel("ranged"), skills.GetLevel("magic"), skills.GetLevel("defence"));

        /// <summary>What a potion heals, with the Bakery's bonus: the one number for drinking and for the "you'd last" estimate.</summary>
        private int PotionHealing(ItemDefinition potion) => potion.HealingAmount + potion.HealingAmount * ((HealBonusPercent?.Invoke() ?? 0) + GearSum(GearPerk.PotionHeal)) / 100;

        /// <summary>
        /// How long the player can keep fighting the current enemy before falling, on average: what gets past block,
        /// evasion and barrier, the health got back between fights, and the potions in the bank. Infinity when the fight can be held for good.
        /// </summary>
        public double EstimatedSecondsToFall
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return double.PositiveInfinity;
                double crushes = CrushesPerHour(CurrentEnemy, ActiveSkillId, activeDungeon);
                double byPotions = SecondsByPotions(playerHealth);
                return crushes > 0 ? System.Math.Min(byPotions, 3600 / crushes) : byPotions;
            }
        }

        // The same without crushing blows.
        private double SecondsByPotions(int health)
        {
            double fightSeconds = EstimatedFightSeconds;
            double damagePerFight = EstimatedDamagePerFight;
            double lossPerSecond = (damagePerFight - EstimatedRecoveryPerFight) / (fightSeconds + RespawnDelaySeconds);
            if (lossPerSecond <= 0.0001)
            {
                // It holds on average. Without a potion, or with a weak one, a row of blows that get through can still be the end.
                double falls = activeDungeon != null ? 0 : FallsPerHour(NextPotion, CurrentEnemy, ActiveSkillId);
                return falls > RiskAnHour ? 3600 / falls : double.PositiveInfinity;
            }

            return SecondsWithPotions(System.Math.Max(1, health), lossPerSecond);
        }

        /// <summary>A fight that lasts this long is called held.</summary>
        private const double HeldSeconds = 24 * 3600;

        /// <summary>The health one fight gives back: the rest after a win and what special attacks heal.</summary>
        private double EstimatedRecoveryPerFight =>
            RecoveryAfterWin + Forecast.Healed;

        /// <summary>The words for how long potions last here: about a night, some hours, and hardly any time.</summary>
        private const double NightHeld = 9 * 3600, AWhile = 3600, NotLong = 300;

        /// <summary>A short plain line on how long the player would last here, for the pace estimate. In words: how many potions a fight takes is for the player to find out.</summary>
        public string SurvivalText
        {
            get
            {
                if (CanBeCrushedHere) return CrushingText;
                if (PotionTooWeak) return TooWeakNow();
                double seconds = EstimatedSecondsToFall;
                if (double.IsInfinity(seconds) || seconds >= HeldSeconds) return "You can hold out here.";
                bool withPotions = NextPotion != null;
                bool old = !withPotions && (activeDungeon != null ? IsLostByOldArmour(activeDungeon, ActiveSkillId) : IsLostByOldArmour(CurrentEnemy, ActiveSkillId));
                if (seconds >= NightHeld) return withPotions ? "Your potions should last you a night here." : "You can hold out here for a night.";
                if (seconds >= AWhile) return withPotions ? "Your potions last a good while here, but not for a night." : "You can hold out here for a while.";
                string soon = seconds < NotLong ? "You won't last long here." : withPotions ? "Your potions will soon run out here." : "You won't last an hour here.";
                string guard = GuardAdvice(ActiveSkillId, CurrentEnemy);
                return $"{(old ? OldArmourText + " " : "")}{soon}{(withPotions || old ? "" : " You have no potions ready.")}{(guard.Length > 0 ? " " + guard : "")}";
            }
        }

        /// <summary>Share of the next hour the player is expected to still be standing, from 0 to 1.</summary>
        private double HourShareStanding => System.Math.Min(1.0, EstimatedSecondsToFall / 3600.0);

        /// <summary>Approximate defeats in the next hour against the current enemy, counting only the time the player lasts.</summary>
        public double EstimatedKillsPerHour
        {
            get
            {
                if (!IsActive || CurrentEnemy == null) return 0;
                return 3600.0 * Pace.wins / Pace.seconds * HourShareStanding;
            }
        }

        /// <summary>Approximate current combat XP rate, including the same bonuses used by the combat loop.</summary>
        public double EstimatedXpPerHour(string skillId)
        {
            if (!IsActive || CurrentEnemy == null) return 0;
            var pace = Pace;
            return (skillId == "defence" ? pace.defence : skillId == ActiveSkillId ? pace.style : 0) / pace.wins * EstimatedKillsPerHour;
        }

        private (DungeonDefinition dungeon, string style, int hit, float every, int evasion, int specials, int level, int bonus, int defenceBonus, bool rule, Stance stance) paceFor;
        private (int wins, double seconds, double style, double defence) pace;

        /// <summary>Wins, seconds and XP of what repeats here: one enemy in an area, a whole run in a dungeon, or its boss alone would promise far too much.</summary>
        private (int wins, double seconds, double style, double defence) Pace
        {
            get
            {
                if (activeDungeon == null) return (1, EstimatedFightSeconds + RespawnDelaySeconds, StyleXpPerWin, DefenceXpPerWin);
                var fought = CurrentEnemy;
                try
                {
                    CurrentEnemy = activeDungeon.Waves[0].Enemy;
                    var key = (activeDungeon, ActiveSkillId, PlayerDamage(), PlayerAttackInterval, EvasionPercent, Specials.Version, skills.GetLevel(ActiveSkillId), CombatXpBonusPercent, CombatXpBonusFor("defence"),
                        Biting(BossRules.Of(activeDungeon), ActiveSkillId) != null, StanceOf(ActiveSkillId));
                    if (key.Equals(paceFor)) return pace;
                    paceFor = key;
                    pace = default;
                    foreach (var wave in activeDungeon.Waves)
                    {
                        CurrentEnemy = wave.Enemy; // the estimates are about the current enemy
                        pace.wins += wave.Count;
                        pace.seconds += wave.Count * (EstimatedFightSeconds + RespawnDelaySeconds);
                        pace.style += wave.Count * StyleXpPerWin;
                        pace.defence += wave.Count * DefenceXpPerWin;
                    }
                    return pace;
                }
                finally { CurrentEnemy = fought; }
            }
        }

        private double StyleXpPerWin => System.Math.Round(StyleXpPerDefeat * (100.0 + CombatXpBonusPercent) / 100.0, System.MidpointRounding.AwayFromZero);

        private double DefenceXpPerWin
        {
            get
            {
                int bonus = CombatXpBonusFor("defence");
                int attacksBeforeDefeat = Mathf.Max(0, Mathf.CeilToInt(EstimatedFightSeconds / CurrentEnemy.AttackInterval) - 1);
                return BoostXp(DefenceXpPerEnemyAttack, bonus) * attacksBeforeDefeat + BoostXp(DefenceXpPerDefeat, bonus)
                    + BoostXp(XpForWithstanding(CurrentEnemy, ActiveSkillId), bonus) * BossMoves.HeavyBlows(CurrentEnemy, attacksBeforeDefeat);
            }
        }

        public bool StartAreaCombat(CombatAreaDefinition area, CombatEnemyDefinition enemy, string skillId)
        {
            if (area == null || enemy == null) return false;
            if (!area.Enemies.Contains(enemy)) { LastMessage = "That enemy is not part of this area."; Changed?.Invoke(); return false; }
            string style = ValidStyle(skillId);
            if (!CanEnter(area.RequiredLevel, style)) { LastMessage = $"This area needs {StyleName(style)} level {area.RequiredLevel}."; Changed?.Invoke(); return false; }
            if (!CanEnter(enemy.Level, style)) { LastMessage = $"This enemy needs {StyleName(style)} level {enemy.Level}."; Changed?.Invoke(); return false; }
            if (Gate(area.Id) is { Length: > 0 } gate) { LastMessage = gate; Changed?.Invoke(); return false; }
            if (!FlushPendingLoot()) { LastMessage = "Free a bank slot to collect your pending combat loot first."; Changed?.Invoke(); return false; }
            if (!HasRequiredWeapon(style) && !PutOnWeapon(style)) { LastMessage = WeaponPlaces.Needed(database, style); Changed?.Invoke(); return false; }
            runner?.Stop();
            activeArea = area; activeDungeon = null; ActiveSkillId = ValidStyle(skillId);
            IsDead = false; LastDeathXpLoss = 0; LastDeathSkillId = null; playerHealth = PlayerMaximumHealth;
            queuedRespawnEnemy = null; enemyRespawnRemaining = 0; potionCooldown = 0;
            SpawnEnemy(enemy); IsActive = true; LastMessage = $"Fighting {enemy.DisplayName} in {area.DisplayName}.";
            LastFight = (ActiveSkillId, enemy, null);
            Goals?.Started(WorkGoals.FightId(enemy.Id));
            Changed?.Invoke(); return true;
        }

        public bool StartDungeon(DungeonDefinition dungeon, string skillId)
        {
            if (dungeon == null || dungeon.Waves.Count == 0 || dungeon.Chest == null) return false;
            if (WhyNotDungeon(dungeon, skillId) is { Length: > 0 } why) { LastMessage = why; Changed?.Invoke(); return false; }
            FlushPendingLoot(); // there is room for all of it
            runner?.Stop();
            EnterDungeon(dungeon, skillId);
            Haul = NewHaul(dungeon);
            Goals?.Started(WorkGoals.DungeonId(dungeon.Id));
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
            if (!HasRequiredWeapon(ActiveSkillId)) { LastMessage = WeaponPlaces.Needed(database, ActiveSkillId); Changed?.Invoke(); return; }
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
            if (IsStandingStill(ref deltaSeconds)) return;
            foughtSeconds += deltaSeconds;
            // Counted to the end of this step: below zero means that the wait ended that long before it.
            potionCooldown = System.Math.Max(0, potionCooldown) - deltaSeconds;
            if (enemyHealth <= 0)
            {
                if (queuedRespawnEnemy == null) return;
                float waited = enemyRespawnRemaining;
                enemyRespawnRemaining = Mathf.Max(0, enemyRespawnRemaining - deltaSeconds);
                if (enemyRespawnRemaining > 0) return;
                var returningEnemy = queuedRespawnEnemy;
                queuedRespawnEnemy = null;
                SpawnEnemy(returningEnemy);
                LastMessage = RuleHere is { } rule ? $"{returningEnemy.DisplayName} is here. {rule.Name}: {rule.Text}" : $"{returningEnemy.DisplayName} returned. Fight on.";
                Changed?.Invoke();
                // The time left over after the wait goes to the fight, so a long step loses nothing.
                deltaSeconds -= waited;
                if (deltaSeconds <= 0) return;
                potionCooldown = System.Math.Max(potionCooldown, -deltaSeconds); // nothing was drunk while nobody was there
            }
            if (!HasRequiredWeapon(ActiveSkillId)) { Stop(); return; }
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
                    int hit = PlayerDamage() * LuckyHits(ActiveSkillId, unlucky ? neverLucky : rollBelow);
                    enemyHealth -= Moves.IsHard ? Mathf.Max(1, Mathf.RoundToInt((float)(hit * Moves.HitThrough()))) : hit;
                    Hit?.Invoke(true);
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

        /// <summary>Writes the stances and the fight that is running, so it can carry on after a restart.</summary>
        public void SaveFight(SaveData data)
        {
            SaveStances(data);
            data.onlyWornPotion = !OtherPotions;
            data.lastFightStyle = LastFight.style;
            data.lastFightEnemyId = LastFight.enemy?.Id;
            data.lastFightDungeonId = LastFight.dungeon?.Id;
            if (!IsActive || CurrentEnemy == null) return;
            data.fightStyle = ActiveSkillId;
            data.fightAreaId = activeArea?.Id;
            data.fightDungeonId = activeDungeon?.Id;
            data.runHaul = activeDungeon != null && Haul != null ? Haul : new Save.RunHaul();
            data.fightEnemyId = CurrentEnemy.Id;
            data.fightWave = waveIndex;
            data.fightEnemiesLeft = enemiesLeftInWave;
            data.fightHealth = playerHealth;
            data.fightAwaitingRespawn = IsEnemyRespawning;
            data.fightGolden = IsGolden || goldenNext != null;
        }

        /// <summary>Puts the saved stances back and, when a fight was running, carries on with it. False if there was none
        /// or it can no longer be fought (a changed level, a missing weapon).</summary>
        public bool RestoreFight(SaveData data)
        {
            RestoreStances(data);
            OtherPotions = !data.onlyWornPotion;
            RestoreLastFight(data);
            if (database == null || string.IsNullOrEmpty(data.fightStyle)) return false;
            string style2 = ValidStyle(data.fightStyle);
            CombatEnemyDefinition enemy;
            CombatAreaDefinition area = null;
            DungeonDefinition dungeon = null;
            if (!string.IsNullOrEmpty(data.fightDungeonId))
            {
                dungeon = database.Dungeons.FirstOrDefault(d => d != null && d.Id == data.fightDungeonId);
                if (dungeon == null || data.fightWave < 0 || data.fightWave >= dungeon.Waves.Count) return false;
                enemy = dungeon.Waves[data.fightWave].Enemy;
                if (!CanEnter(dungeon.RecommendedLevel, style2)) return false;
            }
            else
            {
                area = database.CombatAreas.FirstOrDefault(a => a != null && a.Id == data.fightAreaId);
                enemy = area?.Enemies.FirstOrDefault(e => e != null && e.Id == data.fightEnemyId);
                if (enemy == null || !CanEnter(area.RequiredLevel, style2) || !CanEnter(enemy.Level, style2)) return false;
            }
            if (!HasRequiredWeapon(style2)) return false;
            activeArea = area; activeDungeon = dungeon; ActiveSkillId = style2;
            LastFight = (style2, dungeon != null ? null : enemy, dungeon);
            if (dungeon != null) Haul = data.runHaul?.dungeonId == dungeon.Id ? data.runHaul : NewHaul(dungeon);
            IsDead = false; LastDeathXpLoss = 0; LastDeathSkillId = null;
            queuedRespawnEnemy = null; enemyRespawnRemaining = 0; potionCooldown = 0;
            if (dungeon != null)
            {
                waveIndex = data.fightWave;
                enemiesLeftInWave = Mathf.Clamp(data.fightEnemiesLeft, 1, dungeon.Waves[waveIndex].Count);
            }
            playerHealth = Mathf.Clamp(data.fightHealth, 1, PlayerMaximumHealth);
            goldenNext = data.fightGolden ? enemy.Id : null;
            SpawnEnemy(enemy, trackEncounter: data.fightAwaitingRespawn || data.statistics == null || data.version < SaveData.StatisticsVersion);
            IsActive = true;
            LastMessage = $"Fighting {enemy.DisplayName} in {ActiveLocationName}.";
            return true;
        }

        /// <summary>
        /// Runs the running fight for the time the player was away, by the same rules as live play, just in coarse steps.
        /// It stops when the player falls, the bank is full or a dungeon is finished and not run again. Falling while away costs no XP and no
        /// gear: the fight just ends. Returns null when no fight was running.
        /// </summary>
        public CombatAwayReport SimulateAway(double seconds, IReadOnlyList<(double at, System.DateTime day)> midnights = null, System.Action<System.DateTime> newDay = null)
        {
            if (!IsActive || CurrentEnemy == null || seconds <= 0) return null;
            var report = new CombatAwayReport
            {
                Style = ActiveSkillId, Location = ActiveLocationName, EnemyName = CurrentEnemy.DisplayName,
                IsDungeon = activeDungeon != null, Chest = activeDungeon?.Chest,
            };
            string ammoId = ActiveSkillId == "ranged" ? equipment?.GetItemId("ranged", EquipmentSlot.Ammo) : null;
            report.WornPotion = RunPotion;
            long ammoBefore = string.IsNullOrEmpty(ammoId) ? 0 : inventory.Count(ammoId);
            long styleXpBefore = skills.GetXp(ActiveSkillId), defenceXpBefore = skills.GetXp("defence");
            report.StyleLevelBefore = skills.GetLevel(ActiveSkillId);
            void Kill(string _) => report.Kills++;
            void AtGoal(WorkGoal goal) => report.Goal = goal;
            EnemyDefeated += Kill;
            if (Goals != null) Goals.Reached += AtGoal;
            away = report;
            stillFor = 0; // nobody sees the rest of a pause
            awayDied = false;
            double fought = 0;
            int nextDay = 0;
            try
            {
                // Two second steps keep the potion wait and the respawn pause close to live play, and 48 hours quick to run.
                while (fought < seconds && IsActive)
                {
                    if (midnights != null && nextDay < midnights.Count && fought >= midnights[nextDay].at)
                    {
                        // A new day may hand out ammunition: it was not saved by fighting less.
                        long ammo = string.IsNullOrEmpty(ammoId) ? 0 : inventory.Count(ammoId);
                        newDay?.Invoke(midnights[nextDay++].day);
                        if (!string.IsNullOrEmpty(ammoId)) ammoBefore += inventory.Count(ammoId) - ammo;
                    }
                    float step = (float)System.Math.Min(AwayStepSeconds, seconds - fought);
                    Tick(step);
                    fought += step;
                }
            }
            finally { EnemyDefeated -= Kill; away = null; if (Goals != null) Goals.Reached -= AtGoal; }
            report.SecondsFought = fought;
            report.Stop = awayDied ? CombatAwayStop.Defeated
                : IsActive ? CombatAwayStop.StillFighting
                : pendingLoot.Count > 0 ? CombatAwayStop.BankFull
                : report.Goal != null ? report.Goal.why != null ? CombatAwayStop.PotionsLow : CombatAwayStop.GoalReached
                : CurrentEnemy == null && report.IsDungeon ? CombatAwayStop.DungeonCleared
                : CombatAwayStop.Stopped;
            report.StyleXp = skills.GetXp(report.Style) - styleXpBefore;
            report.DefenceXp = skills.GetXp("defence") - defenceXpBefore;
            report.StyleLevelAfter = skills.GetLevel(report.Style);

            if (!string.IsNullOrEmpty(ammoId)) report.AmmoUsed = (database.FindItem(ammoId), ammoBefore - inventory.Count(ammoId));
            if (report.Stop != CombatAwayStop.StillFighting) report.EnemyName = CurrentEnemy?.DisplayName ?? report.EnemyName;
            return report;
        }

        public const float AwayStepSeconds = 2f;

        internal void RestoreLoot(ItemDefinition item, int quantity)
        {
            if (item != null && quantity > 0) pendingLoot.Add(new CombatLootResult(item, quantity));
        }

        private string ValidStyle(string id) => id == "ranged" || id == "magic" ? id : "melee";

        // Bows and staffs have no fight without one, so the best weapon in the bank goes on by itself.
        private bool PutOnWeapon(string style)
        {
            var best = inventory?.Slots.Select(id => database?.FindItem(id))
                .Where(i => i != null && i.CombatPower > 0 && i.EquipmentSkillId == style && i.Fits(style, EquipmentSlot.Tool) && i.RequiredSkillLevel <= EquipLevel(style, i))
                .OrderByDescending(i => i.CombatPower).FirstOrDefault();
            return best != null && TryEquipItem(style, EquipmentSlot.Tool, best) && HasRequiredWeapon(style);
        }

        private bool HasRequiredWeapon(string style)
        {
            if (style == "melee") return true; // unarmed melee is the entry-level fallback
            var weapon = database?.FindItem(equipment?.GetItemId(style, EquipmentSlot.Tool));
            return weapon != null && weapon.Fits(style, EquipmentSlot.Tool) && weapon.CombatPower > 0
                && (style != "magic" || weapon.EquipmentSkillId == "magic");
        }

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
            LastMessage = $"Auto-used {potion.DisplayName} · restored {heal} HP." + (uses > 1 ? " A second one boiled away." : "");
            return true;
        }

        /// <summary>The player asks for a potion now. Same potion, same wait as the automatic one. Says what happened.</summary>
        public string DrinkNow()
        {
            if (NextPotion is not { } potion) return "You have no potion ready. Put one in the potion slot on a combat page.";
            if (playerHealth <= 0) return "You can not drink now.";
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

        public string LastDeathItemId { get; private set; }

        public void Respawn()
        {
            if (!IsDead) return;
            IsDead = false;
            playerHealth = PlayerMaximumHealth;
            CurrentEnemy = queuedRespawnEnemy = null;
            EndForm();
            activeDungeon = null;
            activeArea = null;
            playerAttackTimer = enemyAttackTimer = enemyRespawnRemaining = 0;
            LastMessage = "You are back on your feet. Choose a fight when you are ready.";
            Changed?.Invoke();
        }

        private int DeathLoss => System.Math.Max(0, DeathLossPercent?.Invoke() ?? TownBonuses.DeathLossBasePercent);

        /// <summary>
        /// High levels take a day and more, so a share of the level alone would cost most of a night. A fall never takes more
        /// than two hours of the same fight, and less with a Chapel.
        /// </summary>
        private long MostXpLostInAFall =>
            (long)(Pace.style / Pace.seconds * 3600 * MostHoursLostInAFall * DeathLoss / TownBonuses.DeathLossBasePercent);
        public const double MostHoursLostInAFall = 2;

        private void Die(string enemyName)
        {
            if (IsDead) return;
            if (trial) { trialFalls++; playerHealth = PlayerMaximumHealth; return; } // only counted: the run is played to its end
            if (activeDungeon != null) Goals?.Clear(WorkGoals.DungeonId(activeDungeon.Id)); // a fall ends the runs
            if (away != null)
            {
                // Falling while away only ends the fight: nothing is lost, and Resume starts the same fight again.
                awayDied = true;
                IsActive = false;
                playerHealth = PlayerMaximumHealth;
                enemyHealth = CurrentEnemy != null ? CurrentEnemy.MaximumHealth : 0;
                playerAttackTimer = enemyAttackTimer = 0;
                StartOver();
                away.Crushed = WasCrushed;
                LastMessage = $"You were defeated by {enemyName} while you were away. Nothing was lost. {WhatWasMissing}".TrimEnd();
                Changed?.Invoke();
                return;
            }
            long mostLost = MostXpLostInAFall; // worked out while the fight still counts as running
            playerHealth = 0;
            IsActive = false;
            IsDead = true;
            LastDeathSkillId = ActiveSkillId;
            long currentXp = skills.GetXp(ActiveSkillId);
            long levelProgress = currentXp - XpTable.XpForLevel(skills.GetLevel(ActiveSkillId));
            LastDeathXpLoss = System.Math.Min(mostLost, (System.Math.Max(0L, levelProgress) * DeathLoss + 99) / 100);
            LastDeathItemId = null;
            // A newcomer can't lose a worn item: that is how the first sword used to vanish.
            if (equipment != null && skills.GetLevel(ActiveSkillId) >= ItemSafeLevel && Random.Range(0, 5) == 0)
            {
                var candidates = equipment.All.Where(entry => entry.slot != EquipmentSlot.Potion && entry.slot != EquipmentSlot.Ammo &&
                    (entry.skillId == ActiveSkillId || entry.skillId == "combat" || (ActiveSkillId == "melee" && entry.skillId == "defence" && entry.slot == EquipmentSlot.Tool))).ToList();
                if (candidates.Count > 0)
                {
                    var lost = candidates[Random.Range(0, candidates.Count)];
                    // A legendary piece is never lost. When the dice pick one, nothing is, so the other pieces are in no more danger.
                    if (database?.FindItem(lost.itemId)?.GearRarity != GearRarity.Legendary)
                    {
                        LastDeathItemId = lost.itemId;
                        equipment.DestroyEquipped(lost.skillId, lost.slot);
                    }
                }
            }
            if (LastDeathXpLoss > 0) skills.SetXp(ActiveSkillId, currentXp - LastDeathXpLoss);
            LastMessage = $"You were defeated by {enemyName}. {WhatWasMissing}".TrimEnd();
            Died?.Invoke(LastDeathXpLoss, LastDeathSkillId);
            Changed?.Invoke();
        }

        /// <summary>One hint after a fall: the crushing blow, the potions that ran out, or what helps against the boss.</summary>
        private string WhatWasMissing => WasCrushed ? CrushedText : string.Join(" ", new[] { NextPotion != null ? "" : RunPotion == null ? "Your potion slot was empty." : "You had no potions left, and the fight was not over.", RuleAdvice, CurrentEnemy != null ? GuardAdvice(ActiveSkillId, CurrentEnemy) : "" }.Where(t => !string.IsNullOrEmpty(t)));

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
            (database?.FindItem(equipment?.GetItemId("ranged", EquipmentSlot.Tool))?.IsCrossbow ?? false);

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

        private int DefenceXpPerEnemyAttack => XpOfABlow(CurrentEnemy) * (Guarding ? 2 : 1) + (UsesShield(ActiveSkillId) ? 1 : 0);
        private int DefenceXpPerDefeat => DefenceXpFor(StanceOf(ActiveSkillId));
        private int StyleXpPerDefeat => StyleXpFor(StanceOf(ActiveSkillId));
        private int DefenceXpFor(Stance stance) => Mathf.Max(1, CurrentEnemy.ExperienceReward * GuardRules.DefenceXpPercent(stance) / 100);
        private int StyleXpFor(Stance stance) => Mathf.Max(1, CurrentEnemy.ExperienceReward * GuardRules.StyleXpPercent(stance) / 100);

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

        /// <summary>XP bonus of the active style's gear (rings included) plus the equipped necklace or charm.</summary>
        private int CombatXpBonusPercent => CombatXpBonusFor(ActiveSkillId);

        private int CombatXpBonusFor(string skillId, bool reward = false)
        {
            int bonus = equipment?.SkillXpBonusPercent(skillId, database) ?? 0;
            // The shield's Defence XP goes with using it.
            if (skillId == "defence" && !UsesShield(ActiveSkillId)) bonus -= EquippedShield?.SkillXpBonusPercent ?? 0;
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
                var weapon = database?.FindItem(equipment?.GetItemId(ActiveSkillId, EquipmentSlot.Tool));
                return weapon != null && weapon.Fits(ActiveSkillId, EquipmentSlot.Tool) ? weapon.CombatPower : 0;
            }
        }

        // The charm, and cloth armour that strengthens spells (forged and leather armour has no power of its own).
        private int SupportPower
        {
            get
            {
                int power = 0;
                var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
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
                if (ActiveSkillId != "ranged" || inventory == null) return null;
                var ammo = database?.FindItem(equipment?.GetItemId("ranged", EquipmentSlot.Ammo));
                if (ammo == null || skills.GetLevel("ranged") < ammo.RequiredSkillLevel || inventory.Count(ammo.Id) < 1) return null;
                return ammo.AmmoFitsWeapon(database.FindItem(equipment.GetItemId("ranged", EquipmentSlot.Tool))) ? ammo : null;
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
            var charm = database?.FindItem(equipment?.GetItemId("combat", EquipmentSlot.Charm));
            if (charm != null && charm.Fits("combat", EquipmentSlot.Charm)) guard += charm.CombatGuard;
            return guard + (UsesShield(style) ? EquippedShield.CombatGuard : 0) + (SetFor(style)?.Guard ?? 0);
        }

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
            Moves.Start(enemy);
            StartRule();
            ShowGolden(enemy);
            playerHealth = Mathf.Max(1, playerHealth == 0 ? PlayerMaximumHealth : playerHealth);
            if (trackEncounter && enemy != null) EnemyEncountered?.Invoke(CountsAs(enemy.Id));
        }

        private void OnEnemyDefeated()
        {
            string defeatedEnemyId = CountsAs(CurrentEnemy.Id);
            if (!string.IsNullOrEmpty(defeatedEnemyId)) Records[defeatedEnemyId] = Record(defeatedEnemyId) + 1;
            EnemyDefeated?.Invoke(defeatedEnemyId);
            int bonus = CombatXpBonusFor(ActiveSkillId, true);
            long xp = (long)System.Math.Round(StyleXpPerDefeat * (100 + bonus) / 100.0, System.MidpointRounding.AwayFromZero);
            int gold = GoldFor(CurrentEnemy);
            int goldBonus = (GoldBonusPercent?.Invoke(defeatedEnemyId) ?? 0) + (Upgrades?.EnemyGoldFor(ActiveSkillId) ?? 0) + GearSum(GearPerk.EnemyGold);
            if (goldBonus > 0)
            {
                goldCarry += gold * goldBonus;
                gold += goldCarry / 100;
                goldCarry %= 100;
            }
            gold = WithGoldLuck(gold);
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
                        IsActive = false;
                        queuedRespawnEnemy = null;
                        enemyRespawnRemaining = 0;
                        activeDungeon = null;
                        CurrentEnemy = null;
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
            RollEnemyDrops(defeatedEnemy);
            if (goldenLoot) BeatGolden(defeatedEnemy, gold);
            goldenLoot = false;
            if (activeArea != null) RollGolden(defeatedEnemy);
            if (activeArea != null) LastMessage += DiscoverDungeonMap(defeatedEnemy);
            if (activeArea != null && Goals?.Count(WorkGoals.FightId(defeatedEnemyId), 1) == true) StopAtGoal(defeatedEnemyId);
            if (runsOver != null) Goals.Finish(runsOver.id);
            Changed?.Invoke();
        }

        private void RollEnemyDrops(CombatEnemyDefinition enemy)
        {
            foreach (var (item, count) in RollDrops(enemy)) QueueLoot(item, count);
            if (!FlushPendingLoot() && IsActive)
            {
                IsActive = false;
                LastMessage = "Bank full · combat loot is waiting. Free a slot, then resume.";
            }
        }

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
