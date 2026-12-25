using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEditor;
using static Pachari.Skills.CombatDamageType;

namespace Pachari.Editor
{
    public static partial class ProgressionContentGenerator
    {
        [MenuItem("Pachari/Refresh Frontier Encounters and Recipes")]
        public static void RefreshFrontier()
        {
            var db = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            BuildFrontier(db);
            ItemTexts.Apply(db); // the story's texts, which no generator writes itself
            AssetDatabase.SaveAssets();
            Debug.Log("Frontier ready: " + db.CombatAreas.Sum(a => a.Enemies.Count) + " enemies and " + db.Dungeons.Count + " elite caches.");
        }

        // Also applied by the existing full and crafting-only generators. Reuse authored
        // assets, combat stats, quest IDs, area gates and the original dungeon approach waves.
        private static void ApplyHuntRewards(SkillDatabase db)
        {
            var enemies = db.CombatAreas.SelectMany(area => area.Enemies).ToDictionary(e => e.Id);
            var smith = db.Get("smithing");
            var catalog = db.EditorCatalog.ToList();
            ItemDefinition Gear(string id, string name, string skill, int level, int power, bool elite = false)
            {
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Pachari/Art/Icons/item_{id}.png");
                if (icon == null) throw new InvalidOperationException(id);
                string path = $"{ItemsRoot}/{id}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemDefinition>();
                    AssetDatabase.CreateAsset(item, path);
                }
                bool accessory = skill != "defence" && power == 0;
                item.EditorInitEquipment(id, name, (elite ? 300 : 6) * level, skill,
                    accessory ? EquipmentSlot.Accessory : EquipmentSlot.Tool,
                    elite ? 10 : accessory ? 5 : 4, elite ? 7 : accessory ? 3 : 4, elite ? 4 : 0);
                item.EditorSetRequiredSkillLevel(level);
                item.EditorSetCombatStats(power, skill == "defence" ? (level == 99 ? 14 : 8) + (elite ? 4 : 0) : 0);
                item.EditorSetIcon(icon);
                EditorUtility.SetDirty(item);
                if (!catalog.Contains(item)) catalog.Add(item);
                return item;
            }

            void Prize(string enemy, string id, string name, string skill, int level, int power, bool refine = true)
            {
                var prize = Gear(id, name, skill, level, power);
                enemies[enemy].EditorSetDrop(new CombatDropDefinition(prize, refine ? (power > 0 || skill == "defence" ? 2 : 5) : 1));
                if (!refine) return;

                var elite = Gear("elite_" + id, "Elite " + name, skill, level, power > 0 ? power + 3 + level / 20 : 0, true);
                string key = "smithing." + elite.Id;
                string path = $"{ActionsRoot}/{key}.asset";
                var recipe = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
                if (recipe == null)
                {
                    recipe = ScriptableObject.CreateInstance<SkillAction>();
                    AssetDatabase.CreateAsset(recipe, path);
                }
                recipe.EditorInit(key, "Forge " + elite.DisplayName, smith, level, PachariSetup.ActionSeconds, 100 * level, elite, 1);
                recipe.EditorSetRecipe(new[] { new RecipeIngredient(prize, 100) });
                recipe.EditorSetCategory("Relics");
                smith.EditorSetActions(smith.Actions.Where(a => a.Id != key).Append(recipe));
                EditorUtility.SetDirty(recipe);
                EditorUtility.SetDirty(smith);
            }

            Prize("trail_archer", "briarstring", "Briarstring", "ranged", 6, 6);
            Prize("mire_toad", "boglight_wand", "Boglight Wand", "magic", 19, 11);
            Prize("ash_harpy", "cinderknife", "Cinderknife", "melee", 39, 18);
            Prize("thorn_treant", "rootwall", "Rootwall", "defence", 52, 0);
            Prize("frost_owl", "rimecaller", "Rimecaller", "magic", 59, 23);
            Prize("void_stalker", "nightthread", "Nightthread", "ranged", 78, 29);
            Prize("ancient_dragon", "wyrmshield", "Wyrmheart Aegis", "defence", 99, 0);
            Prize("garnet_sting", "veinheart", "Veinheart", "mining", 25, 0, true);
            Prize("bell_crab", "tideglass", "Tideglass", "fishing", 40, 0, true);
            Prize("rift_eye", "riftspindle", "Rift Spindle", "weaving", 75, 0, true);
            Prize("kilnback", "coalbrand", "Coalbrand", "smithing", 34, 0, false);
            Prize("dawn_griffin", "sunpin", "Sunfeather Pin", "woodworking", 90, 0, false);

            void Bundle(string enemy, string id, int chance, int low, int high)
            {
                var material = db.FindItem(id) ?? throw new InvalidOperationException(id);
                enemies[enemy].EditorSetDrop(new CombatDropDefinition(material, chance, low, high));
            }
            Bundle("trail_archer", "chicken_feather", 32, 4, 9);
            Bundle("thorn_boar", "chicken_leather", 24, 2, 4);
            Bundle("moss_beetle", "slime_core", 35, 1, 1); // four skills' first tool upgrades ask for it
            Bundle("iron_hound", "copper_ore", 30, 3, 7);
            Bundle("boglurker", "chamomile", 25, 3, 6);
            Bundle("crystal_golem", "coal", 36, 4, 9);
            Bundle("ash_harpy", "goose_feather", 30, 5, 12);
            Bundle("kilnback", "iron_bar", 24, 2, 5);
            Bundle("thorn_treant", "ash_logs", 36, 4, 9);
            Bundle("frost_owl", "owl_feather", 38, 5, 12);
            Bundle("brass_bull", "cobalt_ore", 32, 2, 4);
            Bundle("void_weaver", "starsilk", 33, 2, 3);
            Bundle("dawn_griffin", "griffin_feather", 30, 6, 14);
            Bundle("stellar_colossus", "worldheart_ore", 32, 1, 3);

            var blade = Gear("kilnblade", "Karn's Kilnblade", "melee", 30, 18);
            var vaults = db.Dungeons.ToList();
            int index = vaults.FindIndex(d => d.Id == "ashen_sanctum");
            var vault = vaults[index];
            if (!vault.ChestDrops.Any(drop => drop.Item == blade))
            {
                var table = vault.ChestDrops.ToList();
                var common = table[0];
                table[0] = new CombatDropDefinition(common.Item, common.ChancePercent - 3, common.MinimumQuantity, common.MaximumQuantity);
                table.Add(new CombatDropDefinition(blade, 3));
                vaults[index] = new DungeonDefinition(vault.Id, vault.DisplayName, vault.RecommendedLevel, vault.Description, vault.Waves, table, vault.Chest);
            }
            db.EditorSetCombatContent(catalog, db.CombatAreas, vaults, db.CombatBackdrop, db.DungeonBackdrop);
            ChestWeaponsGenerator.Apply(db);
        }

        private static void BuildFrontier(SkillDatabase db)
        {
            var items = db.AllItems.ToDictionary(i => i.Id);
            var added = new List<ItemDefinition>();
            // Items have their pictures in Art/Icons, enemies in Resources.
            // Two bosses are somebody else since the story was written anew: the ids stayed, for the saves.
            var pictures = new Dictionary<string, string> { ["antler_saint"] = "kester", ["eclipse_queen"] = "ansel_burning" };
            Texture2D Art(string id) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Pachari/Art/Icons/item_{id}.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Pachari/Resources/Pachari/Frontier/{pictures.GetValueOrDefault(id, id)}.png")
                ?? throw new InvalidOperationException("Missing artwork: " + id);

            ItemDefinition Make(string id, string name, int value, string style = null, int level = 1, int power = 0)
            {
                string path = $"{ItemsRoot}/{id}.asset";
                if (!items.TryGetValue(id, out var item)) item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemDefinition>();
                    AssetDatabase.CreateAsset(item, path);
                }
                if (style == null) item.EditorInit(id, name, value);
                else
                {
                    item.EditorInitEquipment(id, name, value, style, style == "combat" ? EquipmentSlot.Charm : EquipmentSlot.Tool,
                        4 + level / 15, 3 + level / 20, 0);
                    item.EditorSetCombatStats(power, style == "combat" ? 4 : 0);
                    item.EditorSetRequiredSkillLevel(level);
                }
                item.EditorSetIcon(Art(id));
                EditorUtility.SetDirty(item);
                items[id] = item;
                added.Add(item);
                return item;
            }

            var silk = Make("rift_silk", "Rift Silk", 95);
            var moon = items["moonfang_blade"];
            moon.EditorSetIcon(Art(moon.Id));
            EditorUtility.SetDirty(moon);
            var plume = items["phoenix_feather"];
            plume.EditorSetIcon(Art(plume.Id));
            EditorUtility.SetDirty(plume);
            var foes = db.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(db.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)))
                .GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
            CombatEnemyDefinition Beast(string id, string name, int level, CombatDamageType type,
                CombatDamageType weak, string material, string bonus, bool elite = false)
            {
                int armour = level / 6 + (type == Melee ? 2 : 0);
                int ward = level / 6 + (type == Magic ? 3 : 0);
                var foe = new CombatEnemyDefinition(id, name, level, (25 + 6 * level) * (elite ? 2 : 1),
                    2 + level / 3 + (elite ? 2 : 0), armour, ward, type, weak, type,
                    (elite ? 3.7f : 2.6f) + (level % 4) * .18f, (20 + level * 5 + level * level / 6) * (elite ? 2 : 1),
                    Art(id), elite ? null : new[] { new CombatDropDefinition(items[material], 65, 1, 3),
                        new CombatDropDefinition(items[bonus], 16, 1, 2) }, elite);
                foes[id] = foe;
                return foe;
            }
            var areas = new List<CombatAreaDefinition>();
            void Area(string id, params CombatEnemyDefinition[] group)
            {
                var a = db.CombatAreas.First(x => x.Id == id);
                foreach (var enemy in group) enemy.EditorSetIcon(Art(enemy.Id));
                areas.Add(new CombatAreaDefinition(id, a.DisplayName, a.RequiredLevel, a.Description, group.OrderBy(e => e.Level)));
            }
            Area("goblin_forest", foes["goblin_scout"], foes["mind_goblin"],
                Beast("duskcap", "Duskcap", 2, Magic, Ranged, "mint", "minor_tonic"),
                Beast("thorn_boar", "Briar Tusk", 4, Melee, Magic, "boar_leather", "raw_boar_meat"),
                Beast("moss_beetle", "Mossback Beetle", 5, Earth, Melee, "stone", "copper_ore"));
            Area("bandit_trail", foes["bandit_scout"], foes["hobgoblin_brute"],
                Beast("trail_archer", "Pinewatch Archer", 6, Ranged, Melee, "pine_logs", "wood_arrow"),
                Beast("iron_hound", "Ironjaw Hound", 8, Melee, Ranged, "marsh_wolf_pelt", "iron_ore"),
                Beast("scarlet_duelist", "Scarlet Duelist", 10, Melee, Magic, "bandit_token", "iron_bar"));
            Area("misty_marsh", foes["marsh_wolf"], foes["ember_wisp"], foes["boglurker"],
                Beast("bloodwing", "Bloodwing", 14, Ranged, Melee, "flax", "small_health_potion"),
                Beast("mire_toad", "Mire Toad", 19, Earth, Magic, "raw_trout", "minor_tonic"));
            Area("ancient_caves", foes["cave_troll"], foes["crystal_golem"],
                Beast("echo_bat", "Echo Bat", 21, Ranged, Melee, "iron_ore", "crystal_shard"),
                Beast("garnet_sting", "Garnet Stinger", 25, Melee, Magic, "coal", "silver_ore"),
                Beast("blind_maw", "The Blind Maw", 29, Earth, Ranged, "cave_troll_hide", "steel_bar"));
            Area("ember_crater", foes["ash_drake"], foes["ash_elemental"],
                Beast("cinder_ram", "Cinderhorn Ram", 30, Melee, Magic, "coal", "ember_shard"),
                Beast("kilnback", "Kilnback", 34, Fire, Ranged, "obsidian", "silver_ore"),
                Beast("ash_harpy", "Pyre Harpy", 39, Ranged, Melee, "ember_shard", "hawk_feather"));
            Area("sunken_ruins", foes["reef_marauder"], foes["tide_serpent"],
                Beast("bell_crab", "Bell Tower Crab", 40, Melee, Magic, "iron_ore", "stormglass_shard"),
                Beast("veil_jelly", "Veil Jelly", 44, Magic, Ranged, "moonpetal", "moonpetal_elixir"),
                Beast("tide_guard", "Sea Court Guard", 49, Ranged, Melee, "stormglass_shard", "silver_bar"));
            Area("spiritwood", foes["thorn_treant"], foes["moon_stag"],
                Beast("dusk_bloom", "Nightbloom", 50, Magic, Ranged, "moonpetal", "moonpetal_elixir"),
                Beast("briar_ranger", "Ranger of the White Stag", 55, Ranged, Melee, "redwood_logs", "maple_arrows"),
                Beast("frost_owl", "Frostveil Owl", 59, Magic, Ranged, "owl_feather", "owl_leather"));
            Area("obsidian_citadel", foes["obsidian_golem"], foes["blackguard"], foes["dusk_wraith"],
                Beast("basalt_gargoyle", "Basalt Gargoyle", 64, Earth, Melee, "obsidian", "obsidian_bar"),
                Beast("brass_bull", "Brass Minotaur", 74, Melee, Magic, "cobalt_bar", "void_essence"));
            Area("voidreach", foes["void_stalker"], foes["night_drake"],
                Beast("rift_eye", "Rift Watcher", 75, Magic, Ranged, "void_essence", "moonpetal_elixir"),
                Beast("veil_magus", "Veil Magus", 81, Ranged, Melee, "cobalt_ore", "cobalt_bar"),
                Beast("void_weaver", "Abyss Weaver", 88, Melee, Magic, "rift_silk", "starfall_core"));
            Area("starfall_summit", foes["star_tyrant"], foes["ancient_dragon"],
                Beast("dawn_griffin", "Dawn Griffin", 90, Ranged, Melee, "griffin_feather", "griffin_leather"),
                Beast("star_sentinel", "Throne Sentinel", 95, Magic, Ranged, "starmetal_ore", "starfall_core"),
                Beast("stellar_colossus", "Stellar Colossus", 98, Earth, Magic, "aetherite_ore", "worldheart_bar"));

            // Blows that fit the level of the dungeon, where the enemy itself is for a higher one. With the best potion and
            // decent armour of the dungeon's level nobody may fall, not even when every blow lands (FairFightTests).
            var blows = new Dictionary<(string dungeon, string enemy), (int attack, float interval)>
            {
                [("hobgoblin_camp", "hobgoblin_chief")] = (5, 3.7f),
                [("sunken_mine", "cave_troll")] = (6, 3.5f),
                [("sunken_mine", "geode_warden")] = (4, 3.2f),
            };
            // The three highest bosses give less than the formula says, or their dungeons beat every fight outside by half.
            var rewards = new Dictionary<string, int> { ["antler_saint"] = 1490, ["eclipse_queen"] = 1980, ["astral_hydra"] = 2990 };
            CombatEnemyDefinition Fitted(string dungeon, CombatEnemyDefinition foe) =>
                blows.TryGetValue((dungeon, foe.Id), out var own) ? foe.EditorWithBlows(own.attack, own.interval) : foe;
            // The white stag comes right before Kester. He is as strong as the Moonlit Stag that once stood there.
            foes["white_stag"] = foes["moon_stag"].EditorAs("white_stag", "The White Stag", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Resources/Pachari/Frontier/antler_saint.png"));
            CombatEnemyDefinition InWave(string dungeon, string enemy) => foes[dungeon == "spiritwood_hollow" && enemy == "moon_stag" ? "white_stag" : enemy];
            var dungeons = new List<DungeonDefinition>();
            void Vault(string id, string title, string bossId, string bossName, int level, CombatDamageType type,
                CombatDamageType weak, string common, string supply, string uncommon, string rare, ItemDefinition relic)
            {
                var original = db.Dungeons.Single(d => d.Id == id);
                var boss = Beast(bossId, bossName, level, type, weak, null, null, true);
                if (rewards.TryGetValue(bossId, out int reward)) boss = boss.EditorWithReward(reward);
                var waves = original.Waves.Take(original.Waves.Count - 1)
                    .Select(w => new DungeonWaveDefinition(Fitted(id, InWave(id, w.Enemy.Id)), w.Count)).ToList();
                waves.Add(new DungeonWaveDefinition(Fitted(id, boss), 1));
                var chest = Make(id + "_chest", title, 0);
                var drops = new[] { new CombatDropDefinition(items[common], 44, 4, 9),
                    new CombatDropDefinition(items[supply], 30, 3, 6), new CombatDropDefinition(items[uncommon], 16, 2, 4),
                    new CombatDropDefinition(items[rare], 7, 1, 2), new CombatDropDefinition(relic, 3) };
                dungeons.Add(new DungeonDefinition(id, original.DisplayName, original.RecommendedLevel,
                    $"Defeat {bossName} to win the {title}.", waves, drops, chest));
            }
            Vault("hobgoblin_camp", "Warband Chest", "hobgoblin_chief", "Ghelbak, the Hob Chief", 12, Melee, Magic,
                "dungeon_coins", "iron_bar", "hobgoblin_crest", "hobgoblin_sigil", moon);
            Vault("sunken_mine", "Geode Strongbox", "geode_warden", "The Lantern Warden", 25, Earth, Magic,
                "iron_bar", "cave_troll_hide", "crystal_shard", "steel_bar", Make("deepstrike", "Deepstrike", 1200, "melee", 15, 14));
            Vault("ashen_sanctum", "Furnace Chest", "kiln_king", "Karn, King of Cinders", 39, Fire, Ranged,
                "ember_shard", "obsidian", "stormglass_shard", "moonpetal_elixir", Make("pyre_staff", "Karn's Ember Staff", 2200, "magic", 30, 19));
            Vault("tidal_court", "Coral Reliquary", "drowned_crown", "The Drowned Crown", 52, Magic, Ranged,
                "stormglass_shard", "dungeon_coins", "silver_bar", "large_health_potion", Make("coral_bow", "Tidecall Bow", 3800, "ranged", 45, 25));
            Vault("spiritwood_hollow", "Briar Chest", "antler_saint", "Kester", 68, Earth, Melee,
                "redwood_logs", "elk_leather", "moonpetal_elixir", "starfall_core", Make("thorn_lance", "Thornheart Lance", 5800, "melee", 60, 35));
            Vault("void_citadel", "Eclipse Coffer", "eclipse_queen", "The Burning Man", 85, Magic, Ranged,
                "void_essence", "rift_silk", "starmetal_bar", "ancient_dragon_scale", Make("eclipse_fang", "Veyra's Eclipse Blade", 7800, "melee", 75, 38));
            Vault("starfall_raid", "Astral Treasury", "astral_hydra", "The Astral Hydra", 99, Fire, Ranged,
                "starfall_core", "ancient_dragon_scale", "worldheart_bar", "divine_health_potion", Make("solstice", "Solstice", 15000, "melee", 90, 47));

            void Recipe(string owner, ItemDefinition product, int level, string category, int amount, params RecipeIngredient[] costs)
            {
                string id = owner + "." + product.Id;
                string path = $"{ActionsRoot}/{id}.asset";
                var action = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
                if (action == null)
                {
                    action = ScriptableObject.CreateInstance<SkillAction>();
                    AssetDatabase.CreateAsset(action, path);
                }
                var skill = db.Get(owner);
                action.EditorInit(id, product.DisplayName, skill, level, PachariSetup.ActionSeconds, 10 + level + level * level / 55, product, amount);
                action.EditorSetRecipe(costs);
                action.EditorSetCategory(category);
                skill.EditorSetActions(skill.Actions.Where(a => a != null && a.Id != id).Append(action));
                EditorUtility.SetDirty(action);
                EditorUtility.SetDirty(skill);
            }
            RecipeIngredient Cost(string id, int amount) => new(items[id], amount);
            var arrows = Make("sunflare_arrows", "Sunflare Arrows", 48);
            Recipe("woodworking", arrows, 90, "Arrows", 12, Cost("phoenix_feather", 2),
                Cost("silverleaf_sticks", 2), Cost("ember_shard", 3), Cost("worldheart_bar", 1));
            var charm = Make("sunstone_pendant", "Sunstone Pendant", 4400, "combat", 85, 5);
            Recipe("leatherworking", charm, 88, "Charms", 1, Cost("rift_silk", 4), Cost("starfall_core", 2),
                Cost("ancient_dragon_scale", 3), Cost("sunflare_arrows", 12), Cost("manticore_leather", 3));

            string[] meals = {
                "Hearth Chicken", "Rabbit Pot Pie", "Honey Duck", "Crisp Pork Belly", "Homecoming Turkey",
                "Seared Steak", "Goat Curry", "Venison Skewers", "Old Road Goose Stew", "Smoked Boar Ribs",
                "Pepper Sausage", "Herb-Roasted Hawk", "Midnight Broth", "Bear Roast", "Elk Dumplings",
                "Golden Wings", "Lynx Trail Chili", "Wolf Jerky", "Moose Pie", "Griffin Satay",
                "Basilisk Stew", "Wyvern Steak", "Manticore Kebab", "Phoenix Roast", "Thunder Wings"
            };
            string[] buffs = { "woodcutting", "hunting", "fishing", "mining", "herbalism", "woodworking", "leatherworking", "smithing", "alchemy" };
            string[] sides = { "mint", "wheat", "potato", "carrot", "corn" };
            // The five crops past level 50 are each the side of a dish near their level, and corn comes too late for the turkey.
            var otherSides = new Dictionary<string, string> { ["turkey"] = "cabbage", ["lynx"] = "silverbeet", ["griffin"] = "emberroot", ["wyvern"] = "frostmelon", ["phoenix"] = "duskberry", ["thunderbird"] = "dawnfruit" };
            for (int i = 0; i < HuntAnimals.Length; i++)
            {
                var animal = HuntAnimals[i];
                var dish = Make(animal.id + "_supper", meals[i], 10 + animal.level * 2);
                dish.EditorSetSkillBuff(buffs[i % buffs.Length], 3 + i / 4, 1 + i / 8, 300 + i * 15);
                Recipe("cooking", dish, animal.level, i < 10 ? "Hearth Meals" : i < 20 ? "Wild Game" : "Mythic Feasts",
                    1, Cost(animal.meatId, 1), Cost(otherSides.TryGetValue(animal.id, out var other) ? other : sides[i % sides.Length], 1));
            }
            db.EditorSetCombatContent(db.EditorCatalog.Concat(added).Distinct(), areas, dungeons, db.CombatBackdrop, db.DungeonBackdrop);
            ApplyHuntRewards(db);
            CookingFilletsContent.Apply(db); // fillets, no-crop dishes, healing food, crop dish bonus
        }
    }
}
