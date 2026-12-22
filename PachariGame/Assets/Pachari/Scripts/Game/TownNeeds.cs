using System.Collections.Generic;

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
    /// What it takes to raise each building by one level. Every level asks for gold first, then two or
    /// three goods that fit the building (the smith wants bars, the apothecary herbs and potions).
    /// The goods climb with the level: level 1 is raw stuff from the first days, level 4 asks for goods of about level 70 to 80
    /// and level 5 for goods of 80 to 95, so what is crafted that late has a use at that level. Finished gear is in here too:
    /// the watch needs bows and coats, the library books. Fish, gems and monster loot are here on purpose, since they have few
    /// other uses. Counts were set from how long each good takes to make (see GoodsUseTests).
    /// </summary>
    public static class TownNeeds
    {
        /// <summary>Gold for reaching level 1 to 5, the same for every building.</summary>
        public static readonly IReadOnlyList<long> Gold = new long[] { 400, 2_500, 30_000, 400_000, 3_000_000 };

        /// <summary>
        /// Hobgoblin sigils only lie in the chest of Ghelbak's Camp, about one in ten runs. This many are about 95 runs; it
        /// was 100, which took 950 runs of a dungeon for level 8.
        /// </summary>
        internal const string Sigil = "hobgoblin_sigil";
        internal const int SigilsBefore = 100;

        private static readonly Dictionary<string, (string, int)[][]> Goods = new()
        {
            ["inn"] = Levels(
                "cotton_cloth 10 wheat 50",
                "cooked_bass 25 linen_cloth 35",
                "goat_supper 60 silk_cloth 120",
                "griffin_supper 120 voidweave_cloth 550",
                "phoenix_supper 200 starsilk_cloth 1000 void_essence 100"),
            ["town_hall"] = Levels(
                "pine_logs 40 hazel_sticks 30",
                "birch_logs 120 goblin_token 8",
                "oak_logs 400 bandit_token 18",
                "ironwood_logs 1500 hobgoblin_crest 60",
                "elderwood_logs 1500 hobgoblin_sigil 10 elderwood_spear 100"),
            ["library"] = Levels(
                "flax 40 cotton_cloth 10",
                "linen_cloth 35 quartz 110",
                "silk_cloth 120 uncut_amethyst 400",
                "voidweave_cloth 550 uncut_ruby 1200",
                "starsilk_cloth 1000 voidbound_grimoire 100 uncut_diamond 1500"),
            ["blacksmith"] = Levels(
                "copper_bar 10 stone 40",
                "iron_bar 35 coal 120",
                "steel_bar 60 silver_bar 120",
                "starmetal_bar 750 bloodstone_bar 750 crystal_shard 60",
                "aetherite_bar 1500 worldheart_bar 1000 void_essence 100"),
            ["tavern"] = Levels(
                "wheat 50 raw_minnow 10",
                "cabbage 50 raw_trout 30",
                "corn 90 raw_herring 80",
                "emberroot 230 wayfarers_stew 120",
                "frostmelon 300 manticore_supper 150 raw_reef_shark 400"),
            ["apothecary"] = Levels(
                "nettle 40 tiny_health_potion 20",
                "thyme 120 minor_health_potion 40",
                "wolfsbane 450 large_health_potion 140",
                "royal_health_potion 400 ghostcap 1500",
                "dreamblossom 1500 divine_health_potion 500 starlight_cordial 150"),
            ["bakery"] = Levels(
                "wheat 50 potato 50",
                "harvest_medley 10 cabbage 50",
                "forgefire_pie 15 corn 90",
                "basilisk_supper 120 emberroot 230",
                "royal_fillet_banquet 200 duskberry 200 coral_fillet_stew 200"),
            ["market"] = Levels(
                "rabbit_leather 40 raw_chicken 40",
                "goat_leather 120 raw_herring 25",
                "bear_leather 450 raw_pike 90",
                "griffin_leather 1500 raw_parrotfish 300",
                "thunderbird_leather 1500 raw_frilled_shark 400 phoenix_leather_body 120"),
            ["chapel"] = Levels(
                "stone 40 copper_ore 40",
                "uncut_jade 110 quartz 110",
                "silver_bar 120 uncut_amethyst 400",
                "starmetal_bar 550 uncut_ruby 1200",
                "uncut_diamond 1500 diamond_ring 150 starfall_core 100"),
            ["watchtower"] = Levels(
                "stone_arrowheads 100 pine_logs 40",
                "iron_arrowheads 300 briar_sticks 100",
                "bear_leather 450 cave_troll_hide 18",
                "ironwood_bow 120 moose_leather_body 150 cave_troll_hide 60",
                "elderwood_bow 120 elderwood_arrows 3000 hobgoblin_sigil 10"),
        };

        // How many of each good levels 4 and 5 asked for until 21 December 2026, when they were goods of level 45 to 68. Saves from
        // then do not say it themselves, so this tells how much of the way a gift was.
        private static readonly Dictionary<string, int[][]> CountsBefore = new()
        {
            ["inn"] = new[] { new[] { 80, 550 }, new[] { 1000, 1500, 100 } },
            ["town_hall"] = new[] { new[] { 1500, 60 }, new[] { 1500, 10 } },
            ["library"] = new[] { new[] { 550, 1500 }, new[] { 1500, 1500, 1500 } },
            ["blacksmith"] = new[] { new[] { 750, 750, 60 }, new[] { 1500, 1500, 100 } },
            ["tavern"] = new[] { new[] { 230, 400 }, new[] { 300, 300, 550 } },
            ["apothecary"] = new[] { new[] { 1000, 1500 }, new[] { 1500, 1500 } },
            ["bakery"] = new[] { new[] { 80, 230 }, new[] { 1000, 300, 250 } },
            ["market"] = new[] { new[] { 1500, 400 }, new[] { 1500, 550 } },
            ["chapel"] = new[] { new[] { 550, 1500 }, new[] { 1500, 1500, 100 } },
            ["watchtower"] = new[] { new[] { 1000, 1500, 60 }, new[] { 1500, 1500, 10 } },
        };
        private const int FirstChanged = 4;

        /// <summary>How many of each good this level asked for in saves that do not note it, or null when it asks for the same today.</summary>
        internal static IReadOnlyList<int> GoodsBefore(string buildingId, int level) =>
            level >= FirstChanged && level <= TownCatalog.MaxLevel && buildingId != null && CountsBefore.TryGetValue(buildingId, out var levels) ? levels[level - FirstChanged] : null;

        // Each level is written as "id count id count" (two or three goods).
        private static (string, int)[][] Levels(params string[] levels)
        {
            var result = new (string, int)[levels.Length][];
            for (int i = 0; i < levels.Length; i++)
            {
                var words = levels[i].Split(' ');
                var goods = new (string, int)[words.Length / 2];
                for (int g = 0; g < goods.Length; g++) goods[g] = (words[g * 2], int.Parse(words[g * 2 + 1]));
                result[i] = goods;
            }
            return result;
        }

        /// <summary>
        /// What reaching this level asks for: gold, then the goods. Empty for level 0 or below, or past the top,
        /// and for an unknown building.
        /// </summary>
        public static IReadOnlyList<TownNeed> For(string buildingId, int level)
        {
            var needs = new List<TownNeed>();
            if (buildingId == null || level < 1 || level > TownCatalog.MaxLevel || !Goods.TryGetValue(buildingId, out var levels)) return needs;
            needs.Add(new TownNeed(null, Gold[level - 1]));
            foreach (var (id, count) in levels[level - 1]) needs.Add(new TownNeed(id, count));
            return needs;
        }
    }
}
