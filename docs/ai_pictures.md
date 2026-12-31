# AI made pictures in Pachari (for Steam's content survey)

All pictures below were made with an AI image generator (OpenAI image generation, run through Codex, December 2026),
from text descriptions written for this game. They replaced temporary placeholder pictures drawn in code. Nothing was
copied from another game, and the pictures contain no text. The game's other art (the pixel art icons, camp figures,
backdrops and the rest) is hand made or made with Blender and is not listed here.

The game files are shrunk from larger masters (icons 256 px, pets, trophies and outfits 512 px, monsters 1024 px).

## Item icons (55), Assets/Pachari/Art/Icons/item_<id>.png

- item_birch_staff.png
- item_cinderhorn_bow.png
- item_cinderhorn_greatsword.png
- item_cinderhorn_shard.png
- item_cinderhorn_shield.png
- item_cinderhorn_staff.png
- item_common_fillet.png
- item_coral_fillet_stew.png
- item_dawnfruit.png
- item_dawnfruit_seed.png
- item_duskberry.png
- item_duskberry_seed.png
- item_duskwyrm_bow.png
- item_duskwyrm_greatsword.png
- item_duskwyrm_shard.png
- item_duskwyrm_shield.png
- item_duskwyrm_staff.png
- item_emberroot.png
- item_emberroot_seed.png
- item_fine_fillet.png
- item_frostmelon.png
- item_frostmelon_seed.png
- item_galeshriek_bow.png
- item_galeshriek_shard.png
- item_galeshriek_shield.png
- item_galeshriek_spear.png
- item_galeshriek_staff.png
- item_herbed_fillet_parcel.png
- item_hunters_fillet_skewers.png
- item_mirejaw_bow.png
- item_mirejaw_cleaver.png
- item_mirejaw_shard.png
- item_mirejaw_shield.png
- item_mirejaw_staff.png
- item_nightmaw_blade.png
- item_nightmaw_bow.png
- item_nightmaw_charm.png
- item_nightmaw_shard.png
- item_nightmaw_staff.png
- item_prized_fillet.png
- item_royal_fillet_banquet.png
- item_sealkeepers_lantern.png
- item_silverbeet.png
- item_silverbeet_seed.png
- item_smoked_fillet_platter.png
- item_tidemother_bow.png
- item_tidemother_charm.png
- item_tidemother_sabre.png
- item_tidemother_shard.png
- item_tidemother_staff.png
- item_worldweave_cloth.png
- item_worldweave_cloth_hood.png
- item_worldweave_cloth_leggings.png
- item_worldweave_cloth_robe.png
- item_worldweave_cloth_shoes.png

## Companion pets (15), Assets/Pachari/Resources/Pachari/Pets/<skill>.png

- alchemy.png
- cooking.png
- farming.png
- fishing.png
- herbalism.png
- hunting.png
- leatherworking.png
- magic.png
- melee.png
- mining.png
- ranged.png
- smithing.png
- weaving.png
- woodcutting.png
- woodworking.png

## Raid bosses (7), Assets/Pachari/Resources/Pachari/Raids

- cinderhorn.png
- duskwyrm.png
- galeshriek.png
- mirejaw.png
- nightmaw.png
- tidemother.png
- weekend_giant.png

## Raid trophies (7), Assets/Pachari/Resources/Pachari/Raids/trophy_<boss>.png

- trophy_cinderhorn.png
- trophy_duskwyrm.png
- trophy_galeshriek.png
- trophy_mirejaw.png
- trophy_nightmaw.png
- trophy_tidemother.png
- trophy_weekend_giant.png

## Outfits (12), Assets/Pachari/Resources/Pachari/Outfits/<id>.png

- cook_hat.png
- feather_cap.png
- flower_crown.png
- golden_crown.png
- horned_helm.png
- moth_wings.png
- red_bandana.png
- stag_antlers.png
- star_halo.png
- straw_hat.png
- travel_cape.png
- wool_scarf.png

## Still placeholder, for the next batch

- Fishing (checked 21 December against the files): 100 of the 102 items under `Data/Items/Fishing` (fish, junk, worms, treasures, chests and rare finds) still have a drawn 32 px icon made by `FishingContentGenerator` (`EnsureFindIcon`: "Most are placeholders until they are painted"). Only item_old_coin and item_silver_locket are painted. 25 of the 49 pieces under `Data/Equipment/fishing` (rods and the like) are 32 px too; it was not checked whether those are drawn placeholders or finished pixel art.
- All 1,167 items have an icon assigned. Whether a file still shows the word TEMP was not looked at; `WorkGearGenerator` only draws one for gear that has no file. The other 32 px item icons (747 files in all, fishing ones included) are counted as finished pixel art, as before; that was not looked at one by one.
- The six camp reactions are painted (see "Reactions (6)" above) and shown above the players, so they are no longer placeholders.

## Random event pictures (15, 512 px, Assets/Pachari/Resources/Pachari/Events)
lost_traveller, shiny_crow, old_master, lost_chest, after_the_rain, bees, fallen_tree, hollow_wall, strange_fish, unknown_plant, fresh_tracks, broken_cart, hungry_guests, humming_bottle, leftover_stock

## Header icon (1, 256 px, Assets/Pachari/Art/Icons/nav_journal.png)
- nav_journal.png: the adventurer's journal with a feather quill, shown beside the total level and in the Records book title. It replaced the last temporary icon (nav_journal_temp.png). Made from a text description and the finished header icons as style references; the 1254 px original is kept outside the game.

## Party screen (2)
- war_table.png (1680 x 944, PachariGame/Assets/Pachari/Art/Party): the war table in a wooden hall, background of the Party screen. Keeps its full size (a wide "smooth" picture is imported up to 2048 px).
- nav_party.png (256 px, PachariGame/Assets/Pachari/Resources/Pachari/Party): two swords before a banner, the Party button in the top bar. Scaled down from the 1254 px original.

## Interface frames (Assets/Pachari/Art/UI, December 2026)
Carved wood with gold edges, made from text descriptions and the theme picture the owner chose. Cut to size and, where the grain was strong, made calmer by a script.
- button_normal, button_hover, button_pressed, button_disabled, button_primary
- skill_row, skill_row_selected, nav_button, nav_button_selected, icon_frame, bar_track, bar_fill
- badge, tab, tab_selected, divider, name_sign, header_bar, panel, card
- search, nav_goals, nav_more
- party_banner: crossed swords on a red banner, the camp's short way to raids and dungeons

## Camp painting (Assets/Pachari/Art/Camp, December 2026)
The clearing drawn twice, by moonlight and by firelight, 1672 x 940. The other layers are cut or mixed from these two by a script.
- camp_large_moon, camp_large_light_center
- mixed from them: camp_large_light_left, camp_large_light_right, camp_large_fire_front, camp_large_fire_front_lit

## Special gear icons (333), Assets/Pachari/Art/Icons/item_<id>.png, 19 and 20 December 2026
Made from text descriptions; each set was drawn to match its own colours and cloth.
- woodcutting (24): timber_walker_cap, acorn_hood, owlwatch_hat, crown_of_the_elder_oak, timber_walker_vest, checked_flannel_shirt, barkskin_coat, mantle_of_the_elder_oak, timber_walker_trousers, sap_stained_overalls, mossy_climbing_breeches, rootbound_greaves, timber_walker_boots, spiked_log_boots, squirrelstep_shoes, boots_of_the_silent_grove, timber_walker_hatchet, two_man_saw, woodpecker_axe, heartwood_cleaver, timber_walker_gloves, pine_resin_pouch, carved_owl_whistle, living_seed_locket
- mining (24): deep_shaft_helmet, candle_cap, glowworm_headlamp, crown_of_the_mountain_king, deep_shaft_jacket, dusty_miner_shirt, crystal_studded_vest, gemheart_cuirass, deep_shaft_trousers, padded_kneeling_breeches, orecart_leggings, bedrock_legplates, deep_shaft_boots, gravel_boots, tunnel_runner_boots, earthshaker_boots, deep_shaft_pick, prospector_hammer, geode_splitter, worldbreaker_pickaxe, deep_shaft_gloves, canary_cage, dowsing_crystal, eye_of_the_mountain
- fishing (24): harbor_hand_cap, yellow_rain_hat, lure_covered_hat, crown_of_the_deep_king, harbor_hand_coat, fisherman_oilskin_coat, pearl_diver_vest, leviathan_scale_coat, harbor_hand_trousers, rubber_waders, otterskin_waders, tidewalker_waders, harbor_hand_boots, muddy_pier_boots, heronstep_boots, boots_of_the_calm_sea, harbor_hand_tackle_box, old_landing_net, silver_hook_set, net_of_the_moon_tide, harbor_hand_gloves, cork_float_necklace, glass_fishing_float, pearl_of_the_abyss
- herbalism (24): meadow_keeper_bonnet, clover_cap, beekeeper_veil, wreath_of_eternal_spring, meadow_keeper_smock, patchwork_herb_apron, dewdrop_cloak, robe_of_a_thousand_petals, meadow_keeper_trousers, grass_stained_trousers, thornproof_leggings, vinewoven_leggings, meadow_keeper_shoes, marsh_clogs, mothwing_slippers, steps_of_the_first_bloom, meadow_keeper_sickle, bone_trowel, moonsilver_sickle, sickle_of_the_green_dawn, meadow_keeper_basket, pressed_flower_book, humming_bee_jar, heart_of_the_wildwood
- farming (24): golden_field_hat, scarecrow_hat, sunflower_hat, crown_of_golden_wheat, golden_field_shirt, scarecrow_coat, pumpkin_vine_vest, mantle_of_the_harvest_moon, golden_field_overalls, patched_denim_overalls, ploughman_breeches, leggings_of_fertile_earth, golden_field_boots, muddy_farm_boots, rainpuddle_boots, boots_of_the_four_seasons, golden_field_hoe, wooden_pitchfork, copper_watering_can, scythe_of_plenty, golden_field_gloves, lucky_rooster_feather, earthworm_jar, horn_of_plenty
- hunting (24): trail_finder_hood, foxfur_hat, antlered_stalker_hood, crown_of_the_white_stag, trail_finder_jacket, camouflage_poncho, lynxhide_vest, cloak_of_the_great_wolf, trail_finder_trousers, bramble_breeches, silent_deerskin_leggings, leggings_of_the_wild_hunt, trail_finder_boots, rabbitfur_boots, panther_moccasins, boots_of_the_wind_runner, trail_finder_knife, snare_bundle, falconer_bow, horn_bow_of_the_wild_hunt, trail_finder_gloves, duck_call, falconry_glove, fang_of_the_first_wolf
- smithing (24): anvil_guild_bandana, soot_covered_goggles, emberglass_visor, crown_of_living_flame, anvil_guild_apron, scorched_leather_apron, dragonhide_apron, forgefather_cuirass, anvil_guild_trousers, riveted_work_trousers, cinderproof_leggings, molten_core_legplates, anvil_guild_boots, iron_toed_boots, coalwalker_boots, boots_of_the_burning_mountain, anvil_guild_hammer, long_forge_tongs, thunder_hammer, hammer_of_the_first_forge, anvil_guild_gloves, pocket_bellows, salamander_gauntlets, everburning_ember
- woodworking (24): master_joiner_cap, sawdust_cap, magnifying_headband, crown_of_carved_branches, master_joiner_apron, canvas_tool_vest, varnished_walnut_vest, robe_of_the_dream_carver, master_joiner_trousers, wood_shaving_trousers, many_pocket_breeches, leggings_of_living_wood, master_joiner_shoes, wooden_clogs, cork_soled_shoes, boots_of_the_dancing_puppet, master_joiner_plane, bent_chisel, ivory_carving_knife, chisel_of_creation, master_joiner_gloves, folding_ruler, beeswax_polish_tin, heart_of_the_wooden_boy
- cooking (24): kitchen_brigade_cap, checkered_headscarf, grand_chef_hat, crown_of_the_royal_feast, kitchen_brigade_apron, flour_dusted_apron, pepperspice_jacket, coat_of_the_royal_chef, kitchen_brigade_trousers, striped_kitchen_trousers, gravyproof_breeches, leggings_of_endless_appetite, kitchen_brigade_shoes, slippery_waiter_boots, copper_buckle_shoes, boots_of_the_banquet_hall, kitchen_brigade_ladle, worn_rolling_pin, dragonfire_skillet, cauldron_of_plenty, kitchen_brigade_mitts, pepper_mill, rainbow_spice_rack, golden_spoon_of_taste
- alchemy (24): bubbling_flask_goggles, pointed_scholar_hat, plague_doctor_mask, crown_of_liquid_starlight, bubbling_flask_coat, acid_burned_coat, coat_of_many_vials, robe_of_the_philosopher, bubbling_flask_trousers, splashproof_trousers, serpentskin_leggings, leggings_of_shifting_mist, bubbling_flask_shoes, cracked_glass_shoes, floating_slippers, boots_of_the_silver_river, bubbling_flask_stirrer, chipped_mortar, crystal_distiller, philosopher_alembic, bubbling_flask_gloves, recipe_scroll_case, bottled_lightning, philosopher_stone
- leatherworking (24): tannery_guild_cap, stitched_hide_cap, bisonfur_hat, crown_of_the_horned_beast, tannery_guild_apron, saddle_maker_vest, bearhide_vest, coat_of_the_ancient_dragon, tannery_guild_trousers, fringed_trousers, crocodile_chaps, leggings_of_the_great_serpent, tannery_guild_boots, laced_moccasins, ostrich_boots, boots_of_the_endless_trail, tannery_guild_knife, rusty_awl, boar_tusk_awl, needle_of_the_ancients, tannery_guild_gloves, waxed_thread_spool, branding_iron, golden_fleece_band
- weaving (24): silver_thread_kerchief, knitted_wool_cap, feathered_beret, veil_of_the_moon_spider, silver_thread_blouse, colorful_patch_cardigan, peacock_silk_vest, gown_of_woven_dreams, silver_thread_skirt, woolen_leggings, ribboned_trousers, leggings_of_twilight_silk, silver_thread_slippers, felt_slippers, dancing_silk_shoes, steps_of_the_moon_spider, silver_thread_shuttle, bone_knitting_needles, ivory_spindle, spindle_of_fate, silver_thread_thimble, pincushion_bracelet, silkworm_box, thread_of_destiny
- rings, charms and cloaks (24): copper_coin_ring, wolf_tooth_ring, turtle_shell_ring, herbal_band, brass_compass_necklace, lucky_clover_pendant, soldier_tag_necklace, traveler_wool_cloak, roadwarden_cloak, scout_leaf_cloak, magpie_ring, alchemist_band, duelist_signet, heart_of_amber, hunter_moon_pendant, stone_golem_core, ravenfeather_cloak, emberwoven_cloak, ring_of_the_dragon_hoard, ring_of_the_last_breath, pendant_of_the_phoenix, eye_of_the_storm, cloak_of_the_night_king, cloak_of_falling_stars
- spell books (10): apprentice_spell_book, book_of_sparks, frostbound_tome, book_of_whispering_winds, emberscript_tome, tome_of_the_deep_tide, book_of_thorns, stormcaller_codex, voidbound_grimoire, worldheart_codex
- geodes and hollow logs (6): dusty_geode, crystal_geode, starlit_geode, small_hollow_log, mossy_hollow_log, glowing_hollow_log
- wands (5): birch_wand, yew_wand, ash_wand, cedar_wand, elderwood_wand

## Added with the special gear
- Outfits (3): crown_of_a_thousand_suns, dragonlord_wings, royal_phoenix_cape
- Empty slot pictures (2), Assets/Pachari/Resources/Pachari/EquipmentSlots: book, tackle

## Added with the friends features
- Friends (4), Assets/Pachari/Resources/Pachari/Friends: together, request_board, gift, big_moment
- Reactions (6), Assets/Pachari/Resources/Pachari/Reactions: wave, cheer, laugh, thanks, sorry, brb

## Added with the fighting features and the three new dungeons
- Assets/Pachari/Art/Icons (14): item_buried_sun_chest, item_clockwork_cellar_chest, item_coilspring_bow, item_dunewind_bow, item_frostbound_crypt_chest, item_hunters_compass, item_mainspring_sabre, item_pendulum_staff, item_rime_crosier, item_sun_scepter, item_sunfang_khopesh, item_trophy_necklace, item_whitewind_bow, item_winterbite
- Assets/Pachari/Resources/Pachari/Contracts (2): contract_mark, garrick_thorn
- Assets/Pachari/Resources/Pachari/Dungeons (3): buried_sun, clockwork_cellar, frostbound_crypt
- Assets/Pachari/Resources/Pachari/Frontier (15): clock_king, cuckoo_sentry, dune_viper, frozen_squire, glacier_golem, icebone_archer, jackal_lancer, linen_guardian, music_box_dancer, snow_shade, sun_queen, sun_scarab, tin_soldier, windup_mouse, winter_king
- Assets/Pachari/Resources/Pachari/Outfits (1): monster_hunter_hat
- Assets/Pachari/Resources/Pachari/Specials (18): aimed_shot, arrow_rain, banishing_light, deep_cut, dragon_piercer, falling_star, firebrand, flurry, giant_slayer, heavy_blow, mirror_ward, poison_arrow, second_wind, shield_wall, smoke_step, soul_sip, spark_storm, thin_the_herd

## Store pictures (3 paintings, docs/steam_store/pictures.md), 20 December 2026
Art/Store/key_wide.png, key_tall.png and hero_wide.png, made from text descriptions with the game's own camp and figures as examples. The capsules and library pictures are cut from these by a script; the logo on them is the game's own file.

## Added with the late game
- Companions grown up (30), Assets/Pachari/Resources/Pachari/Pets: <skill>_2.png (young) and <skill>_3.png (full grown) for all 15 companions. The picture without a number is the small one and was there before.
- Treasure maps (20), Assets/Pachari/Resources/Pachari/Maps: goblin_forest, blight_acres, bandit_trail, misty_marsh, ancient_caves, ember_crater, sunken_ruins, spiritwood, obsidian_citadel, voidreach, starfall_summit, willow_creek, misty_falls, glowmoss_grotto, starfall_lagoon, pine_stand, forge, kitchen, garden, alchemist
- Stories (5), Assets/Pachari/Resources/Pachari/Stories: fall_of_pachari, five_keepers, old_road, great_beasts, forgotten_crowns
- Journal (5), Assets/Pachari/Resources/Pachari/Journal: journal, map_piece, story_page, secret_recipe, treasure
- Assets/Pachari/Art/Icons (12): item_weavers_honey_cakes, item_night_watch_pie, item_stargazer_tea, item_everbloom_tonic, item_ashkeepers_tongs, item_drowned_bell, item_wayfarers_stick, item_hollow_hart_flute, item_old_road_boots, item_ash_drake_gloves, item_lantern_shawl, item_eclipse_coat

## Steam achievement pictures (60), 20 December 2026
docs/steam_store/achievements: one picture for each achievement, made from text descriptions with the game's own pictures as examples. The grey `_locked` versions are made from these by a script. Not used inside the game.

## Trophy stands at the camp (3), Assets/Pachari/Resources/Pachari/Camp, 20 December 2026

- trophy_banner.png, trophy_post.png (512 x 1024), trophy_stump.png (512 x 384). The game draws the trophy on top, so each keeps a calm, empty spot.

## Growing crops (2, 512 px), Assets/Pachari/Resources/Pachari/Farm, 20 December 2026

- crop_sprout.png, crop_young.png: the first two stages of every crop on the farming page.

## The plain fighter (4, 512 px), Assets/Pachari/Resources/Pachari/Frontier, 20 December 2026

- plain_0.png to plain_3.png (standing, arm back, punch, arm half down): the unarmoured fighter every new player sees, in a linen shirt and brown trousers. Made from a text description with the finished class fighters as style examples. Head, chest, legs, feet and front hand sit where the old placeholder had them, because the worn gear is drawn on top (places in Scripts/UI/FighterFigure.cs).

## Empty equipment slot markers (15, 256 px), Assets/Pachari/Resources/Pachari/EquipmentSlots, 20 December 2026

- accessory, ammo, bait, book, boots, charm, chest, helmet, legs, potion, ring, shield, tackle, tool, weapon: shown dimmed in empty slots. They replaced plain grey drawn shapes (one with the word TEMP). Made from text descriptions with the finished item icons as style examples.

## Monster prize icons (12, 256 px), Assets/Pachari/Art/Icons, 20 December 2026

- item_briarstring, item_boglight_wand, item_cinderknife, item_rootwall, item_rimecaller, item_nightthread, item_wyrmshield, item_veinheart, item_tideglass, item_riftspindle, item_coalbrand, item_sunpin: they replaced tiny recoloured placeholder emblems. Made from text descriptions with the finished item icons as style examples.

## Elite prize icons (10, 256 px), Assets/Pachari/Art/Icons, 20 December 2026

- item_elite_briarstring, item_elite_boglight_wand, item_elite_cinderknife, item_elite_rootwall, item_elite_rimecaller, item_elite_nightthread, item_elite_wyrmshield, item_elite_veinheart, item_elite_tideglass, item_elite_riftspindle: the gilded, gem-set twins of the prize icons above. They replaced recoloured placeholder emblems. Made from a text description with the prize icons as examples.

## Painted again for the story of the twelve acts (13, 256 px), Assets/Pachari/Art/Icons, 21 December 2026

- item_sealkeepers_lantern, item_apprentice_spell_book, item_cloak_of_the_night_king, item_voidbound_grimoire, item_fishermans_chowder, item_silver_locket, item_old_coin, item_book_of_thorns, item_soldier_tag_necklace, item_traveler_wool_cloak, item_starfall_banquet, item_royal_fillet_banquet, item_eclipse_fang. Five of them (the chowder, the locket, the coin, the Starfall Banquet and the Eclipse Fang) replaced hand made icons, by the owner's wish.

## The faces of the story (5, 512 px), Assets/Pachari/Resources/Pachari/Faces, 21 December 2026

- portrait_wren, portrait_bramble, portrait_ashe, portrait_ansel: the three first campmates and the old lamplighter, beside the texts in which they speak (who and where: Scripts/Game/Story/StoryFaces.cs). Made from text descriptions; Wren was the example for the other three. portrait_ashe was painted again when Ashe became an exiled knight commander.
- portrait_ashe_helmet: Ashe with her helmet on, only on quests that are a fight. Made from portrait_ashe.
- portrait_ashe_plain: Ashe in borrowed common clothes, for the scene of the laces in act 5. Made from portrait_ashe.
- portrait_ashe_heart: Ashe after act 11, in the ruined armor with the crystal behind the hole (StoryFaces.Heart): on her page, on her quests of act 12. Made from portrait_ashe; only this one file has to be changed for another version.
- portrait_veyra, portrait_veyra_before, portrait_veyra_monster: Queen Veyra corrupted, as the great queen she once was, and transformed (not shown any more since the story was written anew). The corrupted one was made after the fight picture the last boss of act 8 had then, the other two after it.
- portrait_marla, portrait_tobin, portrait_hale, portrait_idda, portrait_bram, portrait_ysolde, portrait_pell, portrait_ghelbak: the other people of the story, on their pages in the journal. Made from text descriptions; Ghelbak after his fight picture. portrait_bramble and portrait_ansel were painted again in the same realistic style.

## Cauldrons (3, 512 px, Assets/Pachari/Resources/Pachari/Cauldrons)
- cauldron_empty.png, cauldron_brewing.png, cauldron_ready.png: the cauldrons of the Alchemy page.

## Goods and brews of Alchemy (28, 256 px, Assets/Pachari/Art/Icons/item_<id>.png)
- sand_bucket, water_bucket, glass, small_empty_vial, small_empty_bottle, empty_bottle, large_empty_bottle, great_flask
- foragers_tea, miners_brew, lumber_tonic, anglers_draught, brew_of_strength, steady_hand, clear_mind, cooling_draught, stoneskin_draught, plant_food, tide_draught, hunters_draught, smiths_coolant, frostward_draught, crafters_tonic, moonwort_draught, brew_of_heroes, gatherers_nectar, dragonskin_draught, starlight_cordial

## Health potions (10, 256 px, Assets/Pachari/Art/Icons/item_<id>.png)
- tiny, minor, small, medium, large, greater, superior, grand, royal and divine_health_potion: each in the bottle it is brewed in. They keep the marks of the older 32 px pictures by Charlie (bow, ring, crown, cross), which they replaced on December 22, 2026.

## Steam achievement pictures, 10 more (22 December 2026)
docs/steam_store/achievements: ACH_BREW_1, ACH_CAULDRONS_5, ACH_POTIONS_5000, ACH_ALL_BREWS, ACH_WITHSTOOD_1, ACH_WITHSTOOD_1000, ACH_STRUCK_BACK_100, ACH_OWN_ARMOR, ACH_NIGHTS_ALL, ACH_PEOPLE_ALL, made from text descriptions like the first 60. The grey `_locked` versions are made from them by a script. Not yet seen by the owner.

## All other item icons, painted anew in one quality (725, 256 px, 22 December 2026, Assets/Pachari/Art/Icons/item_<id>.png)
Until then they were 32 px pixel pictures, many of them by Charlie; the owner wanted all items in one consistent quality. GPT painted each after its old picture (idea, colors, direction) in the style of the finished 256 px icons.
- ores, gems, bars, logs, sticks, cloth, thread, strings, leathers, feathers, herbs, crops, seeds, baits, raw fish, finds from the water, raw meat, cooked fish, suppers, pies, tokens, dungeon chests
- arrowheads, bolt heads, arrows, bolts, swords, shields, spears, staffs, bows, wands, crossbows, fishing rods, rings, necklaces, sea treasure
- plate armor (11 sets), leather armor (11 sets), cloth armor (10 sets), work clothes and tools of every craft
- ten greatswords (new)
- with a new look for their new names: Heartwood (ids starwood_*: red-brown, green-gold glowing heart) and Nightfall (ids worldheart_*: a meteorite, dark as the night sky, white-gold veins)
- Resources/Pachari/Frontier/woodcutting_starwood.png: the Heartwood tree (512 px)

## People and scenes of the new story (9, 22 December 2026)
Made by GPT from text descriptions of the story. They took the place of the last pictures with TEMP on them.
- Resources/Pachari/Frontier (1024 px): kester (the end of act 6), ansel_burning (the end of act 8; painted anew on December 30: The Man on Fire, a monster, chosen by the owner), king_nightshirt (floor 20 of the Endless Tower)
- Resources/Pachari/Faces (512 px): portrait_kester, portrait_perrin, portrait_hild, portrait_joren, on their pages in the journal and on the quest cards. Kester has his page only after act 6, when the helmet has come off.
- Resources/Pachari/Stories (1024 x 576 px): fall_of_pachari and five_keepers, painted anew for what these two stories tell now

## Item icons painted once more (9, 256 px, 22 December 2026, Assets/Pachari/Art/Icons/item_<id>.png)
- worldheart_sword, worldheart_greatsword, worldheart_arrows, worldheart_bolts, worldheart_codex, elderwood_arrows, elderwood_bolts, glass: the first ones were hard to read when small
- hollow_throne_chest: new. The chest of The Hollow Throne had the picture of the Starfall Nest's chest before.

## Faces with the sign of the kingdom (5, 512 px, 22 December 2026, Assets/Pachari/Resources/Pachari/Faces)
The sign of the queen is the Thorn Ring: a flame in a ring of thorns. It took the place of a star. They replaced the earlier pictures of the same name.
- portrait_ashe, portrait_ashe_helmet: worn plain steel, with the sign on the shoulder
- portrait_ashe_heart: the same armor, burst open, with the crystal (after act 11)
- portrait_wren: the sign is burned into her cheek as a scar
- portrait_wren (second round, December 22): closer, thinner and more careful, three hammered silver rings in the rim of her ear, no dagger on her back. Chosen by the owner.
- portrait_veyra_before: the flame as it was before the thorns
- portrait_veyra, portrait_veyra_monster (second round): the queen with a braided crown of hair and the mother-of-pearl button, and the same woman with the crystal breaking out of her
- blackguard (from Charlie; only the sign on the shield is new), frozen_squire (only the brooch is new): the Thorn Ring instead of the star

## Older pictures painted again, large and clear (25, 22 December 2026)
The originals are by Charlie. They were small pixel pictures (icons 32 px, monsters about 260 px, the scene 616 x 240) and looked blurred or jagged beside the newer ones. GPT painted each after its original, with the same motif, pose and colors, and the owner said yes to them.
- Assets/Pachari/Art/Icons (256 px): nav_bank, nav_camp, nav_gold, nav_quests, nav_shop, nav_town and skill_<id> of all 17 skills. Their small copies are made with the sharper filter (Kaiser), because they are drawn at 27 to 60 pixels.
- Resources/Pachari/Frontier (1024 px): hobgoblin_chief (Ghelbak in his camp), direwolf (on its hunting card)
- Resources/Pachari/Frontier/forest.png (1848 x 720 px, shown at up to 1024): the evening forest behind the cards of Hunting and Woodcutting

## Veyra's last fight (2, 1024 px, 22 December 2026, Assets/Pachari/Resources/Pachari/Frontier)
- veyra_queen: the queen as the fight begins. veyra_monster: what she becomes at half of her health, with one claw and one wing of black crystal. Both chosen by the owner.

## Still to paint: more poses for the fighters (12, 512 px, not before December 26)
The fight page moves the four pictures of each figure and turns the weapon in the hand (Scripts/UI/FighterMotion.cs). These poses would make it better. They are NEW files beside the finished ones: nothing here is painted over. The same man, light, colors and outline as plain_0.png to plain_3.png and melee_0.png to magic_3.png, transparent ground, feet on the same spots as in the first picture of the figure, the whole figure 60 of 64 parts high. The hands of the plain fighter are always EMPTY fists with room for a handle: the game puts the weapon in.
- plain_two_0 (Resources/Pachari/Frontier, 512 px): standing, facing right. Both fists one above the other in front of the belly, the near one on top, as around an upright pole. For the greatsword, the staff and the spear. Today the second hand is a copy of the first arm behind the body.
- plain_two_1: both fists together above the rear shoulder, elbows up, weight on the rear foot: a greatsword is about to come down. Today only the near hand goes back and the other stays in front.
- plain_two_2: both arms stretched forward at the height of the chest, fists together, weight on the front foot: the blow has landed.
- plain_swing: between plain_1 and plain_2: the near arm high beside the head, elbow bent, fist above and a little before the face. Today the arm goes from the back to the front in one step.
- plain_draw: the front arm straight out at the height of the shoulder, fist upright as around a bow; the near hand at the cheek with two bent fingers, elbow back. Today the hand on the string is far behind the shoulder, so the arrow points a little down.
- plain_guard: the near arm as in plain_0, the other forearm held up across the chest, as behind a shield. Today the shield is moved up by itself.
- melee_swing, magic_swing (512 px): between the second and the third picture: sword or staff straight up, arms half stretched.
- melee_hit, ranged_hit, magic_hit (512 px): the third picture once more WITHOUT the painted flash, the flying arrow and the star, and with the feet where they are in the first picture. The third pictures stand up to 7.6 parts of 64 further to the left to make room for the effect; the game moves them back.
- melee_two_0 (512 px): the knight at rest with a greatsword in both hands, the blade up and forward. Today a knight with a greatsword or a spear is shown with the painted one-handed sword.

## Added on December 26, 2026: maces, jewelry, trees, town parts, the Smoker and its food, and the notice board
The owner has seen and approved all of them.
- Assets/Pachari/Art/Icons, maces (11): item_stone_mace, item_copper_mace, item_iron_mace, item_steel_mace, item_silver_mace, item_obsidian_mace, item_bloodstone_mace, item_cobalt_mace, item_starmetal_mace, item_aetherite_mace, item_worldheart_mace
- Assets/Pachari/Art/Icons, jewelry (6): item_jade_ring, item_jade_necklace, item_amethyst_ring, item_amethyst_necklace, item_topaz_ring, item_topaz_necklace
- Assets/Pachari/Art/Icons, logs and town parts (12): item_alder_logs, item_linden_logs, item_cherry_logs, item_walnut_logs, item_silverleaf_logs, item_whisperwood_logs, item_alder_barrel, item_linden_awning, item_cherry_chair, item_walnut_shelf, item_silverleaf_tent, item_whisperwood_bench
- Assets/Pachari/Art/Icons, smoked food (12): item_smoked_perch, item_smoked_turkey, item_smoked_trout, item_smoked_boar, item_smoked_salmon, item_smoked_pike, item_smoked_bear, item_smoked_moose, item_smoked_swordfish, item_smoked_wyvern, item_smoked_phoenix, item_smoked_thunderbird
- Assets/Pachari/Art/Icons, meals (16): item_perch_bread, item_sage_bread, item_turkey_sandwich, item_trout_chowder, item_herb_bread, item_boar_and_cabbage, item_farmers_pan, item_salmon_soup, item_pike_pie, item_pumpkin_soup, item_bear_stew, item_moose_pot_pie, item_swordfish_platter, item_wyvern_roast, item_phoenix_pie, item_thunderbird_feast
- Trees (6, 512 px), Assets/Pachari/Resources/Pachari/Frontier: woodcutting_alder, woodcutting_linden, woodcutting_cherry, woodcutting_walnut, woodcutting_silverleaf, woodcutting_whisperwood
- Assets/Pachari/Resources/Pachari/Smoker: smoker (the sign of the Smoker tab)
- Assets/Pachari/Resources/Pachari/Contracts: notice_board (512 px, the long board stands at the bottom of the square picture; see TownBoard). In the town it is only about 100 pixels wide, where the thin painted outline disappeared, so the small picture has a wider dark line around it, is a little sharper, and its wood is a little darker, because a fine grain gets paler when the game makes it small; nothing was painted new. notice_board_shadow is the soft shadow on the ground, drawn from the shape. notice_board_outline is not painted: it is a plain white line drawn around the finished shape. Both have to be made again when the board changes.
- portrait_ashe_new and portrait_ashe_helmet (Faces, 512 px) were painted again.

## Painted again on December 27, 2026: pixel pictures as smooth paintings

The same creatures and places in the same pose, on the same ground line, in place of the small pixel pictures (same names, same .meta files). All in Assets/Pachari/Resources/Pachari/Frontier.

- Monsters (1024 px, userData smooth): ancient_dragon, antler_saint, ash_drake, ash_elemental, ash_harpy, astral_hydra, bandit_scout, basalt_gargoyle, bell_crab, blackguard, blind_maw, bloodwing, boglurker, brass_bull, briar_ranger, bristlecomb, cave_troll, cinder_ram, crystal_golem, dawn_griffin, drowned_crown, dusk_bloom, dusk_wraith, duskcap, echo_bat, ember_wisp, frost_owl, garnet_sting, geode_warden, gloam_ox, goblin_scout, hobgoblin_brute, iron_hound, kiln_king, kilnback, marsh_wolf, mind_goblin, mire_toad, moon_stag, moss_beetle, night_drake, night_ram, obsidian_golem, pale_goose, reef_marauder, rift_eye, scarlet_duelist, star_sentinel, star_tyrant, stellar_colossus, thorn_boar, thorn_treant, tide_guard, tide_serpent, trail_archer, veil_crow, veil_jelly, veil_magus, void_stalker, void_weaver
- Animals of the hunt (512 px, userData smooth): basilisk, bear, boar, chicken, cow, deer, duck, eagle, elk, fox, goat, goose, griffin, hawk, lynx, manticore, moose, owl, phoenix, pig, rabbit, thunderbird, turkey, wyvern
- Places behind the cards (1024 x 399, userData smooth scene): caldera, garden, lake, marsh, mine, oakwood, pasture, peaks
- Places behind the ore (800 x 529, userData smooth scene): quarry_caldera, quarry_canyon, quarry_cathedral, quarry_crater, quarry_depths, quarry_grotto, quarry_lanterns, quarry_pink (December 30, for the Tourmaline), quarry_rail, quarry_terraces

## How large a picture is brought into the game (since December 27, 2026)

The files keep the size they were painted in. The word in the userData of the .meta file says what Unity makes of them (PixelArtImporter).

- `smooth`: with smaller copies of itself, compressed. Its sides have to be powers of two, or it takes four times the memory.
- `smooth flat`: always drawn about as large as it is, so it has no smaller copies and any sides that are multiples of 4 will do: Maps, Stories.
- `smooth 256`: only ever drawn small: Events, the raid trophies, the shadow of the notice board.
- `smooth scene`: a landscape behind a card, not compressed.
- Every enemy has a second, small file (256 px) in Assets/Pachari/Art/Monsters. After painting one anew: Pachari/Make Small Monster Pictures.
- The picture behind the page of a skill lies in Assets/Pachari/Resources/Pachari/Backdrops, named by the id of the skill (mining.png). It is loaded when its page opens. Only the pictures of the bank and the quests are still in Assets/Pachari/Art/SkillBackdrops.
- Assets/Pachari/Resources/Pachari/Places: the pictures of the places to fight at, cut out of the treasure maps (PlacePictures.Cuts).

## Painted on December 29, 2026: what is gathered, larger (512 px, userData smooth 512)

All in Assets/Pachari/Resources/Pachari/Gathering. The same things as the small files of the same names in Resources/Pachari/Frontier, which stay for the phone.

- Plants (21): herbalism_bloodroot, _chamomile, _dreamblossom, _embervine, _flax, _foxglove, _ghostcap, _hemp, _lavender, _mint, _moonpetal, _moonreed, _nettle, _nightshade, _rosemary, _sage, _spidervine, _starbloom, _starsilk, _thyme, _wolfsbane
- Fish (25): fishing_anglerfish, _bass, _carp, _catfish, _cod, _eel, _gloomfin, _grouper, _halibut, _herring, _mackerel, _marlin, _minnow, _moonray, _perch, _pike, _salmon, _sardine, _snapper, _starscale, _stormfin, _sturgeon, _swordfish, _trout, _tuna
- Trees (10): woodcutting_ash, _birch, _cedar, _elderwood, _ironwood, _maple, _oak, _pine, _redwood, _yew
- Stone, ores and coal (11): mining_aetherite_ore, _bloodstone, _coal, _cobalt_ore, _copper_ore, _iron_ore, _obsidian, _quartz, _silver_ore, _starmetal_ore, _stone
- Gems, as open geodes (7): mining_amethyst_vein, _diamond_vein, _emerald_vein, _jade_vein (pink Tourmaline), _ruby_vein, _sapphire_vein, _topaz_vein

## Painted again on December 29, 2026: item icons (256 px, same names, same .meta files)

- glass, common_fillet, fine_fillet, prized_fillet, emberroot, dawnfruit, duskberry, frostmelon, silverbeet
- cinderhorn_shard, duskwyrm_shard, galeshriek_shard, mirejaw_shard, nightmaw_shard, tidemother_shard, boglight_wand, elite_boglight_wand, rimecaller, elite_rimecaller (the elite ones also in Resources/Pachari/Gear)
- coalbrand, dawnfruit_seed, deep_shaft_helmet, duskberry_seed, elite_riftspindle, elite_rootwall, elite_tideglass, elite_veinheart, elite_wyrmshield, emberroot_seed, frostmelon_seed, riftspindle, rootwall, silverbeet_seed, sunpin, tideglass, veinheart, wyrmshield
- gray stone, like the heap in the mine: pine_bolts, stone, stone_arrowheads, stone_bolt_heads, stone_boots, stone_chestplate, stone_helmet, stone_leggings, stone_mace, stone_sword, wood_arrow
- black Obsidian: ash_arrows, ash_bolts, obsidian, obsidian_arrowheads, obsidian_bar, obsidian_bolt_heads, obsidian_boots, obsidian_chestplate, obsidian_helmet, obsidian_leggings, obsidian_mace
- maces: aetherite_mace, bloodstone_mace, cobalt_mace, copper_mace, iron_mace, silver_mace, starmetal_mace, steel_mace
- mauls: icebreaker_maul, karns_forge_maul, last_word_maul
- bows: ash_bow, birch_bow, bow_of_the_silent_moon, briarstring, cedar_bow, cinderhorn_bow, coilspring_bow, coral_bow, dunewind_bow, duskwyrm_bow, elderwood_bow, elite_briarstring, elite_nightthread, falconer_bow, galeshriek_bow, horn_bow_of_the_wild_hunt, ironwood_bow, mirejaw_bow, nightmaw_bow, nightthread, oak_bow, redwood_bow, rough_bow, starwood_bow, tidemother_bow, whitewind_bow
- others: goblin_toasting_fork, kilnblade, rime_crosier, scythe_of_plenty, thorn_lance

## Painted on December 29, 2026: signs beside words (256 px, Assets/Pachari/Resources/Pachari/Signs, userData smooth 128)

They stand beside the shop upgrades for every skill, achievements, titles, stances, kinds of damage, arrow points, the More menu and the help (Scripts/UI/Signs.cs finds them by id). The first part of the file name is the group.

- damage (4): any_magic, blunt, piercing, slashing
- damage, the six elements: earth, fire, ice, lightning, water, wind
- goal (67): act_1, act_2, act_3, act_4, actions_1000, actions_25000, actions_250000, all_20, all_brews, all_dungeons, bosses_25, bounty_1, bounty_30, bounty_days_10, bounty_sweep, brew_1, camp_100h, camp_10h, camp_full, camp_goal, camp_goals_25, cauldrons_5, combat_50, combat_99, contract_1, contract_50, first_boss, first_craft, first_dungeon, first_fall, first_gather, first_harvest, first_kill, gold_100m, gold_10k, gold_1m, golden_1, golden_25, harvest_500, kills_100, kills_1000, kills_10000, level_10, level_30, level_60, level_99, nights_all, own_armor, people_all, pet_1, pet_grown, potions_5000, quests_10, quests_all, raid_1, raid_10, raid_joined, struck_back_100, total_1000, total_500, town_1, town_10, town_all, trade_1, trade_25, withstood_1, withstood_1000
- help (7): choosing_a_fight, dungeons, rarities, sets, trading, trophies, what_next
- menu (9): bonuses, music, notifications, profiles, settings, statistics, stop_after, titles, you
- others: seeds, sold_lately, tower, tower_above_the_clouds
- points (3): blunt, piercing, slashing
- stance (6): magic_attack, magic_guard, melee_attack, melee_guard, ranged_attack, ranged_guard
- title (3): grandmaster, monster_sage, monster_scholar
- up (6): all_craft, all_gather, all_gold, all_meals, all_pets, bank

Mastery (Assets/Pachari/Resources/Pachari/Mastery, userData smooth 256): deep_focus, full_baskets, full_shelves, good_student, good_trader, nothing_wasted, quick_hands, rich_soil, second_wind, watchful_eye, your_choice

## Other colors since December 29, 2026: one color for each metal (70, 256 px, same names, same .meta files)

The painted icons of December 22 and 26 with new colors, changed by script. The shapes are the same.

- bars, heads, ore: aetherite_arrowheads, aetherite_bar, aetherite_bolt_heads, aetherite_ore, bloodstone_arrowheads, bloodstone_bar, bloodstone_bolt_heads, cobalt_arrowheads, cobalt_bar, cobalt_bolt_heads, silver_arrowheads, silver_bar, silver_bolt_heads, starmetal_arrowheads, starmetal_bar, starmetal_bolt_heads, starmetal_ore
- armor: aetherite_boots, aetherite_chestplate, aetherite_helmet, aetherite_leggings, aetherite_shield, bloodstone_boots, bloodstone_chestplate, bloodstone_helmet, bloodstone_leggings, bloodstone_shield, cobalt_boots, cobalt_chestplate, cobalt_helmet, cobalt_leggings, cobalt_shield, silver_boots, silver_chestplate, silver_helmet, silver_leggings, starmetal_boots, starmetal_chestplate, starmetal_helmet, starmetal_leggings, starmetal_shield
- maces: aetherite_mace, bloodstone_mace, cobalt_mace, iron_mace, starmetal_mace
- arrows and bolts: cedar_arrows, cedar_bolts, ironwood_arrows, ironwood_bolts, redwood_arrows, redwood_bolts
- jewelry: diamond_necklace, diamond_ring, emerald_necklace, emerald_ring, ruby_necklace, ruby_ring, sapphire_necklace, sapphire_ring
- tools: anvil_guild_hammer, deep_shaft_pick, hunting_tool_kit, meadow_keeper_sickle, smithing_tool_kit, tannery_guild_knife, timber_walker_hatchet, trail_finder_knife, weaving_tool_kit, woodworking_tool_kit

## Painted again on December 29, 2026, second part (256 px, same names, same .meta files)

- purple Wyvern leather: wyvern_leather, wyvern_leather_body, wyvern_leather_boots, wyvern_leather_chaps, wyvern_leather_hood
- straight Cinderknives: cinderknife, elite_cinderknife (this one also in Resources/Pachari/Gear)
- pink Tourmaline in place of the green Jade, the files keep their names: uncut_jade, jade_ring, jade_necklace

## Painted again on December 30, 2026 (256 px, same names, same .meta files)

New pictures with their own outlines, so weapon_grips.txt and gear_effects.txt were measured again. Those with a living light stand in Resources/Pachari/Gear too.

- swords and a mace: aetherite_sword, bloodstone_sword, cobalt_sword, copper_sword, iron_sword, obsidian_sword, silver_sword, starmetal_sword, steel_sword, stone_sword, worldheart_sword, worldheart_mace
- greatswords: aetherite_greatsword, bloodstone_greatsword, cobalt_greatsword, copper_greatsword, duskwyrm_greatsword, high_table_greatsword, iron_greatsword, mirejaw_greatsword, obsidian_greatsword, silver_greatsword, starmetal_greatsword, steel_greatsword, worldheart_greatsword
- spears: ash_spear, birch_spear, cedar_spear, elderwood_spear, ironwood_spear, maple_spear, oak_spear, pine_spear, redwood_spear, starwood_spear, yew_spear
- crossbows: ash_crossbow, birch_crossbow, blackguard_crossbow, cedar_crossbow, cinderhorn_crossbow, cuckoo_crossbow, duskwyrm_crossbow, elderwood_crossbow, galeshriek_crossbow, geode_crossbow, ironwood_crossbow, maple_crossbow, mirejaw_crossbow, nightmaw_crossbow, oak_crossbow, pine_crossbow, redwood_crossbow, starwood_crossbow, yew_crossbow
- bows: maple_bow, yew_bow
- staffs: ash_staff, cedar_staff, elderwood_staff, galeshriek_staff, ironwood_staff, maple_staff, mirejaw_staff, oak_staff, pine_staff, pyre_staff, redwood_staff, starwood_staff, tidemother_staff, yew_staff
- wands: cinder_wand, duskwyrm_wand, elderwood_wand, ironwood_wand, long_evening_wand, maple_wand, oak_wand, pine_wand, redwood_wand, starwood_wand, tidemother_wand, yew_wand
- arrows: wood_arrow, ash_arrows, birch_arrows, cedar_arrows, elderwood_arrows, ironwood_arrows, maple_arrows, oak_arrows, redwood_arrows, sunflare_arrows, worldheart_arrows, yew_arrows
- bolts: ash_bolts, birch_bolts, cedar_bolts, elderwood_bolts, ironwood_bolts, maple_bolts, oak_bolts, pine_bolts, redwood_bolts, worldheart_bolts, yew_bolts

The arrows and bolts were joined by script from two painted bundles. By script from painted pictures: copper_shield, steel_shield, obsidian_shield, silver_shield, worldheart_shield (straight), coal (black and shining).

## Signs of December 30, 2026 (256 px, Assets/Pachari/Resources/Pachari/Signs)

Pale steel on a round plate of dark iron.

- moves of bosses: move_crush, move_flurry, move_cloud, move_harden, move_daze
- rules of dungeon bosses: rule_ and the id of the boss: antler_saint, astral_hydra, clock_king, drowned_crown, eclipse_queen (a hand with heat), geode_warden, hobgoblin_chief, hollow_sovereign (a crown with an eye), kiln_king, sun_queen, winter_king
- contract_second_set, daily_bounty, not_found_yet

## Runecarving, December 30, 2026

Chosen by the owner.

- Resources/Pachari/Pets (512 px): runecarving, runecarving_2, runecarving_3: Etch, the snail with the signs of the elements on its shell, small, grown and big
- Art/Icons/skill_runecarving.png (256 px): three round stones with fire, ice and lightning
- Resources/Pachari/Backdrops/runecarving.png (1536 x 1024 px): standing stones in the forest at night, and a round stone table with the six signs. The signs glow and the vines move (LivingScenes.Skills.cs)
- Art/Icons (256 px), the work gear: item_runecarving_*_kit (6, from the Shop), item_glowstone_* (6), chalky_hood, old_study_coat, kneepad_trousers, soft_cave_shoes, flint_chisel, string_of_test_stones, hood_of_small_lights, coat_of_forty_pockets, moonlit_trousers, slate_soles, crystal_chisel, reading_lens, and the six pieces of the First Rune

## Weak pictures painted again, December 30, 2026 (same names, same .meta files)

Each one shown to the owner beside the old one, and chosen by the owner.

- goblin_scout: he holds his slingshot now (Resources/Pachari/Frontier, 1024 px, and Art/Monsters, 256 px)
- Art/UI (256 px): nav_goals, party_banner
- Resources/Pachari/Frontier: quarry_terraces (800 x 529 px), oakwood (1024 x 399 px); by script a little lighter and with a little more color, evenly over the whole picture
- Resources/Pachari/Backdrops (1536 x 1024 px): melee, magic, ranged. Their movements were measured again (LivingScenes.Skills.cs, SceneMasks.txt)
