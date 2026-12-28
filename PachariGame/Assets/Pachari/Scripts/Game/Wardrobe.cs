using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>One thing to change how the character looks: something to wear, or a dye for the clothes. It never changes any numbers.</summary>
    public sealed class LookItem
    {
        public string Id { get; }
        public string Name { get; }
        public bool IsDye { get; }
        public long GoldCost { get; }
        /// <summary>A dye's colour: the whole figure is tinted with it while the game runs.</summary>
        public (byte r, byte g, byte b) Colour { get; }

        internal LookItem(string id, string name, long gold, (byte, byte, byte)? colour = null)
        { Id = id; Name = name; GoldCost = gold; IsDye = colour.HasValue; Colour = colour ?? ((byte)255, (byte)255, (byte)255); }
    }

    /// <summary>
    /// Outfits and dyes bought for gold in the shop, and which ones the player has on. Bought ones are free to change.
    /// Campmates get the choice as a short text ("outfit:dye"), so an unknown one from another version is simply left out.
    /// </summary>
    public sealed class Wardrobe
    {
        public static readonly IReadOnlyList<LookItem> Items = new[]
        {
            new LookItem("straw_hat", "Straw Hat", 1_000),
            new LookItem("flower_crown", "Flower Crown", 3_000),
            new LookItem("wool_scarf", "Wool Scarf", 8_000),
            new LookItem("feather_cap", "Feather Cap", 20_000),
            new LookItem("red_bandana", "Red Bandana", 50_000),
            new LookItem("cook_hat", "Cook's Hat", 120_000),
            new LookItem("stag_antlers", "Stag Antlers", 250_000),
            new LookItem("horned_helm", "Horned Helm", 500_000),
            new LookItem("travel_cape", "Traveler's Cape", 900_000),
            new LookItem("moth_wings", "Moth Wings", 1_800_000),
            new LookItem("golden_crown", "Golden Crown", 4_000_000),
            new LookItem("star_halo", "Star Halo", 8_000_000),
            new LookItem("royal_phoenix_cape", "Royal Phoenix Cape", 25_000_000),
            new LookItem("crown_of_a_thousand_suns", "Crown of a Thousand Suns", 50_000_000),
            new LookItem("dragonlord_wings", "Dragonlord Wings", 100_000_000),

            new LookItem("moss", "Moss", 1_000, (150, 190, 120)),
            new LookItem("rust", "Rust", 2_500, (225, 140, 100)),
            new LookItem("sky", "Sky", 6_000, (130, 185, 235)),
            new LookItem("rose", "Rose", 15_000, (240, 150, 175)),
            new LookItem("wheat", "Wheat", 40_000, (240, 215, 130)),
            new LookItem("slate", "Slate", 100_000, (140, 150, 165)),
            new LookItem("plum", "Plum", 220_000, (180, 120, 205)),
            new LookItem("ember", "Ember", 450_000, (255, 115, 80)),
            new LookItem("lagoon", "Lagoon", 900_000, (90, 205, 190)),
            new LookItem("midnight", "Midnight", 1_800_000, (95, 105, 175)),
            new LookItem("sunlit_gold", "Sunlit Gold", 3_500_000, (255, 205, 70)),
            new LookItem("blood_moon", "Blood Moon", 7_000_000, (205, 60, 75)),
            new LookItem("royal_violet", "Royal Violet", 15_000_000, (150, 70, 215)),
            new LookItem("frostfire", "Frostfire", 30_000_000, (80, 235, 245)),
            new LookItem("dragon_jade", "Dragon Jade", 60_000_000, (40, 215, 120)),
        };

        /// <summary>The looks Garrick Thorn gives for contract marks. They are never sold for gold.</summary>
        public static readonly IReadOnlyList<LookItem> HunterItems = new[]
        {
            new LookItem("monster_hunter_hat", "Monster Hunter's Hat", 0),
            new LookItem("hunter_green", "Hunter Green", 0, (95, 140, 80)),
        };
        public static bool IsHunterLook(LookItem item) => item != null && HunterItems.Contains(item);

        /// <summary>The dyes that come with a level of a skill (LevelGoalCatalog). They are never sold either.</summary>
        public static bool IsGoalLook(LookItem item) => item != null && LevelGoalCatalog.FindDye(item.Id) == item;

        public static LookItem Find(string id) => string.IsNullOrEmpty(id) ? null : Items.FirstOrDefault(i => i.Id == id) ?? HunterItems.FirstOrDefault(i => i.Id == id) ?? LevelGoalCatalog.FindDye(id);

        private readonly HashSet<string> owned = new(StringComparer.Ordinal);
        /// <summary>What is worn; "" for nothing.</summary>
        public string OutfitId { get; private set; } = "";
        public string DyeId { get; private set; } = "";
        public IEnumerable<string> OwnedIds => owned;
        // Looks this game does not know (GameSession.IsFromLater). They were paid for, so the save keeps them.
        private readonly List<string> later = new();
        internal IEnumerable<string> IdsForSave => owned.Concat(later);

        public bool Owns(string id) => id != null && owned.Contains(id);
        public bool IsWorn(string id) => !string.IsNullOrEmpty(id) && (id == OutfitId || id == DyeId);

        /// <summary>The worn look as campmates hear it.</summary>
        public string Look => LookText(OutfitId, DyeId);
        public static string LookText(string outfit, string dye) =>
            string.IsNullOrEmpty(outfit) && string.IsNullOrEmpty(dye) ? "" : outfit + ":" + dye;

        /// <summary>Reads such a text. Anything this version does not know is left out.</summary>
        public static (LookItem outfit, LookItem dye) Parse(string look)
        {
            var parts = (look ?? "").Split(':');
            if (parts.Length != 2) return (null, null);
            LookItem outfit = Find(parts[0]), dye = Find(parts[1]);
            return (outfit is { IsDye: false } ? outfit : null, dye is { IsDye: true } ? dye : null);
        }

        internal bool Add(string id) => Find(id) != null && owned.Add(id);

        /// <summary>Takes away a look that was given for a level which is gone, off the back first.</summary>
        internal void Remove(string id)
        {
            TakeOff(id);
            owned.Remove(id);
        }

        /// <summary>Puts on something the player owns.</summary>
        public bool Wear(string id)
        {
            if (!Owns(id) || IsWorn(id)) return false;
            if (Find(id).IsDye) DyeId = id; else OutfitId = id;
            return true;
        }

        public bool TakeOff(string id)
        {
            if (!IsWorn(id)) return false;
            if (id == DyeId) DyeId = ""; else OutfitId = "";
            return true;
        }

        internal void Restore(IEnumerable<string> ids, string outfit, string dye)
        {
            later.Clear();
            foreach (string id in ids ?? Array.Empty<string>())
                if (Find(id) != null) Add(id);
                else if (!string.IsNullOrEmpty(id) && !later.Contains(id)) later.Add(id);
            OutfitId = Owns(outfit) && !Find(outfit).IsDye ? outfit : "";
            DyeId = Owns(dye) && Find(dye).IsDye ? dye : "";
        }
    }
}
