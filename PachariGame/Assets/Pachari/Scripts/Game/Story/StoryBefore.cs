using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>What quests asked for in older plans. Only for saves from then: what was given counts as the same share of what a quest wants today.</summary>
    internal static class StoryBefore
    {
        /// <summary>What a quest asked for in the plan a save was written with; null when that was the same as now.</summary>
        public static (string key, int count)[] Of(string questId, int plan)
        {
            if (plan < QuestJournal.TwelveActs) return Parts.GetValueOrDefault(questId);
            if (plan == QuestJournal.TwelveActs && TwelveActs.TryGetValue(questId, out var before)) return before;
            if (plan < EveryStyle && OneStyle.TryGetValue(questId, out before)) return before;
            if (plan <= EveryStyle && Gifts.TryGetValue(questId, out before)) return before;
            if (plan < EvenAlchemy && FewBrews.TryGetValue(questId, out before)) return before;
            if (plan < EvenWalls && HighWalls.TryGetValue(questId, out before)) return before;
            return plan == EvenWalls ? Chaps.GetValueOrDefault(questId) : null;
        }

        /// <summary>The plan that prepared every style for its bosses, but still handed out armour and the potions for the last one.</summary>
        internal const int EveryStyle = 4;
        /// <summary>The plan in which Alchemy rose in even steps. What came to the quests later stands in their parts (QuestPart.Since).</summary>
        private const int EvenAlchemy = 6;
        /// <summary>The plan in which no stop of the last three acts is much longer than the others.</summary>
        private const int EvenWalls = 8;

        /// <summary>Plan 8: Marla wanted chaps for the ones who pour the gold. Now she wants hoods.</summary>
        public static readonly Dictionary<string, (string key, int count)[]> Chaps = new()
        {
            ["quest.act4.deep-ore"] = new[] { ("bring:cobalt_ore", 2000), ("bring:cobalt_boots", 10), ("bring:eagle_leather_chaps", 15), ("level:woodworking", 66) },
        };

        /// <summary>
        /// Plan 7: what the quests asked for when three stops of the last acts took nine to twelve days each, with light ones between them. Only the
        /// quests that ask for other goods now.
        /// </summary>
        public static readonly Dictionary<string, (string key, int count)[]> HighWalls = new()
        {
            ["quest.act10.wells"] = new[] { ("bring:lynx_supper", 30), ("bring:stormweave_cloth_leggings", 15), ("bring:eagle_leather_chaps", 15), ("bring:grand_health_potion", 100) },
            ["quest.act4.deep-ore"] = new[] { ("bring:cobalt_ore", 2000), ("bring:cobalt_boots", 10), ("bring:eagle_leather_body", 12), ("level:woodworking", 66) },
            ["quest.act10.map"] = new[] { ("bring:stormweave_cloth_robe", 15), ("bring:direwolf_supper", 25), ("bring:direwolf_leather", 150), ("bring:moonwort_draught", 10) },
            ["quest.act4.ridge-fires"] = new[] { ("bring:wayfarers_stew", 25), ("bring:moose_leather_boots", 12), ("bring:spidersilk_cloth_shoes", 12), ("bring:cobalt_sword", 8) },
            ["quest.act4.long-dark"] = new[] { ("bring:royal_health_potion", 100), ("bring:voidlotus", 1000), ("bring:moose_leather_hood", 15), ("bring:spidersilk_cloth_leggings", 15) },
            ["quest.act12.ruby-road"] = new[] { ("bring:uncut_ruby", 60), ("bring:moose_leather_body", 12), ("bring:wyvern_supper", 30), ("bring:wyvern_leather", 200) },
        };

        /// <summary>
        /// Plan 5: what the quests asked for before Alchemy rose in even steps, with the new brews between the health potions. Only the quests that ask
        /// for other goods now.
        /// </summary>
        public static readonly Dictionary<string, (string key, int count)[]> FewBrews = new()
        {
            ["quest.act1.medics-shelf"] = new[] { ("bring:minor_health_potion", 15), ("bring:common_fillet", 12) },
            ["quest.act2.fertile-ground"] = new[] { ("bring:carrot", 10) },
            ["quest.act2.potions-for-the-watch"] = new[] { ("bring:small_health_potion", 20), ("bring:chamomile", 60) },
            ["quest.act2.forge-armor"] = new[] { ("bring:iron_bar", 30), ("bring:iron_boots", 4), ("bring:iron_ore", 60) },
            ["quest.act3.water-through-fire"] = new[] { ("bring:steel_chestplate", 10), ("bring:deer_leather_hood", 20), ("bring:goose_supper", 20), ("bring:quartz", 60) },
            ["quest.act5.short-days"] = new[] { ("bring:yew_logs", 1000), ("bring:boar_supper", 25), ("bring:corn", 30) },
            ["quest.act7.fever"] = new[] { ("bring:greater_health_potion", 50), ("bring:moonweave_cloth", 60), ("bring:smoked_fillet_platter", 25), ("bring:raw_taimen", 80) },
            ["quest.act9.pell"] = new[] { ("bring:moonweave_cloth_robe", 12), ("bring:bear_leather_body", 12), ("level:alchemy", 60), ("bring:bloodstone_sword", 8) },
            ["quest.act10.sand-boots"] = new[] { ("bring:stormweave_cloth_hood", 15), ("bring:redwood_rod", 6), ("bring:lynx_leather", 1000), ("level:alchemy", 63) },
            ["quest.act10.map"] = new[] { ("bring:stormweave_cloth_robe", 15), ("bring:direwolf_supper", 25), ("bring:direwolf_leather", 150), ("bring:foxglove", 100) },
            ["quest.act11.many-heads"] = new[] { ("bring:basilisk_supper", 30), ("bring:emberroot", 30), ("bring:griffin_leather", 1000), ("bring:raw_tuna", 60) },
            ["quest.act4.long-dark"] = new[] { ("bring:grand_health_potion", 150), ("bring:voidlotus", 1000), ("bring:moose_leather_hood", 15), ("bring:spidersilk_cloth_leggings", 15) },
        };

        /// <summary>Plan 4: only the quests that ask for other goods since the player crafts all armour.</summary>
        public static readonly Dictionary<string, (string key, int count)[]> Gifts = new()
        {
            ["quest.act4.deep-ore"] = new[] { ("bring:cobalt_ore", 2000), ("bring:cobalt_boots", 10), ("bring:eagle_leather_body", 12) },
            ["quest.act4.ridge-fires"] = new[] { ("bring:wayfarers_stew", 25), ("bring:raw_tuna", 60), ("bring:cobalt_sword", 8), ("level:woodworking", 66) },
            ["quest.act11.many-heads"] = new[] { ("bring:basilisk_supper", 30), ("bring:emberroot", 30), ("bring:griffin_leather", 1000), ("bring:moose_leather_boots", 20) },
        };

        /// <summary>
        /// Plan 3: what the quests asked for before the story prepared archers and mages for its bosses as well as knights, and before no skill
        /// had to climb ten levels at one stop. Only the quests that ask for other goods now.
        /// </summary>
        public static readonly Dictionary<string, (string key, int count)[]> OneStyle = new()
        {
            ["quest.act2.before-the-mine"] = new[] { ("bring:miners_handpie", 12), ("bring:cabbage", 10), ("bring:hemp", 200) },
            ["quest.act3.ash-cloaks"] = new[] { ("bring:cow_leather_hood", 10), ("bring:hemp_cloth_hood", 10), ("bring:oak_staff", 20), ("bring:cow_leather", 250) },
            ["quest.act3.crater-camp"] = new[] { ("bring:medium_health_potion", 60), ("bring:thyme", 200), ("bring:goat_supper", 20) },
            ["quest.act3.deep-provisions"] = new[] { ("bring:forgefire_pie", 25), ("bring:raw_eel", 60), ("bring:deer_leather", 400) },
            ["quest.act5.long-weave"] = new[] { ("bring:silk_cloth_leggings", 25), ("bring:deer_leather_chaps", 20), ("bring:boar_leather", 1000) },
            ["quest.act3.hollow-lanterns"] = new[] { ("bring:frostlace_cloth", 60), ("bring:silver_chestplate", 6), ("bring:fox_supper", 20) },
            ["quest.act6.light-in-jars"] = new[] { ("bring:lavender", 1000), ("bring:frostlace_cloth_hood", 15), ("bring:frostlace", 100) },
            ["quest.act3.lowland-winter"] = new[] { ("bring:fox_leather_chaps", 20), ("bring:frostlace_cloth_leggings", 15), ("bring:hawk_supper", 25), ("bring:hawk_leather", 150) },
            ["quest.act7.fever"] = new[] { ("bring:greater_health_potion", 100), ("bring:moonweave_cloth", 60), ("bring:smoked_fillet_platter", 25), ("bring:raw_taimen", 80) },
            ["quest.act3.eclipse-glass"] = new[] { ("bring:obsidian", 1500), ("bring:stormweave_cloth", 60), ("bring:bear_leather_boots", 25), ("bring:ash_bow", 20) },
            ["quest.act8.light-for-the-lost"] = new[] { ("bring:moonpetal", 2000), ("bring:moonweave_cloth_leggings", 12), ("bring:sapphire_ring", 12), ("bring:uncut_sapphire", 30) },
            ["quest.act9.cold-stove"] = new[] { ("bring:moonpetal_roast", 25), ("bring:bear_leather_chaps", 12), ("bring:sapphire_necklace", 8), ("bring:raw_snapper", 80) },
            ["quest.act9.pell"] = new[] { ("bring:moonweave_cloth_robe", 12), ("bring:bear_leather_body", 12), ("bring:eagle_supper", 25), ("bring:bloodstone_helmet", 8) },
            ["quest.act10.sand-boots"] = new[] { ("bring:stormweave_cloth_shoes", 15), ("bring:redwood_rod", 6), ("bring:lynx_leather", 1000) },
            ["quest.act10.wells"] = new[] { ("bring:lynx_supper", 30), ("bring:stormweave_cloth_hood", 15), ("bring:eagle_leather_chaps", 15), ("bring:raw_tuna", 60) },
            ["quest.act4.deep-ore"] = new[] { ("bring:cobalt_ore", 2000), ("bring:cobalt_helmet", 10) },
            ["quest.act10.map"] = new[] { ("bring:stormweave_cloth_leggings", 15), ("bring:direwolf_supper", 25), ("bring:direwolf_leather", 150), ("bring:foxglove", 100) },
            ["quest.act4.ridge-fires"] = new[] { ("bring:wayfarers_stew", 25), ("bring:grand_health_potion", 100), ("bring:eagle_leather_body", 12), ("bring:cobalt_sword", 8) },
            ["quest.act4.ward-cloth"] = new[] { ("bring:stormweave_cloth_robe", 15), ("bring:cedar_rod", 6), ("bring:griffin_feather", 200), ("bring:spidervine", 1000) },
            ["quest.act11.many-heads"] = new[] { ("bring:basilisk_supper", 30), ("bring:emberroot", 30), ("bring:griffin_leather", 1000) },
            ["quest.act4.long-dark"] = new[] { ("bring:grand_health_potion", 150), ("bring:voidlotus", 1000), ("bring:moose_leather_boots", 20), ("bring:spidersilk_cloth_hood", 15) },
        };

        /// <summary>The twelve acts at first (plan 2): only the quests that ask for other goods now.</summary>
        public static readonly Dictionary<string, (string key, int count)[]> TwelveActs = new()
        {
            ["quest.act1.scout-hoods"] = new[] { ("bring:chicken_leather_hood", 4), ("bring:chicken_feather", 40) },
            ["quest.act2.forge-armor"] = new[] { ("bring:iron_bar", 30), ("bring:iron_boots", 4) },
            ["quest.act3.tidal-boat"] = new[] { ("bring:yew_logs", 400), ("bring:yew_spear", 15), ("bring:deer_leather_boots", 15) },
            ["quest.act3.deep-provisions"] = new[] { ("bring:forgefire_pie", 25), ("bring:raw_trout", 60), ("bring:deer_leather", 400) },
            ["quest.act3.water-through-fire"] = new[] { ("bring:steel_chestplate", 10), ("bring:deer_leather_hood", 20), ("bring:goose_supper", 20) },
            ["quest.act3.springs-and-oil"] = new[] { ("bring:silver_bar", 80), ("bring:silver_helmet", 8) },
            ["quest.act6.light-in-jars"] = new[] { ("bring:lavender", 1000), ("bring:frostlace_cloth_hood", 15) },
            ["quest.act3.lowland-winter"] = new[] { ("bring:fox_leather_chaps", 20), ("bring:frostlace_cloth_leggings", 15), ("bring:hawk_supper", 25), ("bring:maple_staff", 15) },
            ["quest.act7.ash-road"] = new[] { ("bring:ash_logs", 1500), ("bring:obsidian_shield", 10) },
            ["quest.act7.fever"] = new[] { ("bring:greater_health_potion", 100), ("bring:moonweave_cloth", 60), ("bring:smoked_fillet_platter", 25) },
            ["quest.act7.last-camp"] = new[] { ("bring:bear_supper", 25), ("bring:fox_leather_body", 12), ("bring:frostlace_cloth_robe", 12), ("bring:moonreed", 1500) },
            ["quest.act8.marching-supper"] = new[] { ("bring:elk_supper", 30), ("bring:pumpkin", 30), ("bring:ash_bow", 20) },
            ["quest.act3.eclipse-glass"] = new[] { ("bring:obsidian", 1500), ("bring:stormweave_cloth", 60), ("bring:bear_leather_boots", 25) },
            ["quest.act8.light-for-the-lost"] = new[] { ("bring:moonpetal", 2000), ("bring:moonweave_cloth_leggings", 12), ("bring:sapphire_ring", 12) },
            ["quest.act9.cold-stove"] = new[] { ("bring:moonpetal_roast", 25), ("bring:superior_health_potion", 100), ("bring:bear_leather_chaps", 12) },
            ["quest.act3.summit-ropes"] = new[] { ("bring:redwood_logs", 2000), ("bring:redwood_staff", 12), ("bring:eagle_leather_boots", 25) },
            ["quest.act4.ridge-packs"] = new[] { ("bring:nightshade", 1000), ("bring:silverbeet", 30) },
            ["quest.act10.wells"] = new[] { ("bring:lynx_supper", 30), ("bring:stormweave_cloth_hood", 15), ("bring:eagle_leather_chaps", 15) },
            ["quest.act10.map"] = new[] { ("bring:stormweave_cloth_leggings", 15), ("bring:direwolf_supper", 25) },
            ["quest.act4.ward-cloth"] = new[] { ("bring:stormweave_cloth_robe", 15), ("bring:cedar_rod", 6), ("bring:griffin_supper", 30), ("bring:spidervine", 1000) },
            ["quest.act4.ward-bars"] = new[] { ("bring:cobalt_bar", 100), ("bring:emerald_necklace", 10), ("bring:cedar_bow", 15) },
            ["quest.act4.every-weapon"] = new[] { ("defeat::melee", 100), ("defeat::ranged", 100), ("defeat::magic", 100), ("level:defence", 75) },
            ["quest.act12.ruby-road"] = new[] { ("bring:uncut_ruby", 60), ("bring:moose_leather_chaps", 15), ("bring:wyvern_supper", 30), ("bring:frostmelon", 30) },
        };

        /// <summary>The first plan with goods to hand over (plan 1): four acts, 56 quests.</summary>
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
            ["quest.act2.watch-bows"] = new[] { ("bring:oak_bow", 10), ("bring:oak_arrows", 3000) },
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
