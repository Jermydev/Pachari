using System;
using System.Collections.Generic;

namespace Pachari.Skills
{
    /// <summary>
    /// The one table of the levels at which Smithing and Woodworking open their gear for fights, spread so that nearly every level brings something
    /// (December 2026; before, each metal came in five levels and each wood in one). Whatever makes or changes a recipe in the editor gets its level from
    /// here (SkillAction.EditorInit and EditorSetBalance), so a generator that runs again never brings an old level back. CraftLevelsTests holds the recipes to it.
    /// Beside each recipe stands the level from before: who could make it then may go on making it (see PlayerSkills.KeepOpenRecipes).
    /// Rules behind the table: a shield opens near the level it is worn at and never together with a piece of metal armor; heads, bars and strings open no
    /// later than what is made of them; no step of the story jumps by more than eight levels.
    /// </summary>
    public static class CraftLevels
    {
        public readonly struct Entry
        {
            public readonly int Level;
            /// <summary>The level before December 2026, or 0 for what nobody could make then.</summary>
            public readonly int Before;
            public Entry(int level, int before) { Level = level; Before = before; }
        }

        private static readonly Dictionary<string, Entry> entries = Build();
        public static IReadOnlyDictionary<string, Entry> All => entries;

        /// <summary>The level at which this recipe opens, or the given one for a recipe that is not in the table.</summary>
        public static int Of(string recipeId, int otherwise) => recipeId != null && entries.TryGetValue(recipeId, out var entry) ? entry.Level : otherwise;
        public static int Of(string recipeId) => entries[recipeId].Level;

        /// <summary>Open at this level before the change, and closed now.</summary>
        public static bool WasOpen(string recipeId, int level) => entries.TryGetValue(recipeId, out var entry) && entry.Before > 0 && level >= entry.Before && level < entry.Level;

        private static Dictionary<string, Entry> Build()
        {
            var all = new Dictionary<string, Entry>(StringComparer.Ordinal);
            void At(int level, string skill, params (string recipe, int before)[] recipes)
            {
                foreach (var (recipe, before) in recipes) all.Add($"{skill}.{recipe}", new Entry(level, before));
            }
            // Mining
            At(16, "mining", ("iron_ore", 20));
            At(22, "mining", ("quartz", 27));
            // Smithing
            At(1, "smithing", ("stone_boots", 1), ("stone_sword", 1), ("stone_arrowheads", 1));
            At(2, "smithing", ("stone_helmet", 2), ("stone_mace", 0));
            At(3, "smithing", ("stone_leggings", 3));
            At(4, "smithing", ("stone_chestplate", 4), ("stone_bolt_heads", 4));
            At(5, "smithing", ("copper_shield", 8));
            At(6, "smithing", ("copper_helmet", 6));
            At(7, "smithing", ("copper_sword", 7));
            At(8, "smithing", ("copper_boots", 5));
            At(9, "smithing", ("jade_ring", 0));
            At(10, "smithing", ("copper_leggings", 7));
            At(11, "smithing", ("copper_chestplate", 9));
            At(12, "smithing", ("copper_arrowheads", 6));
            At(13, "smithing", ("jade_necklace", 0));
            At(14, "smithing", ("copper_greatsword", 7));
            At(15, "smithing", ("copper_mace", 0));
            At(16, "smithing", ("iron_bar", 20), ("bulwark_shield", 23));
            At(17, "smithing", ("copper_bolt_heads", 8));
            At(18, "smithing", ("iron_boots", 20));
            At(19, "smithing", ("iron_sword", 22));
            At(20, "smithing", ("iron_helmet", 21));
            At(21, "smithing", ("iron_arrowheads", 21));
            At(22, "smithing", ("iron_leggings", 22));
            At(23, "smithing", ("iron_chestplate", 24));
            At(24, "smithing", ("iron_greatsword", 22));
            At(25, "smithing", ("iron_mace", 0));
            At(26, "smithing", ("iron_bolt_heads", 23));
            At(27, "smithing", ("steel_shield", 30));
            At(28, "smithing", ("steel_boots", 27));
            At(29, "smithing", ("steel_sword", 29));
            At(30, "smithing", ("steel_helmet", 28));
            At(31, "smithing", ("steel_leggings", 29), ("steel_arrowheads", 28));
            At(32, "smithing", ("steel_chestplate", 31), ("steel_greatsword", 29));
            At(33, "smithing", ("amethyst_ring", 0));
            At(34, "smithing", ("amethyst_necklace", 0), ("steel_mace", 0));
            At(35, "smithing", ("silver_shield", 38));
            At(36, "smithing", ("silver_boots", 35));
            At(37, "smithing", ("steel_bolt_heads", 30));
            At(38, "smithing", ("silver_helmet", 36));
            At(39, "smithing", ("silver_sword", 37));
            At(40, "smithing", ("silver_leggings", 37), ("silver_greatsword", 37));
            At(41, "smithing", ("silver_chestplate", 39), ("silver_arrowheads", 36));
            At(42, "smithing", ("obsidian_shield", 45));
            At(43, "smithing", ("obsidian_boots", 42));
            At(44, "smithing", ("obsidian_helmet", 43), ("silver_mace", 0));
            At(45, "smithing", ("obsidian_sword", 44));
            At(46, "smithing", ("obsidian_leggings", 44));
            At(47, "smithing", ("obsidian_chestplate", 46));
            At(48, "smithing", ("silver_bolt_heads", 38));
            At(49, "smithing", ("topaz_ring", 0));
            At(50, "smithing", ("obsidian_greatsword", 44));
            At(51, "smithing", ("topaz_necklace", 0));
            At(52, "smithing", ("obsidian_arrowheads", 43));
            At(53, "smithing", ("sapphire_ring", 53));
            At(54, "smithing", ("obsidian_mace", 0));
            At(55, "smithing", ("sapphire_necklace", 55));
            At(56, "smithing", ("obsidian_bolt_heads", 45));
            At(57, "smithing", ("bloodstone_shield", 60));
            At(58, "smithing", ("bloodstone_boots", 57), ("bloodstone_helmet", 58));
            At(59, "smithing", ("bloodstone_sword", 59));
            At(60, "smithing", ("bloodstone_leggings", 59));
            At(61, "smithing", ("bloodstone_arrowheads", 58));
            At(62, "smithing", ("bloodstone_chestplate", 61));
            At(63, "smithing", ("bloodstone_greatsword", 59));
            At(64, "smithing", ("bloodstone_mace", 0));
            At(65, "smithing", ("cobalt_shield", 68));
            At(66, "smithing", ("cobalt_boots", 65));
            At(67, "smithing", ("bloodstone_bolt_heads", 60));
            At(68, "smithing", ("emerald_ring", 68));
            At(69, "smithing", ("cobalt_sword", 67));
            At(70, "smithing", ("cobalt_helmet", 66));
            At(71, "smithing", ("cobalt_leggings", 67));
            At(72, "smithing", ("cobalt_arrowheads", 66));
            At(73, "smithing", ("cobalt_chestplate", 69));
            At(74, "smithing", ("emerald_necklace", 70));
            At(75, "smithing", ("cobalt_greatsword", 67));
            At(76, "smithing", ("cobalt_mace", 0));
            At(77, "smithing", ("cobalt_bolt_heads", 68));
            At(78, "smithing", ("ruby_ring", 76));
            At(79, "smithing", ("ruby_necklace", 78));
            At(80, "smithing", ("starmetal_shield", 83));
            At(81, "smithing", ("starmetal_boots", 80), ("starmetal_sword", 82));
            At(82, "smithing", ("starmetal_helmet", 81), ("starmetal_arrowheads", 81));
            At(83, "smithing", ("starmetal_leggings", 82));
            At(84, "smithing", ("starmetal_chestplate", 84));
            At(85, "smithing", ("diamond_ring", 85));
            At(86, "smithing", ("starmetal_greatsword", 82));
            At(87, "smithing", ("starmetal_bolt_heads", 83));
            At(88, "smithing", ("starmetal_mace", 0));
            At(89, "smithing", ("diamond_necklace", 87));
            At(90, "smithing", ("aetherite_shield", 93), ("aetherite_sword", 92));
            At(91, "smithing", ("aetherite_boots", 90), ("aetherite_arrowheads", 91));
            At(92, "smithing", ("aetherite_helmet", 91), ("aetherite_greatsword", 92));
            At(93, "smithing", ("aetherite_leggings", 92), ("aetherite_mace", 0));
            At(94, "smithing", ("aetherite_chestplate", 94), ("aetherite_bolt_heads", 93));
            At(95, "smithing", ("worldheart_shield", 98), ("worldheart_sword", 97));
            At(96, "smithing", ("worldheart_boots", 95), ("worldheart_arrowheads", 96));
            At(97, "smithing", ("worldheart_helmet", 96), ("worldheart_greatsword", 97));
            At(98, "smithing", ("worldheart_leggings", 97), ("worldheart_mace", 0));
            At(99, "smithing", ("worldheart_chestplate", 99), ("worldheart_bolt_heads", 98));
            // Woodworking
            At(1, "woodworking", ("rough_bow", 1), ("pine_staff", 1), ("wood_arrow", 1));
            At(2, "woodworking", ("pine_spear", 1));
            At(3, "woodworking", ("pine_wand", 1));
            At(5, "woodworking", ("pine_crossbow", 5));
            At(6, "woodworking", ("pine_bolts", 5));
            At(10, "woodworking", ("ashen_staff", 10));
            At(11, "woodworking", ("birch_bow", 10));
            At(12, "woodworking", ("birch_arrows", 10));
            At(13, "woodworking", ("birch_spear", 10));
            At(14, "woodworking", ("birch_wand", 10));
            At(16, "woodworking", ("birch_crossbow", 10));
            At(17, "woodworking", ("birch_bolts", 10));
            At(20, "woodworking", ("oak_bow", 20));
            At(21, "woodworking", ("oak_staff", 20));
            At(22, "woodworking", ("oak_arrows", 20));
            At(23, "woodworking", ("oak_spear", 20));
            At(25, "woodworking", ("oak_wand", 20));
            At(26, "woodworking", ("oak_crossbow", 20));
            At(27, "woodworking", ("oak_bolts", 20));
            At(30, "woodworking", ("yew_staff", 30));
            At(31, "woodworking", ("yew_bow", 30));
            At(32, "woodworking", ("yew_arrows", 30), ("yew_spear", 30));
            At(34, "woodworking", ("yew_wand", 30));
            At(36, "woodworking", ("yew_crossbow", 30));
            At(37, "woodworking", ("yew_bolts", 30));
            At(40, "woodworking", ("maple_staff", 40));
            At(41, "woodworking", ("maple_bow", 40));
            At(42, "woodworking", ("maple_arrows", 40));
            At(43, "woodworking", ("maple_spear", 40));
            At(44, "woodworking", ("maple_wand", 40));
            At(45, "woodworking", ("maple_crossbow", 40));
            At(48, "woodworking", ("maple_bolts", 40));
            At(50, "woodworking", ("ash_staff", 50));
            At(51, "woodworking", ("ash_bow", 50));
            At(52, "woodworking", ("ash_arrows", 50));
            At(54, "woodworking", ("ash_spear", 50));
            At(55, "woodworking", ("ash_wand", 50));
            At(56, "woodworking", ("ash_crossbow", 50));
            At(57, "woodworking", ("ash_bolts", 50));
            At(60, "woodworking", ("redwood_staff", 60));
            At(61, "woodworking", ("redwood_bow", 60));
            At(62, "woodworking", ("redwood_arrows", 60));
            At(63, "woodworking", ("redwood_spear", 60));
            At(64, "woodworking", ("redwood_wand", 60));
            At(66, "woodworking", ("redwood_crossbow", 60));
            At(67, "woodworking", ("redwood_bolts", 60));
            At(70, "woodworking", ("cedar_staff", 70));
            At(71, "woodworking", ("cedar_bow", 70));
            At(72, "woodworking", ("cedar_arrows", 70));
            At(73, "woodworking", ("cedar_spear", 70));
            At(74, "woodworking", ("cedar_wand", 70));
            At(75, "woodworking", ("cedar_crossbow", 70));
            At(77, "woodworking", ("cedar_bolts", 70));
            At(80, "woodworking", ("ironwood_staff", 80));
            At(81, "woodworking", ("ironwood_bow", 80));
            At(82, "woodworking", ("ironwood_arrows", 80));
            At(83, "woodworking", ("ironwood_spear", 80));
            At(84, "woodworking", ("ironwood_wand", 80));
            At(86, "woodworking", ("ironwood_crossbow", 80));
            At(87, "woodworking", ("ironwood_bolts", 80));
            At(90, "woodworking", ("elderwood_bow", 90), ("elderwood_staff", 90), ("sunflare_arrows", 90));
            At(91, "woodworking", ("elderwood_arrows", 90));
            At(92, "woodworking", ("elderwood_spear", 90));
            At(93, "woodworking", ("elderwood_wand", 90), ("elderwood_crossbow", 90));
            At(94, "woodworking", ("elderwood_bolts", 90));
            At(95, "woodworking", ("starwood_bow", 95), ("starwood_staff", 95));
            At(96, "woodworking", ("worldheart_arrows", 95), ("starwood_spear", 95));
            At(97, "woodworking", ("starwood_wand", 95));
            At(98, "woodworking", ("starwood_crossbow", 95));
            At(99, "woodworking", ("worldheart_bolts", 95));
            // PROPOSAL of December 29, 2026, not yet approved: a few recipes one to four levels earlier, each to a level that was empty. To take it back, take these
            // lines out and give the recipes the second number again.
            At(3, "cooking", ("fillet_common", 5));
            At(7, "cooking", ("perch_bread", 8));
            At(13, "cooking", ("harvest_medley", 15));
            At(14, "cooking", ("mutton_dumplings", 18));
            At(23, "cooking", ("trout_chowder", 24));
            At(28, "cooking", ("forgefire_pie", 30));
            At(54, "cooking", ("moonpetal_roast", 55));
            At(63, "cooking", ("cook_tuna", 65));
            At(69, "cooking", ("wayfarers_stew", 70));
            At(21, "leatherworking", ("deep_shaft_gloves", 22));
            At(27, "leatherworking", ("deep_shaft_boots", 28));
            At(33, "leatherworking", ("master_joiner_shoes", 34));
            At(21, "weaving", ("timber_walker_cap", 23));
            At(35, "woodworking", ("harbor_hand_tackle_box", 36));
            return all;
        }
    }
}
