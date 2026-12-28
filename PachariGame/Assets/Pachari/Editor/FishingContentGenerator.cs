using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Fishing by water, spot and rod. Twelve waters (a creek up to an abyssal trench) each have shallows
    /// and a deep spot, and every spot needs a rod tier: rod N fishes water N's shallows and water N-1's
    /// deep, so each new rod opens two spots. Each spot has a catch table for its rod and every better one:
    /// better rods reach its bigger fish, with less junk and more rare finds (trophy fish, valuables, rare
    /// gear and chests), and the deep has more of those. Baits change the odds; rods set the wait between
    /// bites. Fish XP is tuned here so Fishing keeps the gathering pace in BalanceTests.
    /// Safe to run again: it updates what exists and only creates what is missing.
    /// </summary>
    public static class FishingContentGenerator
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const string FishingActions = "Assets/Pachari/Data/Actions/Fishing";
        private const string CookingActions = "Assets/Pachari/Data/Actions/Cooking";
        private const string WoodworkingActions = "Assets/Pachari/Data/Actions/Woodworking";
        private const string RodFolder = "Assets/Pachari/Data/Equipment/fishing";
        private const string TreasureFolder = "Assets/Pachari/Data/Equipment/treasure";
        private const string CatchFolder = "Assets/Pachari/Data/Items/Fishing";
        private const string IconFolder = "Assets/Pachari/Art/Icons";

        // --- Rods ---------------------------------------------------------------------------------

        private sealed class Rod
        {
            public string Id, Name, Base; public int Level, Value, CarveXp;
            public float Junk, Rare; public (string item, int qty)[] Recipe;
            // New rods only: how the base icon is recoloured.
            public float Hue, Sat = 1, Val = 1, Bobber = -1;
        }

        // Thirteen rods, one tier each. Junk and Rare are each cast's share in percent.
        private static readonly Rod[] Rods =
        {
            new() { Id = "wooden_rod", Name = "Wooden Rod", Level = 1, Value = 6, CarveXp = 15, Junk = 20, Rare = 0, Recipe = new[] { ("pine_logs", 3) } },
            new() { Id = "willow_rod", Name = "Willow Rod", Level = 8, Value = 28, CarveXp = 21, Junk = 16, Rare = .8f, Recipe = new[] { ("pine_logs", 4), ("linen_string", 2) } },
            new() { Id = "hazel_rod", Name = "Hazel Rod", Level = 15, Value = 45, CarveXp = 30, Junk = 13, Rare = 1.2f, Recipe = new[] { ("hazel_sticks", 4), ("linen_string", 2) }, Base = "willow_rod", Hue = 22, Sat = .7f, Val = 1.5f, Bobber = 110 },
            new() { Id = "oak_rod", Name = "Oak Rod", Level = 24, Value = 70, CarveXp = 41, Junk = 11, Rare = 1.6f, Recipe = new[] { ("oak_logs", 4), ("hemp_string", 2) } },
            new() { Id = "yew_rod", Name = "Yew Rod", Level = 31, Value = 82, CarveXp = 52, Junk = 9, Rare = 2f, Recipe = new[] { ("yew_logs", 5), ("silk_string", 2) }, Base = "oak_rod", Hue = -12, Sat = 1.1f, Val = .8f, Bobber = 355 },
            new() { Id = "maple_rod", Name = "Maple Rod", Level = 38, Value = 96, CarveXp = 63, Junk = 8, Rare = 2.4f, Recipe = new[] { ("maple_logs", 5), ("frostlace_string", 2) } },
            new() { Id = "briar_rod", Name = "Briar Rod", Level = 46, Value = 110, CarveXp = 82, Junk = 7, Rare = 2.8f, Recipe = new[] { ("briar_sticks", 5), ("moonweave_string", 2) }, Base = "maple_rod", Hue = -20, Sat = 1.3f, Val = .7f, Bobber = 285 },
            new() { Id = "ash_rod", Name = "Ash Rod", Level = 53, Value = 124, CarveXp = 104, Junk = 6, Rare = 3.2f, Recipe = new[] { ("ash_logs", 5), ("stormweave_string", 2) } },
            new() { Id = "redwood_rod", Name = "Redwood Rod", Level = 61, Value = 138, CarveXp = 140, Junk = 5, Rare = 3.6f, Recipe = new[] { ("redwood_logs", 6), ("stormweave_string", 2) }, Base = "cedar_rod", Hue = -14, Sat = 1.2f, Val = .9f, Bobber = 190 },
            new() { Id = "cedar_rod", Name = "Cedar Rod", Level = 68, Value = 152, CarveXp = 175, Junk = 4.5f, Rare = 4f, Recipe = new[] { ("cedar_logs", 6), ("spidersilk_string", 2) } },
            new() { Id = "silverleaf_rod", Name = "Silverleaf Rod", Level = 76, Value = 166, CarveXp = 240, Junk = 4, Rare = 4.4f, Recipe = new[] { ("silverleaf_sticks", 6), ("voidweave_string", 2) }, Base = "ash_rod", Hue = 0, Sat = .25f, Val = 1.2f, Bobber = 205 },
            new() { Id = "ironwood_rod", Name = "Ironwood Rod", Level = 85, Value = 181, CarveXp = 306, Junk = 3.5f, Rare = 4.8f, Recipe = new[] { ("ironwood_logs", 6), ("starsilk_string", 2) } },
            new() { Id = "elderwood_rod", Name = "Elderwood Rod", Level = 92, Value = 210, CarveXp = 400, Junk = 3, Rare = 5.2f, Recipe = new[] { ("elderwood_logs", 7), ("starsilk_string", 3) }, Base = "ironwood_rod", Hue = 250, Sat = 2.8f, Val = 1.4f, Bobber = 50 },
        };

        // Seconds between bites: the Wooden Rod waits 5s, each better rod 0.4s longer for bigger fish.
        private static float BiteSeconds(int rodIndex) => 5f + .4f * rodIndex;

        // --- Fish ---------------------------------------------------------------------------------

        // Every fish and the Fishing level it belongs to. A name means a new fish (its icon is a placeholder
        // until it is painted); no name means the fish already exists. A water's shallows fish sit a little
        // above its rod's level, so they pay a bit more XP than the deep spot the same rod opens upstream.
        private static readonly (string id, int level, string name, int hue)[] Fish =
        {
            // Willow Creek
            ("raw_minnow", 1, null, 0), ("raw_stickleback", 3, "Raw Stickleback", 95), ("raw_perch", 5, null, 0),
            ("raw_crayfish", 8, "Raw Crayfish", 8), ("raw_trout", 10, null, 0), ("raw_brook_char", 12, "Raw Brook Char", 20),
            // Mill Pond
            ("raw_roach", 10, "Raw Roach", 350), ("raw_chub", 12, "Raw Chub", 40), ("raw_rudd", 14, "Raw Rudd", 30),
            ("raw_bluegill", 15, "Raw Bluegill", 205), ("raw_bream", 17, "Raw Bream", 50), ("raw_carp", 20, null, 0),
            // Lily Pond
            ("raw_pumpkinseed", 17, "Raw Pumpkinseed", 25), ("raw_bass", 19, null, 0), ("raw_tench", 22, "Raw Tench", 75),
            ("raw_koi", 24, "Raw Koi", 25), ("raw_catfish", 26, null, 0), ("raw_gar", 28, "Raw Gar", 100),
            // Rushing River
            ("raw_grayling", 26, "Raw Grayling", 230), ("raw_dace", 28, "Raw Dace", 210), ("raw_eel", 30, null, 0),
            ("raw_salmon", 31, null, 0), ("raw_pike", 33, null, 0), ("raw_steelhead", 35, "Raw Steelhead", 220),
            // Misty Falls
            ("raw_whitefish", 33, "Raw Whitefish", 190), ("raw_cutthroat", 35, "Raw Cutthroat Trout", 10), ("raw_stone_loach", 37, "Raw Stone Loach", 40),
            ("raw_sturgeon", 38, null, 0), ("raw_taimen", 40, "Raw Taimen", 0), ("raw_mistfin", 42, "Raw Mistfin", 180),
            // Sunlit Coast
            ("raw_sardine", 40, null, 0), ("raw_herring", 42, null, 0), ("raw_mackerel", 45, null, 0),
            ("raw_cod", 46, null, 0), ("raw_snapper", 48, null, 0), ("raw_halibut", 50, null, 0),
            // Glowmoss Grotto
            ("raw_cavefish", 48, "Raw Blind Cavefish", 300), ("raw_lanternfish", 50, "Raw Lanternfish", 160), ("raw_crystal_shrimp", 52, "Raw Crystal Shrimp", 185),
            ("raw_anglerfish", 53, null, 0), ("raw_gloomfin", 55, null, 0), ("raw_glow_crab", 57, "Raw Glow Crab", 150),
            // Kelp Forest
            ("raw_kelp_bass", 55, "Raw Kelp Bass", 120), ("raw_sea_bream", 57, "Raw Sea Bream", 340), ("raw_wrasse", 60, "Raw Wrasse", 280),
            ("raw_lobster", 61, "Raw Lobster", 5), ("raw_sheepshead", 63, "Raw Sheepshead", 60), ("raw_lingcod", 65, "Raw Lingcod", 140),
            // Open Sea
            ("raw_grouper", 63, null, 0), ("raw_tuna", 65, null, 0), ("raw_mahi_mahi", 67, "Raw Mahi-Mahi", 80),
            ("raw_marlin", 68, null, 0), ("raw_sailfish", 70, "Raw Sailfish", 215), ("raw_swordfish", 73, null, 0),
            // Coral Reef
            ("raw_parrotfish", 70, "Raw Parrotfish", 170), ("raw_angelfish", 72, "Raw Angelfish", 55), ("raw_triggerfish", 75, "Raw Triggerfish", 260),
            ("raw_barracuda", 76, "Raw Barracuda", 200), ("raw_moray_eel", 78, "Raw Moray Eel", 90), ("raw_reef_shark", 81, "Raw Reef Shark", 215),
            // Starfall Lagoon
            ("raw_moonray", 78, null, 0), ("raw_stormfin", 80, null, 0), ("raw_comet_carp", 83, "Raw Comet Carp", 50),
            ("raw_starscale", 85, null, 0), ("raw_nebula_eel", 87, "Raw Nebula Eel", 275), ("raw_aurora_fish", 89, "Raw Aurora Fish", 300),
            // Abyssal Trench
            ("raw_gulper_eel", 87, "Raw Gulper Eel", 260), ("raw_giant_squid", 89, "Raw Giant Squid", 345), ("raw_viperfish", 91, "Raw Viperfish", 240),
            ("raw_coelacanth", 92, "Raw Coelacanth", 230), ("raw_frilled_shark", 95, "Raw Frilled Shark", 20), ("raw_abyssal_kraken", 98, "Raw Abyssal Kraken", 320),
        };
        private static readonly Dictionary<string, int> FishLevel = Fish.ToDictionary(f => f.id, f => f.level);

        /// <summary>The Fishing level a fish belongs to, or 0 for an item that is not one of the fish.</summary>
        public static int FishLevelOf(string itemId) => itemId != null && FishLevel.TryGetValue(itemId, out var level) ? level : 0;

        // --- Waters and spots ---------------------------------------------------------------------

        // Twelve waters, each with two spots. The rods form a chain: rod N fishes water N's shallows and
        // water N-1's deep spot, so every new rod opens two spots (the Wooden Rod only the first shallows): the shallows of
        // the new water at once and the deep spot a few levels later (WaterLevels).
        // Shallows: smaller fish and more junk. Deep: bigger fish, fewer snags, more rare finds and chests.
        private sealed class Water
        {
            public string Id, Name, Scene, Description;
            public string[] Shallows, Deep, Junk;
            public (string id, float weight)[] ShallowRares, DeepRares;
        }

        private static readonly Water[] Waters =
        {
            new() { Id = "creek", Name = "Willow Creek", Scene = "water_creek",
                Description = "A clear, shallow creek under the willows. Small fish and easy casting.",
                Shallows = new[] { "raw_minnow", "raw_stickleback", "raw_perch" }, Deep = new[] { "raw_crayfish", "raw_trout", "raw_brook_char" },
                Junk = new[] { "old_boot", "driftwood", "tangled_line" },
                ShallowRares = new[] { ("waterlogged_crate", 5f), ("uncut_jade", 3f) },
                DeepRares = new[] { ("waterlogged_crate", 5f), ("uncut_jade", 3f), ("pearl", 2f), ("rainbow_trout", 2f), ("message_in_a_bottle", 1f) } },
            new() { Id = "millpond", Name = "Mill Pond", Scene = "water_millpond",
                Description = "A quiet pond behind the old water mill. Schools of roach and rudd swim under the wheel.",
                Shallows = new[] { "raw_roach", "raw_chub", "raw_rudd" }, Deep = new[] { "raw_bluegill", "raw_bream", "raw_carp" },
                Junk = new[] { "old_boot", "rusty_tin", "tangled_line" },
                ShallowRares = new[] { ("waterlogged_crate", 5f), ("uncut_jade", 3f) },
                DeepRares = new[] { ("waterlogged_crate", 5f), ("uncut_amethyst", 3f), ("old_coin", 3f), ("pearl", 2f), ("rainbow_trout", 1f) } },
            new() { Id = "pond", Name = "Lily Pond", Scene = "water_pond",
                Description = "Still water thick with lily pads. Fat, lazy fish feed in the shade.",
                Shallows = new[] { "raw_pumpkinseed", "raw_bass", "raw_tench" }, Deep = new[] { "raw_koi", "raw_catfish", "raw_gar" },
                Junk = new[] { "old_boot", "rusty_tin", "tangled_line" },
                ShallowRares = new[] { ("waterlogged_crate", 5f), ("uncut_jade", 3f), ("pearl", 2f) },
                DeepRares = new[] { ("waterlogged_crate", 4f), ("uncut_amethyst", 3f), ("pearl", 2f), ("golden_koi", 2f), ("silver_locket", 1f) } },
            new() { Id = "river", Name = "Rushing River", Scene = "water_river",
                Description = "Cold, fast water through the forest. Salmon run here, and pike wait in the pools.",
                Shallows = new[] { "raw_grayling", "raw_dace", "raw_eel" }, Deep = new[] { "raw_salmon", "raw_pike", "raw_steelhead" },
                Junk = new[] { "driftwood", "old_boot", "tangled_line" },
                ShallowRares = new[] { ("waterlogged_crate", 4f), ("uncut_amethyst", 3f), ("message_in_a_bottle", 2f) },
                DeepRares = new[] { ("waterlogged_crate", 3f), ("sunken_chest", 3f), ("uncut_topaz", 3f), ("ghost_pike", 2f), ("message_in_a_bottle", 2f) } },
            new() { Id = "falls", Name = "Misty Falls", Scene = "water_falls",
                Description = "A waterfall in the mountains, its pool always half hidden in spray. Old, wary fish live under it.",
                Shallows = new[] { "raw_whitefish", "raw_cutthroat", "raw_stone_loach" }, Deep = new[] { "raw_sturgeon", "raw_taimen", "raw_mistfin" },
                Junk = new[] { "driftwood", "old_boot", "tangled_line" },
                ShallowRares = new[] { ("waterlogged_crate", 4f), ("uncut_topaz", 3f), ("pearl", 2f) },
                DeepRares = new[] { ("sunken_chest", 4f), ("uncut_topaz", 3f), ("uncut_sapphire", 2f), ("ghost_pike", 1.5f) } },
            new() { Id = "coast", Name = "Sunlit Coast", Scene = "water_coast",
                Description = "Warm shallows off the beach. Schools of sea fish, and whatever the tide brings in.",
                Shallows = new[] { "raw_sardine", "raw_herring", "raw_mackerel" }, Deep = new[] { "raw_cod", "raw_snapper", "raw_halibut" },
                Junk = new[] { "seaweed", "rusty_tin", "old_boot" },
                ShallowRares = new[] { ("pearl", 4f), ("message_in_a_bottle", 3f), ("uncut_topaz", 3f) },
                DeepRares = new[] { ("sunken_chest", 4f), ("pearl", 3f), ("uncut_sapphire", 3f), ("pearlfish", 2f), ("barnacled_chest", 1.5f) } },
            new() { Id = "grotto", Name = "Glowmoss Grotto", Scene = "water_grotto",
                Description = "A still pool deep in a cave, lit by glowing moss. Pale, strange fish live in the dark.",
                Shallows = new[] { "raw_cavefish", "raw_lanternfish", "raw_crystal_shrimp" }, Deep = new[] { "raw_anglerfish", "raw_gloomfin", "raw_glow_crab" },
                Junk = new[] { "rusty_tin", "driftwood", "tangled_line" },
                ShallowRares = new[] { ("sunken_chest", 3f), ("uncut_sapphire", 3f) },
                DeepRares = new[] { ("sunken_chest", 3f), ("uncut_emerald", 3f), ("albino_cavefish", 2f), ("abyssal_coffer", 1f) } },
            new() { Id = "kelp", Name = "Kelp Forest", Scene = "water_kelp",
                Description = "Tall kelp sways under the waves off a rocky shore. Lobsters hide among the stems.",
                Shallows = new[] { "raw_kelp_bass", "raw_sea_bream", "raw_wrasse" }, Deep = new[] { "raw_lobster", "raw_sheepshead", "raw_lingcod" },
                Junk = new[] { "seaweed", "rusty_tin", "tangled_line" },
                ShallowRares = new[] { ("pearl", 4f), ("sunken_chest", 3f), ("uncut_emerald", 2f) },
                DeepRares = new[] { ("barnacled_chest", 3f), ("uncut_emerald", 3f), ("black_pearl", 2f), ("pearlfish", 1.5f) } },
            new() { Id = "sea", Name = "Open Sea", Scene = "water_sea",
                Description = "Deep blue water far from land. Big game fish, and wrecks on the sea floor.",
                Shallows = new[] { "raw_grouper", "raw_tuna", "raw_mahi_mahi" }, Deep = new[] { "raw_marlin", "raw_sailfish", "raw_swordfish" },
                Junk = new[] { "seaweed", "rusty_tin", "old_boot" },
                ShallowRares = new[] { ("barnacled_chest", 3f), ("pearl", 4f), ("message_in_a_bottle", 3f) },
                DeepRares = new[] { ("barnacled_chest", 4f), ("black_pearl", 3f), ("uncut_ruby", 2f), ("kraken_tentacle", 2f), ("abyssal_coffer", 1f) } },
            new() { Id = "reef", Name = "Coral Reef", Scene = "water_reef",
                Description = "A bright reef in clear warm water, crowded with colorful fish and the things that hunt them.",
                Shallows = new[] { "raw_parrotfish", "raw_angelfish", "raw_triggerfish" }, Deep = new[] { "raw_barracuda", "raw_moray_eel", "raw_reef_shark" },
                Junk = new[] { "seaweed", "rusty_tin", "old_boot" },
                ShallowRares = new[] { ("pearl", 4f), ("black_pearl", 2f), ("uncut_ruby", 2f) },
                DeepRares = new[] { ("barnacled_chest", 4f), ("uncut_ruby", 3f), ("black_pearl", 3f), ("abyssal_coffer", 1.5f) } },
            new() { Id = "lagoon", Name = "Starfall Lagoon", Scene = "water_lagoon",
                Description = "A lagoon where a star once fell. The water glows at night, and so do the fish.",
                Shallows = new[] { "raw_moonray", "raw_stormfin", "raw_comet_carp" }, Deep = new[] { "raw_starscale", "raw_nebula_eel", "raw_aurora_fish" },
                Junk = new[] { "seaweed", "driftwood", "tangled_line" },
                ShallowRares = new[] { ("barnacled_chest", 3f), ("black_pearl", 3f), ("uncut_diamond", 1.5f) },
                DeepRares = new[] { ("abyssal_coffer", 3f), ("black_pearl", 3f), ("uncut_diamond", 2f), ("comet_koi", 2f) } },
            new() { Id = "trench", Name = "Abyssal Trench", Scene = "water_trench",
                Description = "Black water above a crack in the sea floor. Whatever lives down there has never seen light.",
                Shallows = new[] { "raw_gulper_eel", "raw_giant_squid", "raw_viperfish" }, Deep = new[] { "raw_coelacanth", "raw_frilled_shark", "raw_abyssal_kraken" },
                Junk = new[] { "seaweed", "rusty_tin", "tangled_line" },
                ShallowRares = new[] { ("abyssal_coffer", 3f), ("black_pearl", 3f), ("uncut_diamond", 2f) },
                DeepRares = new[] { ("abyssal_coffer", 4f), ("uncut_diamond", 3f), ("kraken_tentacle", 2f), ("comet_koi", 1f) } },
        };

        /// <summary>One place to cast: a water's shallows or its deep spot, and the rod tier it needs.</summary>
        private sealed class Spot
        {
            public Water Water; public bool Deep; public int Tier;
            public int Level => WaterLevels.Of(Id, Rods[Tier - 1].Level);
            // The shallows keep the water's old action id, so saves that were fishing there still resume.
            public string Id => Deep ? $"fishing.{Water.Id}.deep" : $"fishing.{Water.Id}";
            public string Name => $"{Water.Name} {(Deep ? "Deep" : "Shallows")}";
            public string AssetName => Deep ? $"Fish {Water.Name} Deep" : $"Fish {Water.Name}";
            public string[] Fish => Deep ? Water.Deep : Water.Shallows;
            public (string id, float weight)[] Rares => Deep ? Water.DeepRares : Water.ShallowRares;
            // Nobody wades far from land, and a shallow creek has no deep water.
            public string Description => Water.Description + (Deep
                ? $" Cast out to the {(Water.Id == "creek" ? "deepest spot" : "deep water")}: bigger fish, fewer snags, and more rare finds and chests."
                : Water.Id is "sea" or "trench" ? " Fish near the surface: smaller fish, and a little more junk." : " Wade in along the bank: the water's smaller fish, and a little more junk.");
        }

        private static readonly Spot[] Spots = Waters.SelectMany((water, k) => new[]
        {
            new Spot { Water = water, Deep = false, Tier = k + 1 },
            new Spot { Water = water, Deep = true, Tier = k + 2 },
        }).ToArray();
        // --- Finds --------------------------------------------------------------------------------

        // Junk: (id, name, value, description).
        private static readonly (string id, string name, int value, string description)[] Junk =
        {
            ("old_boot", "Old Boot", 1, "Somebody left in a hurry and never came back for the other one."),
            ("driftwood", "Driftwood", 1, "A waterlogged branch. Not much use to anyone."),
            ("rusty_tin", "Rusty Tin", 1, "An empty tin, rusted through."),
            ("seaweed", "Seaweed", 2, "A slimy clump of weed from the bottom."),
            ("tangled_line", "Tangled Line", 1, "Somebody else's lost fishing line, in a hopeless knot."),
        };

        // Rare things that are not fish or gear: (id, name, value, kind of icon, description). Gems already exist.
        private static readonly (string id, string name, int value, string icon, string rarity, string description)[] Treasures =
        {
            ("pearl", "Pearl", 40, "pearl", "Rare", "A small, perfect pearl from an oyster that took the hook."),
            ("black_pearl", "Black Pearl", 250, "black_pearl", "Rare", "A rare pearl from the deep, dark and shining."),
            ("message_in_a_bottle", "Message in a Bottle", 75, "message_in_a_bottle", "Rare", "\"If you find this, please light a fire. We could not.\" Collectors pay well for it."),
            ("old_coin", "King's Old Coin", 25, "coin_copper", "Valuable", "A worn coin of the young king. Nobody has seen him in years. They say he's ill."),
            ("silver_locket", "Silver Locket", 120, "locket", "Valuable", "The picture inside has washed away. On the back it says: to Maris, who is always late."),
            ("gold_doubloon", "Gold Doubloon", 300, "coin_gold", "Valuable", "Paid by a ferryman who wanted to leave quickly."),
            ("captains_compass", "Captain's Compass", 650, "compass", "Valuable", "It still points true. That wasn't the ship's problem."),
            ("jeweled_goblet", "Jeweled Goblet", 1500, "goblet", "Valuable", "Gold, with small gems. One of a set of six."),
            ("sunken_crown", "Sunken Crown", 4000, "crown", "Valuable", "The Sea Court had one for every chair. They are all empty now."),
            ("leviathan_pearl", "Leviathan Pearl", 8000, "big_pearl", "Valuable", "A pearl the size of a fist, from something far bigger than an oyster."),
            ("starfall_idol", "Starfall Idol", 15000, "idol", "Valuable", "A small figure of a woman, looking up. Her hands are open. Somebody made it when people still liked her."),
        };

        // Trophy fish: rare catches worth far more than their kin. (id, name, value, hue, description).
        private static readonly (string id, string name, int value, int hue, string description)[] Trophies =
        {
            ("rainbow_trout", "Rainbow Trout", 120, 300, "A trout with every color on its scales. A creek angler's pride."),
            ("golden_koi", "Golden Koi", 300, 45, "A koi of pure gold. Said to bring luck to whoever lands it."),
            ("ghost_pike", "Ghost Pike", 450, 190, "Pale and nearly see-through. Bramble has seen it twice and hasn't told anybody."),
            ("pearlfish", "Pearlfish", 600, 30, "A silver fish with a pearl-white sheen. Rare and prized at market."),
            ("albino_cavefish", "Albino Cavefish", 900, 0, "A ghost-white cavefish that has never seen the sun."),
            ("kraken_tentacle", "Kraken Tentacle", 1400, 320, "A severed tentacle as long as a boat. Whatever it came from got away."),
            ("comet_koi", "Comet Koi", 2500, 200, "A koi that trails light like a falling star."),
        };

        // Rare gear for several skills, found in chests: (id, name, value, skill, slot, xp, speed, yield, level, icon, description).
        private static readonly (string id, string name, int value, string skill, EquipmentSlot slot, int xp, int speed, int yield, int level, string icon, string description)[] Gear =
        {
            ("anglers_lucky_charm", "Angler's Lucky Charm", 400, "fishing", EquipmentSlot.Accessory, 4, 0, 4, 20, "charm", "A lucky charm whittled from driftwood. Fish seem to like it."),
            ("eelskin_boots", "Eelskin Boots", 700, "fishing", EquipmentSlot.Boots, 0, 6, 0, 35, "boots", "Slick boots that never slip on wet rocks."),
            ("sunken_captains_hat", "Sunken Captain's Hat", 1600, "fishing", EquipmentSlot.Helmet, 6, 0, 3, 55, "hat", "He went back for one more passenger."),
            ("tidecaller_ring", "Sea Court Ring", 1800, ItemDefinition.AnySkill, EquipmentSlot.Ring1, 3, 0, 2, 40, "ring", "The ladies of the Sea Court wore it when the bells rang."),
            ("drowned_miners_lamp", "Drowned Miner's Lamp", 1200, "mining", EquipmentSlot.Accessory, 6, 0, 0, 45, "lamp", "From a flooded shaft. It still lights at a touch, as if somebody were coming back for it."),
            ("kelpwoven_satchel", "Kelpwoven Satchel", 1200, "herbalism", EquipmentSlot.Accessory, 0, 0, 6, 45, "satchel", "A satchel woven from sea kelp. Herbs stay fresh in it for days."),
            ("coral_chefs_apron", "Coral Chef's Apron", 1300, "cooking", EquipmentSlot.Chest, 6, 0, 0, 50, "apron", "A ship cook's apron, stiff with salt and coral dust."),
            ("mossback_cloak", "Mossback Hunter's Cloak", 1300, "hunting", EquipmentSlot.Chest, 0, 5, 0, 50, "cloak", "It lay under a tree in Spiritwood, folded. A flute had been lying on it."),
        };

        // Chests, opened from the bank: (id, name, value, rolls, wood colour, description, loot as (id, chance, min, max)).
        private static readonly (string id, string name, int value, int rolls, Color32 colour, string description, (string id, float chance, int min, int max)[] loot)[] Chests =
        {
            ("waterlogged_crate", "Waterlogged Crate", 15, 1, new Color32(120, 92, 60, 255), "A soggy crate hauled up from the bottom. Open it in the bank.", new[]
            {
                ("old_coin", 29f, 1, 3), ("earthworm", 16f, 3, 6), ("worm_bait", 14f, 10, 20), ("uncut_jade", 12f, 1, 1),
                ("silver_locket", 9f, 1, 1), ("uncut_amethyst", 8f, 1, 1), ("pearl", 6f, 1, 1),
                ("anglers_lucky_charm", 3f, 1, 1), ("gold_doubloon", 3f, 1, 1),
            }),
            ("sunken_chest", "Sunken Chest", 60, 2, new Color32(100, 70, 44, 255), "An iron-bound chest from a wreck. Two finds inside. Open it in the bank.", new[]
            {
                ("old_coin", 20f, 3, 8), ("gold_doubloon", 16f, 1, 2), ("uncut_topaz", 13f, 1, 1), ("uncut_sapphire", 11f, 1, 1),
                ("silver_locket", 10f, 1, 2), ("pearl", 9f, 1, 2), ("captains_compass", 7f, 1, 1), ("nightcrawler", 6f, 3, 6),
                ("eelskin_boots", 2.5f, 1, 1), ("anglers_lucky_charm", 2.5f, 1, 1), ("jeweled_goblet", 2f, 1, 1), ("drowned_miners_lamp", 1f, 1, 1),
            }),
            ("barnacled_chest", "Barnacled Treasure Chest", 200, 2, new Color32(84, 96, 92, 255), "A treasure chest crusted with barnacles. Two finds inside. Open it in the bank.", new[]
            {
                ("gold_doubloon", 24f, 2, 5), ("uncut_emerald", 13f, 1, 1), ("captains_compass", 12f, 1, 1), ("black_pearl", 10f, 1, 1),
                ("uncut_ruby", 9f, 1, 1), ("jeweled_goblet", 9f, 1, 1), ("tidecaller_ring", 5f, 1, 1), ("sunken_captains_hat", 4f, 1, 1),
                ("coral_chefs_apron", 4f, 1, 1), ("kelpwoven_satchel", 3f, 1, 1), ("mossback_cloak", 3f, 1, 1),
                ("sunken_crown", 2.5f, 1, 1), ("leviathan_pearl", 1.5f, 1, 1),
            }),
            ("abyssal_coffer", "Abyssal Coffer", 600, 3, new Color32(60, 50, 86, 255), "A black coffer from the deepest water. Three finds inside. Open it in the bank.", new[]
            {
                ("gold_doubloon", 22f, 4, 10), ("jeweled_goblet", 13f, 1, 1), ("uncut_diamond", 12f, 1, 1), ("uncut_ruby", 12f, 1, 1),
                ("sunken_crown", 9f, 1, 1), ("tidecaller_ring", 6f, 1, 1), ("leviathan_pearl", 6f, 1, 1), ("drowned_miners_lamp", 5f, 1, 1),
                ("glowworm", 4.5f, 3, 6), ("mossback_cloak", 4f, 1, 1), ("sunken_captains_hat", 4f, 1, 1), ("starfall_idol", 2.5f, 1, 1),
            }),
        };

        // --- Worms and bait -------------------------------------------------------------------------

        // Worms turn up while picking herbs: (id, name, value, herbalism levels from..to, description).
        private static readonly (string id, string name, int value, int from, int to, string description)[] Worms =
        {
            ("earthworm", "Earthworm", 2, 1, 34, "A fat worm dug up with the roots. Fish love them."),
            ("nightcrawler", "Nightcrawler", 5, 35, 64, "A long, lively worm that comes out at dusk."),
            ("glowworm", "Glowworm", 10, 65, 99, "A worm that glows faintly in the dark water. Big fish can't resist it."),
        };
        private const float WormChancePercent = 4f;

        /// <summary>Worms: a small chance on every herb pick, the kind set by the herb's level.</summary>
        internal static void SetWormDrops(SkillDefinition herbalism, System.Func<string, ItemDefinition> find)
        {
            if (herbalism == null) return;
            foreach (var pick in herbalism.Actions.Where(a => a != null && !a.IsSupply))
            {
                var worm = Worms.First(w => pick.RequiredLevel >= w.from && pick.RequiredLevel <= w.to || w.to == 99);
                if (pick.ChanceDrops.Count == 1 && pick.ChanceDrops[0].item == find(worm.id)) continue;
                pick.EditorSetChanceDrops(new[] { new ChanceDrop(find(worm.id), WormChancePercent) });
                EditorUtility.SetDirty(pick);
            }
        }

        // Baits, one about every 15 Fishing levels, each a step of about 5 to 10% above the one before in XP and in gold. Each recipe makes 15. Effects: junk, best fish, rare
        // finds (all percent weight changes) and how much sooner fish bite.
        private sealed class Bait
        {
            public string Id, Name, Description; public int Level, Value, Xp, Junk, BigFish, Rare, Bite;
            public (string item, int qty)[] Recipe; public Color32 Colour;
        }
        private static readonly Bait[] Baits =
        {
            new() { Id = "worm_bait", Name = "Worm Bait", Level = 1, Value = 1, Xp = 4, Junk = -50, Recipe = new[] { ("earthworm", 1) },
                Colour = new(196, 112, 120, 255), Description = "Plain worms on a hook. Fish take it before the junk drifts in." },
            new() { Id = "chum_bait", Name = "Chum Bait", Level = 15, Value = 2, Xp = 10, Bite = 25, Recipe = new[] { ("earthworm", 1), ("raw_chicken", 1) },
                Colour = new(178, 74, 60, 255), Description = "Chopped meat and worms. The smell brings fish in fast." },
            new() { Id = "nightcrawler_bait", Name = "Nightcrawler Bait", Level = 30, Value = 4, Xp = 20, Bite = 28, BigFish = 75, Recipe = new[] { ("nightcrawler", 1), ("raw_pork", 1) },
                Colour = new(120, 86, 140, 255), Description = "A big wriggling mouthful. The best fish in the water go for it." },
            new() { Id = "glimmer_bait", Name = "Glimmer Bait", Level = 45, Value = 6, Xp = 45, Bite = 31, BigFish = 75, Rare = 60, Recipe = new[] { ("nightcrawler", 1), ("raw_venison", 1) },
                Colour = new(222, 190, 90, 255), Description = "Bait that catches the light. Things that shine below come up with it." },
            new() { Id = "bloodworm_bait", Name = "Bloodworm Bait", Level = 60, Value = 9, Xp = 100, Bite = 34, BigFish = 75, Rare = 80, Junk = -50, Recipe = new[] { ("nightcrawler", 2), ("raw_bear_meat", 1) },
                Colour = new(150, 30, 40, 255), Description = "Rich, bloody bait. Fish bite sooner, bigger fish come up, and junk rarely does." },
            new() { Id = "glowworm_bait", Name = "Glowworm Bait", Level = 75, Value = 14, Xp = 220, Bite = 37, BigFish = 90, Rare = 100, Junk = -75, Recipe = new[] { ("glowworm", 1), ("raw_griffin_meat", 1) },
                Colour = new(120, 220, 170, 255), Description = "The finest bait there is: it glows, it smells, and everything in the deep wants it." },
        };

        // --- Catch tables -----------------------------------------------------------------------------

        private readonly struct Line
        {
            public readonly string Id; public readonly float Weight; public readonly int Xp; public readonly bool Junk, Rare;
            public Line(string id, float weight, int xp, bool junk = false, bool rare = false) { Id = id; Weight = weight; Xp = xp; Junk = junk; Rare = rare; }
        }

        // Small fish that a recipe, a quest or a building asks for. A better rod leaves them alone but for this part of its fish, which
        // comes off the next bigger one. So nobody has to look for an old rod (a test looks at every fish there is).
        private static readonly string[] AlwaysBite = { "raw_minnow", "raw_bluegill", "raw_salmon", "raw_sardine", "raw_grouper" };
        private const float AlwaysBiteShare = .12f;

        /// <summary>
        /// What rod <paramref name="rodIndex"/> catches at a spot it can fish (its tier or higher): the spot's
        /// fish it reaches (up to 8 levels above the rod, 2 for the Wooden Rod), minus the ones far below it
        /// (28 levels), keeping at least two and a few of those that are <see cref="AlwaysBite"/>; the rod's junk share split over the water's junk (less in the
        /// deep); its rare share over the spot's rare finds (much more in the deep).
        /// </summary>
        private static List<Line> BuildTable(Spot spot, int rodIndex, IReadOnlyDictionary<string, int> fishXp)
        {
            var rod = Rods[rodIndex];
            int reach = rod.Level + (rodIndex == 0 ? 2 : 8);
            var pool = spot.Fish.OrderBy(id => FishLevel[id]).ToList();
            var reachable = pool.Where(id => FishLevel[id] <= reach).ToList();
            if (reachable.Count == 0) reachable = pool.Take(1).ToList();
            var window = reachable.Where(id => FishLevel[id] >= rod.Level - 28).ToList();
            if (window.Count < 2) window = reachable.Skip(Math.Max(0, reachable.Count - 2)).ToList();

            var rares = spot.Rares;
            float rareShare = rares.Length > 0 ? rod.Rare * (spot.Deep ? 1.5f : .6f) : 0;
            float junkShare = rod.Junk * (spot.Deep ? .75f : 1f);
            float fishShare = 100f - junkShare - rareShare;
            // Most catches come from the upper-middle of what the rod reaches; the Wooden Rod mostly lands its smallest fish.
            float peak = rodIndex == 0 ? 0f : .62f;
            var weights = window.Select((_, i) => .35f + 1f - Mathf.Abs((i + .5f) / window.Count - peak)).ToArray();
            float weightSum = weights.Sum();
            var lines = new List<Line>();
            var small = reachable.Where(id => AlwaysBite.Contains(id) && !window.Contains(id)).ToList();
            foreach (string id in small) lines.Add(new Line(id, Round(fishShare * AlwaysBiteShare), fishXp[id]));
            for (int i = 0; i < window.Count; i++)
                lines.Add(new Line(window[i], Round(fishShare * (weights[i] / weightSum - (i == 0 ? AlwaysBiteShare * small.Count : 0))), fishXp[window[i]]));
            int smallestXp = fishXp[window[0]], biggestXp = fishXp[window[^1]];
            int junkXp = Mathf.Max(1, Mathf.RoundToInt(smallestXp / 4f));
            foreach (var junk in spot.Water.Junk)
                lines.Add(new Line(junk, Round(junkShare / spot.Water.Junk.Length), junkXp, junk: true));
            float rareSum = rares.Sum(r => r.weight);
            if (rareShare > 0)
                foreach (var rare in rares)
                    lines.Add(new Line(rare.id, Round(rareShare * rare.weight / rareSum), biggestXp, rare: true));
            return lines;
        }
        private static float Round(float percent) => Mathf.Round(percent * 100f) / 100f;

        private static double ExpectedXp(List<Line> lines)
        {
            double weight = lines.Sum(l => (double)l.Weight);
            return weight <= 0 ? 0 : lines.Sum(l => l.Weight * (double)l.Xp) / weight;
        }

        // --- Pace ---------------------------------------------------------------------------------

        // The gathering pace (BalanceTests): days per level band, about 30 days from 1 to 99.
        private static readonly (int from, int to, double days)[] Bands = { (1, 40, 1.25), (40, 60, 3.75), (60, 80, 8.75), (80, 99, 16.9) };
        private static int Band(int level) => level < 40 ? 0 : level < 60 ? 1 : level < 80 ? 2 : 3;

        // XP per second the old one-fish-per-level ladder gave at a level, the starting point for fish XP.
        private static readonly (int level, double rate)[] ReferenceRates =
        {
            (1, 1.33), (5, 2), (8, 2.33), (10, 2.67), (15, 3), (20, 3.33), (24, 3.67), (27, 4), (31, 4.33), (35, 4.67),
            (38, 5), (42, 10), (46, 15), (50, 22), (53, 30.7), (57, 47.3), (61, 63.3), (65, 95), (68, 139.7), (72, 232.7),
            (76, 380), (80, 616.7), (85, 1022.3), (90, 1694.3), (95, 2808.3), (99, 4000),
        };

        private static double ReferenceRate(int level)
        {
            for (int i = 1; i < ReferenceRates.Length; i++)
            {
                var (l0, r0) = ReferenceRates[i - 1];
                var (l1, r1) = ReferenceRates[i];
                if (level > l1) continue;
                double t = (level - l0) / (double)(l1 - l0);
                return Math.Exp(Math.Log(r0) + (Math.Log(r1) - Math.Log(r0)) * t);
            }
            return ReferenceRates[^1].rate;
        }

        private static int BestRodAt(int level)
        {
            int best = 0;
            for (int i = 0; i < Rods.Length; i++) if (Rods[i].Level <= level) best = i;
            return best;
        }

        /// <summary>The best XP per second at a level: any rod the player can hold, at any spot it can fish.</summary>
        private static double BestRate(int level, IReadOnlyDictionary<string, int> fishXp)
        {
            double best = 0;
            foreach (var spot in Spots)
            {
                if (spot.Level > level) continue;
                for (int r = spot.Tier - 1; r < Rods.Length; r++)
                {
                    if (Rods[r].Level > level) continue;
                    best = Math.Max(best, ExpectedXp(BuildTable(spot, r, fishXp)) / BiteSeconds(r));
                }
            }
            return best;
        }

        private static double Days(int from, int to, IReadOnlyDictionary<string, int> fishXp)
        {
            double seconds = 0;
            for (int level = from; level < to; level++)
                seconds += (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / BestRate(level, fishXp);
            return seconds / 86400;
        }

        /// <summary>
        /// Each fish's XP per catch: the old rate at its level times the bite wait there, then scaled per
        /// level band until every band takes its target time (within 3%).
        /// </summary>
        private static Dictionary<string, int> CalibrateFishXp(System.Text.StringBuilder log)
        {
            var tune = new double[Bands.Length];
            for (int b = 0; b < tune.Length; b++) tune[b] = 1;
            Dictionary<string, int> xp = null;
            for (int round = 0; round < 30; round++)
            {
                xp = Fish.ToDictionary(f => f.id, f => Math.Max(1, (int)Math.Round(
                    ReferenceRate(f.level) * BiteSeconds(BestRodAt(f.level)) * tune[Band(f.level)])));
                bool settled = true;
                for (int b = 0; b < Bands.Length; b++)
                {
                    double ratio = Days(Bands[b].from, Bands[b].to, xp) / Bands[b].days;
                    if (Math.Abs(ratio - 1) > .03) settled = false;
                    tune[b] *= Math.Clamp(ratio, .5, 2);
                }
                if (settled) break;
            }
            foreach (var (from, to, days) in Bands)
                log.AppendLine($"pace {from}-{to}: {Days(from, to, xp):0.00} days (target {days})");
            log.AppendLine($"pace 1-99: {Days(1, 99, xp):0.00} days (target 30)");
            return xp;
        }

        // --- Build ----------------------------------------------------------------------------------

        [MenuItem("Pachari/Rebuild Fishing (areas, rods, catches)")]
        public static void Rebuild() => Debug.Log(Run());

        public static string Run()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) return "No skill database.";
            var fishing = database.Get("fishing");
            var woodworking = database.Get("woodworking");
            var cooking = database.Get("cooking");
            if (fishing == null || woodworking == null || cooking == null) return "Fishing, Woodworking or Cooking is missing.";
            if (!AssetDatabase.IsValidFolder(TreasureFolder)) AssetDatabase.CreateFolder(RodFolder.Substring(0, RodFolder.LastIndexOf('/')), "treasure");

            var items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Pachari/Data" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(i => i != null && !string.IsNullOrEmpty(i.Id)).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            ItemDefinition Find(string id) => items.TryGetValue(id, out var item) ? item : throw new Exception($"No item '{id}'.");
            var log = new System.Text.StringBuilder();
            var fishXp = CalibrateFishXp(log);

            // Junk, worms, treasures, trophies and new fish.
            foreach (var junk in Junk) items[junk.id] = EnsureItem(junk.id, junk.name, junk.value, "Junk", junk.description, items, () => EnsureFindIcon(junk.id));
            foreach (var worm in Worms) items[worm.id] = EnsureItem(worm.id, worm.name, worm.value, "Bait material", worm.description, items, () => EnsureFindIcon(worm.id));
            foreach (var treasure in Treasures)
                items[treasure.id] = EnsureItem(treasure.id, treasure.name, treasure.value, treasure.rarity, treasure.description, items,
                    () => EnsureFindIcon(treasure.icon, treasure.id));
            foreach (var trophy in Trophies)
                items[trophy.id] = EnsureItem(trophy.id, trophy.name, trophy.value, "Trophy", trophy.description, items,
                    () => EnsureFishIcon(trophy.id, trophy.hue, trophy: true));
            var homes = Spots.SelectMany(s => s.Fish.Select(f => (f, s.Water))).GroupBy(p => p.f).ToDictionary(g => g.Key, g => g.First().Item2);
            var unhomed = Fish.Where(f => !homes.ContainsKey(f.id)).Select(f => f.id).ToList();
            if (unhomed.Count > 0) throw new Exception("Fish in no water: " + string.Join(", ", unhomed));
            foreach (var fish in Fish.Where(f => f.name != null))
            {
                int value = Mathf.Max(1, Mathf.RoundToInt(fish.level * .95f));
                items[fish.id] = EnsureItem(fish.id, fish.name, value, "", $"A catch from {(homes[fish.id].Id == "creek" ? "" : "the ")}{homes[fish.id].Name}.", items,
                    () => EnsureFishIcon(fish.id, fish.hue, trophy: false));
            }

            // Rare gear, then chests (their loot is all made by now).
            foreach (var gear in Gear)
            {
                if (!items.TryGetValue(gear.id, out var item))
                {
                    item = ScriptableObject.CreateInstance<ItemDefinition>();
                    item.EditorInitEquipment(gear.id, gear.name, gear.value, gear.skill, gear.slot, gear.xp, gear.speed, gear.yield);
                    AssetDatabase.CreateAsset(item, $"{TreasureFolder}/{gear.name.Replace("'", "")}.asset");
                    items[gear.id] = item;
                    log.AppendLine($"new gear {gear.name}");
                }
                item.EditorInitEquipment(gear.id, gear.name, gear.value, gear.skill, gear.slot, gear.xp, gear.speed, gear.yield);
                item.EditorSetRequiredSkillLevel(gear.level);
                item.EditorSetRarity("Rare");
                item.EditorSetDescription(gear.description);
                item.EditorSetIcon(EnsureFindIcon(gear.icon, gear.id));
                EditorUtility.SetDirty(item);
            }

            // Baits go in Fishing's Bait slot; each is cooked in Cooking's Bait tab from worms and raw meat.
            var baitItems = new List<ItemDefinition>();
            var baitActions = new List<SkillAction>();
            foreach (var spec in Baits)
            {
                if (!items.TryGetValue(spec.Id, out var bait))
                {
                    bait = ScriptableObject.CreateInstance<ItemDefinition>();
                    bait.EditorInitEquipment(spec.Id, spec.Name, spec.Value, "fishing", EquipmentSlot.Bait, 0, 0, 0);
                    AssetDatabase.CreateAsset(bait, $"{RodFolder}/{spec.Name}.asset");
                    items[spec.Id] = bait;
                    log.AppendLine($"new bait {spec.Name}");
                }
                bait.EditorInitEquipment(spec.Id, spec.Name, spec.Value, "fishing", EquipmentSlot.Bait, 0, 0, 0);
                bait.EditorSetRequiredSkillLevel(spec.Level);
                bait.EditorSetBait(spec.Junk, spec.BigFish, spec.Rare, spec.Bite);
                bait.EditorSetRarity("Bait");
                bait.EditorSetDescription(spec.Description);
                bait.EditorSetIcon(EnsureBaitIcon(spec));
                EditorUtility.SetDirty(bait);
                baitItems.Add(bait);

                // Bait is cooked: a recipe in Cooking's Bait tab (moved there from Fishing, keeping the asset).
                string path = $"{CookingActions}/Make {spec.Name}.asset";
                string oldPath = $"{FishingActions}/Make {spec.Name}.asset";
                if (AssetDatabase.LoadAssetAtPath<SkillAction>(path) == null && AssetDatabase.LoadAssetAtPath<SkillAction>(oldPath) != null)
                    AssetDatabase.MoveAsset(oldPath, path);
                var make = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
                if (make == null)
                {
                    make = ScriptableObject.CreateInstance<SkillAction>();
                    AssetDatabase.CreateAsset(make, path);
                }
                make.EditorInit($"cooking.bait.{spec.Id}", $"Make {spec.Name}", cooking, spec.Level, 2f, spec.Xp, bait, 15);
                make.EditorSetRecipe(spec.Recipe.Select(r => new RecipeIngredient(Find(r.item), r.qty)));
                make.EditorSetCategory("Bait");
                EditorUtility.SetDirty(make);
                baitActions.Add(make);
            }

            foreach (var chest in Chests)
            {
                float total = chest.loot.Sum(l => l.chance);
                if (Mathf.Abs(total - 100f) > .01f) throw new Exception($"{chest.name}: loot chances add up to {total}, not 100.");
                var item = EnsureItem(chest.id, chest.name, chest.value, "Chest", chest.description, items, () => EnsureChestIcon(chest.id, chest.colour));
                item.EditorSetChest(chest.loot.Select(l => new ChestDrop(Find(l.id), l.chance, l.min, l.max)), chest.rolls);
                EditorUtility.SetDirty(item);
                items[chest.id] = item;
            }

            SetWormDrops(database.Get("herbalism"), id => items[id]);

            // Rods: tier, level and bite wait. What they catch is on each area.
            var rods = new List<ItemDefinition>();
            for (int i = 0; i < Rods.Length; i++)
            {
                var spec = Rods[i];
                if (!items.TryGetValue(spec.Id, out var rod))
                {
                    rod = ScriptableObject.CreateInstance<ItemDefinition>();
                    rod.EditorInitEquipment(spec.Id, spec.Name, spec.Value, "fishing", EquipmentSlot.Tool, 0, 0, 0);
                    AssetDatabase.CreateAsset(rod, $"{RodFolder}/{spec.Name}.asset");
                    items[spec.Id] = rod;
                    log.AppendLine($"new rod {spec.Name}");
                }
                if (spec.Base != null) rod.EditorSetIcon(EnsureRodIcon(spec));
                rod.EditorSetValue(spec.Value);
                rod.EditorSetToolTier(i + 1);
                rod.EditorSetRequiredSkillLevel(spec.Level);
                rod.EditorSetBiteSeconds(BiteSeconds(i));
                rod.EditorSetDescription(spec.Rare > 0
                    ? $"A tier {i + 1} rod: fish bite every {BiteSeconds(i):0.#}s, with a {spec.Rare:0.#}% chance of a rare find each cast."
                    : $"A plain rod for small fish: they bite every {BiteSeconds(i):0.#}s, and junk comes up often.");
                EditorUtility.SetDirty(rod);
                rods.Add(rod);
            }
            // The fishing starter kit's rod works like a Willow Rod.
            if (items.TryGetValue("fishing_tool_kit", out var kitRod))
            {
                kitRod.EditorSetToolTier(2);
                kitRod.EditorSetBiteSeconds(BiteSeconds(1));
                EditorUtility.SetDirty(kitRod);
            }

            // Spots: a cast action each (a water's shallows and its deep spot), needing its rod tier,
            // with a catch table for that rod and every better one.
            var areaActions = new List<SkillAction>();
            foreach (var spot in Spots)
            {
                string path = $"{FishingActions}/{spot.AssetName}.asset";
                var action = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
                if (action == null)
                {
                    action = ScriptableObject.CreateInstance<SkillAction>();
                    AssetDatabase.CreateAsset(action, path);
                    log.AppendLine($"new spot {spot.Name}");
                }
                action.EditorInit(spot.Id, spot.Name, fishing, spot.Level, BiteSeconds(spot.Tier - 1), 0, null);
                action.EditorSetRequiredToolTier(spot.Tier);
                action.EditorSetCatchesFromTool(true);
                action.EditorSetCategory("Waters");
                var tables = new List<RodCatchTable>();
                for (int r = spot.Tier - 1; r < Rods.Length; r++)
                    tables.Add(new RodCatchTable(r + 1, BuildTable(spot, r, fishXp)
                        .Select(l => new CatchEntry(Find(l.Id), l.Weight, l.Xp, l.Junk, l.Rare))));
                action.EditorSetArea(tables, spot.Water.Scene, spot.Description, spot.Tier, spot.Water.Name, spot.Deep);
                EditorUtility.SetDirty(action);
                areaActions.Add(action);
            }
            // Fishing: the areas, then the bait recipes; the rods in tier order, then the baits, in its gear list.
            var keep = new HashSet<SkillAction>(areaActions);
            var oldActions = fishing.Actions.Where(a => a != null && !keep.Contains(a)).ToList();
            fishing.EditorSetActions(areaActions);
            // Cooking: its own recipes, then the baits (their own tab).
            cooking.EditorSetActions(cooking.Actions.Where(a => a != null && !baitActions.Contains(a) && (a.Item == null || !a.Item.IsBait))
                .Concat(baitActions));
            EditorUtility.SetDirty(cooking);
            var gearList = fishing.EquipmentItems.Where(i => i != null && !rods.Contains(i) && !baitItems.Contains(i)).ToList();
            fishing.EditorSetEquipment(gearList.Concat(rods).Concat(baitItems));
            EditorUtility.SetDirty(fishing);
            foreach (var old in oldActions)
            {
                string path = AssetDatabase.GetAssetPath(old);
                if (path.StartsWith(FishingActions + "/")) AssetDatabase.DeleteAsset(path);
            }
            if (oldActions.Count > 0) log.AppendLine($"removed {oldActions.Count} old fishing actions");

            // Woodworking: a carving recipe for every rod, in level order.
            var carving = woodworking.Actions.Where(a => a != null).ToList();
            foreach (var spec in Rods)
            {
                var rod = items[spec.Id];
                var recipe = carving.FirstOrDefault(a => a.Item == rod);
                if (recipe == null)
                {
                    recipe = ScriptableObject.CreateInstance<SkillAction>();
                    AssetDatabase.CreateAsset(recipe, $"{WoodworkingActions}/Carve {spec.Name}.asset");
                    carving.Add(recipe);
                    log.AppendLine($"new recipe Carve {spec.Name}");
                }
                // Saves store recipe ids: an existing recipe keeps its own.
                string recipeId = string.IsNullOrEmpty(recipe.Id) ? $"woodworking.{spec.Id}" : recipe.Id;
                recipe.EditorInit(recipeId, $"Carve {spec.Name}", woodworking, spec.Level, 3f, spec.CarveXp, rod);
                recipe.EditorSetRecipe(spec.Recipe.Select(r => new RecipeIngredient(Find(r.item), r.qty)));
                recipe.EditorSetCategory("Fishing");
                EditorUtility.SetDirty(recipe);
            }
            woodworking.EditorSetActions(carving.OrderBy(a => a.RequiredLevel));
            EditorUtility.SetDirty(woodworking);

            database.ClearIndex();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            EnsureBaitSlotIcon();

            // A summary: each spot with its first and best rod.
            foreach (var area in areaActions)
            {
                foreach (var table in new[] { area.RodTables.First(), area.RodTables.Last() })
                {
                    var odds = table.catches;
                    log.AppendLine($"{area.DisplayName} with tier {table.rodTier}: ~{CatchOdds.ExpectedXp(odds, null):N0} XP/catch · " +
                                   string.Join(", ", odds.Select((c, i) => $"{c.item.DisplayName.Replace("Raw ", "")} {CatchOdds.Percent(odds, i, null):0.##}%")));
                }
            }
            return log.ToString();
        }

        private static ItemDefinition EnsureItem(string id, string name, int value, string rarity, string description,
            Dictionary<string, ItemDefinition> items, Func<Texture2D> icon)
        {
            if (!items.TryGetValue(id, out var item))
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInit(id, name, value);
                AssetDatabase.CreateAsset(item, $"{CatchFolder}/{name.Replace("'", "")}.asset");
                item.EditorSetIcon(icon());
            }
            else if (item.Icon == null) item.EditorSetIcon(icon());
            item.EditorSetValue(value);
            item.EditorSetRarity(rarity);
            item.EditorSetDescription(description);
            EditorUtility.SetDirty(item);
            return item;
        }

        // --- Icons --------------------------------------------------------------------------------

        // A new rod is an existing rod icon with its shaft and line recoloured and a new bobber colour.
        private static Texture2D EnsureRodIcon(Rod spec)
        {
            string path = $"{IconFolder}/item_{spec.Id}.png";
            if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes($"{IconFolder}/item_{spec.Base}.png"));
            var pixels = source.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                if (c.a == 0) continue;
                int x = i % source.width, y = source.height - 1 - i / source.width; // y down, as in the PNG
                Color.RGBToHSV(c, out float h, out float s, out float v);
                bool grip = x < 10 && y > 14;
                bool bobber = x >= 18 && y >= 18;
                if (bobber && s > .5f && spec.Bobber >= 0)
                    pixels[i] = Hsv(spec.Bobber / 360f, s, v, c.a);
                else if (!grip && !bobber && v > .12f)
                    pixels[i] = Hsv(Mathf.Repeat(h + spec.Hue / 360f, 1f), Mathf.Clamp01(s * spec.Sat), Mathf.Clamp01(v * spec.Val), c.a);
            }
            var icon = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            icon.SetPixels32(pixels);
            File.WriteAllBytes(path, icon.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(source);
            UnityEngine.Object.DestroyImmediate(icon);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D EnsureBaitIcon(Bait spec)
        {
            string path = $"{IconFolder}/item_{spec.Id}.png";
            if (!File.Exists(path))
            {
                var art = new PixelCanvas();
                art.BaitTin(spec.Colour);
                File.WriteAllBytes(path, art.Finish());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // The empty Bait slot shows a worm outline in the same pale grey as the other empty slots.
        private static void EnsureBaitSlotIcon()
        {
            const string path = "Assets/Pachari/Resources/Pachari/EquipmentSlots/bait.png";
            const string pattern = "Assets/Pachari/Resources/Pachari/EquipmentSlots/accessory.png";
            if (File.Exists(path) || !File.Exists(pattern)) return;
            var sample = new Texture2D(2, 2);
            sample.LoadImage(File.ReadAllBytes(pattern));
            var pixels = sample.GetPixels32();
            Color32 tone = pixels.Where(p => p.a > 200).GroupBy(p => (p.r, p.g, p.b)).OrderByDescending(g => g.Count()).First().First();
            var art = new PixelCanvas(sample.width);
            art.Worm(tone, outline: false);
            File.WriteAllBytes(path, art.Finish(outline: false));
            UnityEngine.Object.DestroyImmediate(sample);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static Color32 Hsv(float h, float s, float v, byte a)
        {
            Color32 c = Color.HSVToRGB(h, s, v);
            c.a = a;
            return c;
        }

        // Junk, worms, treasures and rare gear get a small 32x32 pixel icon of their own (kept if one exists).
        // Most are placeholders until they are painted.
        private static Texture2D EnsureFindIcon(string kind, string id = null)
        {
            id ??= kind;
            string path = $"{IconFolder}/item_{id}.png";
            if (!File.Exists(path))
            {
                var art = new PixelCanvas();
                switch (kind)
                {
                    case "tangled_line": art.Worm(new Color32(214, 214, 200, 255)); art.Worm(new Color32(170, 190, 200, 255), shift: 5); break;
                    case "coin_copper": art.Coin(new Color32(190, 120, 70, 255)); break;
                    case "coin_gold": art.Coin(new Color32(236, 196, 80, 255)); break;
                    case "locket": art.Locket(); break;
                    case "compass": art.Compass(); break;
                    case "goblet": art.Goblet(); break;
                    case "crown": art.Crown(); break;
                    case "big_pearl": art.Pearl(new Color32(226, 236, 244, 255), big: true); break;
                    case "idol": art.Idol(); break;
                    case "charm": art.Charm(); break;
                    case "boots": art.Boot(new Color32(70, 110, 100, 255)); break;
                    case "hat": art.Hat(); break;
                    case "ring": art.Ring(new Color32(90, 190, 160, 255)); break;
                    case "lamp": art.Lamp(); break;
                    case "satchel": art.Satchel(); break;
                    case "apron": art.Garment(new Color32(232, 130, 110, 255), apron: true); break;
                    case "cloak": art.Garment(new Color32(86, 120, 70, 255), apron: false); break;
                    case "old_boot": art.Boot(); break;
                    case "driftwood": art.Driftwood(); break;
                    case "rusty_tin": art.Tin(); break;
                    case "seaweed": art.Seaweed(); break;
                    case "pearl": art.Pearl(new Color32(236, 232, 222, 255)); break;
                    case "black_pearl": art.Pearl(new Color32(70, 58, 92, 255)); break;
                    case "message_in_a_bottle": art.Bottle(); break;
                    case "earthworm": art.Worm(new Color32(206, 120, 120, 255)); break;
                    case "nightcrawler": art.Worm(new Color32(150, 92, 120, 255)); break;
                    case "glowworm": art.Worm(new Color32(150, 236, 170, 255)); break;
                    default: return null;
                }
                File.WriteAllBytes(path, art.Finish());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // A placeholder fish: one shape, coloured per fish; trophies get a gold fin and shine.
        private static Texture2D EnsureFishIcon(string id, int hue, bool trophy)
        {
            string path = $"{IconFolder}/item_{id}.png";
            if (!File.Exists(path))
            {
                var art = new PixelCanvas();
                art.Fish(Hsv(hue / 360f, trophy ? .55f : .45f, trophy ? .95f : .8f, 255), trophy);
                File.WriteAllBytes(path, art.Finish());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D EnsureChestIcon(string id, Color32 wood)
        {
            string path = $"{IconFolder}/item_{id}.png";
            if (!File.Exists(path))
            {
                var art = new PixelCanvas();
                art.Chest(wood);
                File.WriteAllBytes(path, art.Finish());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Tiny pixel painter: flat shapes, light from the top left, a dark outline.</summary>
        private sealed class PixelCanvas
        {
            private readonly int Size;
            private readonly Color32[] px;
            public PixelCanvas(int size = 32) { Size = size; px = new Color32[size * size]; }
            private static readonly Color32 Outline = new(20, 12, 18, 255);

            private void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < Size && y < Size) px[(Size - 1 - y) * Size + x] = c; }

            private static Color32 Shade(Color32 c, float k) =>
                new((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);

            // An ellipse lit from the top left: lighter there, darker at the bottom right.
            private void Ellipse(float cx, float cy, float rx, float ry, Color32 c)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float dx = (x + .5f - cx) / rx, dy = (y + .5f - cy) / ry;
                        if (dx * dx + dy * dy > 1) continue;
                        float light = -(dx + dy) * .5f;
                        Set(x, y, Shade(c, 1f + light * .35f));
                    }
            }

            private void Rect(int x0, int y0, int x1, int y1, Color32 c, bool lit = true)
            {
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float k = !lit ? 1f : x == x0 || y == y0 ? 1.18f : x == x1 || y == y1 ? .78f : 1f;
                        Set(x, y, Shade(c, k));
                    }
            }

            // A thick line from (x0, y0) to (x1, y1).
            private void Line(float x0, float y0, float x1, float y1, float width, Color32 c)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float px0 = x + .5f - x0, py0 = y + .5f - y0, lx = x1 - x0, ly = y1 - y0;
                        float t = Mathf.Clamp01((px0 * lx + py0 * ly) / (lx * lx + ly * ly));
                        float dx = px0 - t * lx, dy = py0 - t * ly;
                        if (dx * dx + dy * dy <= width * width / 4f) Set(x, y, c);
                    }
            }

            public void Boot() => Boot(new Color32(122, 78, 44, 255));

            public void Boot(Color32 leather)
            {
                
                Rect(9, 5, 18, 19, leather);                 // shaft
                Ellipse(17, 21.5f, 10, 5, leather);          // foot
                Rect(7, 24, 27, 26, new Color32(52, 34, 26, 255), false); // sole
                for (int y = 8; y <= 16; y += 4) Line(10, y, 17, y + 1, 1.2f, new Color32(214, 196, 150, 255)); // laces
                Rect(8, 4, 19, 5, Shade(leather, .7f), false); // cuff
            }

            public void Driftwood()
            {
                var wood = new Color32(150, 134, 112, 255);
                Line(4, 22, 28, 9, 7, wood);
                Line(4, 23.5f, 28, 10.5f, 2, Shade(wood, .72f));
                Line(5, 20, 27, 8, 1.2f, Shade(wood, 1.22f));
                Line(17, 15, 21, 22, 3, wood);                // broken branch
                Ellipse(12, 18.5f, 1.6f, 1.2f, new Color32(92, 78, 64, 255)); // knot
            }

            public void Tin()
            {
                var rust = new Color32(168, 92, 46, 255);
                Rect(9, 8, 22, 25, rust);
                Ellipse(15.5f, 8, 7, 2.2f, new Color32(186, 170, 150, 255)); // open top
                Ellipse(15.5f, 8.2f, 5.4f, 1.3f, new Color32(60, 40, 32, 255));
                Rect(9, 14, 22, 18, new Color32(120, 140, 160, 255));          // faded label
                Ellipse(12, 21, 1.6f, 1.6f, new Color32(110, 50, 26, 255));     // rust spots
                Ellipse(19, 12, 1.4f, 1.4f, new Color32(110, 50, 26, 255));
            }

            public void Seaweed()
            {
                var weed = new Color32(64, 128, 70, 255);
                for (int s = 0; s < 3; s++)
                {
                    float baseX = 10 + s * 6;
                    for (int y = 4; y < 28; y++)
                    {
                        float x = baseX + Mathf.Sin((y + s * 3) * .45f) * 2.2f;
                        Line(x, y, x, y + 1, 3.2f - y * .04f, Shade(weed, .85f + s * .15f));
                    }
                }
            }

            public void Worm(Color32 colour, bool outline = true, float shift = 0)
            {
                float w = 3.4f;
                for (float s = 0; s < 1; s += .01f)
                {
                    float x = 5 + s * 22, y = 16 + shift + Mathf.Sin(s * Mathf.PI * 2.4f + shift) * 6;
                    float x2 = 5 + (s + .01f) * 22, y2 = 16 + shift + Mathf.Sin((s + .01f) * Mathf.PI * 2.4f + shift) * 6;
                    Line(x, y, x2, y2, w, s > .05f && s < .95f && (int)(s * 22) % 5 == 0 && outline ? Shade(colour, .8f) : colour);
                }
                Ellipse(27.3f, 16 + shift + Mathf.Sin(Mathf.PI * 2.4f + shift) * 6, 2.1f, 2.1f, outline ? Shade(colour, 1.1f) : colour);
            }

            public void BaitTin(Color32 colour)
            {
                var tin = new Color32(150, 156, 168, 255);
                Rect(6, 14, 25, 26, tin);                                    // tin body
                Ellipse(15.5f, 14, 10, 3.6f, Shade(tin, 1.15f));             // rim
                Ellipse(15.5f, 14.3f, 8.4f, 2.6f, colour);                   // the bait inside
                Ellipse(12, 13.2f, 2.6f, 1.1f, Shade(colour, 1.35f));
                Line(16, 13, 21, 6, 2.2f, Shade(colour, 1.1f));              // a worm curling out
                Line(21, 6, 24, 8, 2.2f, Shade(colour, 1.1f));
                Rect(6, 19, 25, 21, colour, false);                          // label band
            }

            public void Pearl(Color32 colour, bool big = false)
            {
                float r = big ? 12 : 9;
                Ellipse(16, 17, r, r, colour);
                Ellipse(16 - r * .4f, 17 - r * .4f, r * .29f, r * .24f, Shade(colour, 1.5f));
                Set((int)(16 - r * .45f), (int)(17 - r * .45f), new Color32(255, 255, 255, 255));
            }

            public void Fish(Color32 body, bool trophy)
            {
                var fin = trophy ? new Color32(240, 200, 80, 255) : Shade(body, .75f);
                Line(24, 16, 30, 10, 4, fin);                                // tail
                Line(24, 16, 30, 22, 4, fin);
                Line(13, 10, 19, 7, 3, fin);                                 // back fin
                Ellipse(15, 16, 11, 6.5f, body);                             // body
                Ellipse(13, 19, 7, 2.4f, Shade(body, 1.3f));                 // pale belly
                Ellipse(8, 14.5f, 1.6f, 1.6f, new Color32(250, 250, 250, 255));
                Set(8, 14, new Color32(20, 20, 30, 255));                    // eye
                if (trophy) { Set(17, 11, new Color32(255, 255, 220, 255)); Set(21, 13, new Color32(255, 255, 220, 255)); }
            }

            public void Coin(Color32 metal)
            {
                Ellipse(16, 16, 11, 11, metal);
                Ellipse(16, 16, 7.5f, 7.5f, Shade(metal, .82f));
                Line(13, 12, 19, 20, 2, Shade(metal, 1.25f));                // a stamped mark
                Line(19, 12, 13, 20, 2, Shade(metal, 1.25f));
            }

            public void Locket()
            {
                var silver = new Color32(196, 200, 212, 255);
                Line(9, 4, 16, 12, 1.4f, silver); Line(23, 4, 16, 12, 1.4f, silver);  // chain
                Ellipse(16, 19, 8, 9, silver);
                Ellipse(16, 19, 4, 4.5f, new Color32(120, 60, 90, 255));
            }

            public void Compass()
            {
                var brass = new Color32(196, 150, 70, 255);
                Ellipse(16, 16, 12, 12, brass);
                Ellipse(16, 16, 9, 9, new Color32(232, 226, 204, 255));
                Line(16, 16, 16, 8, 2.4f, new Color32(190, 50, 50, 255));    // needle
                Line(16, 16, 16, 24, 2.4f, new Color32(60, 60, 70, 255));
            }

            public void Goblet()
            {
                var gold = new Color32(226, 184, 72, 255);
                Ellipse(16, 10, 9, 6, gold);                                  // cup
                Rect(14, 13, 18, 22, gold);                                   // stem
                Rect(9, 23, 23, 26, gold);                                    // foot
                Ellipse(12, 10, 1.6f, 1.6f, new Color32(200, 40, 60, 255));   // gems
                Ellipse(16, 11, 1.6f, 1.6f, new Color32(40, 120, 200, 255));
                Ellipse(20, 10, 1.6f, 1.6f, new Color32(60, 180, 90, 255));
            }

            public void Crown()
            {
                var gold = new Color32(232, 192, 76, 255);
                Rect(6, 16, 25, 25, gold);
                Line(7, 17, 7, 7, 3, gold); Line(16, 17, 16, 5, 3, gold); Line(25, 17, 25, 7, 3, gold);
                Ellipse(16, 20.5f, 2.4f, 2.4f, new Color32(200, 40, 60, 255));
                Ellipse(10, 20.5f, 1.6f, 1.6f, new Color32(40, 120, 200, 255));
                Ellipse(22, 20.5f, 1.6f, 1.6f, new Color32(40, 120, 200, 255));
                Rect(6, 23, 25, 25, Shade(gold, .7f), false);                // barnacles along the base
            }

            public void Idol()
            {
                var stone = new Color32(120, 110, 160, 255);
                Ellipse(16, 9, 5.5f, 5.5f, stone);                            // head
                Rect(11, 13, 21, 24, stone);                                  // body
                Rect(8, 25, 24, 28, Shade(stone, .8f));                       // plinth
                Ellipse(14, 8.5f, 1.2f, 1.2f, new Color32(255, 240, 150, 255));
                Ellipse(18, 8.5f, 1.2f, 1.2f, new Color32(255, 240, 150, 255));
                Ellipse(16, 18, 2.2f, 2.2f, new Color32(255, 240, 150, 255)); // a star in the chest
            }

            public void Charm()
            {
                Line(16, 3, 16, 10, 1.4f, new Color32(200, 190, 160, 255));   // cord
                Ellipse(16, 18, 8, 9, new Color32(160, 130, 96, 255));        // driftwood disc
                Line(12, 18, 20, 18, 2, new Color32(90, 150, 200, 255));      // a carved fish
                Line(20, 18, 22, 15, 1.6f, new Color32(90, 150, 200, 255));
                Line(20, 18, 22, 21, 1.6f, new Color32(90, 150, 200, 255));
            }

            public void Hat()
            {
                var cloth = new Color32(40, 50, 80, 255);
                Ellipse(16, 21, 14, 4.5f, cloth);                             // brim
                Rect(9, 9, 23, 20, cloth);                                    // crown of the hat
                Rect(9, 17, 23, 19, new Color32(220, 186, 80, 255), false);   // gold band
            }

            public void Ring(Color32 stone)
            {
                var gold = new Color32(226, 184, 72, 255);
                Ellipse(16, 19, 10, 9, gold);
                Ellipse(16, 19, 6.5f, 5.5f, default);                         // the hole
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    float dx = (x + .5f - 16) / 6.5f, dy = (y + .5f - 19) / 5.5f;
                    if (dx * dx + dy * dy <= 1) Set(x, y, default);
                }
                Ellipse(16, 9, 4.5f, 4.5f, stone);
            }

            public void Lamp()
            {
                var iron = new Color32(90, 92, 100, 255);
                Line(11, 6, 21, 6, 2, iron);                                  // handle
                Rect(10, 8, 22, 25, iron);
                Rect(12, 11, 20, 22, new Color32(250, 200, 90, 255));         // the light
                Ellipse(16, 16, 2.5f, 3.5f, new Color32(255, 240, 190, 255));
            }

            public void Satchel()
            {
                var kelp = new Color32(70, 110, 70, 255);
                Line(8, 6, 24, 6, 1.6f, Shade(kelp, .8f));                    // strap
                Line(8, 6, 8, 14, 1.6f, Shade(kelp, .8f)); Line(24, 6, 24, 14, 1.6f, Shade(kelp, .8f));
                Rect(6, 13, 26, 27, kelp);
                Rect(6, 13, 26, 18, Shade(kelp, 1.2f));                       // flap
                Ellipse(16, 18, 1.8f, 1.8f, new Color32(200, 180, 110, 255)); // clasp
            }

            public void Garment(Color32 cloth, bool apron)
            {
                if (apron)
                {
                    Line(12, 4, 12, 10, 1.4f, Shade(cloth, .8f)); Line(20, 4, 20, 10, 1.4f, Shade(cloth, .8f));
                    Rect(10, 9, 22, 15, cloth);
                    for (int y = 15; y <= 27; y++) Rect(10 - (y - 15) / 3, y, 22 + (y - 15) / 3, y, cloth, false);
                    Rect(12, 18, 20, 21, Shade(cloth, .8f), false);            // pocket
                }
                else
                {
                    Ellipse(16, 7, 5, 4, Shade(cloth, .85f));                  // hood
                    for (int y = 9; y <= 28; y++) Rect(12 - (y - 9) / 2, y, 20 + (y - 9) / 2, y, cloth, false);
                    Line(16, 10, 16, 28, 1, Shade(cloth, .7f));                // opening
                }
            }

            public void Chest(Color32 wood)
            {
                var iron = new Color32(70, 72, 80, 255);
                Rect(4, 14, 27, 27, wood);                                    // box
                Ellipse(15.5f, 14, 12, 6, Shade(wood, 1.1f));                 // rounded lid
                Rect(4, 13, 27, 15, iron, false);                             // seam band
                Rect(8, 9, 10, 27, iron, false); Rect(21, 9, 23, 27, iron, false);
                Rect(14, 14, 17, 19, new Color32(226, 184, 72, 255));         // lock
            }

            public void Bottle()
            {
                var glass = new Color32(86, 150, 118, 255);
                Line(9, 24, 21, 10, 9, glass);                // body
                Line(21, 10, 25, 5.5f, 4, glass);              // neck
                Line(24.5f, 6, 27, 3, 3.4f, new Color32(150, 104, 62, 255)); // cork
                Line(11, 21, 18, 13, 3.4f, new Color32(232, 218, 180, 255)); // the rolled note
                Line(8, 21, 18, 9.5f, 1.2f, Shade(glass, 1.45f));             // shine
            }

            public byte[] Finish(bool outline = true)
            {
                // Dark outline round every painted pixel.
                var painted = (Color32[])px.Clone();
                if (outline)
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        if (painted[(Size - 1 - y) * Size + x].a != 0) continue;
                        bool edge = false;
                        for (int oy = -1; oy <= 1 && !edge; oy++)
                            for (int ox = -1; ox <= 1 && !edge; ox++)
                            {
                                int nx = x + ox, ny = y + oy;
                                if ((ox == 0) == (oy == 0)) continue; // the four sides only
                                edge = nx >= 0 && ny >= 0 && nx < Size && ny < Size && painted[(Size - 1 - ny) * Size + nx].a != 0;
                            }
                        if (edge) Set(x, y, Outline);
                    }
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                texture.SetPixels32(px);
                var png = texture.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(texture);
                return png;
            }
        }
    }
}
