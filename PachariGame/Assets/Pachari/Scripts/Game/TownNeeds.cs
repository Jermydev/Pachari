using System.Collections.Generic;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One thing a building level asks for: gold, or a number of one item from the bank.</summary>
    public readonly struct TownNeed
    {
        /// <summary>The item's id, or null when the need is gold.</summary>
        public readonly string ItemId;
        public readonly long Count;

        public TownNeed(string itemId, long count)
        {
            ItemId = itemId;
            Count = count;
        }

        public bool IsGold => ItemId == null;
    }

    /// <summary>
    /// What it takes to raise each building by one level: gold first, then two to four goods that fit the building (the smith
    /// wants bars, the apothecary herbs and potions). To rebuild the town is one of the big goals of the game, so it takes tons
    /// of everything: a house is a quarter of an hour of work for level 1, then about 3, 8, 20 and 35 hours, and the Town Hall,
    /// which needs goods of the most skills, about 8, 20, 48 and 92 hours. All in all as long as the way of one skill to 99.
    /// Only the hall's first level is small, since the story ends its first act with it. The goods climb with the story that
    /// opens each level: about level 30, 50, 80 and 95. Loot of monsters is asked for in small numbers, and what grows on the
    /// farm so that the plots need days, not weeks. Counted by TownCostTests.
    /// </summary>
    public static class TownNeeds
    {
        /// <summary>Gold for reaching level 1 to 5: about an evening of the best earnings at that time of the game at first, days of it at the end. The Town Hall is the dearest.</summary>
        private static readonly long[] Gold = { 1_000, 25_000, 200_000, 800_000, 3_000_000 }, HallGold = { 400, 80_000, 600_000, 2_500_000, 10_000_000 };
        public static long GoldFor(string buildingId, int level) => (buildingId == TownConditions.Hall ? HallGold : Gold)[level - 1];

        /// <summary>
        /// Hobgoblin sigils only lie in the chest of Ghelbak's Camp, about one in ten runs. This many are about 95 runs; it
        /// was 100, which took 950 runs of a dungeon for level 8.
        /// </summary>
        internal const string Sigil = "hobgoblin_sigil";
        internal const int SigilsBefore = 100;

        private static readonly Dictionary<string, (string, int)[][]> Goods = new()
        {
            ["inn"] = Levels(
                "cotton_cloth 40 wheat 60",
                "cooked_bass 120 linen_cloth 500 oak_logs 1000",
                "goat_supper 300 silk_cloth 1000 maple_logs 3500",
                "griffin_supper 250 voidweave_cloth 3500 cedar_logs 8000",
                "phoenix_supper 350 starsilk_cloth 10000 void_essence 100"),
            ["town_hall"] = Levels(
                "pine_logs 40 hazel_sticks 30",
                "birch_logs 3000 goblin_token 8 iron_bar 1000 hemp_cloth 600",
                "oak_logs 8000 bandit_token 18 steel_bar 1200 silk_cloth 1900",
                "ironwood_logs 15000 hobgoblin_crest 60 cobalt_bar 6000 spidersilk_cloth 4500",
                "elderwood_logs 40000 hobgoblin_sigil 10 elderwood_spear 1200 aetherite_bar 14000"),
            ["library"] = Levels(
                "flax 150 cotton_cloth 40",
                "linen_cloth 600 quartz 1200",
                "silk_cloth 1400 uncut_amethyst 4000",
                "voidweave_cloth 4000 uncut_ruby 8000",
                "starsilk_cloth 5000 starsilk_cloth_hood 600 uncut_diamond 14000"),
            ["blacksmith"] = Levels(
                "copper_bar 60 stone 100",
                "iron_bar 600 coal 1200",
                "steel_bar 800 silver_bar 1000",
                "starmetal_bar 3000 bloodstone_bar 3000 crystal_shard 60",
                "aetherite_bar 6000 worldheart_bar 5500 void_essence 100"),
            ["tavern"] = Levels(
                "wheat 60 raw_minnow 40",
                "cabbage 80 raw_trout 150 birch_logs 2500",
                "corn 150 raw_herring 500 yew_logs 6000",
                "emberroot 230 wayfarers_stew 250 redwood_logs 20000",
                "frostmelon 300 manticore_supper 1500 raw_reef_shark 2500"),
            ["apothecary"] = Levels(
                "nettle 150 tiny_health_potion 40",
                "thyme 2000 minor_health_potion 250",
                "wolfsbane 6000 large_health_potion 400",
                "royal_health_potion 800 ghostcap 19000",
                "dreamblossom 36000 divine_health_potion 1200 starlight_cordial 400"),
            ["bakery"] = Levels(
                "wheat 60 potato 60",
                "harvest_medley 40 cabbage 80 coal 2500",
                "forgefire_pie 250 corn 150 maple_logs 5000",
                "basilisk_supper 2000 emberroot 230 cedar_logs 12000",
                "royal_fillet_banquet 4000 duskberry 300 coral_fillet_stew 4000"),
            ["market"] = Levels(
                "rabbit_leather 150 raw_chicken 100",
                "goat_leather 2500 raw_bream 200",
                "bear_leather 6500 raw_pike 500",
                "griffin_leather 13000 raw_parrotfish 1000",
                "thunderbird_leather 28000 raw_frilled_shark 1200 phoenix_leather_body 700"),
            ["chapel"] = Levels(
                "stone 150 copper_ore 150",
                "uncut_jade 1800 quartz 1800",
                "silver_bar 1400 uncut_amethyst 4000",
                "starmetal_bar 3500 uncut_ruby 10000",
                "uncut_diamond 28000 diamond_ring 2500 starfall_core 100"),
            ["watchtower"] = Levels(
                "stone_arrowheads 300 pine_logs 180",
                "iron_arrowheads 4000 oak_logs 2200",
                "bear_leather 5000 cave_troll_hide 18 maple_logs 4500",
                "ironwood_bow 700 moose_leather_body 1200 cave_troll_hide 60",
                "elderwood_bow 900 elderwood_arrows 180000 hobgoblin_sigil 10"),
        };

        // With the new trees (NewTrees) these levels ask for something built of their wood, and for less of the rest, so that they take as
        // long as before. The part always comes last: a save that gave some of the others then has it given as far as those.
        private static readonly Dictionary<(string building, int level), (string, int)[]> WithParts = new()
        {
            [("bakery", 2)] = Level("harvest_medley 40 cabbage 80 coal 1400 alder_barrel 100"),
            [("market", 2)] = Level("goat_leather 1500 raw_bream 200 linden_awning 35"),
            [("inn", 3)] = Level("goat_supper 300 silk_cloth 600 maple_logs 2500 cherry_chair 160"),
            [("library", 3)] = Level("silk_cloth 1250 uncut_amethyst 2000 walnut_shelf 200"),
            [("market", 4)] = Level("griffin_leather 7000 raw_parrotfish 1000 silverleaf_tent 150"),
            [("chapel", 5)] = Level("uncut_diamond 20000 diamond_ring 2500 starfall_core 100 whisperwood_bench 450"),
        };

        // With the new animals (NewAnimals) the Inn asks for blankets of their wool, too, and for less linen. Again the new good comes last.
        private static readonly Dictionary<(string building, int level), (string, int)[]> WithAnimals = new()
        {
            [("inn", 2)] = Level("cooked_bass 120 linen_cloth 370 oak_logs 1000 wool_blanket 80"),
        };

        // How many of each good the levels asked for until 21 December 2026 (levels 4 and 5) and 24 December 2026 (levels 1 to 3).
        // Saves from then do not say it themselves, so this tells how much of the way a gift was.
        private static readonly long[] GoldThen = { 400, 2_500, 30_000, 400_000, 3_000_000 };
        private static readonly Dictionary<string, int[][]> CountsBefore = new()
        {
            ["inn"] = new[] { new[] { 10, 50 }, new[] { 25, 35 }, new[] { 60, 120 }, new[] { 80, 550 }, new[] { 1000, 1500, 100 } },
            ["town_hall"] = new[] { new[] { 40, 30 }, new[] { 120, 8 }, new[] { 400, 18 }, new[] { 1500, 60 }, new[] { 1500, 10 } },
            ["library"] = new[] { new[] { 40, 10 }, new[] { 35, 110 }, new[] { 120, 400 }, new[] { 550, 1500 }, new[] { 1500, 1500, 1500 } },
            ["blacksmith"] = new[] { new[] { 10, 40 }, new[] { 35, 120 }, new[] { 60, 120 }, new[] { 750, 750, 60 }, new[] { 1500, 1500, 100 } },
            ["tavern"] = new[] { new[] { 50, 10 }, new[] { 50, 30 }, new[] { 90, 80 }, new[] { 230, 400 }, new[] { 300, 300, 550 } },
            ["apothecary"] = new[] { new[] { 40, 20 }, new[] { 120, 40 }, new[] { 450, 140 }, new[] { 1000, 1500 }, new[] { 1500, 1500 } },
            ["bakery"] = new[] { new[] { 50, 50 }, new[] { 10, 50 }, new[] { 15, 90 }, new[] { 80, 230 }, new[] { 1000, 300, 250 } },
            ["market"] = new[] { new[] { 40, 40 }, new[] { 120, 25 }, new[] { 450, 90 }, new[] { 1500, 400 }, new[] { 1500, 550 } },
            ["chapel"] = new[] { new[] { 40, 40 }, new[] { 110, 110 }, new[] { 120, 400 }, new[] { 550, 1500 }, new[] { 1500, 1500, 100 } },
            ["watchtower"] = new[] { new[] { 100, 40 }, new[] { 300, 100 }, new[] { 450, 18 }, new[] { 1000, 1500, 60 }, new[] { 1500, 1500, 10 } },
        };

        /// <summary>How many of each good this level asked for in saves that do not note it, or null for no such level.</summary>
        internal static IReadOnlyList<int> GoodsBefore(string buildingId, int level) =>
            level >= 1 && level <= TownCatalog.MaxLevel && buildingId != null && CountsBefore.TryGetValue(buildingId, out var levels) ? levels[level - 1] : null;

        /// <summary>The gold this level asked for in saves that do not note it.</summary>
        internal static long GoldBefore(int level) => GoldThen[level - 1];

        /// <summary>How many goods this level asked for in saves that note the count but not that, from 21 to 24 December 2026.</summary>
        internal static int GoodsCountThen(string buildingId, int level) => level == 5 || level == 4 && (buildingId == "blacksmith" || buildingId == "watchtower") ? 3 : 2;

        // Each level is written as "id count id count" (two or three goods).
        private static (string, int)[][] Levels(params string[] levels)
        {
            var result = new (string, int)[levels.Length][];
            for (int i = 0; i < levels.Length; i++) result[i] = Level(levels[i]);
            return result;
        }

        private static (string, int)[] Level(string text)
        {
            var words = text.Split(' ');
            var goods = new (string, int)[words.Length / 2];
            for (int g = 0; g < goods.Length; g++) goods[g] = (words[g * 2], int.Parse(words[g * 2 + 1]));
            return goods;
        }

        /// <summary>
        /// What reaching this level asks for: gold, then the goods. Empty for level 0 or below, or past the top,
        /// and for an unknown building.
        /// </summary>
        public static IReadOnlyList<TownNeed> For(string buildingId, int level)
        {
            var needs = new List<TownNeed>();
            if (buildingId == null || level < 1 || level > TownCatalog.MaxLevel || !Goods.TryGetValue(buildingId, out var levels)) return needs;
            needs.Add(new TownNeed(null, GoldFor(buildingId, level)));
            var goods = NewAnimals.IsOn && WithAnimals.TryGetValue((buildingId, level), out var blankets) ? blankets : NewTrees.IsOn && WithParts.TryGetValue((buildingId, level), out var parts) ? parts : levels[level - 1];
            foreach (var (id, count) in goods) needs.Add(new TownNeed(id, count));
            return needs;
        }
    }
}
