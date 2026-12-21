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
    /// The goods climb with the level: level 1 is raw stuff from the first days, level 5 asks for goods
    /// around skill level 65 to 70, which is what a player has after a couple of months. Fish, gems
    /// and monster loot are in here on purpose, since they have no other use than selling.
    /// Counts were set from how long each good takes to make (see TownTests for the totals).
    /// </summary>
    public static class TownNeeds
    {
        /// <summary>Gold for reaching level 1 to 5, the same for every building.</summary>
        public static readonly IReadOnlyList<long> Gold = new long[] { 400, 2_500, 30_000, 400_000, 3_000_000 };

        /// <summary>
        /// Hobgoblin sigils only lie in the chest of the Hobgoblin Camp, about one in ten runs. This many are about 95 runs; it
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
                "fletchers_pasty 80 silk_cloth 550",
                "hunters_fillet_skewers 1000 moonweave_cloth 1500 void_essence 100"),
            ["town_hall"] = Levels(
                "pine_logs 40 hazel_sticks 30",
                "birch_logs 120 goblin_token 8",
                "oak_logs 400 bandit_token 18",
                "ash_logs 1500 hobgoblin_crest 60",
                "cedar_logs 1500 hobgoblin_sigil 10"),
            ["library"] = Levels(
                "flax 40 cotton_cloth 10",
                "linen_cloth 35 quartz 110",
                "silk_cloth 120 uncut_amethyst 400",
                "moonweave_cloth 550 uncut_topaz 1500",
                "moonweave_cloth 1500 uncut_emerald 1500 uncut_sapphire 1500"),
            ["blacksmith"] = Levels(
                "copper_bar 10 stone 40",
                "iron_bar 35 coal 120",
                "steel_bar 60 silver_bar 120",
                "obsidian_bar 750 bloodstone_bar 750 crystal_shard 60",
                "cobalt_bar 1500 bloodstone_bar 1500 void_essence 100"),
            ["tavern"] = Levels(
                "wheat 50 raw_minnow 10",
                "cabbage 50 raw_trout 30",
                "corn 90 raw_herring 80",
                "pumpkin 230 raw_pike 400",
                "silverbeet 300 emberroot 300 raw_marlin 550"),
            ["apothecary"] = Levels(
                "nettle 40 tiny_health_potion 20",
                "thyme 120 minor_health_potion 40",
                "wolfsbane 450 large_health_potion 220",
                "greater_health_potion 1000 wolfsbane 1500",
                "bloodroot 1500 greater_health_potion 1500"),
            ["bakery"] = Levels(
                "wheat 50 potato 50",
                "harvest_medley 10 cabbage 50",
                "forgefire_pie 15 corn 90",
                "fletchers_pasty 80 pumpkin 230",
                "hunters_fillet_skewers 1000 silverbeet 300 wayfarers_stew 250"),
            ["market"] = Levels(
                "rabbit_leather 40 raw_chicken 40",
                "goat_leather 120 raw_herring 25",
                "bear_leather 450 raw_pike 90",
                "elk_leather 1500 raw_herring 400",
                "direwolf_leather 1500 raw_sailfish 550"),
            ["chapel"] = Levels(
                "stone 40 copper_ore 40",
                "uncut_jade 110 quartz 110",
                "silver_bar 120 uncut_amethyst 400",
                "obsidian_bar 550 uncut_topaz 1500",
                "uncut_emerald 1500 uncut_sapphire 1500 starfall_core 100"),
            ["watchtower"] = Levels(
                "stone_arrowheads 100 pine_logs 40",
                "iron_arrowheads 300 briar_sticks 100",
                "bear_leather 450 cave_troll_hide 18",
                "silverleaf_sticks 1000 direwolf_leather 1500 cave_troll_hide 60",
                "silverleaf_sticks 1500 direwolf_leather 1500 hobgoblin_sigil 10"),
        };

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
