using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Localization;
using UnityEngine;

namespace Pachari.Skills
{
    [Serializable]
    public struct RecipeIngredient
    {
        public ItemDefinition item;
        [Min(1)] public int quantity;
        [Tooltip("0: exactly this item. 1 to 3: any raw fish of that fillet tier will do (common, fine, prized), and item is only the one shown.")]
        [Range(0, 3)] public int fishTier;
        [Tooltip("Wood for the Smoker: used up like the rest, but it burns below the food. The cards show it apart, and it earns no XP.")]
        public bool burns;

        public RecipeIngredient(ItemDefinition item, int quantity) { this.item = item; this.quantity = quantity; fishTier = 0; burns = false; }
        /// <summary>An ingredient that accepts any raw fish of a fillet tier; <paramref name="shown"/> is the fish drawn on the card.</summary>
        public RecipeIngredient(ItemDefinition shown, int quantity, int fishTier) { item = shown; this.quantity = quantity; this.fishTier = fishTier; burns = false; }
        /// <summary>Wood that burns below the food.</summary>
        public static RecipeIngredient Fuel(ItemDefinition wood, int quantity) => new(wood, quantity) { burns = true };

        public bool IsAnyFish => fishTier > 0;
        /// <summary>True if this item can pay for the ingredient.</summary>
        public bool Accepts(ItemDefinition other) => other != null && (other == item || (fishTier > 0 && other.FilletTier == fishTier));
        public static string TierName(int tier) => tier switch { 1 => "common", 2 => "fine", _ => "prized" };
        /// <summary>"Raw Trout", or "Any common fish" for an ingredient that takes any fish of a tier.</summary>
        public string DisplayName => item == null ? "" : fishTier > 0
            ? PachariLocalization.Get($"recipe.any_fish.{fishTier}", $"Any {TierName(fishTier)} fish") : item.DisplayName;
        /// <summary>"1 × Raw Salmon", and "Burns: 2 Cherry Logs" for the wood below it: nobody eats that.</summary>
        public string CardText => burns ? $"Burns: {quantity} {DisplayName}" : $"{quantity} × {DisplayName}";
    }

    /// <summary>An item a completion may also find, such as a worm turned up while picking herbs.</summary>
    [Serializable]
    public struct ChanceDrop
    {
        public ItemDefinition item;
        [Range(0, 100)] public float chancePercent;

        [SerializeField, Min(1)] private int minimum, maximum;
        public int Minimum => Mathf.Max(1, minimum);
        public int Maximum => Mathf.Max(Minimum, maximum);

        public ChanceDrop(ItemDefinition item, float chancePercent, int minimum = 1, int maximum = 1)
        {
            this.item = item;
            this.chancePercent = chancePercent;
            this.minimum = minimum;
            this.maximum = maximum;
        }
    }

    /// <summary>One thing a skill can do. Actions can consume recipe inputs, grant loot and award combat XP.</summary>
    [CreateAssetMenu(menuName = "Pachari/Skill Action", fileName = "Action")]
    public class SkillAction : ScriptableObject
    {
        [Tooltip("Stable save-file key. Never change it once players have saves.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private SkillDefinition skill;
        [SerializeField, Range(XpTable.MinLevel, XpTable.MaxLevel)] private int requiredLevel = 1;
        [Tooltip("Seconds for one completion.")]
        [SerializeField, Min(0.1f)] private float duration = 3f;
        [Tooltip("XP per completion.")]
        [SerializeField, Min(0)] private int xp = 5;
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;
        [Tooltip("Ingredients consumed for each completion.")]
        [SerializeField] private List<RecipeIngredient> ingredients = new();
        [Tooltip("What it takes instead once NewAnimals is on. Empty for nearly every recipe.")]
        [SerializeField] private List<RecipeIngredient> laterIngredients = new();
        [Tooltip("Optional second skill trained by this action, such as Defense in a battle.")]
        [SerializeField] private SkillDefinition secondaryXpSkill;
        [SerializeField, Min(0)] private int secondaryXp;
        [Tooltip("Extra XP in percent on top of the curve. Cooking dishes that need a farmed crop pay more, as the reward for farming. Below zero it pays less: smoked food, which needs no crops, and the great meals made from it.")]
        [SerializeField, Range(-80, 100)] private int xpBonusPercent;
        [Tooltip("Optional tab in the skill's action list, such as Health Potions. When a skill's actions use more than one, the list shows a tab per category.")]
        [SerializeField] private string category;
        [Tooltip("Tool tier needed in the skill's Tool slot (fishing rods); 0 needs no tool.")]
        [SerializeField, Min(0)] private int requiredToolTier;
        [Tooltip("Other items each completion also gives, such as the meat and feathers from a hunt. The equipment yield bonus applies to them too.")]
        [SerializeField] private List<RecipeIngredient> byproducts = new();
        [Tooltip("Each completion rolls one line of the catch table on the tool in the skill's Tool slot (fishing): the item and XP come from that line instead of this action.")]
        [SerializeField] private bool catchesFromTool;
        [Tooltip("Items each completion has a chance to find as well, rolled once per completion.")]
        [SerializeField] private List<ChanceDrop> chanceDrops = new();
        [Header("Fishing area (when catches come from the tool)")]
        [Tooltip("What a cast here can bring up, one table per rod tier: a rod uses the table of the highest tier it reaches.")]
        [SerializeField] private List<RodCatchTable> rodTables = new();
        [Tooltip("Backdrop picture in Resources/Pachari/Frontier, such as lake.")]
        [SerializeField] private string areaScene;
        [SerializeField, TextArea(1, 3)] private string areaDescription;
        [Tooltip("The rod tier this spot is meant for (the tier it needs).")]
        [SerializeField, Min(0)] private int suitedRodTier;
        [Tooltip("The water this spot is in, such as Willow Creek: its shallows and deep spot share one tile.")]
        [SerializeField] private string waterName;
        [Tooltip("The water's deep spot (needs the next rod up); otherwise its shallows.")]
        [SerializeField] private bool deepSpot;

        public string Id => id;
        public string Category => category ?? "";
        /// <summary>
        /// A one-off recipe: a relic (paid by dungeon currency, worth 20 to 50 normal crafts), the lone charm or a piece of special gear.
        /// Camp sharing never counts these, since nobody makes them again and again.
        /// </summary>
        public bool IsOneOff => IsSecretGear || Category == "Relics" || Category == "Charms" || (id != null && id.Contains(".elite_")) ||
            MakesSpecialGear;
        public const string SecretCategory = "Secret";
        public const string GlasswareCategory = "Glassware";
        public const string SmokerCategory = "Smoker";
        /// <summary>Has to be found before it can be used (see SecretRecipes).</summary>
        public bool IsSecret => Category == SecretCategory;
        /// <summary>A secret piece of gear is made once; secret meals are cooked again and again.</summary>
        public bool IsSecretGear => IsSecret && item != null && item.IsEquipment;
        /// <summary>The recipe of an uncommon piece of gear: hours of materials for one piece.</summary>
        public bool MakesSpecialGear => item != null && item.GearRarity != GearRarity.None;
        /// <summary>A bucket of sand or water: goods for Alchemy, quick to get, without a price and with next to no XP.</summary>
        public bool IsSupply => id != null && id.EndsWith("_bucket", StringComparison.Ordinal);
        public string DisplayName => PachariLocalization.Get($"action.{id}", displayName);
        public SkillDefinition Skill => skill;
        public int RequiredLevel => requiredLevel;
        public int RequiredToolTier => Mathf.Max(0, requiredToolTier);
        public float Duration => duration;
        public int Xp
        {
            get
            {
                int total = CurveXp();
                if (xpBonusPercent != 0) total = (int)Math.Round(total * (100 + xpBonusPercent) / 100.0);
                return Paced(total);
            }
        }

        // What an action pays without any bonus (see SkillPace).
        /// <summary>
        /// The XP of one round for this player. Staffs and wands moved from Woodworking to Runecarving, and who could make one goes on making it. Above their level
        /// it pays only like the best staff or wand of their own level: otherwise 170 Heartwood Staffs would give the first 60 levels.
        /// </summary>
        public int XpFor(PlayerSkills skills)
        {
            if (skill == null || skill.Id != "runecarving" || skills == null) return Xp;
            int level = skills.GetLevel(skill.Id);
            if (level >= requiredLevel) return Xp;
            int best = 0;
            foreach (var other in skill.Actions)
                if (other != null && other.requiredLevel <= level && other.item != null && other.item.CombatPower > 0) best = Math.Max(best, other.Xp);
            return Math.Min(Xp, best);
        }

        private int Paced(int written) => skill == null ? written : SkillPace.Apply(written, skill.Id, skill.Group, requiredLevel);

        private int CurveXp()
        {
            if (xp <= 0 || skill == null || skill.Group != SkillGroup.Crafting)
                return xp;
            var tuning = CurveFor(skill.Id);
            // A skill can pay a share of each recipe's own XP (Cooking does), at every level.
            int own = tuning.ownShare >= 1 ? xp : Math.Max(1, (int)Math.Round(xp * tuning.ownShare));
            // Keep early recipes intact. Reward components as well as finished goods.
            if (requiredLevel <= 30) return own;
            double effort = 0;
            foreach (var input in Ingredients) if (!input.burns) effort += input.quantity;
            if (Item is { IsRune: true }) effort = 5; // some take six buckets of water, some two logs: the same work
            double weight = 1 + Math.Min(12, effort - 1) * tuning.perInput;
            double curve = tuning.amplitude * (Math.Pow(tuning.growth, requiredLevel - 30) - 1);
            // Finishing work pays up to 30% more at the top of the forge.
            if (skill.Id == "smithing" && requiredLevel > 84)
                curve *= 1 + (requiredLevel - 84) * .02;
            if (Category == GlasswareCategory) curve *= .5; // bottles are a material, not a way to level
            return own + (int)Math.Round(curve * weight);
        }

        // How fast each crafting skill's XP grows above level 30. The ingredients take time to gather
        // too, so these are tuned so each of these skills takes about 60 days of nonstop play to reach 99
        // (BalanceTests keeps that true). A recipe's XP is its own XP plus
        //   amplitude * (growth ^ (level - 30) - 1) * (1 + perInput * (ingredients - 1)).
        // perInput makes a recipe that eats more ingredients pay more, as it takes longer to supply.
        private readonly struct CraftCurve
        {
            public readonly double amplitude, growth, perInput, ownShare;
            public CraftCurve(double amplitude, double growth, double perInput, double ownShare = 1)
            { this.amplitude = amplitude; this.growth = growth; this.perInput = perInput; this.ownShare = ownShare; }
        }
        private static readonly CraftCurve DefaultCurve = new(1.25, 1.14, .18);
        private static CraftCurve CurveFor(string skillId) => skillId switch
        {
            "alchemy"        => new CraftCurve(2.4, 1.14, .3),
            "leatherworking" => new CraftCurve(2.3, 1.135, .5),
            "smithing"       => new CraftCurve(11.3, 1.115, .3),
            "weaving"        => new CraftCurve(2.7, 1.15, .5),
            "woodworking"    => new CraftCurve(8.3, 1.105, .5),
            "runecarving"    => new CraftCurve(8.4, 1.11, .5),
            // Cooking pays 70% of each recipe's own XP so the first 40 levels last a couple of days, then climbs steeply.
            // Dishes with a farmed crop are left out of the 60 days (BalanceTests): they pay 20% more on top.
            "cooking"        => new CraftCurve(8.4, 1.13, .5, .7),
            _ => DefaultCurve
        };
        public ItemDefinition Item => item;
        public int Quantity => quantity;
        private static readonly RecipeIngredient[] NoIngredients = Array.Empty<RecipeIngredient>();
        public IReadOnlyList<RecipeIngredient> Ingredients => NewAnimals.IsOn && laterIngredients != null && laterIngredients.Count > 0 ? laterIngredients
            : ingredients != null ? (IReadOnlyList<RecipeIngredient>)ingredients : NoIngredients;
        /// <summary>The recipe as it was before NewAnimals, where that is another one now. Null for every other recipe.</summary>
        internal IReadOnlyList<RecipeIngredient> EarlierIngredients => NewAnimals.IsOn && laterIngredients != null && laterIngredients.Count > 0 ? ingredients : null;
        public IReadOnlyList<RecipeIngredient> Byproducts => byproducts != null ? (IReadOnlyList<RecipeIngredient>)byproducts : NoIngredients;
        public SkillDefinition SecondaryXpSkill => secondaryXpSkill;
        public int SecondaryXp => secondaryXp;
        /// <summary>The catch comes from the equipped tool's catch table (a fishing cast).</summary>
        public bool CatchesFromTool => catchesFromTool;
        public string AreaScene => areaScene ?? "";
        public string AreaDescription => PachariLocalization.Get($"action.{id}.description", areaDescription ?? "");
        /// <summary>The water a fishing spot is in; its own name when it has none.</summary>
        public string WaterName => string.IsNullOrEmpty(waterName) ? DisplayName : PachariLocalization.Get($"water.{waterName}", waterName);
        /// <summary>True for a water's deep spot, false for its shallows.</summary>
        public bool IsDeepSpot => deepSpot;
        public IReadOnlyList<RodCatchTable> RodTables => rodTables != null ? (IReadOnlyList<RodCatchTable>)rodTables : Array.Empty<RodCatchTable>();
        private static readonly CatchEntry[] NoCatches = Array.Empty<CatchEntry>();

        /// <summary>The catch table for a rod of this tier: the highest table at or below it, or empty.</summary>
        public IReadOnlyList<CatchEntry> CatchTableFor(int rodTier)
        {
            RodCatchTable best = null;
            foreach (var table in RodTables)
                if (table != null && table.rodTier <= rodTier && (best == null || table.rodTier > best.rodTier)) best = table;
            if (best?.catches == null) return NoCatches;
            // Asked for every frame while fishing, so the paced copies are kept.
            pacedTables ??= new Dictionary<RodCatchTable, CatchEntry[]>();
            if (pacedTables.TryGetValue(best, out var paced) && paced.Length == best.catches.Count) return paced;
            paced = best.catches.ToArray();
            for (int i = 0; i < paced.Length; i++) paced[i].xp = Paced(paced[i].xp);
            return pacedTables[best] = paced;
        }
        [NonSerialized] private Dictionary<RodCatchTable, CatchEntry[]> pacedTables;

        private static readonly ChanceDrop[] NoChanceDrops = Array.Empty<ChanceDrop>();
        public IReadOnlyList<ChanceDrop> ChanceDrops => chanceDrops != null ? (IReadOnlyList<ChanceDrop>)chanceDrops : NoChanceDrops;
        public bool IsUnlocked(PlayerSkills skills) => skill != null && !IsAhead(skills) && (!IsSecret || skills.KnowsRecipe(id));
        /// <summary>Its level is still to come, and the player could not make it before the levels changed either (see CraftLevels).</summary>
        public bool IsAhead(PlayerSkills skills) => skill != null && skills.GetLevel(skill.Id) < requiredLevel && !skills.KeepsRecipe(id);

#if UNITY_EDITOR
        public void EditorInit(string newId, string newName, SkillDefinition newSkill, int newRequiredLevel,
            float newDuration, int newXp, ItemDefinition newItem, int newQuantity = 1)
        {
            id = newId; displayName = newName; skill = newSkill; requiredLevel = CraftLevels.Of(newId, newRequiredLevel);
            duration = newDuration; xp = newXp; item = newItem; quantity = newQuantity;
            ingredients = new(); secondaryXpSkill = null; secondaryXp = 0;
        }

        public void EditorSetRecipe(IEnumerable<RecipeIngredient> recipe, SkillDefinition secondSkill = null, int secondXp = 0)
        {
            ingredients = new List<RecipeIngredient>(recipe ?? Array.Empty<RecipeIngredient>());
            secondaryXpSkill = secondSkill;
            secondaryXp = Mathf.Max(0, secondXp);
        }

        /// <summary>The recipe as it is while NewAnimals is off.</summary>
        public IReadOnlyList<RecipeIngredient> EditorRecipeBefore => ingredients;
        /// <summary>The recipe as it is once NewAnimals is on.</summary>
        public void EditorSetLaterRecipe(IEnumerable<RecipeIngredient> recipe) => laterIngredients = new List<RecipeIngredient>(recipe);
        public void EditorSetCategory(string newCategory) => category = newCategory ?? "";
        public void EditorSetXpBonusPercent(int percent) => xpBonusPercent = Mathf.Clamp(percent, -80, 100);
        public void EditorSetRequiredToolTier(int tier) => requiredToolTier = Mathf.Max(0, tier);
        public void EditorSetCatchesFromTool(bool value) => catchesFromTool = value;
        public void EditorSetArea(IEnumerable<RodCatchTable> tables, string scene, string description, int suitedTier = 0,
            string water = null, bool deep = false)
        {
            rodTables = new List<RodCatchTable>(tables ?? Array.Empty<RodCatchTable>());
            areaScene = scene ?? ""; areaDescription = description ?? "";
            suitedRodTier = Mathf.Max(0, suitedTier);
            waterName = water ?? ""; deepSpot = deep;
        }
        public void EditorSetChanceDrops(IEnumerable<ChanceDrop> drops) =>
            chanceDrops = new List<ChanceDrop>(drops ?? Array.Empty<ChanceDrop>());

        public void EditorSetByproducts(IEnumerable<RecipeIngredient> drops) =>
            byproducts = new List<RecipeIngredient>(drops ?? Array.Empty<RecipeIngredient>());

        public void EditorSetBalance(int newRequiredLevel, float newDuration, int newXp)
        { requiredLevel = CraftLevels.Of(id, newRequiredLevel); duration = newDuration; xp = newXp; }
#endif
    }
}
