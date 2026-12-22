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
    /// <summary>Creates the first usable crafting/combat loop, skill kits and soft skill backdrops.</summary>
    public static partial class ProgressionContentGenerator
    {
        private const string ItemsRoot = "Assets/Pachari/Data/Items";
        private static readonly string[] CropIds = { "wheat", "potato", "carrot", "cabbage", "corn", "pumpkin", "silverbeet", "emberroot", "frostmelon", "duskberry", "dawnfruit" };
        private const string ActionsRoot = "Assets/Pachari/Data/Actions";
        private const string GearRoot = "Assets/Pachari/Data/Equipment";
        private const string BackdropRoot = "Assets/Pachari/Art/SkillBackdrops";
        private const string IconRoot = "Assets/Pachari/Art/Icons";
        private const string CombatRoot = "Assets/Pachari/Art/Combat";
        // Enemy portraits are the Frontier pictures, one per enemy id (the old Art/Enemies set is gone).
        private const string EnemyRoot = "Assets/Pachari/Resources/Pachari/Frontier";
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";

        private static readonly (string id, string name)[][] KitNames =
        {
            new[] { ("Boughworker Hood", "Bark Hood"), ("Grovekeeper Coat", "Grovecoat"), ("Fernstep Trousers", "Fern Trousers"), ("Mosswalk Boots", "Moss Boots"), ("Sapforged Hatchet", "Sap Hatchet"), ("Old Growth Signet", "Old Growth Signet") },
            new[] { ("Deepdelver Helm", "Deepdelver Helm"), ("Stoneward Hauberk", "Stoneward Hauberk"), ("Cavern Trousers", "Cavern Trousers"), ("Surefoot Boots", "Surefoot Boots"), ("Geode Pick", "Wren's Geode Pick"), ("Prospector's Eye", "Prospector's Eye") },
            new[] { ("Tidewatch Cap", "Tidewatch Cap"), ("Sailcloth Jacket", "Sailcloth Jacket"), ("Currentweave Waders", "Currentweave Waders"), ("Reedwalker Boots", "Reedwalker Boots"), ("Moonlit Rod", "Bramble's Moonlit Rod"), ("Pearl of the Deep", "Pearl of the Deep") },
            new[] { ("Petalshade Circlet", "Petalshade Circlet"), ("Briarweave Mantle", "Briarweave Mantle"), ("Meadowbound Leggings", "Meadowbound Leggings"), ("Thornsoft Boots", "Thornsoft Boots"), ("Starbloom Sickle", "Starbloom Sickle"), ("Seed of Renewal", "Seed of Renewal") },
            new[] { ("Fieldkeeper Cap", "Fieldkeeper Cap"), ("Harvestweave Tunic", "Harvestweave Tunic"), ("Furrow Trousers", "Furrow Trousers"), ("Dewstep Boots", "Dewstep Boots"), ("Mooniron Spade", "Mooniron Spade"), ("Everyield Charm", "Everyield Charm") },
            new[] { ("Forgeflame Coif", "Forgeflame Coif"), ("Emberguard Apron", "Emberguard Apron"), ("Scaleweave Greaves", "Scaleweave Greaves"), ("Coalwalker Boots", "Coalwalker Boots"), ("Masterwork Hammer", "Marla's Masterwork Hammer"), ("Heart of the Forge", "Heart of the Forge") },
            new[] { ("Carver's Cap", "Carver's Cap"), ("Joiner's Jerkin", "Joiner's Jerkin"), ("Sawdust Trousers", "Sawdust Trousers"), ("Workshop Boots", "Workshop Boots"), ("Whisperwood Chisel", "Bram's Whisperwood Chisel"), ("Woodgrain Charm", "Woodgrain Charm") },
            new[] { ("Hearthkeeper Bandana", "Hearthkeeper Bandana"), ("Ovenwarm Apron", "Ovenwarm Apron"), ("Flour-dusted Trousers", "Flour-dusted Trousers"), ("Hearthstep Clogs", "Hearthstep Clogs"), ("Copperleaf Frying Pan", "Tobin's Copperleaf Pan"), ("Golden Ladle", "Golden Ladle") },
            new[] { ("Apothecary Hood", "Apothecary Hood"), ("Vialkeeper Coat", "Vialkeeper Coat"), ("Tincture-stained Leggings", "Tincture-stained Leggings"), ("Quietstep Shoes", "Quietstep Shoes"), ("Moonphase Mortar", "Ysolde's Moonphase Mortar"), ("Glasswing Pendant", "Glasswing Pendant") },
            new[] { ("Duelist's Visor", "Duelist's Visor"), ("Ironbark Cuirass", "Ironbark Cuirass"), ("Sparring Greaves", "Sparring Greaves"), ("Swiftguard Boots", "Swiftguard Boots"), ("Oathkeeper Blade", "Oathkeeper Blade"), ("Lionheart Brooch", "Lionheart Brooch") },
            new[] { ("Hawkeye Hood", "Hawkeye Hood"), ("Longshot Jerkin", "Longshot Jerkin"), ("Fletchers' Legguards", "Fletchers' Legguards"), ("Windstep Boots", "Windstep Boots"), ("Whisperwind Bow", "Whisperwind Bow"), ("Falconer's Charm", "Falconer's Charm") },
            new[] { ("Stargazer Cowl", "Stargazer Cowl"), ("Astral Mantle", "Astral Mantle"), ("Cometfall Leggings", "Cometfall Leggings"), ("Cloudwalk Shoes", "Cloudwalk Shoes"), ("Prismwood Staff", "Prismwood Staff"), ("Familiar's Orb", "Familiar's Orb") },
            new[] { ("Bastion Helm", "Bastion Helm"), ("Ironwall Plate", "Ironwall Plate"), ("Gatekeeper Greaves", "Gatekeeper Greaves"), ("Rampart Boots", "Rampart Boots"), ("Bulwark Shield", "Bulwark Shield"), ("Lastlight Medallion", "Lastlight Medallion") },
            new[] { ("Stalker's Hood", "Stalker's Hood"), ("Trailhide Jerkin", "Trailhide Jerkin"), ("Brushguard Leggings", "Brushguard Leggings"), ("Silentstep Boots", "Silentstep Boots"), ("Tracker's Knife", "Tracker's Knife"), ("Hunter's Feather Charm", "Hunter's Feather Charm") },
            new[] { ("Tanner's Cap", "Tanner's Cap"), ("Hidestitch Apron", "Hidestitch Apron"), ("Tanner's Breeches", "Tanner's Breeches"), ("Cobbler's Boots", "Cobbler's Boots"), ("Bone Awl", "Bone Awl"), ("Thimble of Patience", "Thimble of Patience") },
            new[] { ("Loomkeeper Cap", "Loomkeeper Cap"), ("Patchwork Smock", "Patchwork Smock"), ("Spinner's Trousers", "Spinner's Trousers"), ("Softstep Slippers", "Softstep Slippers"), ("Silver Shuttle", "Idda's Silver Shuttle"), ("Spindle Charm", "Spindle Charm") },
        };
        private static readonly string[] KitSkillIds = { "woodcutting", "mining", "fishing", "herbalism", "farming", "smithing", "woodworking", "cooking", "alchemy", "melee", "ranged", "magic", "defence", "hunting", "leatherworking", "weaving" };
        private static readonly EquipmentSlot[] Slots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool, EquipmentSlot.Accessory };

        // This used to run Generate() by itself the first time a copy of the project opened. The content
        // is in the repository now and later tools have changed it, so it only runs from the menu.
        [MenuItem("Pachari/Generate Skill Progression Content")]
        public static void Generate()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            if (database == null) { Debug.LogError("Create the default skills first."); return; }
            EnsureFolder(GearRoot);
            EnsureFolder(BackdropRoot);

            var itemIndex = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            ItemDefinition Item(string id, string name, int value = 1) => GetItem(id, name, value, itemIndex);
            ItemDefinition Gear(string id, string name, string skillId, EquipmentSlot slot, int xp, int speed, int yield, int value = 10) =>
                GetGear(id, name, skillId, slot, xp, speed, yield, value, itemIndex);

            var skills = database.Skills.Where(s => s != null).ToDictionary(s => s.Id);
            var generated = skills.Keys.ToDictionary(id => id, _ => new List<SkillAction>());
            var equipment = skills.Keys.ToDictionary(id => id, _ => new List<ItemDefinition>());

            // A hand-tailored six-piece collection belongs to every skill, with modest, stackable bonuses.
            foreach (var skill in skills.Values)
            {
                equipment[skill.Id].AddRange(BuildKit(skill, itemIndex));
            }

            SkillAction Add(SkillDefinition owner, string id, string name, int level, float seconds, int xp, ItemDefinition output,
                RecipeIngredient[] recipe = null, SkillDefinition secondary = null, int secondaryXp = 0, int quantity = 1)
            {
                var action = GetAction(owner, id, name, level, seconds, xp, output, recipe, secondary, secondaryXp, quantity);
                generated[owner.Id].Add(action);
                return action;
            }

            var smith = skills["smithing"];
            var ironOre = Item("iron_ore", "Iron Ore");
            var coal = Item("coal", "Coal");
            var bars = Item("iron_bar", "Iron Bar", 8);
            Add(smith, "smithing.iron_bar", "Smelt Iron Bar", 1, 5, 22, bars,
                new[] { new RecipeIngredient(ironOre, 2), new RecipeIngredient(coal, 1) });

            ItemDefinition CombatGear(string id, string name, string skillId, EquipmentSlot slot, int xpBonus, int speedBonus) =>
                Gear(id, name, skillId, slot, xpBonus, speedBonus, 0, 18);
            var helmet = CombatGear("iron_helmet", "Iron Helmet", "defence", EquipmentSlot.Helmet, 2, 0);
            var chest = CombatGear("iron_chestplate", "Iron Chestplate", "defence", EquipmentSlot.Chest, 0, 1);
            var legs = CombatGear("iron_leggings", "Iron Leggings", "defence", EquipmentSlot.Legs, 1, 0);
            var boots = CombatGear("iron_boots", "Iron Boots", "defence", EquipmentSlot.Boots, 0, 2);
            var sword = CombatGear("iron_sword", "Iron Sword", "melee", EquipmentSlot.Tool, 3, 3);
            var pan = CombatGear("iron_frying_pan", "Iron Frying Pan", "cooking", EquipmentSlot.Tool, 3, 5);
            var pick = CombatGear("iron_pickaxe", "Iron Pickaxe", "mining", EquipmentSlot.Tool, 3, 5);
            var hatchet = CombatGear("iron_hatchet", "Iron Hatchet", "woodcutting", EquipmentSlot.Tool, 3, 5);
            SetCombatStats(helmet, 0, 2); SetCombatStats(chest, 0, 3); SetCombatStats(legs, 0, 2); SetCombatStats(boots, 0, 1);
            SetCombatStats(sword, 4, 0);
            foreach (var gear in new[] { helmet, chest, legs, boots, sword, pan, pick, hatchet }) equipment[gear.EquipmentSkillId].Add(gear);
            Add(smith, "smithing.iron_helmet", "Forge Iron Helmet", 10, 14, 55, helmet, new[] { new RecipeIngredient(bars, 4) });
            Add(smith, "smithing.iron_chestplate", "Forge Iron Chestplate", 20, 23, 92, chest, new[] { new RecipeIngredient(bars, 8) });
            Add(smith, "smithing.iron_leggings", "Forge Iron Leggings", 16, 18, 74, legs, new[] { new RecipeIngredient(bars, 6) });
            Add(smith, "smithing.iron_boots", "Forge Iron Boots", 12, 14, 57, boots, new[] { new RecipeIngredient(bars, 4) });
            Add(smith, "smithing.iron_sword", "Forge Iron Sword", 10, 16, 68, sword, new[] { new RecipeIngredient(bars, 5) });
            Add(smith, "smithing.iron_frying_pan", "Forge Iron Frying Pan", 8, 12, 48, pan, new[] { new RecipeIngredient(bars, 3) });
            Add(smith, "smithing.iron_pickaxe", "Forge Iron Pickaxe", 8, 12, 48, pick, new[] { new RecipeIngredient(bars, 3) });
            Add(smith, "smithing.iron_hatchet", "Forge Iron Hatchet", 8, 12, 48, hatchet, new[] { new RecipeIngredient(bars, 3) });


            var farming = skills["farming"];
            var wheatSeed = Item("wheat_seed", "Wheat Seeds"); var wheat = Item("wheat", "Wheat", 2);
            var potatoSeed = Item("potato_seed", "Potato Seeds"); var potato = Item("potato", "Potato", 3);
            var carrotSeed = Item("carrot_seed", "Carrot Seeds"); var carrot = Item("carrot", "Carrot", 4);
            var cabbageSeed = Item("cabbage_seed", "Cabbage Seeds"); var cabbage = Item("cabbage", "Cabbage", 5);
            var cornSeed = Item("corn_seed", "Corn Seeds"); var corn = Item("corn", "Corn", 7);
            var pumpkinSeed = Item("pumpkin_seed", "Pumpkin Seeds"); var pumpkin = Item("pumpkin", "Pumpkin", 10);
            // Five crops past level 50. Their icons are painted pictures (see PaintedIcons).
            var silverbeetSeed = Item("silverbeet_seed", "Silverbeet Seeds"); var silverbeet = Item("silverbeet", "Silverbeet", 14);
            var emberrootSeed = Item("emberroot_seed", "Emberroot Seeds"); var emberroot = Item("emberroot", "Emberroot", 18);
            var frostmelonSeed = Item("frostmelon_seed", "Frostmelon Seeds"); var frostmelon = Item("frostmelon", "Frostmelon", 24);
            var duskberrySeed = Item("duskberry_seed", "Duskberry Seeds"); var duskberry = Item("duskberry", "Duskberry", 30);
            var dawnfruitSeed = Item("dawnfruit_seed", "Dawnfruit Seeds"); var dawnfruit = Item("dawnfruit", "Dawnfruit", 38);
            // Crop XP comes from an XP per hour per plot that grows with the level, so a player who keeps every open
            // plot planted reaches Farming 5 in about 8 hours, 10 in a day, 50 in two weeks and 99 in about 90 days
            // (FarmingTests checks this). Growth is short early and long late.
            farming.EditorSetCrops(new[]
            {
                new FarmingCropDefinition("wheat", "Wheat", 1, 0.5f, 50, 5, 1, wheatSeed, wheat),
                new FarmingCropDefinition("potato", "Potato", 1, 1f, 150, 5, 1, potatoSeed, potato),
                new FarmingCropDefinition("carrot", "Carrot", 10, 1.5f, 420, 5, 1, carrotSeed, carrot),
                new FarmingCropDefinition("cabbage", "Cabbage", 20, 2f, 1130, 5, 1, cabbageSeed, cabbage),
                new FarmingCropDefinition("corn", "Corn", 35, 3f, 4860, 6, 1, cornSeed, corn),
                new FarmingCropDefinition("pumpkin", "Pumpkin", 50, 4f, 18500, 8, 1, pumpkinSeed, pumpkin),
                new FarmingCropDefinition("silverbeet", "Silverbeet", 60, 6f, 92000, 8, 1, silverbeetSeed, silverbeet),
                new FarmingCropDefinition("emberroot", "Emberroot", 70, 8f, 408000, 8, 1, emberrootSeed, emberroot),
                new FarmingCropDefinition("frostmelon", "Frostmelon", 80, 10f, 1700000, 10, 1, frostmelonSeed, frostmelon),
                new FarmingCropDefinition("duskberry", "Duskberry", 90, 12f, 6750000, 10, 1, duskberrySeed, duskberry),
                new FarmingCropDefinition("dawnfruit", "Dawnfruit", 95, 16f, 16400000, 12, 1, dawnfruitSeed, dawnfruit),
            });

            var cooking = skills["cooking"];
            string[] fishIds = { "raw_minnow", "raw_trout", "raw_bass", "raw_salmon", "raw_pike", "raw_tuna", "raw_swordfish" };
            string[] fishNames = { "Minnow", "Trout", "Bass", "Salmon", "Pike", "Tuna", "Swordfish" };
            // A cooked fish sells for a little more than the raw one.
            int[] cookedValues = { 3, 4, 8, 15, 24, 42, 72 };
            var fishItems = fishIds.Select((id, i) => Item(id, $"Raw {fishNames[i]}")).ToArray();
            for (int i = 0; i < fishItems.Length; i++)
            {
                var cooked = Item($"cooked_{Slug(fishNames[i])}", $"Cooked {fishNames[i]}", cookedValues[i]);
                Add(cooking, $"cooking.cook_{Slug(fishNames[i])}", $"Cook {fishNames[i]}", new[] { 1, 10, 20, 35, 50, 65, 80 }[i],
                    4 + i * 0.7f, 16 + i * 8, cooked, new[] { new RecipeIngredient(fishItems[i], 1) });
            }

            var woodworking = skills["woodworking"];
            var pine = Item("pine_logs", "Pine Logs"); var oak = Item("oak_logs", "Oak Logs"); var ash = Item("ash_logs", "Ash Logs");
            var roughBow = CombatGear("rough_bow", "Roughwood Bow", "ranged", EquipmentSlot.Tool, 2, 2);
            var oakBow = CombatGear("oak_bow", "Oak Longbow", "ranged", EquipmentSlot.Tool, 3, 3);
            var ashStaff = CombatGear("ash_staff", "Ashen Staff", "magic", EquipmentSlot.Tool, 3, 3);
            SetCombatStats(roughBow, 2, 0); SetCombatStats(oakBow, 5, 0); SetCombatStats(ashStaff, 5, 0);
            equipment["ranged"].Add(roughBow); equipment["ranged"].Add(oakBow); equipment["magic"].Add(ashStaff);
            Add(woodworking, "woodworking.rough_bow", "Shape Roughwood Bow", 1, 9, 28, roughBow, new[] { new RecipeIngredient(pine, 5) });
            Add(woodworking, "woodworking.oak_bow", "Carve Oak Longbow", 20, 15, 68, oakBow, new[] { new RecipeIngredient(oak, 7) });
            Add(woodworking, "woodworking.ashen_staff", "Carve Ashen Staff", 35, 18, 92, ashStaff, new[] { new RecipeIngredient(ash, 8) });

            var alchemy = skills["alchemy"];
            var mint = Item("mint", "Mint"); var chamomile = Item("chamomile", "Chamomile"); var thyme = Item("thyme", "Thyme"); var moonpetal = Item("moonpetal", "Moonpetal");
            Add(alchemy, "alchemy.minor_tonic", "Brew Minor Tonic", 1, 7, 24, Item("minor_tonic", "Minor Tonic", 6), new[] { new RecipeIngredient(mint, 2) })
                .EditorSetCategory(PotionsCategory);
            Add(alchemy, "alchemy.moonbrew", "Brew Chamomile Elixir", 25, 13, 70, Item("moonpetal_elixir", "Chamomile Elixir", 18), new[] { new RecipeIngredient(chamomile, 2), new RecipeIngredient(thyme, 1) })
                .EditorSetCategory(PotionsCategory);
            generated["alchemy"].AddRange(BuildHealthPotions(alchemy, itemIndex));

            // A dungeon-only weapon and trophies feed back into the existing equipment and bank systems.
            var moonfang = Gear("moonfang_blade", "Moonfang Blade", "melee", EquipmentSlot.Tool, 6, 5, 0, 250);
            SetCombatStats(moonfang, 9, 0);
            equipment["melee"].Add(moonfang);
            var goblinToken = Item("goblin_token", "Goblin Token", 4);
            var wolfPelt = Item("marsh_wolf_pelt", "Marsh Wolf Pelt", 9);
            var emberShard = Item("ember_shard", "Ember Shard", 16);
            var trollHide = Item("cave_troll_hide", "Cave Troll Hide", 22);
            var hobCrest = Item("hobgoblin_crest", "Hobgoblin Crest", 28);
            var dungeonSigil = Item("hobgoblin_sigil", "Hobgoblin Sigil", 36);
            var dungeonCoin = Item("dungeon_coins", "Dungeon Coins", 8);
            var stormglass = Item("stormglass_shard", "Stormglass Shard", 38);
            var voidEssence = Item("void_essence", "Void Essence", 55);
            var starCore = Item("starfall_core", "Starfall Core", 92);
            var dragonScale = Item("ancient_dragon_scale", "Ancient Dragon Scale", 110);

            var loot = Item("slime_core", "Forest Slime Core", 5);
            foreach (string skillId in new[] { "melee", "ranged", "magic" })
            {
                var combat = skills[skillId];
                Add(combat, $"{skillId}.forest_slime", "Fight Forest Slime", 1, 5, 24, loot,
                    null, skills["defence"], 8);
                Add(combat, $"{skillId}.bandit_scout", "Challenge Bandit Scout", 15, 8, 55, Item("bandit_token", "Bandit Token", 12),
                    null, skills["defence"], 18);
                Add(combat, $"{skillId}.crystal_golem", "Face Crystal Golem", 35, 13, 125, Item("crystal_shard", "Crystal Shard", 24),
                    null, skills["defence"], 42);
            }
            var defence = skills["defence"];
            Add(defence, "defence.training_dummy", "Block Training Dummy", 1, 4, 18, null);
            Add(defence, "defence.slime_guard", "Guard the Forest Trail", 10, 7, 42, loot);
            Add(defence, "defence.golem_guard", "Hold the Crystal Gate", 30, 12, 100, Item("crystal_shard", "Crystal Shard", 24));

            foreach (var skill in skills.Values)
            {
                bool isCombatStyle = skill.Id == "melee" || skill.Id == "ranged" || skill.Id == "magic" || skill.Id == "defence";
                var retainedActions = skill.Actions.Where(a => a != null && (!isCombatStyle || !a.Id.StartsWith(skill.Id + ".")));
                var merged = retainedActions.Concat(generated[skill.Id])
                    .GroupBy(a => a.Id).Select(g => g.First()).OrderBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList();
                skill.EditorSetActions(merged);
                skill.EditorSetEquipment(equipment[skill.Id]);
                EditorUtility.SetDirty(skill);
            }
            GenerateCraftingContent(skills, itemIndex);

            var enemies = BuildCombatContent(itemIndex, goblinToken, wolfPelt, emberShard, trollHide, hobCrest, dungeonSigil,
                dungeonCoin, moonfang, stormglass, voidEssence, starCore, dragonScale);
            foreach (var item in itemIndex.Values) EnsureItemIcon(item);
            var combatBackdrop = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CombatRoot}/combat_backdrop.png");
            var dungeonBackdrop = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CombatRoot}/dungeon_backdrop.png");
            ConfigureBackdropImporter($"{CombatRoot}/combat_backdrop.png");
            ConfigureBackdropImporter($"{CombatRoot}/dungeon_backdrop.png");
            database.EditorSetCombatContent(itemIndex.Values, enemies.areas, enemies.dungeons, combatBackdrop, dungeonBackdrop);
            BuildFrontier(database);
            RaidContentGenerator.Apply(database);
            WorkGearGenerator.Apply(database);
            ApplyCauldrons(database); // after the health potions: it gives them their water and bottles
            ItemTexts.Apply(database); // the story's texts, which no generator writes itself
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            database.ClearIndex();
            Debug.Log("Pachari progression content is ready: recipes, combat areas, dungeon rewards, item icons, skill kits and backdrops.");
        }

        /// <summary>A skill's starter kit (six pieces, fewer for fighters), and its page's backdrop.</summary>
        private static List<ItemDefinition> BuildKit(SkillDefinition skill, Dictionary<string, ItemDefinition> itemIndex)
        {
            var kit = new List<ItemDefinition>();
            var set = KitNames[Array.IndexOf(KitSkillIds, skill.Id)];
            for (int index = 0; index < Slots.Length; index++)
            {
                int xp = index == 4 ? 4 : index == 5 ? 3 : 2;
                int speed = index == 4 ? 3 : index == 3 ? 2 : 1;
                int yield = index == 5 ? 3 : 0;
                string id = $"{skill.Id}_{Slug(Slots[index].ToString())}_kit";
                if (IsRetired(id)) continue;
                string path = $"{GearRoot}/{skill.Id}/{set[index].id}.asset";
                EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                kit.Add(CreateGearAsset(path, id, set[index].name, skill.Id, Slots[index], xp, speed, yield, itemIndex));
            }
            var backdropPath = $"{BackdropRoot}/{skill.Id}.png";
            EnsureBackdrop(backdropPath, skill.Id);
            skill.EditorSetBackdrop(AssetDatabase.LoadAssetAtPath<Texture2D>(backdropPath));
            return kit;
        }

        // Alchemy's action list has a tab per category: the skill-boosting brews, then health potions.
        public const string PotionsCategory = "Potions";
        public const string HealthPotionsCategory = "Health Potions";

        // Health potions, smallest first: unlock level, XP per brew (about 1.6x a herb picked at the
        // same level, since every brew uses herbs), health restored, gold value and the herbs used.
        // Item icons are Art/Icons/item_<id>.png, drawn by build_icons.py (health_potion()).
        public static readonly (string name, int level, int xp, int heal, int value, (string herb, int count)[] herbs)[] HealthPotions =
        {
            ("Tiny",     1,    8,  10,   3, new[] { ("mint", 1) }),
            ("Minor",    8,   10,  20,   6, new[] { ("mint", 1), ("nettle", 1) }),
            ("Small",   15,   13,  35,  10, new[] { ("sage", 1), ("chamomile", 1) }),
            ("Medium",  25,   16,  55,  15, new[] { ("chamomile", 1), ("thyme", 1) }),
            ("Large",   35,   30,  80,  25, new[] { ("rosemary", 1), ("lavender", 1) }),
            ("Greater", 45,   60, 110,  40, new[] { ("lavender", 1), ("wolfsbane", 1) }),
            ("Superior",55,  130, 150,  52, new[] { ("wolfsbane", 1), ("moonpetal", 1) }),
            ("Grand",   66,  600, 200,  90, new[] { ("nightshade", 1), ("bloodroot", 1) }),
            ("Royal",   77, 1500, 260, 120, new[] { ("bloodroot", 1), ("ghostcap", 1) }),
            ("Divine",  88, 4000, 340, 200, new[] { ("starbloom", 1), ("embervine", 1) }),
        };

        public static string HealthPotionId(string tier) => $"{Slug(tier)}_health_potion";

        /// <summary>Creates or updates the health potion items and their Alchemy brewing actions.</summary>
        private static List<SkillAction> BuildHealthPotions(SkillDefinition alchemy, Dictionary<string, ItemDefinition> itemIndex)
        {
            var actions = new List<SkillAction>();
            foreach (var (tier, level, xp, heal, value, herbs) in HealthPotions)
            {
                var potion = GetItem(HealthPotionId(tier), $"{tier} Health Potion", value, itemIndex);
                potion.EditorSetValue(value);
                potion.EditorSetHealingAmount(heal);
                EditorUtility.SetDirty(potion);
                var recipe = herbs.Select(h => itemIndex.TryGetValue(h.herb, out var herb)
                    ? new RecipeIngredient(herb, h.count)
                    : throw new InvalidOperationException($"Health potions need the herb '{h.herb}': generate the gathering tiers first.")).ToArray();
                var action = GetAction(alchemy, $"alchemy.{HealthPotionId(tier)}", $"Brew {tier} Health Potion", level,
                    PachariSetup.ActionSeconds, xp, potion, recipe);
                action.EditorSetBalance(level, PachariSetup.ActionSeconds, xp);
                action.EditorSetCategory(HealthPotionsCategory);
                actions.Add(action);
            }
            return actions;
        }

        /// <summary>Adds only the health potions to Alchemy, leaving the rest of the content alone.</summary>
        [MenuItem("Pachari/Add Health Potions")]
        public static void GenerateHealthPotions()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            var alchemy = database != null ? database.Skills.FirstOrDefault(s => s != null && s.Id == "alchemy") : null;
            if (alchemy == null) { Debug.LogError("Create the default skills first."); return; }
            var itemIndex = AssetDatabase.FindAssets("t:ItemDefinition", new[] { ItemsRoot, GearRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var potions = BuildHealthPotions(alchemy, itemIndex);
            foreach (var action in alchemy.Actions.Where(a => a != null && string.IsNullOrEmpty(a.Category)))
            {
                action.EditorSetCategory(PotionsCategory);
                EditorUtility.SetDirty(action);
            }
            var merged = alchemy.Actions.Where(a => a != null).Concat(potions)
                .GroupBy(a => a.Id).Select(g => g.First()).OrderBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList();
            alchemy.EditorSetActions(merged);
            EditorUtility.SetDirty(alchemy);
            foreach (var potion in potions) EnsureItemIcon(potion.Item);
            AssetDatabase.SaveAssets();
            database.ClearIndex();
            Debug.Log($"Alchemy now brews {potions.Count} health potions.");
        }

        private static SkillAction GetAction(SkillDefinition owner, string id, string name, int level, float seconds, int xp,
            ItemDefinition output, RecipeIngredient[] recipe = null, SkillDefinition secondary = null, int secondaryXp = 0, int quantity = 1)
        {
            // Every action takes PachariSetup.ActionSeconds; the times and XP passed in are the
            // pacing reference, scaled so XP per second stays the same.
            xp = PachariSetup.XpForActionSeconds(xp, seconds);
            secondaryXp = PachariSetup.XpForActionSeconds(secondaryXp, seconds);
            seconds = PachariSetup.ActionSeconds;
            string folder = $"{ActionsRoot}/{owner.DisplayName}";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var action = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
            if (action == null)
            {
                action = ScriptableObject.CreateInstance<SkillAction>();
                action.EditorInit(id, Pachari.Game.ShownNames.Of(name), owner, level, seconds, xp, output, quantity);
                AssetDatabase.CreateAsset(action, path);
            }
            action.EditorSetRecipe(recipe ?? Array.Empty<RecipeIngredient>(), secondary, secondaryXp);
            EditorUtility.SetDirty(action);
            return action;
        }

        private static (List<CombatAreaDefinition> areas, List<DungeonDefinition> dungeons) BuildCombatContent(
            Dictionary<string, ItemDefinition> itemIndex, ItemDefinition goblinToken, ItemDefinition wolfPelt,
            ItemDefinition emberShard, ItemDefinition trollHide, ItemDefinition hobCrest, ItemDefinition dungeonSigil,
            ItemDefinition dungeonCoin, ItemDefinition moonfang, ItemDefinition stormglass, ItemDefinition voidEssence,
            ItemDefinition starCore, ItemDefinition dragonScale)
        {
            Texture2D Art(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{EnemyRoot}/{name}.png");
            CombatEnemyDefinition Foe(string id, string name, int level, int health, int attack, int armour, int ward,
                CombatDamageType attackType, CombatDamageType weakness, CombatDamageType resistance, float interval,
                int xp, string art, CombatDropDefinition[] drops = null, bool boss = false) =>
                new(id, name, level, health, attack, armour, ward, attackType, weakness, resistance, interval, xp, Art(id), drops, boss);

            var scout = Foe("goblin_scout", "Goblin Scout", 1, 30, 3, 1, 0, CombatDamageType.Melee, CombatDamageType.Magic,
                CombatDamageType.Melee, 2.8f, 24, "goblin_scout", new[] { new CombatDropDefinition(goblinToken, 42, 1, 2), new CombatDropDefinition(ItemFrom(itemIndex, "iron_ore"), 12, 1, 2) });
            var mindGoblin = Foe("mind_goblin", "Mind Goblin", 3, 42, 4, 0, 2, CombatDamageType.Magic, CombatDamageType.Ranged,
                CombatDamageType.Magic, 3f, 34, "mind_goblin", new[] { new CombatDropDefinition(goblinToken, 60, 1, 3), new CombatDropDefinition(emberShard, 8) });
            var bandit = Foe("bandit_scout", "Bandit Scout", 5, 46, 5, 1, 0, CombatDamageType.Ranged, CombatDamageType.Melee,
                CombatDamageType.Ranged, 2.5f, 42, "goblin_chief", new[] { new CombatDropDefinition(ItemFrom(itemIndex, "bandit_token"), 58), new CombatDropDefinition(ItemFrom(itemIndex, "iron_ore"), 18, 1, 2) });
            var wolf = Foe("marsh_wolf", "Marsh Wolf", 8, 68, 6, 2, 0, CombatDamageType.Melee, CombatDamageType.Ranged,
                CombatDamageType.Magic, 2.35f, 58, "marsh_wolf", new[] { new CombatDropDefinition(wolfPelt, 58), new CombatDropDefinition(ItemFrom(itemIndex, "raw_trout"), 16, 1, 2) });
            var wisp = Foe("ember_wisp", "Ember Wisp", 12, 82, 7, 0, 5, CombatDamageType.Magic, CombatDamageType.Melee,
                CombatDamageType.Magic, 2.7f, 76, "ember_wisp", new[] { new CombatDropDefinition(emberShard, 68), new CombatDropDefinition(ItemFrom(itemIndex, "minor_tonic"), 14) });
            var brute = Foe("hobgoblin_brute", "Hobgoblin Brute", 9, 70, 5, 3, 0, CombatDamageType.Melee, CombatDamageType.Ranged,
                CombatDamageType.Melee, 3.1f, 50, "hobgoblin_brute", new[] { new CombatDropDefinition(hobCrest, 30), new CombatDropDefinition(dungeonCoin, 55, 2, 4) });
            var chief = Foe("hobgoblin_chief", "Ghelbak, the Hob Chief", 12, 105, 6, 4, 1, CombatDamageType.Melee, CombatDamageType.Magic,
                CombatDamageType.Ranged, 3.1f, 115, "goblin_chief", new[] { new CombatDropDefinition(hobCrest, 100, 1, 2), new CombatDropDefinition(dungeonCoin, 100, 25, 50) }, true);
            var boglurker = Foe("boglurker", "Bog Lurker", 18, 104, 9, 3, 2, CombatDamageType.Melee, CombatDamageType.Fire,
                CombatDamageType.Earth, 3.2f, 112, "marsh_wolf", new[] { new CombatDropDefinition(wolfPelt, 45), new CombatDropDefinition(ItemFrom(itemIndex, "moonpetal"), 22) });
            var troll = Foe("cave_troll", "Cave Troll", 22, 165, 12, 8, 1, CombatDamageType.Melee, CombatDamageType.Magic,
                CombatDamageType.Ranged, 3.5f, 168, "cave_troll", new[] { new CombatDropDefinition(trollHide, 60), new CombatDropDefinition(ItemFrom(itemIndex, "iron_bar"), 38, 1, 3) });
            var crystalGolem = Foe("crystal_golem", "Crystal Golem", 27, 190, 13, 10, 4, CombatDamageType.Earth, CombatDamageType.Ranged,
                CombatDamageType.Magic, 3.7f, 218, "cave_troll", new[] { new CombatDropDefinition(ItemFrom(itemIndex, "crystal_shard"), 72, 1, 2), new CombatDropDefinition(ItemFrom(itemIndex, "iron_bar"), 35, 1, 4) });
            var ashDrake = Foe("ash_drake", "Ash Drake", 32, 222, 15, 8, 7, CombatDamageType.Fire, CombatDamageType.Ranged,
                CombatDamageType.Fire, 3.4f, 286, "ember_wisp", new[] { new CombatDropDefinition(emberShard, 74, 1, 3), new CombatDropDefinition(dragonScale, 18) });
            var ashElemental = Foe("ash_elemental", "Ash Elemental", 36, 245, 16, 4, 12, CombatDamageType.Magic, CombatDamageType.Melee,
                CombatDamageType.Magic, 3.2f, 330, "ember_wisp", new[] { new CombatDropDefinition(emberShard, 85, 1, 3), new CombatDropDefinition(ItemFrom(itemIndex, "minor_tonic"), 24) });
            var reefMarauder = Foe("reef_marauder", "Reef Marauder", 42, 280, 17, 10, 6, CombatDamageType.Melee, CombatDamageType.Magic,
                CombatDamageType.Ranged, 3.5f, 408, "hobgoblin_brute", new[] { new CombatDropDefinition(stormglass, 44), new CombatDropDefinition(wolfPelt, 40) });
            var tideSerpent = Foe("tide_serpent", "Tide Serpent", 47, 306, 18, 7, 10, CombatDamageType.Ranged, CombatDamageType.Melee,
                CombatDamageType.Ranged, 3.1f, 476, "marsh_wolf", new[] { new CombatDropDefinition(stormglass, 68, 1, 2), new CombatDropDefinition(ItemFrom(itemIndex, "moonpetal_elixir"), 16) });
            var thornTreant = Foe("thorn_treant", "Thorn Treant", 52, 338, 19, 13, 7, CombatDamageType.Earth, CombatDamageType.Fire,
                CombatDamageType.Earth, 3.8f, 560, "cave_troll", new[] { new CombatDropDefinition(ItemFrom(itemIndex, "redwood_logs"), 58, 1, 3), new CombatDropDefinition(starCore, 8) });
            var moonStag = Foe("moon_stag", "Moonlit Stag", 58, 372, 20, 8, 12, CombatDamageType.Magic, CombatDamageType.Melee,
                CombatDamageType.Magic, 3.3f, 680, "marsh_wolf", new[] { new CombatDropDefinition(stormglass, 52), new CombatDropDefinition(ItemFrom(itemIndex, "moonpetal"), 48, 1, 3) });
            var obsidianGolem = Foe("obsidian_golem", "Obsidian Golem", 62, 410, 21, 18, 9, CombatDamageType.Earth, CombatDamageType.Magic,
                CombatDamageType.Earth, 4.0f, 782, "cave_troll", new[] { new CombatDropDefinition(voidEssence, 34), new CombatDropDefinition(ItemFrom(itemIndex, "obsidian"), 58, 1, 3) });
            var blackguard = Foe("blackguard", "Veyra's Blackguard", 68, 445, 23, 16, 10, CombatDamageType.Melee, CombatDamageType.Ranged,
                CombatDamageType.Melee, 3.6f, 930, "hobgoblin_brute", new[] { new CombatDropDefinition(dragonScale, 22), new CombatDropDefinition(dungeonCoin, 82, 4, 8) });
            var duskWraith = Foe("dusk_wraith", "Dusk Wraith", 72, 470, 24, 8, 18, CombatDamageType.Magic, CombatDamageType.Earth,
                CombatDamageType.Magic, 3.4f, 1050, "ember_wisp", new[] { new CombatDropDefinition(voidEssence, 58, 1, 2), new CombatDropDefinition(ItemFrom(itemIndex, "moonpetal_elixir"), 28) });
            var voidStalker = Foe("void_stalker", "Void Stalker", 78, 520, 26, 16, 16, CombatDamageType.Ranged, CombatDamageType.Melee,
                CombatDamageType.Ranged, 3.2f, 1240, "mind_goblin", new[] { new CombatDropDefinition(voidEssence, 72, 1, 2), new CombatDropDefinition(starCore, 10) });
            var nightDrake = Foe("night_drake", "Night Drake", 84, 565, 28, 16, 20, CombatDamageType.Fire, CombatDamageType.Melee,
                CombatDamageType.Fire, 3.7f, 1470, "ember_wisp", new[] { new CombatDropDefinition(dragonScale, 45, 1, 2), new CombatDropDefinition(voidEssence, 36) });
            var starTyrant = Foe("star_tyrant", "Starfall Tyrant", 92, 625, 30, 22, 22, CombatDamageType.Magic, CombatDamageType.Ranged,
                CombatDamageType.Magic, 3.6f, 1830, "goblin_chief", new[] { new CombatDropDefinition(starCore, 60), new CombatDropDefinition(voidEssence, 70, 1, 3) }, true);
            var ancientDragon = Foe("ancient_dragon", "The Ancient Dragon", 99, 700, 33, 24, 25, CombatDamageType.Fire, CombatDamageType.Ranged,
                CombatDamageType.Fire, 4.0f, 2200, "cave_troll", new[] { new CombatDropDefinition(dragonScale, 100, 1, 3), new CombatDropDefinition(starCore, 100, 1, 2) }, true);

            var areas = new List<CombatAreaDefinition>
            {
                new("goblin_forest", "Goblin Forest", 1, "Lantern-lit clearings and goblin trails. Scout the camp edge for tokens and ore.", new[] { scout, mindGoblin }),
                new("bandit_trail", "Bandit Trail", 5, "A muddy road through the old woods, now claimed by bandits and hobgoblin raiders.", new[] { bandit, brute, wolf }),
                new("misty_marsh", "Misty Marsh", 10, "A drowned woodland where wolves, bog lurkers and ember wisps move through the fog.", new[] { wolf, wisp, boglurker }),
                new("ancient_caves", "Ancient Caves", 20, "Deep stone passages guarded by cave trolls and crystal golems.", new[] { troll, crystalGolem }),
                new("ember_crater", "Ember Crater", 30, "A volcanic basin where ash drakes and fire spirits circle the molten rock.", new[] { ashDrake, ashElemental }),
                new("sunken_ruins", "Sunken Ruins", 40, "Flooded temples house reef marauders and fast-moving tide serpents.", new[] { reefMarauder, tideSerpent }),
                new("spiritwood", "Spiritwood", 50, "Ancient roots and moonlit clearings are home to thorn treants and spectral stags.", new[] { thornTreant, moonStag }),
                new("obsidian_citadel", "Obsidian Citadel", 60, "Black stone halls shelter heavily armored golems, guards and dusk wraiths.", new[] { obsidianGolem, blackguard, duskWraith }),
                new("voidreach", "Voidreach", 75, "The sky darkens beyond the rift. Void stalkers hunt beside night drakes.", new[] { voidStalker, nightDrake }),
                new("starfall_summit", "Starfall Summit", 90, "The last mountain. Lords kneel in the snow here and have forgotten how one gets up, and the level 99 Ancient Dragon came for the view.", new[] { starTyrant, ancientDragon })
            };
            var dungeons = new List<DungeonDefinition>
            {
            new DungeonDefinition("hobgoblin_camp", "Ghelbak's Camp", 8,
                "Push through the scouts and mind-mage, defeat the brute and Ghelbak, then open the camp's sealed reward chest.",
                new[] { new DungeonWaveDefinition(scout, 2), new DungeonWaveDefinition(mindGoblin, 1),
                        new DungeonWaveDefinition(brute, 1), new DungeonWaveDefinition(chief, 1) },
                new[] { new CombatDropDefinition(hobCrest, 100, 1, 2), new CombatDropDefinition(dungeonSigil, 60),
                        new CombatDropDefinition(dungeonCoin, 100, 25, 60), new CombatDropDefinition(ItemFrom(itemIndex, "iron_bar"), 35, 2, 5),
                        new CombatDropDefinition(moonfang, 3) }),
            new DungeonDefinition("sunken_mine", "Sunken Mine", 15, "Fight through the submerged mine and open the foreman's iron cache.",
                new[] { new DungeonWaveDefinition(bandit, 2), new DungeonWaveDefinition(troll, 1), new DungeonWaveDefinition(crystalGolem, 1) },
                new[] { new CombatDropDefinition(ItemFrom(itemIndex, "iron_bar"), 80, 3, 8), new CombatDropDefinition(trollHide, 45), new CombatDropDefinition(dungeonCoin, 100, 40, 100) }),
            new DungeonDefinition("ashen_sanctum", "Ashen Sanctum", 30, "Push past the fire spirits and claim the crater's ember vault.",
                new[] { new DungeonWaveDefinition(ashElemental, 2), new DungeonWaveDefinition(ashDrake, 1), new DungeonWaveDefinition(crystalGolem, 1) },
                new[] { new CombatDropDefinition(emberShard, 100, 3, 9), new CombatDropDefinition(stormglass, 45, 1, 3), new CombatDropDefinition(ItemFrom(itemIndex, "moonpetal_elixir"), 35, 1, 2) }),
            new DungeonDefinition("tidal_court", "Tidal Court", 45, "Defeat the guardians of the drowned court and reveal its stormglass cache.",
                new[] { new DungeonWaveDefinition(reefMarauder, 2), new DungeonWaveDefinition(tideSerpent, 1), new DungeonWaveDefinition(tideSerpent, 1) },
                new[] { new CombatDropDefinition(stormglass, 100, 3, 8), new CombatDropDefinition(dungeonCoin, 100, 90, 180), new CombatDropDefinition(moonfang, 4) }),
            new DungeonDefinition("spiritwood_hollow", "Spiritwood Hollow", 60, "A sacred grove guarded by treants and the moonlit stag.",
                new[] { new DungeonWaveDefinition(thornTreant, 2), new DungeonWaveDefinition(moonStag, 1), new DungeonWaveDefinition(thornTreant, 1) },
                new[] { new CombatDropDefinition(starCore, 45), new CombatDropDefinition(ItemFrom(itemIndex, "redwood_logs"), 100, 4, 12), new CombatDropDefinition(moonfang, 5) }),
            new DungeonDefinition("void_citadel", "Citadel of the Black Sun", 75, "Survive the citadel's blackguard and wraith ranks to claim void-forged relics.",
                new[] { new DungeonWaveDefinition(blackguard, 2), new DungeonWaveDefinition(duskWraith, 1), new DungeonWaveDefinition(voidStalker, 1), new DungeonWaveDefinition(nightDrake, 1) },
                new[] { new CombatDropDefinition(voidEssence, 100, 3, 10), new CombatDropDefinition(dragonScale, 45, 1, 3), new CombatDropDefinition(moonfang, 6) }),
            new DungeonDefinition("starfall_raid", "Starfall Nest", 90, "The last ascent ends at the Ancient Dragon. Rare Worldheart rewards await the victors.",
                new[] { new DungeonWaveDefinition(nightDrake, 2), new DungeonWaveDefinition(starTyrant, 1), new DungeonWaveDefinition(ancientDragon, 1) },
                new[] { new CombatDropDefinition(starCore, 100, 2, 5), new CombatDropDefinition(dragonScale, 100, 2, 6), new CombatDropDefinition(moonfang, 12) })
            };
            return (areas, dungeons);
        }

        private static ItemDefinition ItemFrom(Dictionary<string, ItemDefinition> items, string id) =>
            items.TryGetValue(id, out var item) ? item : null;

        private static void EnsureItemIcon(ItemDefinition item)
        {
            if (item == null || item.Icon != null) return;
            if (PaintedIcons.Assign(item)) return;
            EnsureFolder(IconRoot);
            string path = $"{IconRoot}/item_{Slug(item.Id)}.png";
            if (!File.Exists(Path.GetFullPath(path)))
            {
                var texture = BuildPixelIcon(item.Id);
                File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point;
                importer.maxTextureSize = 256;
                importer.SaveAndReimport();
                icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            item.EditorSetIcon(icon);
            EditorUtility.SetDirty(item);
        }

        private static Texture2D BuildPixelIcon(string id)
        {
            const int size = 32;
            var clear = new Color(0, 0, 0, 0);
            var pixels = Enumerable.Repeat(clear, size * size).ToArray();
            Color dark = C(29, 31, 38), light = C(224, 211, 168), mid = C(142, 102, 63), accent = C(96, 156, 123);
            bool fish = id.Contains("fish") || id.StartsWith("raw_") || id.StartsWith("cooked_");
            bool crop = id.Contains("seed") || CropIds.Contains(id);
            bool mineral = id.Contains("ore") || id.Contains("bar") || id.Contains("shard") || id.Contains("sigil");
            bool projectile = id.Contains("arrow") || id.Contains("bolt");
            bool heartyFood = new[] { "pie", "stew", "chowder", "roast", "banquet", "medley", "pasty" }.Any(id.Contains);
            bool wood = id.Contains("logs") || id.Contains("pelt") || id.Contains("hide");
            bool gear = id.Contains("blade") || id.Contains("sword") || id.Contains("spear") || id.Contains("helmet") || id.Contains("helm") || id.Contains("chestplate") || id.Contains("leggings") || id.Contains("boots") || id.Contains("bow") || id.Contains("crossbow") || id.Contains("staff") || id.Contains("_kit") || id.Contains("coat") || id.Contains("hood") || id.Contains("tunic") || id.Contains("greaves") || id.Contains("hauberk") || id.Contains("apron");
            Color primary = fish ? C(93, 166, 190) : heartyFood ? C(200, 130, 64) : crop ? C(204, 171, 70) : mineral ? C(126, 151, 176) : wood ? C(135, 88, 55) : gear ? C(202, 205, 211) : id.Contains("coin") || id.Contains("crest") ? C(224, 170, 67) : C(145, 168, 109);
            void Rect(int x0, int y0, int x1, int y1, Color color)
            { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (x >= 0 && x < size && y >= 0 && y < size) pixels[y * size + x] = color; }
            if (fish)
            {
                Rect(5, 13, 23, 21, dark); Rect(8, 11, 21, 23, dark); Rect(10, 13, 22, 21, primary);
                Rect(22, 15, 28, 19, dark); Rect(24, 15, 28, 18, primary); Rect(8, 14, 10, 16, light); Rect(9, 14, 10, 15, dark);
                Rect(14, 9, 19, 13, light); Rect(13, 21, 18, 24, mid);
            }
            else if (crop)
            {
                Rect(14, 8, 18, 26, dark); Rect(15, 11, 17, 25, accent); Rect(8, 10, 15, 15, dark); Rect(9, 11, 14, 14, accent);
                Rect(17, 8, 24, 13, dark); Rect(18, 9, 23, 12, accent); Rect(11, 23, 21, 27, mid);
                Rect(12, 18, 20, 23, primary); Rect(13, 16, 19, 24, primary);
            }
            else if (projectile)
            {
                Rect(7, 15, 23, 18, dark); Rect(21, 13, 27, 16, dark); Rect(21, 17, 27, 20, dark);
                Rect(9, 15, 23, 17, primary); Rect(7, 14, 10, 18, light);
                Rect(13, 12, 15, 20, mid); Rect(16, 12, 18, 20, light);
            }
            else if (heartyFood)
            {
                Rect(7, 12, 25, 24, dark); Rect(9, 11, 23, 22, primary);
                Rect(11, 9, 21, 13, light); Rect(13, 14, 18, 18, C(238, 194, 103));
                Rect(8, 24, 24, 27, mid);
            }
            else if (mineral)
            {
                Rect(8, 9, 23, 24, dark); Rect(6, 13, 25, 21, dark); Rect(9, 11, 22, 22, primary);
                Rect(12, 9, 17, 13, light); Rect(10, 14, 14, 17, C(177, 199, 215)); Rect(18, 17, 22, 20, mid);
            }
            else if (wood)
            {
                Rect(6, 11, 25, 22, dark); Rect(9, 9, 23, 24, dark); Rect(10, 12, 23, 21, primary);
                Rect(7, 14, 11, 20, light); Rect(8, 15, 10, 19, mid); Rect(14, 13, 21, 14, C(179, 121, 77));
            }
            else if (gear)
            {
                Rect(14, 5, 18, 8, light); Rect(11, 8, 21, 22, dark); Rect(13, 9, 19, 20, primary);
                Rect(15, 11, 17, 18, light); Rect(12, 22, 14, 27, dark); Rect(18, 22, 20, 27, dark);
                Rect(9, 12, 12, 20, dark); Rect(20, 12, 23, 20, dark);
            }
            else
            {
                Rect(8, 10, 24, 23, dark); Rect(10, 8, 22, 25, primary); Rect(12, 12, 20, 20, light);
                Rect(14, 14, 18, 18, accent); Rect(11, 25, 21, 27, dark);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels); texture.Apply(); return texture;
        }

        private static ItemDefinition GetItem(string id, string name, int value, Dictionary<string, ItemDefinition> index)
        {
            if (IsRetired(id)) throw new System.ArgumentException($"{id} was retired (RetiredItems).");
            if (index.TryGetValue(id, out var existing)) return existing;
            string folder = id.StartsWith("raw_") ? $"{ItemsRoot}/Fishing" : id.EndsWith("_ore") || id == "coal" ? $"{ItemsRoot}/Mining" : id.EndsWith("_logs") ? $"{ItemsRoot}/Woodcutting" : id == "mint" || id == "lavender" || id == "moonpetal" ? $"{ItemsRoot}/Herbalism" : id.EndsWith("_seed") || CropIds.Contains(id) ? $"{ItemsRoot}/Farming" : $"{ItemsRoot}/Crafted";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInit(id, Pachari.Game.ShownNames.Of(name), value);
                AssetDatabase.CreateAsset(item, path);
            }
            index[id] = item;
            return item;
        }

        private static void SetCombatStats(ItemDefinition item, int power, int guard)
        {
            item.EditorSetCombatStats(power, guard);
            EditorUtility.SetDirty(item);
        }

        private static ItemDefinition GetGear(string id, string name, string skillId, EquipmentSlot slot, int xp, int speed,
            int yield, int value, Dictionary<string, ItemDefinition> index)
        {
            if (IsRetired(id)) throw new System.ArgumentException($"{id} was retired (RetiredItems).");
            if (index.TryGetValue(id, out var existing)) return existing;
            string folder = $"{GearRoot}/{skillId}";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInitEquipment(id, Pachari.Game.ShownNames.Of(name), value, skillId, slot, xp, speed, yield);
                AssetDatabase.CreateAsset(item, path);
            }
            index[id] = item;
            return item;
        }

        private static ItemDefinition CreateGearAsset(string path, string id, string name, string skillId,
            EquipmentSlot slot, int xp, int speed, int yield, Dictionary<string, ItemDefinition> index)
        {
            if (index.TryGetValue(id, out var item)) return item;
            item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInitEquipment(id, Pachari.Game.ShownNames.Of(name), 14, skillId, slot, xp, speed, yield);
                AssetDatabase.CreateAsset(item, path);
            }
            index[id] = item;
            return item;
        }

        private static void EnsureBackdrop(string path, string id)
        {
            if (File.Exists(Path.GetFullPath(path))) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); ConfigureBackdropImporter(path); return; }
            int seed = id.Aggregate(17, (v, c) => unchecked(v * 31 + c));
            var palettes = new Dictionary<string, (Color top, Color mid, Color low)>
            {
                ["woodcutting"] = (C(20,46,40), C(40,80,58), C(24,48,36)), ["mining"] = (C(29,35,48), C(63,67,74), C(34,32,39)),
                ["fishing"] = (C(27,51,78), C(41,87,110), C(26,55,73)), ["herbalism"] = (C(40,55,53), C(77,100,67), C(41,67,54)),
                ["smithing"] = (C(53,37,34), C(112,67,43), C(43,30,29)), ["woodworking"] = (C(52,43,34), C(100,78,53), C(43,37,31)),
                ["cooking"] = (C(77,48,37), C(132,88,52), C(63,43,34)), ["alchemy"] = (C(40,40,74), C(74,65,116), C(39,34,66)),
                ["melee"] = (C(66,37,39), C(115,57,51), C(48,30,34)), ["ranged"] = (C(35,52,50), C(63,88,69), C(27,42,38)),
                ["magic"] = (C(41,42,81), C(85,78,142), C(39,34,75)), ["defence"] = (C(45,51,62), C(78,89,101), C(35,42,53)),
                ["hunting"] = (C(24,40,34), C(54,74,54), C(28,42,32)), ["leatherworking"] = (C(58,40,30), C(108,74,48), C(46,32,26)),
            };
            var palette = palettes.TryGetValue(id, out var value) ? value : palettes["woodcutting"];
            const int w = 640, h = 320;
            var pixels = new Color[w * h];
            var random = new System.Random(seed);
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)h;
                Color row = Color.Lerp(palette.top, palette.mid, Mathf.SmoothStep(0, 1, t * 1.7f));
                if (t > 0.52f) row = Color.Lerp(palette.mid, palette.low, Mathf.SmoothStep(0, 1, (t - 0.52f) / 0.48f));
                for (int x = 0; x < w; x++)
                {
                    float glow = Mathf.Max(0, 1 - Mathf.Abs(x / (float)w - .53f) * 2.5f) * 5f;
                    float grain = (float)(random.NextDouble() - .5) * 3f;
                    pixels[y * w + x] = new Color(row.r + (glow + grain) / 255f, row.g + (glow + grain) / 255f, row.b + (glow + grain) / 255f, 1);
                }
            }
            // Soft rolling silhouettes and skill-specific landmarks give each panel its own place.
            for (int layer = 0; layer < 3; layer++)
            {
                int baseY = 64 + layer * 28;
                Color hill = Color.Lerp(palette.low, palette.mid, layer * .13f);
                for (int x = 0; x < w; x++)
                {
                    int top = baseY + (int)(8 * Mathf.Sin(x * (.012f + layer * .004f) + seed % 9)) + (int)(5 * Mathf.Sin(x * .035f + layer));
                    for (int y = 0; y < top; y++) Blend(pixels, w, h, x, y, new Color(hill.r, hill.g, hill.b, .53f));
                }
            }
            if (id == "woodcutting" || id == "woodworking" || id == "ranged" || id == "hunting")
            {
                for (int i = 0; i < 8; i++)
                {
                    int x = i * 92 + 10; int crown = 188 + (i * 37 % 75); int radius = 38 + i * 7 % 24;
                    DrawRect(pixels, w, h, x + 24, 30, x + 36, crown, new Color(.12f, .23f, .17f, .65f));
                    DrawCircle(pixels, w, h, x + 30, crown, radius, new Color(.16f, .31f, .21f, .65f));
                    DrawCircle(pixels, w, h, x + 8, crown - 16, (int)(radius * .72f), new Color(.21f, .36f, .25f, .54f));
                }
            }
            if (id == "fishing")
            {
                for (int y = 72; y < 175; y += 18) for (int x = 0; x < w; x++)
                    if (Mathf.Sin(x * .055f + y * .06f) > .63f) Blend(pixels, w, h, x, y, new Color(.46f, .69f, .75f, .34f));
            }
            if (id == "smithing" || id == "cooking" || id == "alchemy")
            {
                DrawCircle(pixels, w, h, 498, 116, id == "alchemy" ? 42 : 56, new Color(.91f, .54f, .24f, .44f));
                for (int x = 420; x < 585; x += 35) DrawRect(pixels, w, h, x, 40, x + 9, 147 + (x % 4) * 7, new Color(.21f, .17f, .2f, .56f));
            }
            if (id == "mining")
            {
                for (int x = 55; x < w; x += 128) { DrawCircle(pixels, w, h, x, 72 + x % 29, 14, new Color(.52f, .69f, .74f, .66f)); DrawCircle(pixels, w, h, x + 9, 92 + x % 23, 7, new Color(.83f, .68f, .42f, .58f)); }
            }
            if (id == "herbalism")
            {
                for (int i = 0; i < 16; i++)
                {
                    int x = 18 + i * 39; int y = 74 + (i * 43 % 49);
                    DrawRect(pixels, w, h, x, 34, x + 3, y, new Color(.18f, .37f, .24f, .57f));
                    DrawCircle(pixels, w, h, x + 1, y, 9, new Color(.78f, .60f + (i % 3) * .06f, .53f, .68f));
                    DrawCircle(pixels, w, h, x + 1, y, 4, new Color(.91f, .79f, .54f, .72f));
                }
            }
            if (id == "magic")
            {
                for (int i = 0; i < 6; i++)
                {
                    int x = 75 + i * 93; int y = 83 + i * 17 % 55;
                    DrawRect(pixels, w, h, x, 34, x + 17, y, new Color(.28f, .25f, .47f, .58f));
                    DrawCircle(pixels, w, h, x + 9, y + 11, 13, new Color(.64f, .58f, .91f, .54f));
                }
            }
            if (id == "cooking")
            {
                DrawRect(pixels, w, h, 450, 42, 560, 145, new Color(.23f, .16f, .15f, .66f));
                DrawRect(pixels, w, h, 465, 54, 545, 119, new Color(.62f, .29f, .16f, .55f));
                DrawCircle(pixels, w, h, 506, 84, 26, new Color(.97f, .63f, .29f, .56f));
            }
            if (id == "woodworking")
            {
                for (int x = 80; x < 590; x += 132) DrawRect(pixels, w, h, x, 48, x + 18, 155 + x % 3 * 14, new Color(.28f, .22f, .16f, .50f));
            }
            if (id == "leatherworking")
            {
                // Hides stretched on frames along a drying line.
                DrawRect(pixels, w, h, 40, 196, 600, 200, new Color(.2f, .14f, .11f, .6f));
                for (int i = 0; i < 5; i++)
                {
                    int x = 70 + i * 112; int bottom = 92 + (i * 31 % 40);
                    DrawRect(pixels, w, h, x, bottom, x + 62, 196, new Color(.55f, .34f, .2f, .5f));
                    DrawRect(pixels, w, h, x + 6, bottom + 6, x + 56, 190, new Color(.66f, .44f, .27f, .42f));
                }
            }
            if (id == "melee" || id == "defence")
            {
                DrawRect(pixels, w, h, 30, 80, 55, 245, new Color(.18f, .17f, .2f, .62f));
                DrawRect(pixels, w, h, 588, 80, 612, 245, new Color(.18f, .17f, .2f, .62f));
                DrawRect(pixels, w, h, 30, 232, 612, 246, new Color(.25f, .21f, .23f, .62f));
            }
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels); texture.Apply();
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ConfigureBackdropImporter(path);
        }

        private static void ConfigureBackdropImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }
        }


        private static Color C(float r, float g, float b) => new(r / 255f, g / 255f, b / 255f, 1);
        private static void Blend(Color[] p, int w, int h, int x, int y, Color c)
        { if (x < 0 || x >= w || y < 0 || y >= h) return; int i = y * w + x; p[i] = Color.Lerp(p[i], new Color(c.r, c.g, c.b, 1), c.a); }
        private static void DrawRect(Color[] p, int w, int h, int x0, int y0, int x1, int y1, Color c)
        { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Blend(p, w, h, x, y, c); }
        private static void DrawCircle(Color[] p, int w, int h, int cx, int cy, int radius, Color c)
        { int r2 = radius * radius; for (int y = cy - radius; y <= cy + radius; y++) for (int x = cx - radius; x <= cx + radius; x++) { int dx = x - cx, dy = y - cy; if (dx * dx + dy * dy <= r2) Blend(p, w, h, x, y, c); } }
        private static string Slug(string s) => s.ToLowerInvariant().Replace(' ', '_').Replace('-', '_');
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
