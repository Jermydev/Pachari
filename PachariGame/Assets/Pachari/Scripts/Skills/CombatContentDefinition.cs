using System.Collections.Generic;
using Pachari.Items;
using UnityEngine;

namespace Pachari.Skills
{
    /// <summary>
    /// Melee, Ranged and Magic are ways an enemy hits. What a player does is one of the three hits or the six elements (<see cref="DamageTypes"/>).
    /// The numbers are kept in the enemies, so new ones come at the end.
    /// </summary>
    public enum CombatDamageType { Melee, Ranged, Magic, Fire, Earth, Neutral, Slashing, Piercing, Blunt, Water, Ice, Lightning, Wind }

    [System.Serializable]
    public class CombatDropDefinition
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField, Range(1, 100)] private int chancePercent = 100;
        [SerializeField, Min(1)] private int minimumQuantity = 1;
        [SerializeField, Min(1)] private int maximumQuantity = 1;
        public ItemDefinition Item => item;
        public int ChancePercent => chancePercent;
        public int MinimumQuantity => minimumQuantity;
        public int MaximumQuantity => maximumQuantity;

        public CombatDropDefinition(ItemDefinition item, int chancePercent, int minimumQuantity = 1, int maximumQuantity = 1)
        {
            this.item = item;
            this.chancePercent = Mathf.Clamp(chancePercent, 1, 100);
            this.minimumQuantity = Mathf.Max(1, minimumQuantity);
            this.maximumQuantity = Mathf.Max(this.minimumQuantity, maximumQuantity);
        }
    }

    [System.Serializable]
    public class CombatEnemyDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Range(1, 99)] private int level = 1;
        [SerializeField, Min(1)] private int maximumHealth = 30;
        [SerializeField, Min(0)] private int attackDamage = 3;
        [SerializeField, Min(0)] private int armour;
        [SerializeField, Min(0)] private int magicWard;
        [SerializeField] private CombatDamageType attackType = CombatDamageType.Melee;
        [System.NonSerialized] private WeakSpot spot;
        [SerializeField, Min(0.25f)] private float attackInterval = 2.5f;
        [SerializeField, Min(0)] private int experienceReward = 25;
        [SerializeField] private bool boss;
        [SerializeField] private Texture2D icon;
        [SerializeField] private List<CombatDropDefinition> drops = new();

        public string Id => id;
        /// <summary>As the player may read it now (see StoryNames).</summary>
        public string DisplayName => Pachari.Game.StoryNames.Of(id, displayName);
        internal string WithShownName(string text)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(displayName) || DisplayName == displayName) return text;
            string written = Pachari.Game.ItemCatalog.InText(displayName), shown = Pachari.Game.StoryNames.IsHidden(id) ? "its master" : Pachari.Game.ItemCatalog.InText(DisplayName);
            // "Ghelbak, the Hob Chief, to win": the second comma belongs to the title and goes with it.
            return (written.Contains(", ") ? text.Replace(written + ",", shown) : text).Replace(written, shown);
        }
        public int Level => level;
        // Authored enemy values are the level-one baseline for that creature. Higher-level
        // variants gain 2% per level while keeping their own armor, ward, and attack profile.
        private float LevelScale => 1f + Mathf.Max(0, level - 1) * 0.02f;
        // Enemies below level 15 have less health, ramping smoothly into the full numbers, so a new character can win
        // its first fights. EarlyHealthFloor is how much of the full value an enemy of level 1 keeps.
        public const int EaseUntilLevel = 15;
        public const float EarlyHealthFloor = .5f;
        /// <summary>0 for a level 1 enemy, 1 from level 15 up, smooth in between.</summary>
        public float Maturity => Ease(0f);
        private float Ease(float floor)
        {
            if (level >= EaseUntilLevel) return 1f;
            float t = (level - 1) / (float)(EaseUntilLevel - 1);
            return floor + (1f - floor) * t * t * (3f - 2f * t);
        }
        public int MaximumHealth => Mathf.Max(1, Mathf.CeilToInt((maximumHealth * LevelScale + 26f + level * 0.6f) * Ease(EarlyHealthFloor) * DamageTypes.HealthShare(Spot.Dodge)));
        public int AttackDamage
        {
            get
            {
                if (attackDamage <= 0) return 0;
                // Ramp in the flat damage bonus through the early regions.
                float earlyBonus = Mathf.Lerp(2f, 9f, (level - 1) / 24f);
                return Mathf.CeilToInt(attackDamage * LevelScale + earlyBonus + (level - 1) * .15f);
            }
        }
        public int Armour => Mathf.Max(0, Mathf.CeilToInt(armour * LevelScale));
        public int MagicWard => Mathf.Max(0, Mathf.CeilToInt(magicWard * LevelScale));
        public CombatDamageType AttackType => attackType;
        /// <summary>What is right and wrong here and how well it dodges: its own for a raid boss or a floor of the tower, else that of its id (<see cref="WeakSpots"/>).</summary>
        public WeakSpot Spot => spot ?? WeakSpots.Of(id);
        /// <summary>The kinds that are right.</summary>
        public IReadOnlyList<CombatDamageType> WeakTo => Spot.Right;
        public float AttackInterval => attackInterval;
        public int BaseReward => Mathf.Max(0, Mathf.CeilToInt(experienceReward * LevelScale));
        public int ExperienceReward
        {
            get
            {
                float progress = Mathf.Clamp01((Level - 25) / 74f);
                return (int)System.Math.Round(BaseReward * (1 + 18 * progress * progress * progress) * FightPay.XpShare(Level));
            }
        }
        public bool IsBoss => boss;
        /// <summary>The small picture (256 pixels), for lists, tiles and cards: those of all enemies are in memory the whole time.</summary>
        public Texture2D Icon => Pachari.Game.StoryNames.Picture(id, icon);
        /// <summary>The large picture of the same name, for places that show it larger than about 120 points. It is loaded when it is asked for and gives its
        /// memory back when no page holds it any more (PictureMemory). Whoever knows beforehand what comes says so to PicturesAhead.</summary>
        public Texture2D Picture => icon == null || Pachari.Game.StoryNames.IsHidden(id) ? Icon : Pachari.Game.LargePictures.Of(PictureFile) is { } large ? large : icon;
        /// <summary>Where the large picture lies in Resources; null without a picture.</summary>
        internal string PictureFile => pictureFile ??= icon == null ? null : Pachari.Game.LargePictures.Folder + icon.name;
        [System.NonSerialized] private string pictureFile;
        public IReadOnlyList<CombatDropDefinition> Drops => drops ?? (IReadOnlyList<CombatDropDefinition>)System.Array.Empty<CombatDropDefinition>();

#if UNITY_EDITOR
        /// <summary>Its small picture (Art/Monsters); the large one is found by the same name.</summary>
        public void EditorSetIcon(Texture2D art) => (icon, pictureFile) = (art, null);
        /// <summary>The same enemy with other blows, for one place only.</summary>
        public CombatEnemyDefinition EditorWithBlows(int attack, float interval)
        {
            var copy = (CombatEnemyDefinition)MemberwiseClone();
            copy.attackDamage = attack;
            copy.attackInterval = interval;
            return copy;
        }
        /// <summary>Another enemy with the same strength.</summary>
        public CombatEnemyDefinition EditorAs(string newId, string newName, Texture2D art)
        {
            var copy = (CombatEnemyDefinition)MemberwiseClone();
            (copy.id, copy.displayName, copy.icon, copy.pictureFile) = (newId, newName, art, null);
            return copy;
        }
        /// <summary>The same enemy with another reward, which its XP and its gold are worked out from.</summary>
        public CombatEnemyDefinition EditorWithReward(int reward)
        {
            var copy = (CombatEnemyDefinition)MemberwiseClone();
            copy.experienceReward = reward;
            return copy;
        }
        public void EditorSetDrop(CombatDropDefinition entry)
        {
            drops ??= new List<CombatDropDefinition>();
            drops.RemoveAll(d => d?.Item == entry.Item);
            drops.Add(entry);
        }
#endif
        public CombatEnemyDefinition(string id, string displayName, int level, int health, int attack, int armour, int ward,
            CombatDamageType attackType, float attackInterval,
            int xp, Texture2D icon, IEnumerable<CombatDropDefinition> drops = null, bool boss = false, WeakSpot spot = null)
        {
            this.id = id; this.displayName = displayName; this.level = level; maximumHealth = health;
            attackDamage = attack; this.armour = armour; magicWard = ward; this.attackType = attackType;
            this.attackInterval = attackInterval; this.spot = spot;
            experienceReward = xp; this.icon = icon; this.drops = new List<CombatDropDefinition>(drops ?? System.Array.Empty<CombatDropDefinition>());
            this.boss = boss;
        }
    }

    [System.Serializable]
    public class CombatAreaDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Range(1, 99)] private int requiredLevel = 1;
        [SerializeField] private string description;
        [SerializeField] private List<CombatEnemyDefinition> enemies = new();
        public string Id => id;
        public string DisplayName => displayName;
        public int RequiredLevel => requiredLevel;
        public string Description => description;
        public IReadOnlyList<CombatEnemyDefinition> Enemies => enemies ?? (IReadOnlyList<CombatEnemyDefinition>)System.Array.Empty<CombatEnemyDefinition>();
        public CombatAreaDefinition(string id, string displayName, int requiredLevel, string description, IEnumerable<CombatEnemyDefinition> enemies)
        { this.id = id; this.displayName = displayName; this.requiredLevel = requiredLevel; this.description = description; this.enemies = new List<CombatEnemyDefinition>(enemies); }
#if UNITY_EDITOR
        public void EditorSetDescription(string text) => description = text ?? "";
#endif
    }

    [System.Serializable]
    public class DungeonWaveDefinition
    {
        [SerializeField] private CombatEnemyDefinition enemy;
        [SerializeField, Min(1)] private int count = 1;
        public CombatEnemyDefinition Enemy => enemy;
        public int Count => count;
        public DungeonWaveDefinition(CombatEnemyDefinition enemy, int count) { this.enemy = enemy; this.count = Mathf.Max(1, count); }
    }

    [System.Serializable]
    public class DungeonDefinition
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, Range(1, 99)] private int recommendedLevel = 1;
        [SerializeField] private string description;
        [SerializeField] private List<DungeonWaveDefinition> waves = new();
        [SerializeField] private ItemDefinition chest;
        public ItemDefinition Chest => chest;
        [SerializeField] private List<CombatDropDefinition> chestDrops = new();
        public string Id => id;
        public string DisplayName => displayName;
        public int RecommendedLevel => recommendedLevel;
        /// <summary>"Defeat Karn to win the Furnace Chest." with the name of the boss that the player may read now.</summary>
        public string Description => waves is { Count: > 0 } && waves[^1]?.Enemy is { } boss ? boss.WithShownName(description) : description;
        public IReadOnlyList<DungeonWaveDefinition> Waves => waves ?? (IReadOnlyList<DungeonWaveDefinition>)System.Array.Empty<DungeonWaveDefinition>();
        /// <summary>What waits for its pictures (see <see cref="NewMauls"/>). The most common line of the chest pays for it.</summary>
        [SerializeField] private List<CombatDropDefinition> laterChestDrops = new();
        [System.NonSerialized] private List<CombatDropDefinition> withLater;
        public IReadOnlyList<CombatDropDefinition> ChestDrops => NewMauls.IsOn && laterChestDrops is { Count: > 0 } ? withLater ??= WithLater() : WrittenChestDrops;
        /// <summary>The table without what waits. For the generators; the game asks for <see cref="ChestDrops"/>.</summary>
        public IReadOnlyList<CombatDropDefinition> WrittenChestDrops => chestDrops ?? (IReadOnlyList<CombatDropDefinition>)System.Array.Empty<CombatDropDefinition>();
        private List<CombatDropDefinition> WithLater()
        {
            var table = new List<CombatDropDefinition>(chestDrops);
            int most = 0, percent = 0;
            for (int i = 1; i < table.Count; i++) if (table[i].ChancePercent > table[most].ChancePercent) most = i;
            foreach (var drop in laterChestDrops) percent += drop.ChancePercent;
            var common = table[most];
            table[most] = new CombatDropDefinition(common.Item, common.ChancePercent - percent, common.MinimumQuantity, common.MaximumQuantity);
            table.AddRange(laterChestDrops);
            return table;
        }
        public DungeonDefinition(string id, string displayName, int recommendedLevel, string description,
            IEnumerable<DungeonWaveDefinition> waves, IEnumerable<CombatDropDefinition> chestDrops, ItemDefinition chest = null)
        {
            this.id = id; this.displayName = displayName; this.recommendedLevel = recommendedLevel;
            this.description = description; this.waves = new List<DungeonWaveDefinition>(waves);
            this.chest = chest;
            this.chestDrops = new List<CombatDropDefinition>(chestDrops);
            this.chestDrops.Sort((a, b) => b.ChancePercent.CompareTo(a.ChancePercent));
        }

#if UNITY_EDITOR
        /// <summary>Another table for the chest; everything else of the dungeon stays as it is written.</summary>
        public void EditorSetChestDrops(IEnumerable<CombatDropDefinition> drops)
        {
            chestDrops = new List<CombatDropDefinition>(drops);
            withLater = null;
        }

        /// <summary>What joins the chest once its switch is on.</summary>
        public void EditorSetLaterChestDrops(IEnumerable<CombatDropDefinition> drops)
        {
            laterChestDrops = new List<CombatDropDefinition>(drops);
            withLater = null;
        }
#endif

        // A single ticket in [0, 100). The same percentages drive the bank tooltip.
        public CombatDropDefinition RewardAt(int ticket)
        {
            if (ticket < 0 || ticket >= 100) return null;
            foreach (var drop in ChestDrops)
            {
                ticket -= drop.ChancePercent;
                if (ticket < 0) return drop;
            }
            return null;
        }

        public bool CanOpen(Inventory bank)
        {
            if (Chest == null || bank == null || bank.Count(Chest.Id) < 1) return false;
            int total = 0;
            foreach (var drop in ChestDrops)
            {
                if (drop?.Item == null || drop.Item == Chest || drop.ChancePercent < 1) return false;
                // Check every possible result before rolling. A full bank must never bias the odds.
                if (!bank.CanAdd(drop.Item.Id) && (bank.Count(Chest.Id) > 1 || bank.UsedSlots > bank.Capacity)) return false;
                total += drop.ChancePercent;
            }
            return total == 100;
        }

        public bool TryOpen(Inventory bank) => TryOpen(bank, out _);

        /// <summary>Opens one chest into the bank; found says what was in it.</summary>
        public bool TryOpen(Inventory bank, out CombatLootResult found)
        {
            found = default;
            if (!CanOpen(bank)) return false;
            var drop = RewardAt(Random.Range(0, 100));
            if (drop == null || !bank.TryRemove(Chest.Id, 1)) return false;
            found = new CombatLootResult(drop.Item, Random.Range(drop.MinimumQuantity, drop.MaximumQuantity + 1));
            if (bank.Add(drop.Item.Id, found.quantity)) return true;
            bank.PutBack(Chest.Id, 1);
            return false;
        }
    }

    [System.Serializable]
    public struct CombatLootResult
    {
        public ItemDefinition item;
        public int quantity;
        public CombatLootResult(ItemDefinition item, int quantity) { this.item = item; this.quantity = quantity; }
    }
}
