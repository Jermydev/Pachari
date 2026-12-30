using Pachari.Skills;
using Pachari.Localization;
using UnityEngine;

namespace Pachari.Items
{
    // Saves store the number: add new slots at the end only, and give them a number of their own.
    /// <summary>Book was the second hand of a mage, for the spell books that are gone (RetiredItems). Old saves still name it, so its number is never used again.</summary>
    public enum EquipmentSlot { Helmet, Chest, Legs, Boots, Tool, Accessory, Charm, Potion, Ring1, Ring2, Bait, Ammo, Tackle, Book = 20 }

    /// <summary>
    /// One line of a tool's catch table (a fishing rod): what can come up, its weight and the XP it gives.
    /// Weights are percents by convention; a table is normalised when rolled, so they need not add to 100.
    /// </summary>
    [System.Serializable]
    public struct CatchEntry
    {
        public ItemDefinition item;
        [Min(0)] public float weight;
        [Min(0)] public int xp;
        [Tooltip("Junk: a weak catch, shown apart from the fish.")] public bool junk;
        [Tooltip("A rare find, shown in gold.")] public bool rare;

        public CatchEntry(ItemDefinition item, float weight, int xp, bool junk = false, bool rare = false)
        { this.item = item; this.weight = weight; this.xp = xp; this.junk = junk; this.rare = rare; }
    }

    /// <summary>A catch table for one rod tier: an area's table for rods of this tier and up (to the next table).</summary>
    [System.Serializable]
    public class RodCatchTable
    {
        [Min(1)] public int rodTier = 1;
        public System.Collections.Generic.List<CatchEntry> catches = new();

        public RodCatchTable(int rodTier, System.Collections.Generic.IEnumerable<CatchEntry> catches)
        { this.rodTier = rodTier; this.catches = new System.Collections.Generic.List<CatchEntry>(catches); }
    }

    /// <summary>One possible result of opening a chest: the item, its chance and how many.</summary>
    [System.Serializable]
    public struct ChestDrop
    {
        public ItemDefinition item;
        [Range(0, 100)] public float chancePercent;
        [Min(1)] public int minimum;
        [Min(1)] public int maximum;

        public ChestDrop(ItemDefinition item, float chancePercent, int minimum = 1, int maximum = 1)
        { this.item = item; this.chancePercent = chancePercent; this.minimum = Mathf.Max(1, minimum); this.maximum = Mathf.Max(this.minimum, maximum); }
    }

    /// <summary>Static data for one bank item, including its optional icon and skill-specific bonuses.</summary>
    [CreateAssetMenu(menuName = "Pachari/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Header("Item details (optional)")]
        [SerializeField] private string rarity;
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Gold value. Used for selling and for the trade fee.")]
        [SerializeField, Min(0)] private int baseValue;
        [Tooltip("Painted icon, 256 px (Art/Icons/item_<id>.png).")]
        [SerializeField] private Texture2D icon;
        [Header("Skill equipment (optional)")]
        [SerializeField] private string equipmentSkillId;
        [SerializeField] private EquipmentSlot equipmentSlot;
        [SerializeField, Range(0, 50)] private int skillXpBonusPercent;
        [SerializeField, Range(0, 40)] private int actionSpeedBonusPercent;
        [SerializeField, Range(0, 50)] private int yieldBonusPercent;
        [SerializeField, Min(1)] private int requiredSkillLevel = 1;
        [Tooltip("Tier of a tool such as a fishing rod: actions needing tier N need this tool at N or higher in the Tool slot.")]
        [SerializeField, Min(0)] private int toolTier;
        [Tooltip("For a rod: seconds between bites. Better rods wait longer for bigger fish.")]
        [SerializeField, Min(0)] private float biteSeconds;
        [Header("Fishing bait (optional, for the Bait slot)")]
        [Tooltip("Junk weight change, in percent: -50 halves the chance of junk.")]
        [SerializeField, Range(-100, 0)] private int baitJunkPercent;
        [Tooltip("Weight change for the two best fish on the rod's table, in percent.")]
        [SerializeField, Range(0, 300)] private int baitBigFishPercent;
        [Tooltip("Weight change for rare finds, in percent.")]
        [SerializeField, Range(0, 500)] private int baitRarePercent;
        [Tooltip("How much sooner fish bite, in percent of the rod's wait.")]
        [SerializeField, Range(0, 60)] private int baitBitePercent;
        [Header("Ammo (optional, for the Ammo slot)")]
        [Tooltip("Extra damage on each shot while this ammo is loaded, in percent.")]
        [SerializeField, Range(0, 50)] private int ammoDamagePercent;
        [Header("Fillets")]
        [Tooltip("A raw fish with no recipe of its own: 1 common, 2 fine, 3 prized. A fillet recipe accepts any fish of its tier. 0 for everything else.")]
        [SerializeField, Range(0, 3)] private int filletTier;
        [Header("Consumable effects")]
        [SerializeField, Min(0)] private int healingAmount;
        [SerializeField] private string skillBuffSkillId;
        [SerializeField, Range(0, 50)] private int skillBuffXpPercent;
        [SerializeField, Range(0, 40)] private int skillBuffActionSpeedPercent;
        [SerializeField, Min(0)] private int skillBuffDurationSeconds;
        [Header("Combat stats (optional)")]
        [SerializeField, Min(0)] private int combatPower;
        [SerializeField, Min(0)] private int combatGuard;
        [SerializeField, Min(0)] private int autoPotionThresholdBonus;
        [Header("Uncommon, rare and legendary gear (optional)")]
        [SerializeField] private GearRarity gearRarity;
        [Tooltip("The set it belongs to (SkillSets), or empty.")]
        [SerializeField] private string gearSetId;
        [Tooltip("What it does besides XP, speed and yield.")]
        [SerializeField] private System.Collections.Generic.List<GearPerkAmount> gearPerks = new();

        public string Id => id;
        public string DisplayName => PachariLocalization.Get($"item.{id}", displayName);
        public string Rarity => rarity ?? "";
        public string Description => PachariLocalization.Get($"item.{id}.description", description ?? "");
        /// <summary>The gold for one; for arrows, bolts and runes, of which every hit takes one, for ten (see <see cref="PricedBy"/>).</summary>
        public int BaseValue => baseValue;
        /// <summary>The base value is for this many.</summary>
        public int PricedBy => IsAmmo ? 10 : 1;
        /// <summary>After a price: "10 gold per 10" for arrows, bolts and runes, "10 gold each" for all else.</summary>
        public string PricedWords => PricedBy > 1 ? $"per {PricedBy}" : "each";
        public double ValueEach => baseValue / (double)PricedBy;
        /// <summary>The gold for so many, whole coins only: nobody gets more by selling in small lots. It stops at the largest number.</summary>
        public long ValueOf(long count)
        {
            if (count <= 0 || baseValue <= 0) return 0;
            if (count / PricedBy > long.MaxValue / baseValue - 1) return long.MaxValue;
            return count / PricedBy * baseValue + count % PricedBy * baseValue / PricedBy;
        }
        public Texture2D Icon => icon;
        public string EquipmentSkillId => equipmentSkillId;
        public EquipmentSlot EquipmentSlot => equipmentSlot;
        /// <summary>More XP in its skill. Gear for fights gives none, whatever stands in its file: there it is worth what it does in a fight.</summary>
        public int SkillXpBonusPercent => IsForFights ? 0 : skillXpBonusPercent;
        public int ActionSpeedBonusPercent => actionSpeedBonusPercent;
        public int YieldBonusPercent => yieldBonusPercent;
        /// <summary>None for plain gear, also for the older gear whose rarity text says Rare.</summary>
        public GearRarity GearRarity => gearRarity;
        public string GearSetId => gearSetId ?? "";
        private static readonly GearPerkAmount[] NoPerks = System.Array.Empty<GearPerkAmount>();
        public System.Collections.Generic.IReadOnlyList<GearPerkAmount> GearPerks => gearPerks != null ? (System.Collections.Generic.IReadOnlyList<GearPerkAmount>)gearPerks : NoPerks;
        /// <summary>
        /// The level a piece is made for: how strong it counts against an enemy, which set it belongs to and what it is worth. Everything that judges gear asks
        /// for this one. When somebody may put it on is another question (see <see cref="RequiredSkillLevel"/>), so one can change without the other.
        /// </summary>
        // Existing Gathering/Crafting _kit assets are the level-10 starter sets; combat gear keeps its own requirement.
        public int GearLevel => id != null && id.EndsWith("_kit", System.StringComparison.Ordinal) && !IsCombatSkill(equipmentSkillId)
            ? Mathf.Max(10, requiredSkillLevel) : Mathf.Max(1, requiredSkillLevel);
        /// <summary>From this level on it can be worn. The boots, legs and helmet of a set come a little before its body (see <see cref="ArmourSteps"/>).</summary>
        public int RequiredSkillLevel => equipmentSkillId == "defence" && IsBodyArmour(equipmentSlot) ? ArmourSteps.WornFrom(equipmentSlot, GearLevel) : GearLevel;
        public int ToolTier => Mathf.Max(0, toolTier);
        /// <summary>A fishing rod: a tool with a tier and a wait between bites.</summary>
        public bool IsFishingRod => equipmentSlot == EquipmentSlot.Tool && toolTier > 0 && biteSeconds > 0;
        [Header("Chest (optional): opened from the bank")]
        [Tooltip("What opening one can give; the chances add up to 100.")]
        [SerializeField] private System.Collections.Generic.List<ChestDrop> chestLoot = new();
        [Tooltip("How many times the loot is rolled per chest.")]
        [SerializeField, Min(1)] private int chestRolls = 1;
        private static readonly ChestDrop[] NoLoot = System.Array.Empty<ChestDrop>();
        public System.Collections.Generic.IReadOnlyList<ChestDrop> ChestLoot =>
            chestLoot != null ? (System.Collections.Generic.IReadOnlyList<ChestDrop>)chestLoot : NoLoot;
        public bool IsChest => ChestLoot.Count > 0;
        public int ChestRolls => Mathf.Max(1, chestRolls);

        /// <summary>True when the bank holds one and can take any result of every roll.</summary>
        public bool CanOpenChest(Inventory bank)
        {
            if (!IsChest || bank == null || bank.Count(id) < 1) return false;
            // Opening the last one frees its slot. Each roll may need a new slot of its own.
            int freed = bank.Count(id) == 1 ? 1 : 0;
            int newKinds = 0;
            foreach (var drop in ChestLoot)
                if (drop.item != null && bank.NeedsNewSlot(drop.item.Id)) newKinds++;
            return newKinds == 0 || bank.UsedSlots - freed + System.Math.Min(newKinds, ChestRolls) <= bank.Capacity;
        }

        /// <summary>Opens one chest: rolls the loot <see cref="ChestRolls"/> times and banks the results.</summary>
        public System.Collections.Generic.List<(ItemDefinition item, int count)> OpenChest(Inventory bank, System.Random random)
        {
            var results = new System.Collections.Generic.List<(ItemDefinition, int)>();
            if (!CanOpenChest(bank) || !bank.TryRemove(id, 1)) return results;
            for (int roll = 0; roll < ChestRolls; roll++)
            {
                double ticket = random.NextDouble() * 100.0;
                foreach (var drop in ChestLoot)
                {
                    if (drop.item == null) continue;
                    ticket -= drop.chancePercent;
                    if (ticket >= 0) continue;
                    int count = random.Next(drop.minimum, drop.maximum + 1);
                    if (bank.Add(drop.item.Id, count)) results.Add((drop.item, count));
                    break;
                }
            }
            return results;
        }        /// <summary>A rod's wait between bites, in seconds (0: the cast action's own time).</summary>
        public float BiteSeconds => Mathf.Max(0, biteSeconds);
        public bool IsBait => equipmentSlot == EquipmentSlot.Bait && IsEquipment;
        public int BaitJunkPercent => Mathf.Clamp(baitJunkPercent, -100, 0);
        public int BaitBigFishPercent => Mathf.Max(0, baitBigFishPercent);
        public int BaitRarePercent => Mathf.Max(0, baitRarePercent);
        public int BaitBitePercent => Mathf.Clamp(baitBitePercent, 0, 60);
        /// <summary>What a bait does, in a few words: "−50% junk · bites 25% sooner".</summary>
        public string BaitEffectText
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                if (BaitBitePercent > 0) parts.Add($"bites {BaitBitePercent}% sooner");
                if (BaitBigFishPercent > 0) parts.Add($"+{BaitBigFishPercent}% best fish");
                if (BaitRarePercent > 0) parts.Add($"+{BaitRarePercent}% rare finds");
                if (BaitJunkPercent < 0) parts.Add($"{BaitJunkPercent}% junk".Replace("-", "−"));
                return string.Join(" · ", parts);
            }
        }
        public int HealingAmount => Mathf.Max(0, healingAmount);
        public int FilletTier => Mathf.Clamp(filletTier, 0, 3);
        public string SkillBuffSkillId => skillBuffSkillId ?? "";
        public int SkillBuffXpPercent => Mathf.Max(0, skillBuffXpPercent);
        public int SkillBuffActionSpeedPercent => Mathf.Max(0, skillBuffActionSpeedPercent);
        public int SkillBuffDurationSeconds => Mathf.Max(0, skillBuffDurationSeconds);
        public bool HasSkillBuff => !string.IsNullOrEmpty(SkillBuffSkillId) && SkillBuffDurationSeconds > 0 &&
                                    (SkillBuffXpPercent > 0 || SkillBuffActionSpeedPercent > 0);
        public int CombatPower => combatPower;
        /// <summary>Crossbows shoot slower than bows, and each bolt hits harder.</summary>
        public bool IsCrossbow => equipmentSlot == EquipmentSlot.Tool && id != null && id.EndsWith("_crossbow", System.StringComparison.Ordinal); // asked several times with every shot, and only Ordinal is quick
        public const float CrossbowIntervalMultiplier = 1.4f;
        // Each bolt hits 36% harder and takes 40% longer. That keeps a crossbow's damage per second within a few
        // percent of a bow of the same tier (its power is one higher).
        public const float CrossbowDamageMultiplier = 1.36f;
        /// <summary>What a hit uses up: arrows for bows, bolts for crossbows and runes for a mage's spells. Every shot and every spell of a wand takes one, a spell of a staff two.</summary>
        public bool IsAmmo => equipmentSlot == EquipmentSlot.Ammo && IsEquipment;
        public bool IsBoltAmmo => IsAmmo && id.Contains("bolt");
        public bool IsRune => IsAmmo && equipmentSkillId == "magic";
        /// <summary>The element of the spells a rune is for. Its id says it: "rune_fire_3".</summary>
        public CombatDamageType RuneElement => runeElement ??= IsRune && System.Enum.TryParse(id.Split('_')[1], true, out CombatDamageType element) ? element : CombatDamageType.Neutral;
        [System.NonSerialized] private CombatDamageType? runeElement;
        public int AmmoDamagePercent => Mathf.Max(0, ammoDamagePercent);
        /// <summary>True when this ammo is the kind the weapon shoots (arrows for a bow, bolts for a crossbow). Runes go with every weapon of a mage, and need none.</summary>
        public bool AmmoFitsWeapon(ItemDefinition weapon) => IsRune ? weapon == null || weapon.EquipmentSkillId == "magic" : IsAmmo && weapon != null && IsBoltAmmo == weapon.IsCrossbow;
        public int AutoPotionThresholdBonus => Mathf.Max(0, autoPotionThresholdBonus);
        public int CombatGuard => combatGuard;
        public bool IsEquipment => !string.IsNullOrEmpty(equipmentSkillId);
        /// <summary>Owner of gear that any skill can wear, such as rings.</summary>
        public const string AnySkill = "any";
        public bool IsForAnySkill => equipmentSkillId == AnySkill;
        public static bool IsRingSlot(EquipmentSlot slot) => slot == EquipmentSlot.Ring1 || slot == EquipmentSlot.Ring2;

        /// <summary>A shield: worn beside the metal armour, by knights only.</summary>
        public bool IsShield => equipmentSkillId == "defence" && equipmentSlot == EquipmentSlot.Tool;

        public static bool IsBodyArmour(EquipmentSlot slot) =>
            slot == EquipmentSlot.Helmet || slot == EquipmentSlot.Chest ||
            slot == EquipmentSlot.Legs || slot == EquipmentSlot.Boots;

        // The forged, tanned and woven lines all belong to Defence in the data and in saves.
        // Leatherworking generates stable material IDs in the form <animal>_leather_<piece>,
        // and Weaving <fabric>_cloth_<piece>.
        public string ArmourStyle => !IsBodyArmour(equipmentSlot) || !IsCombatSkill(equipmentSkillId)
            ? null : equipmentSkillId == "defence"
                ? (id?.Contains("_leather_") == true ? "ranged" : id?.Contains("_cloth_") == true ? "magic" : "melee")
                : equipmentSkillId;

        /// <summary>Armour and shields: the fighting style whose level they ask for ("melee"). Null for everything else.</summary>
        public string WearStyle => ArmourStyle ?? (IsShield ? "melee" : null);
        /// <summary>That class as a word ("Knight").</summary>
        public string WearStyleName => ClassName(WearStyle);

        public static string ClassName(string style) => style switch
        {
            "ranged" => "Ranger", "magic" => "Mage", "melee" or "defence" => "Knight", _ => ""
        };

        /// <summary>Rings and cloaks for fighting: owned by "combat", worn in the slots of the three styles.</summary>
        public bool IsFighterGear => equipmentSkillId == "combat" && (IsRingSlot(equipmentSlot) || equipmentSlot == EquipmentSlot.Accessory);

        // A ring fits either ring slot. Gear for any skill fits every skill's loadout, but not the
        // shared "combat" one (charms, necklaces and potions).
        public bool Fits(string skillId, EquipmentSlot slot) =>
            IsEquipment && !string.IsNullOrEmpty(skillId) &&
            (ArmourStyle != null ? ArmourStyle == (skillId == "defence" ? "melee" : skillId)
                                 : IsFighterGear ? skillId is "melee" or "ranged" or "magic"
                                 : equipmentSkillId == skillId || (IsForAnySkill && skillId != "combat")) &&
            (equipmentSlot == slot || (IsRingSlot(equipmentSlot) && IsRingSlot(slot)));

        private static bool IsCombatSkill(string skillId) => CombatSkills.Contains(skillId);
        /// <summary>Weapons, shields, armor, spell books, necklaces, cloaks and the rings of fighters. The rings for any skill are none of these.</summary>
        public bool IsForFights => equipmentSkillId == "combat" || IsCombatSkill(equipmentSkillId);

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, int newBaseValue)
        {
            id = newId;
            displayName = newName;
            baseValue = newBaseValue;
            equipmentSkillId = "";
            skillXpBonusPercent = actionSpeedBonusPercent = yieldBonusPercent = 0;
            requiredSkillLevel = 1;
            toolTier = 0;
            healingAmount = 0;
            skillBuffSkillId = "";
            skillBuffXpPercent = skillBuffActionSpeedPercent = skillBuffDurationSeconds = 0;
            combatPower = combatGuard = 0;
            ammoDamagePercent = 0;
            gearRarity = GearRarity.None; gearSetId = ""; gearPerks = new();
        }

        public void EditorInitEquipment(string newId, string newName, int newBaseValue, string skillId,
            EquipmentSlot slot, int xpPercent, int speedPercent, int yieldPercent)
        {
            EditorInit(newId, newName, newBaseValue);
            equipmentSkillId = skillId;
            equipmentSlot = slot;
            skillXpBonusPercent = xpPercent;
            actionSpeedBonusPercent = speedPercent;
            yieldBonusPercent = yieldPercent;
            requiredSkillLevel = 1;
            combatPower = combatGuard = 0;
        }

        public void EditorSetGear(GearRarity newRarity, string setId, System.Collections.Generic.IEnumerable<GearPerkAmount> perks)
        {
            gearRarity = newRarity;
            rarity = Items.GearPerks.RarityName(newRarity);
            gearSetId = setId ?? "";
            gearPerks = new System.Collections.Generic.List<GearPerkAmount>(perks ?? NoPerks);
        }
        public void EditorSetIcon(Texture2D newIcon) => icon = newIcon;
        public void EditorSetCombatStats(int power, int guard) { combatPower = Mathf.Max(0, power); combatGuard = Mathf.Max(0, guard); }
        public void EditorSetActionSpeed(int percent) => actionSpeedBonusPercent = Mathf.Max(0, percent);
        public void EditorSetHealingAmount(int amount) => healingAmount = Mathf.Max(0, amount);
        public void EditorSetFilletTier(int tier) => filletTier = Mathf.Clamp(tier, 0, 3);
        public void EditorSetRequiredSkillLevel(int level) => requiredSkillLevel = Mathf.Clamp(level, 1, XpTable.MaxLevel);
        public void EditorSetSkillBuff(string skillId, int xpPercent, int actionSpeedPercent, int durationSeconds)
        {
            skillBuffSkillId = skillId ?? "";
            skillBuffXpPercent = Mathf.Clamp(xpPercent, 0, 50);
            skillBuffActionSpeedPercent = Mathf.Clamp(actionSpeedPercent, 0, 40);
            skillBuffDurationSeconds = Mathf.Max(0, durationSeconds);
        }
        public void EditorSetValue(int value) => baseValue = Mathf.Max(0, value);
        public void EditorSetToolTier(int tier) => toolTier = Mathf.Max(0, tier);
        public void EditorSetChest(System.Collections.Generic.IEnumerable<ChestDrop> loot, int rolls)
        {
            chestLoot = new System.Collections.Generic.List<ChestDrop>(loot ?? NoLoot);
            chestRolls = Mathf.Max(1, rolls);
        }
        /// <summary>Makes this item ammo: needs the given level of the class, adds the damage percent per hit.</summary>
        public void EditorSetAmmo(int requiredLevel, int damagePercent, string skillId = "ranged")
        {
            equipmentSkillId = skillId;
            equipmentSlot = EquipmentSlot.Ammo;
            requiredSkillLevel = Mathf.Clamp(requiredLevel, 1, XpTable.MaxLevel);
            ammoDamagePercent = Mathf.Clamp(damagePercent, 0, 50);
        }
        public void EditorSetBiteSeconds(float seconds) => biteSeconds = Mathf.Max(0, seconds);
        public void EditorSetBait(int junkPercent, int bigFishPercent, int rarePercent, int bitePercent)
        {
            baitJunkPercent = junkPercent; baitBigFishPercent = bigFishPercent;
            baitRarePercent = rarePercent; baitBitePercent = bitePercent;
        }
        public void EditorSetRarity(string newRarity) => rarity = newRarity ?? "";
        public void EditorSetDescription(string text) => description = text ?? "";
#endif
    }

    /// <summary>
    /// Catch odds for a table with a bait on: the one place the game, the forecast and the fishing screen
    /// work them out, so what the player reads is what the dice use.
    /// </summary>
    public static class CatchOdds
    {
        private static readonly CatchEntry[] Empty = System.Array.Empty<CatchEntry>();

        /// <summary>The weight of line <paramref name="index"/>, changed by the bait.</summary>
        public static float Weight(System.Collections.Generic.IReadOnlyList<CatchEntry> table, int index, ItemDefinition bait)
        {
            table ??= Empty;
            if (index < 0 || index >= table.Count) return 0;
            var entry = table[index];
            if (entry.item == null) return 0;
            float weight = Mathf.Max(0, entry.weight);
            if (bait == null || !bait.IsBait) return weight;
            if (entry.junk) return weight * (100 + bait.BaitJunkPercent) / 100f;
            if (entry.rare) return weight * (100 + bait.BaitRarePercent) / 100f;
            return IsBestFish(table, index) ? weight * (100 + bait.BaitBigFishPercent) / 100f : weight;
        }

        /// <summary>True for the two biggest fish on a table (the last two fish lines).</summary>
        public static bool IsBestFish(System.Collections.Generic.IReadOnlyList<CatchEntry> table, int index)
        {
            var entry = table[index];
            if (entry.junk || entry.rare) return false;
            int fishAfter = 0;
            for (int i = index + 1; i < table.Count; i++)
                if (table[i].item != null && !table[i].junk && !table[i].rare) fishAfter++;
            return fishAfter < 2;
        }

        public static float Total(System.Collections.Generic.IReadOnlyList<CatchEntry> table, ItemDefinition bait)
        {
            float total = 0;
            if (table == null) return 0;
            for (int i = 0; i < table.Count; i++) total += Weight(table, i, bait);
            return total;
        }

        /// <summary>Chance (0-100) of line <paramref name="index"/> coming up on one cast.</summary>
        public static float Percent(System.Collections.Generic.IReadOnlyList<CatchEntry> table, int index, ItemDefinition bait)
        {
            float total = Total(table, bait);
            return total <= 0 ? 0 : Weight(table, index, bait) * 100f / total;
        }

        /// <summary>Average XP of one cast.</summary>
        public static double ExpectedXp(System.Collections.Generic.IReadOnlyList<CatchEntry> table, ItemDefinition bait)
        {
            float total = Total(table, bait);
            if (total <= 0) return 0;
            double xp = 0;
            for (int i = 0; i < table.Count; i++) xp += Weight(table, i, bait) * (double)table[i].xp;
            return xp / total;
        }

        /// <summary>Seconds between bites before speed bonuses, or <paramref name="fallback"/> for a rod without a wait.</summary>
        public static float BiteSeconds(ItemDefinition rod, ItemDefinition bait, float fallback)
        {
            float wait = rod != null && rod.BiteSeconds > 0 ? rod.BiteSeconds : fallback;
            return bait != null && bait.IsBait ? wait * (100 - bait.BaitBitePercent) / 100f : wait;
        }
    }
}