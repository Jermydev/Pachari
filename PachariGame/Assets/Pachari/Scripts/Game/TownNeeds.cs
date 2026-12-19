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
        public static readonly IReadOnlyList<long> Gold = new long[] { 400, 5_000, 50_000, 400_000, 3_000_000 };

        private static readonly Dictionary<string, (string, int)[][]> Goods = new()
        {
            ["inn"] = Levels(
                "cotton_cloth 10 wheat 50",
                "cooked_bass 45 linen_cloth 60",
                "goat_supper 90 silk_cloth 200",
                "fletchers_pasty 80 silk_cloth 550",
                "hunters_fillet_skewers 1000 moonweave_cloth 1500 void_essence 100"),
            ["town_hall"] = Levels(
                "pine_logs 40 hazel_sticks 30",
                "birch_logs 250 goblin_token 15",
                "oak_logs 800 bandit_token 30",
                "ash_logs 1500 hobgoblin_crest 60",
                "cedar_logs 1500 hobgoblin_sigil 100"),
            ["library"] = Levels(
                "flax 40 cotton_cloth 10",
                "linen_cloth 60 quartz 250",
                "silk_cloth 200 uncut_amethyst 800",
                "moonweave_cloth 550 uncut_topaz 1500",
                "moonweave_cloth 1500 uncut_emerald 1500 uncut_sapphire 1500"),
            ["blacksmith"] = Levels(
                "copper_bar 10 stone 40",
                "iron_bar 60 coal 250",
                "steel_bar 100 silver_bar 200",
                "obsidian_bar 750 bloodstone_bar 750 crystal_shard 60",
                "cobalt_bar 1500 bloodstone_bar 1500 void_essence 100"),
            ["tavern"] = Levels(
                "wheat 50 raw_perch 10",
                "cabbage 90 raw_trout 55",
                "corn 150 raw_herring 150",
                "pumpkin 230 raw_pike 400",
                "silverbeet 300 emberroot 300 raw_marlin 550"),
            ["apothecary"] = Levels(
                "nettle 40 tiny_health_potion 20",
                "thyme 250 minor_health_potion 80",
                "wolfsbane 800 large_health_potion 400",
                "greater_health_potion 1000 wolfsbane 1500",
                "bloodroot 1500 greater_health_potion 1500"),
            ["bakery"] = Levels(
                "wheat 50 potato 50",
                "harvest_medley 15 cabbage 90",
                "forgefire_pie 25 corn 150",
                "fletchers_pasty 80 pumpkin 230",
                "hunters_fillet_skewers 1000 silverbeet 300 wayfarers_stew 250"),
            ["market"] = Levels(
                "rabbit_leather 40 raw_chicken 40",
                "goat_leather 250 raw_herring 45",
                "bear_leather 800 raw_pike 150",
                "elk_leather 1500 raw_herring 400",
                "direwolf_leather 1500 raw_sailfish 550"),
            ["chapel"] = Levels(
                "stone 40 copper_ore 40",
                "uncut_jade 250 quartz 250",
                "silver_bar 200 uncut_amethyst 800",
                "obsidian_bar 550 uncut_topaz 1500",
                "uncut_emerald 1500 uncut_sapphire 1500 starfall_core 100"),
            ["watchtower"] = Levels(
                "stone_arrowheads 100 pine_logs 40",
                "iron_arrowheads 700 briar_sticks 200",
                "bear_leather 800 cave_troll_hide 30",
                "silverleaf_sticks 1000 direwolf_leather 1500 cave_troll_hide 60",
                "silverleaf_sticks 1500 direwolf_leather 1500 hobgoblin_sigil 100"),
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
