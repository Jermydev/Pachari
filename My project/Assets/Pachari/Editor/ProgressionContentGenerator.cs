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
    public static class ProgressionContentGenerator
    {
        private const string ItemsRoot = "Assets/Pachari/Data/Items";
        private const string ActionsRoot = "Assets/Pachari/Data/Actions";
        private const string GearRoot = "Assets/Pachari/Data/Equipment";
        private const string BackdropRoot = "Assets/Pachari/Art/SkillBackdrops";
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";

        private static readonly (string id, string name)[][] KitNames =
        {
            new[] { ("Boughworker Hood", "Bark Hood"), ("Grovekeeper Coat", "Grovecoat"), ("Fernstep Trousers", "Fern Trousers"), ("Mosswalk Boots", "Moss Boots"), ("Sapforged Hatchet", "Sap Hatchet"), ("Old Growth Signet", "Old Growth Signet") },
            new[] { ("Deepdelver Helm", "Deepdelver Helm"), ("Stoneward Hauberk", "Stoneward Hauberk"), ("Cavern Trousers", "Cavern Trousers"), ("Surefoot Boots", "Surefoot Boots"), ("Geode Pick", "Geode Pick"), ("Prospector's Eye", "Prospector's Eye") },
            new[] { ("Tidewatch Cap", "Tidewatch Cap"), ("Sailcloth Jacket", "Sailcloth Jacket"), ("Currentweave Waders", "Currentweave Waders"), ("Reedwalker Boots", "Reedwalker Boots"), ("Moonlit Rod", "Moonlit Rod"), ("Pearl of the Deep", "Pearl of the Deep") },
            new[] { ("Petalshade Circlet", "Petalshade Circlet"), ("Briarweave Mantle", "Briarweave Mantle"), ("Meadowbound Leggings", "Meadowbound Leggings"), ("Thornsoft Boots", "Thornsoft Boots"), ("Starbloom Sickle", "Starbloom Sickle"), ("Seed of Renewal", "Seed of Renewal") },
            new[] { ("Fieldkeeper Cap", "Fieldkeeper Cap"), ("Harvestweave Tunic", "Harvestweave Tunic"), ("Furrow Trousers", "Furrow Trousers"), ("Dewstep Boots", "Dewstep Boots"), ("Mooniron Spade", "Mooniron Spade"), ("Everyield Charm", "Everyield Charm") },
            new[] { ("Forgeflame Coif", "Forgeflame Coif"), ("Emberguard Apron", "Emberguard Apron"), ("Scaleweave Greaves", "Scaleweave Greaves"), ("Coalwalker Boots", "Coalwalker Boots"), ("Masterwork Hammer", "Masterwork Hammer"), ("Heart of the Forge", "Heart of the Forge") },
            new[] { ("Carver's Cap", "Carver's Cap"), ("Joiner's Jerkin", "Joiner's Jerkin"), ("Sawdust Trousers", "Sawdust Trousers"), ("Workshop Boots", "Workshop Boots"), ("Whisperwood Chisel", "Whisperwood Chisel"), ("Woodgrain Charm", "Woodgrain Charm") },
            new[] { ("Hearthkeeper Bandana", "Hearthkeeper Bandana"), ("Ovenwarm Apron", "Ovenwarm Apron"), ("Flour-dusted Trousers", "Flour-dusted Trousers"), ("Hearthstep Clogs", "Hearthstep Clogs"), ("Copperleaf Frying Pan", "Copperleaf Frying Pan"), ("Golden Ladle", "Golden Ladle") },
            new[] { ("Apothecary Hood", "Apothecary Hood"), ("Vialkeeper Coat", "Vialkeeper Coat"), ("Tincture-stained Leggings", "Tincture-stained Leggings"), ("Quietstep Shoes", "Quietstep Shoes"), ("Moonphase Mortar", "Moonphase Mortar"), ("Glasswing Pendant", "Glasswing Pendant") },
            new[] { ("Duelist's Visor", "Duelist's Visor"), ("Ironbark Cuirass", "Ironbark Cuirass"), ("Sparring Greaves", "Sparring Greaves"), ("Swiftguard Boots", "Swiftguard Boots"), ("Oathkeeper Blade", "Oathkeeper Blade"), ("Lionheart Brooch", "Lionheart Brooch") },
            new[] { ("Hawkeye Hood", "Hawkeye Hood"), ("Longshot Jerkin", "Longshot Jerkin"), ("Fletchers' Legguards", "Fletchers' Legguards"), ("Windstep Boots", "Windstep Boots"), ("Whisperwind Bow", "Whisperwind Bow"), ("Falconer's Charm", "Falconer's Charm") },
            new[] { ("Stargazer Cowl", "Stargazer Cowl"), ("Astral Mantle", "Astral Mantle"), ("Cometfall Leggings", "Cometfall Leggings"), ("Cloudwalk Shoes", "Cloudwalk Shoes"), ("Prismwood Staff", "Prismwood Staff"), ("Familiar's Orb", "Familiar's Orb") },
            new[] { ("Bastion Helm", "Bastion Helm"), ("Ironwall Plate", "Ironwall Plate"), ("Gatekeeper Greaves", "Gatekeeper Greaves"), ("Rampart Boots", "Rampart Boots"), ("Bulwark Shield", "Bulwark Shield"), ("Lastlight Medallion", "Lastlight Medallion") },
        };
        private static readonly string[] KitSkillIds = { "woodcutting", "mining", "fishing", "herbalism", "farming", "smithing", "woodworking", "cooking", "alchemy", "melee", "ranged", "magic", "defence" };
        private static readonly EquipmentSlot[] Slots = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool, EquipmentSlot.Accessory };

        [InitializeOnLoadMethod]
        private static void GenerateOnFirstProjectImport()
        {
            string key = "Pachari.FarmingContentGenerated.v1." + Application.dataPath;
            if (EditorPrefs.GetBool(key, false) || AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath) == null) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorPrefs.GetBool(key, false)) return;
                try { PachariSetup.CreateDefaultSkills(); EditorPrefs.SetBool(key, true); }
                catch (Exception exception) { Debug.LogException(exception); }
            };
        }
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
                var set = KitNames[Array.IndexOf(KitSkillIds, skill.Id)];
                for (int index = 0; index < Slots.Length; index++)
                {
                    int xp = index == 4 ? 4 : index == 5 ? 3 : 2;
                    int speed = index == 4 ? 3 : index == 3 ? 2 : 1;
                    int yield = index == 5 ? 3 : 0;
                    string id = $"{skill.Id}_{Slug(Slots[index].ToString())}_kit";
                    string path = $"{GearRoot}/{skill.Id}/{set[index].id}.asset";
                    EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                    var gear = CreateGearAsset(path, id, set[index].name, skill.Id, Slots[index], xp, speed, yield, itemIndex);
                    equipment[skill.Id].Add(gear);
                }
                var backdropPath = $"{BackdropRoot}/{skill.Id}.png";
                EnsureBackdrop(backdropPath, skill.Id);
                skill.EditorSetBackdrop(AssetDatabase.LoadAssetAtPath<Texture2D>(backdropPath));
            }

            void Add(SkillDefinition owner, string id, string name, int level, float seconds, int xp, ItemDefinition output,
                RecipeIngredient[] recipe = null, SkillDefinition secondary = null, int secondaryXp = 0, int quantity = 1)
            {
                string folder = $"{ActionsRoot}/{owner.DisplayName}";
                EnsureFolder(folder);
                string path = $"{folder}/{name}.asset";
                var action = AssetDatabase.LoadAssetAtPath<SkillAction>(path);
                if (action == null)
                {
                    action = ScriptableObject.CreateInstance<SkillAction>();
                    action.EditorInit(id, name, owner, level, seconds, xp, output, quantity);
                    AssetDatabase.CreateAsset(action, path);
                }
                action.EditorSetRecipe(recipe ?? Array.Empty<RecipeIngredient>(), secondary, secondaryXp);
                EditorUtility.SetDirty(action);
                generated[owner.Id].Add(action);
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
            farming.EditorSetCrops(new[]
            {
                new FarmingCropDefinition("wheat", "Wheat", 1, 1f, 12, 3, 1, wheatSeed, wheat),
                new FarmingCropDefinition("potato", "Potato", 1, 2f, 20, 4, 1, potatoSeed, potato),
                new FarmingCropDefinition("carrot", "Carrot", 10, 3f, 35, 4, 1, carrotSeed, carrot),
                new FarmingCropDefinition("cabbage", "Cabbage", 20, 4f, 50, 5, 1, cabbageSeed, cabbage),
                new FarmingCropDefinition("corn", "Corn", 35, 6f, 80, 6, 1, cornSeed, corn),
                new FarmingCropDefinition("pumpkin", "Pumpkin", 50, 8f, 120, 8, 1, pumpkinSeed, pumpkin),
            });

            var cooking = skills["cooking"];
            string[] fishIds = { "raw_minnow", "raw_trout", "raw_bass", "raw_salmon", "raw_pike", "raw_tuna", "raw_swordfish" };
            string[] fishNames = { "Minnow", "Trout", "Bass", "Salmon", "Pike", "Tuna", "Swordfish" };
            var fishItems = fishIds.Select((id, i) => Item(id, $"Raw {fishNames[i]}")).ToArray();
            for (int i = 0; i < fishItems.Length; i++)
            {
                var cooked = Item($"cooked_{Slug(fishNames[i])}", $"Cooked {fishNames[i]}", 3 + i * 2);
                Add(cooking, $"cooking.cook_{Slug(fishNames[i])}", $"Cook {fishNames[i]}", new[] { 1, 10, 20, 35, 50, 65, 80 }[i],
                    4 + i * 0.7f, 16 + i * 8, cooked, new[] { new RecipeIngredient(fishItems[i], 1) });
            }

            var woodworking = skills["woodworking"];
            var pine = Item("pine_logs", "Pine Logs"); var oak = Item("oak_logs", "Oak Logs"); var ash = Item("ash_logs", "Ash Logs");
            var roughBow = CombatGear("rough_bow", "Roughwood Bow", "ranged", EquipmentSlot.Tool, 2, 2);
            var oakBow = CombatGear("oak_bow", "Oak Longbow", "ranged", EquipmentSlot.Tool, 3, 3);
            var ashStaff = CombatGear("ash_staff", "Ashen Staff", "magic", EquipmentSlot.Tool, 3, 3);
            equipment["ranged"].Add(roughBow); equipment["ranged"].Add(oakBow); equipment["magic"].Add(ashStaff);
            Add(woodworking, "woodworking.rough_bow", "Shape Roughwood Bow", 1, 9, 28, roughBow, new[] { new RecipeIngredient(pine, 5) });
            Add(woodworking, "woodworking.oak_bow", "Carve Oak Longbow", 20, 15, 68, oakBow, new[] { new RecipeIngredient(oak, 7) });
            Add(woodworking, "woodworking.ashen_staff", "Carve Ashen Staff", 35, 18, 92, ashStaff, new[] { new RecipeIngredient(ash, 8) });

            var alchemy = skills["alchemy"];
            var mint = Item("mint", "Mint"); var lavender = Item("lavender", "Lavender"); var moonpetal = Item("moonpetal", "Moonpetal");
            Add(alchemy, "alchemy.minor_tonic", "Brew Minor Tonic", 1, 7, 24, Item("minor_tonic", "Minor Tonic", 6), new[] { new RecipeIngredient(mint, 2) });
            Add(alchemy, "alchemy.moonbrew", "Brew Moonpetal Elixir", 25, 13, 70, Item("moonpetal_elixir", "Moonpetal Elixir", 18), new[] { new RecipeIngredient(moonpetal, 2), new RecipeIngredient(lavender, 1) });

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
                var merged = skill.Actions.Where(a => a != null).Concat(generated[skill.Id])
                    .GroupBy(a => a.Id).Select(g => g.First()).OrderBy(a => a.RequiredLevel).ThenBy(a => a.DisplayName).ToList();
                skill.EditorSetActions(merged);
                skill.EditorSetEquipment(equipment[skill.Id]);
                EditorUtility.SetDirty(skill);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            database.ClearIndex();
            Debug.Log("Pachari progression content is ready: recipes, combat actions, skill kits and backdrops.");
        }

        private static ItemDefinition GetItem(string id, string name, int value, Dictionary<string, ItemDefinition> index)
        {
            if (index.TryGetValue(id, out var existing)) return existing;
            string folder = id.StartsWith("raw_") ? $"{ItemsRoot}/Fishing" : id.EndsWith("_ore") || id == "coal" ? $"{ItemsRoot}/Mining" : id.EndsWith("_logs") ? $"{ItemsRoot}/Woodcutting" : id == "mint" || id == "lavender" || id == "moonpetal" ? $"{ItemsRoot}/Herbalism" : id.EndsWith("_seed") || new[] { "wheat", "potato", "carrot", "cabbage", "corn", "pumpkin" }.Contains(id) ? $"{ItemsRoot}/Farming" : $"{ItemsRoot}/Crafted";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInit(id, name, value);
                AssetDatabase.CreateAsset(item, path);
            }
            index[id] = item;
            return item;
        }

        private static ItemDefinition GetGear(string id, string name, string skillId, EquipmentSlot slot, int xp, int speed,
            int yield, int value, Dictionary<string, ItemDefinition> index)
        {
            if (index.TryGetValue(id, out var existing)) return existing;
            string folder = $"{GearRoot}/{skillId}";
            EnsureFolder(folder);
            string path = $"{folder}/{name}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                item.EditorInitEquipment(id, name, value, skillId, slot, xp, speed, yield);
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
                item.EditorInitEquipment(id, name, 14, skillId, slot, xp, speed, yield);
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
            if (id == "woodcutting" || id == "woodworking" || id == "ranged")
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
