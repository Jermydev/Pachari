using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>
    /// What the quests asked for in the first plan with goods to hand over (four acts, 56 quests). Only for saves from then: what was
    /// given counts as the same share of what a quest wants today.
    /// </summary>
    internal static class StoryBefore
    {
        public static readonly Dictionary<string, (string key, int count)[]> Parts = new()
        {
            ["quest.farming.first-harvest"] = new[] { ("bring:wheat", 10) },
            ["quest.act1.scout-hoods"] = new[] { ("bring:chicken_leather_hood", 4), ("bring:chicken_feather", 40) },
            ["quest.smithing.first-shift"] = new[] { ("bring:iron_bar", 8) },
            ["quest.act1.bows-for-the-wall"] = new[] { ("bring:birch_bow", 4), ("bring:linen_cloth", 12) },
            ["quest.act1.medics-shelf"] = new[] { ("bring:minor_health_potion", 15), ("bring:cooked_trout", 12) },
            ["quest.act1.three-ways"] = new[] { ("defeat::melee", 10), ("defeat::ranged", 10), ("defeat::magic", 10), ("level:defence", 6) },
            ["quest.act2.fertile-ground"] = new[] { ("bring:carrot", 15) },
            ["quest.act2.palisade"] = new[] { ("bring:oak_logs", 300), ("bring:hemp", 180) },
            ["quest.act2.forge-armor"] = new[] { ("bring:iron_helmet", 1) },
            ["quest.act2.winter-coats"] = new[] { ("bring:pig_leather_body", 8), ("bring:cow_leather_boots", 12), ("bring:hemp_cloth", 30) },
            ["quest.act2.potions-for-the-watch"] = new[] { ("bring:small_health_potion", 12) },
            ["quest.act2.hot-meal"] = new[] { ("bring:miners_handpie", 15), ("bring:raw_bass", 30), ("bring:cabbage", 10) },
            ["quest.act2.watch-bows"] = new[] { ("bring:oak_bow", 10), ("bring:oak_arrows", 300) },
            ["quest.act2.ridge-watch"] = new[] { ("defeat::ranged", 25), ("defeat::magic", 25), ("level:defence", 20) },
            ["quest.act2.steel-and-silk"] = new[] { ("bring:steel_shield", 6), ("bring:steel_bar", 60), ("bring:silk_cloth", 40), ("bring:deer_leather_boots", 20) },
            ["quest.act2.before-the-mine"] = new[] { ("bring:medium_health_potion", 60), ("bring:yew_staff", 15), ("bring:deer_supper", 20), ("bring:thyme", 180) },
            ["quest.act3.ash-cloaks"] = new[] { ("bring:deer_leather_body", 40), ("bring:boar_leather", 800), ("bring:silk_cloth_robe", 30), ("bring:yew_staff", 40) },
            ["quest.act3.water-through-fire"] = new[] { ("bring:large_health_potion", 150), ("bring:boar_supper", 40), ("bring:silver_bar", 120), ("bring:corn", 60) },
            ["quest.act3.tidal-boat"] = new[] { ("bring:maple_logs", 800), ("bring:frostlace_cloth", 150), ("bring:maple_spear", 40), ("bring:silver_shield", 25) },
            ["quest.act3.deep-provisions"] = new[] { ("bring:fletchers_pasty", 60), ("bring:cooked_salmon", 100), ("bring:greater_health_potion", 150), ("bring:fox_leather_boots", 80) },
            ["quest.act3.hollow-lanterns"] = new[] { ("bring:moonpetal", 1000), ("bring:moonweave_cloth", 150), ("bring:obsidian_bar", 200), ("bring:ash_bow", 40) },
            ["quest.act3.winter-store"] = new[] { ("bring:bear_supper", 80), ("bring:raw_pike", 150), ("bring:bear_leather_hood", 100), ("bring:pumpkin", 60) },
            ["quest.act3.eclipse-glass"] = new[] { ("bring:bloodstone_bar", 200), ("bring:sapphire_necklace", 40), ("bring:redwood_logs", 1000), ("bring:superior_health_potion", 150) },
            ["quest.act3.three-weapons"] = new[] { ("defeat::melee", 80), ("defeat::ranged", 80), ("defeat::magic", 80), ("level:defence", 60) },
            ["quest.act3.springs-and-oil"] = new[] { ("bring:bloodstone_chestplate", 10), ("bring:redwood_staff", 40), ("bring:nightshade", 1000), ("bring:stormweave_cloth", 150) },
            ["quest.act3.lowland-winter"] = new[] { ("bring:eagle_leather_boots", 100), ("bring:direwolf_leather", 800), ("bring:stormweave_cloth_hood", 60), ("bring:silverbeet", 50) },
            ["quest.act3.above-the-clouds"] = new[] { ("tower", 20) },
            ["quest.act3.summit-ropes"] = new[] { ("bring:cobalt_bar", 200), ("bring:cedar_logs", 1000), ("bring:grand_health_potion", 150), ("bring:hunters_fillet_skewers", 80) },
            ["quest.act4.ridge-packs"] = new[] { ("bring:moose_leather_boots", 150), ("bring:spidersilk_cloth", 200), ("bring:cedar_bow", 60), ("bring:emberroot", 40) },
            ["quest.act4.ridge-fires"] = new[] { ("bring:cedar_logs", 1500), ("bring:wayfarers_stew", 80), ("bring:emerald_necklace", 40) },
            ["quest.act4.deep-ore"] = new[] { ("bring:aetherite_ore", 1200) },
            ["quest.act4.ward-cloth"] = new[] { ("bring:voidweave_cloth", 250), ("bring:griffin_leather", 1000), ("bring:ruby_necklace", 40) },
            ["quest.act4.ward-bars"] = new[] { ("bring:aetherite_bar", 150) },
            ["quest.act4.every-weapon"] = new[] { ("defeat::melee", 150), ("defeat::ranged", 150), ("defeat::magic", 150), ("level:defence", 85) },
            ["quest.act4.long-dark"] = new[] { ("bring:divine_health_potion", 200) },
            ["quest.act4.last-supper"] = new[] { ("bring:basilisk_supper", 200), ("bring:raw_swordfish", 150), ("bring:frostmelon", 50) },
        };
    }
}
