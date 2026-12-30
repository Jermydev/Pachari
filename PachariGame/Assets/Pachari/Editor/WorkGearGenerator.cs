using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the uncommon, rare and legendary gear from the list in WorkGear.txt, the recipes of the crafted sets, and the
    /// geodes and hollow logs. Safe to run again: it only touches its own items. Bonuses of the sets are in SkillSets, the
    /// chances of finding a piece in GearFinds.
    /// </summary>
    public static class WorkGearGenerator
    {
        private const string TablePath = "Assets/Pachari/Editor/WorkGear.txt";
        private const string GearFolder = "Assets/Pachari/Data/Equipment";
        private const string FindFolder = "Assets/Pachari/Data/Items/Finds";
        private const string ActionFolder = "Assets/Pachari/Data/Actions/Work Gear";
        private const string IconFolder = "Assets/Pachari/Art/Icons";
        public const string RecipeCategory = "Work Gear";

        // What the shop pays. Found pieces come by themselves beside the work, so they bring less than the work does. A crafted piece costs more to make than it sells for.
        private static readonly Dictionary<GearRarity, int> Values = new()
            { [GearRarity.Uncommon] = 500, [GearRarity.Rare] = 7_500, [GearRarity.Legendary] = 100_000 };
        private const int RecipeWorth = 6_200;

        // ---- Recipes of the crafted sets ----

        // The level of a skill's easiest piece; the other pieces follow in the order below.
        private static readonly Dictionary<string, int> FirstLevel = new()
        {
            ["woodcutting"] = 20, ["mining"] = 22, ["fishing"] = 24, ["herbalism"] = 20, ["farming"] = 25, ["hunting"] = 26,
            ["smithing"] = 30, ["woodworking"] = 28, ["cooking"] = 24, ["alchemy"] = 30, ["leatherworking"] = 32, ["weaving"] = 34, ["runecarving"] = 33,
        };
        private static readonly EquipmentSlot[] LevelOrder =
            { EquipmentSlot.Accessory, EquipmentSlot.Helmet, EquipmentSlot.Boots, EquipmentSlot.Legs, EquipmentSlot.Tool, EquipmentSlot.Chest };
        private const int LevelStep = 3;

        private static readonly HashSet<string> Wooden = new()
        { "meadow_keeper_basket", "harbor_hand_tackle_box", "golden_field_hoe", "master_joiner_plane", "kitchen_brigade_ladle", "bubbling_flask_stirrer", "silver_thread_shuttle" };
        private static readonly HashSet<string> Metal = new() { "deep_shaft_helmet", "bubbling_flask_goggles", "silver_thread_thimble" };

        // A rune carver makes the whole set, which fills the levels without a new rune.
        private static string MakerOf(ItemDefinition item) => item.EquipmentSkillId == "runecarving" ? "runecarving" :
            Wooden.Contains(item.Id) ? "woodworking" : Metal.Contains(item.Id) ? "smithing" : item.EquipmentSlot switch
            {
                EquipmentSlot.Tool => "smithing",
                EquipmentSlot.Helmet or EquipmentSlot.Legs => "weaving",
                _ => "leatherworking",
            };

        // What the maker works with, and what the skill the piece is for adds. The best one the level can reach is used.
        private static readonly Dictionary<string, string[]> MakerMaterials = new()
        {
            ["smithing"] = new[] { "iron_bar", "steel_bar", "silver_bar", "obsidian_bar" },
            ["woodworking"] = new[] { "oak_logs", "yew_logs", "maple_logs", "ash_logs" },
            ["leatherworking"] = new[] { "cow_leather", "goat_leather", "deer_leather", "goose_leather", "boar_leather", "fox_leather", "hawk_leather", "owl_leather" },
            ["weaving"] = new[] { "hemp_cloth", "silk_cloth", "frostlace_cloth", "moonweave_cloth" },
            ["runecarving"] = new[] { "quartz", "obsidian", "bloodstone" },
        };
        private static readonly Dictionary<string, string[]> ThemeMaterials = new()
        {
            ["woodcutting"] = new[] { "oak_logs", "yew_logs", "maple_logs", "ash_logs" },
            ["mining"] = new[] { "iron_ore", "quartz", "silver_ore", "obsidian" },
            ["fishing"] = new[] { "hemp_string", "silk_string", "frostlace_string" },
            ["herbalism"] = new[] { "hemp", "silk_cocoon", "lavender", "wolfsbane" },
            ["farming"] = new[] { "cabbage", "corn" },
            ["hunting"] = new[] { "cow_leather", "deer_leather", "boar_leather", "hawk_leather" },
            ["smithing"] = new[] { "iron_bar", "steel_bar", "silver_bar", "obsidian_bar" },
            ["woodworking"] = new[] { "oak_logs", "yew_logs", "maple_logs", "ash_logs" },
            ["cooking"] = new[] { "hemp", "thyme", "rosemary", "lavender" },
            ["alchemy"] = new[] { "chamomile", "rosemary", "lavender", "wolfsbane" },
            ["leatherworking"] = new[] { "goat_leather", "boar_leather", "hawk_leather" },
            ["weaving"] = new[] { "silk_thread", "frostlace_thread", "moonweave_thread" },
            ["runecarving"] = new[] { "hemp_cloth", "silk_cloth", "frostlace_cloth", "moonweave_cloth" }, // the chisel takes metal, see Recipe
        };

        // ---- What is in a geode and a hollow log ----

        private static readonly (string id, string name, int value, string description, (string id, float chance, int least, int most)[] loot)[] Finds =
        {
            ("dusty_geode", "Dusty Geode", 10, "A round gray stone that rattles. Crack it open.", new[]
                { ("uncut_jade", 30f, 1, 3), ("uncut_amethyst", 16f, 1, 1), ("quartz", 14f, 2, 5), ("iron_ore", 14f, 3, 6), ("coal", 12f, 4, 8), ("carrot_seed", 8f, 2, 4), ("uncut_topaz", 6f, 1, 1) }),
            ("crystal_geode", "Crystal Geode", 30, "Light comes out of the cracks. So might something else.", new[]
                { ("uncut_amethyst", 24f, 1, 3), ("uncut_topaz", 20f, 1, 2), ("uncut_sapphire", 16f, 1, 1), ("silver_ore", 12f, 3, 6), ("obsidian", 10f, 3, 6), ("corn_seed", 10f, 2, 4), ("uncut_emerald", 8f, 1, 1) }),
            ("starlit_geode", "Starlit Geode", 80, "It fell from somewhere very high, and it's still a little warm.", new[]
                { ("uncut_emerald", 22f, 1, 2), ("uncut_ruby", 20f, 1, 2), ("uncut_diamond", 14f, 1, 1), ("starmetal_ore", 14f, 3, 6), ("cobalt_ore", 12f, 4, 8), ("duskberry_seed", 10f, 1, 3), ("aetherite_ore", 8f, 2, 5) }),
            ("small_hollow_log", "Small Hollow Log", 10, "Somebody small used to live here and left a few things.", new[]
                { ("pine_logs", 20f, 4, 8), ("birch_logs", 18f, 3, 6), ("wheat_seed", 16f, 2, 5), ("earthworm", 14f, 3, 6), ("hazel_sticks", 12f, 3, 6), ("uncut_jade", 12f, 1, 2), ("cabbage_seed", 8f, 2, 4) }),
            ("mossy_hollow_log", "Mossy Hollow Log", 30, "Soft and green outside, and full of surprises inside.", new[]
                { ("maple_logs", 20f, 3, 6), ("ash_logs", 16f, 3, 6), ("pumpkin_seed", 14f, 2, 4), ("nightcrawler", 14f, 3, 6), ("silk_cocoon", 14f, 2, 5), ("uncut_amethyst", 12f, 1, 2), ("uncut_topaz", 10f, 1, 1) }),
            ("glowing_hollow_log", "Glowing Hollow Log", 80, "Something inside glows. It's not a fire.", new[]
                { ("cedar_logs", 20f, 4, 8), ("ironwood_logs", 18f, 3, 6), ("frostmelon_seed", 12f, 1, 3), ("glowworm", 14f, 3, 6), ("starbloom", 14f, 2, 4), ("uncut_emerald", 12f, 1, 2), ("uncut_ruby", 10f, 1, 1) }),
        };

        [MenuItem("Pachari/Generate Work Gear")]
        public static void Generate()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            if (database == null) { Debug.LogError("Create the default skills first."); return; }
            Debug.Log(Apply(database));
            AssetDatabase.SaveAssets();
        }

        private sealed class Row
        {
            public string Id, Name, Owner, Description;
            public EquipmentSlot Slot;
            public GearRarity Rarity;
            public bool Crafted;
            public List<GearPerkAmount> Perks;
            public int Level = 1, Power, Guard;
        }

        private static readonly Dictionary<string, GearPerk> PerkWords = new()
        {
            ["xp"] = GearPerk.Xp, ["speed"] = GearPerk.Speed, ["yield"] = GearPerk.Yield, ["double"] = GearPerk.Double, ["save"] = GearPerk.Save,
            ["lucky"] = GearPerk.LuckyFinds, ["finds"] = GearPerk.Treasure, ["raretwice"] = GearPerk.RareTwice, ["seeds"] = GearPerk.Seeds,
            ["spare"] = GearPerk.Spare, ["meals"] = GearPerk.Meals, ["gold"] = GearPerk.Gold, ["gems"] = GearPerk.Gems, ["bait"] = GearPerk.BaitSave,
            ["junk"] = GearPerk.LessJunk, ["bigfish"] = GearPerk.BigFish, ["better"] = GearPerk.Better, ["again"] = GearPerk.Again,
            ["insight"] = GearPerk.Insight, ["enemygold"] = GearPerk.EnemyGold, ["doublegold"] = GearPerk.DoubleGold,
            ["triplegold"] = GearPerk.TripleGold, ["damage"] = GearPerk.Damage, ["guard"] = GearPerk.Guard, ["potionheal"] = GearPerk.PotionHeal,
            ["potionsave"] = GearPerk.PotionSave, ["chestloot"] = GearPerk.ChestLoot, ["raredrop"] = GearPerk.RareLoot, ["crit"] = GearPerk.Critical,
            ["healwin"] = GearPerk.HealAfterWin, ["lastguard"] = GearPerk.LastGuard, ["boss"] = GearPerk.BossDamage, ["laststand"] = GearPerk.LastStand,
            ["twice"] = GearPerk.StrikeTwice,
        };

        private static List<Row> ReadTable()
        {
            var rows = new List<Row>();
            foreach (string line in File.ReadAllLines(Path.GetFullPath(TablePath)))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var cells = line.Split('|').Select(c => c.Trim()).ToArray();
                int Number(int cell, int otherwise) => cells.Length > cell ? int.Parse(cells[cell], CultureInfo.InvariantCulture) : otherwise;
                rows.Add(new Row
                {
                    Id = cells[0], Name = cells[1], Owner = cells[2],
                    Slot = cells[3] == "ring" ? EquipmentSlot.Ring1 : (EquipmentSlot)Enum.Parse(typeof(EquipmentSlot), cells[3], true),
                    Crafted = cells[4] == "crafted",
                    Rarity = cells[4] switch { "rare" => GearRarity.Rare, "legendary" => GearRarity.Legendary, _ => GearRarity.Uncommon },
                    Perks = cells[5].Split(',').Select(p => p.Trim().Split(' '))
                        .Select(p => new GearPerkAmount(PerkWords[p[0]], int.Parse(p[1], CultureInfo.InvariantCulture))).ToList(),
                    Description = cells[6], Level = Number(7, 1), Power = Number(8, 0), Guard = Number(9, 0),
                });
            }
            return rows;
        }

        public static string Apply(SkillDatabase database)
        {
            var items = database.EditorCatalog.Where(i => i != null).ToList();
            var byId = database.AllItems.Where(i => i != null).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            var rows = ReadTable();
            MakeIcons(rows.Select(r => (r.Id, r.Slot.ToString(), r.Rarity)).Concat(Finds.Select(f => (f.id, "Find", GearRarity.None))));

            void Keep(ItemDefinition item)
            {
                PaintedIcons.Assign(item);
                EditorUtility.SetDirty(item);
                if (!items.Contains(item)) items.Add(item);
                byId[item.Id] = item;
            }
            foreach (var row in rows)
            {
                var item = Asset<ItemDefinition>($"{GearFolder}/{row.Owner}", row.Name, row.Id);
                int Sum(GearPerk perk) => row.Perks.Where(p => p.perk == perk).Sum(p => p.amount);
                bool legendary = row.Rarity == GearRarity.Legendary, inSet = row.Owner != GearFinds.Fighters && (row.Crafted || legendary);
                item.EditorInitEquipment(row.Id, Pachari.Game.ShownNames.Of(row.Name), Values[row.Rarity], row.Owner, row.Slot, Sum(GearPerk.Xp), Sum(GearPerk.Speed), Sum(GearPerk.Yield));
                item.EditorSetGear(row.Rarity, inSet ? SkillSet.IdOf(row.Owner, legendary) : "",
                    row.Perks.Where(p => p.perk is not (GearPerk.Xp or GearPerk.Speed or GearPerk.Yield)));
                item.EditorSetRequiredSkillLevel(row.Level);
                item.EditorSetCombatStats(row.Power, row.Guard);
                item.EditorSetDescription(row.Description);
                if (row.Slot == EquipmentSlot.Charm)
                {
                    // Like the gem necklaces of their level: potions are drunk a little earlier.
                    var potion = new SerializedObject(item);
                    potion.FindProperty("autoPotionThresholdBonus").intValue = row.Rarity switch { GearRarity.Uncommon => 2, GearRarity.Rare => 3, _ => 5 };
                    potion.ApplyModifiedPropertiesWithoutUndo();
                }
                Keep(item);
            }
            foreach (var find in Finds)
            {
                var item = Asset<ItemDefinition>(FindFolder, find.name, find.id);
                item.EditorInit(find.id, find.name, find.value);
                item.EditorSetDescription(find.description);
                item.EditorSetChest(find.loot.Select(l => new ChestDrop(byId[l.id], l.chance, l.least, l.most)), 2);
                Keep(item);
            }
            AddWorkFinds(database, byId);

            foreach (var group in rows.Where(r => r.Crafted).Select(r => byId[r.Id]).GroupBy(MakerOf))
            {
                var maker = database.Get(group.Key);
                var recipes = group.Select(item => Recipe(database, maker, item, byId)).OrderBy(a => a.RequiredLevel).ThenBy(a => a.Id, StringComparer.Ordinal).ToList();
                maker.EditorSetActions(maker.Actions.Where(a => a != null && a.Category != RecipeCategory).Concat(recipes));
                EditorUtility.SetDirty(maker);
            }
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
            return $"{rows.Count} pieces of gear, {Finds.Length} finds, {rows.Count(r => r.Crafted)} recipes";
        }

        /// <summary>Puts the geodes and hollow logs on the rocks and trees, next to their other lucky finds.</summary>
        private static void AddWorkFinds(SkillDatabase database, Dictionary<string, ItemDefinition> byId)
        {
            foreach (string skillId in new[] { "mining", "woodcutting" })
                foreach (var action in database.Get(skillId).Actions.Where(a => a != null && !a.IsSupply))
                {
                    var find = GearFinds.WorkFindFor(skillId, action.RequiredLevel);
                    action.EditorSetChanceDrops(action.ChanceDrops.Where(d => GearFinds.WorkFindOf(d.item?.Id) == null)
                        .Append(new ChanceDrop(byId[find.Id], GearFinds.FindPercent)).ToList());
                    EditorUtility.SetDirty(action);
                }
        }

        private static SkillAction Recipe(SkillDatabase database, SkillDefinition maker, ItemDefinition item, Dictionary<string, ItemDefinition> byId)
        {
            var slot = item.EquipmentSlot == EquipmentSlot.Tackle ? EquipmentSlot.Tool : item.EquipmentSlot;
            int level = FirstLevel[item.EquipmentSkillId] + LevelStep * Array.IndexOf(LevelOrder, slot);
            ItemDefinition Best(IEnumerable<string> ids, ItemDefinition not = null) =>
                ids.Select(id => byId[id]).Where(i => i != not && LevelOf(database, i) <= level).OrderByDescending(i => LevelOf(database, i)).First();
            var main = Best(MakerMaterials[maker.Id]);
            var theme = Best(maker.Id == "runecarving" && slot == EquipmentSlot.Tool ? MakerMaterials["smithing"] : ThemeMaterials[item.EquipmentSkillId], main);
            // More than half of the worth in the maker's own material, the rest from the skill the piece is for. Never gems: the low ones are for selling.
            int Amount(ItemDefinition of, double worth) => Math.Clamp((int)Math.Round(worth / of.BaseValue / 5) * 5, 5, 250);
            int themes = Amount(theme, RecipeWorth * .4);
            int mains = (int)Math.Ceiling((RecipeWorth - themes * theme.BaseValue) / (double)main.BaseValue / 5) * 5;
            string verb = maker.Id switch { "smithing" => "Forge", "woodworking" or "runecarving" => "Carve", "weaving" => "Weave", _ => "Stitch" };
            var action = Asset<SkillAction>(ActionFolder, $"{verb} {item.DisplayName}");
            action.EditorInit($"{maker.Id}.{item.Id}", $"{verb} {item.DisplayName}", maker, level, 3f, 40, item);
            action.EditorSetRecipe(new[] { new RecipeIngredient(main, mains), new RecipeIngredient(theme, themes) });
            action.EditorSetCategory(RecipeCategory);
            EditorUtility.SetDirty(action);
            return action;
        }

        private static int LevelOf(SkillDatabase database, ItemDefinition item) =>
            database.Get("farming").Crops.FirstOrDefault(c => c.ProduceItem == item)?.RequiredLevel ?? database.FindSourceAction(item.Id)?.RequiredLevel ?? 1;

        private static T Asset<T>(string folder, string name, string id = null) where T : ScriptableObject
        {
            MakeFolder(folder);
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset is ItemDefinition other && !string.IsNullOrEmpty(other.Id) && id != null && other.Id != id) throw new InvalidOperationException($"{path} belongs to {other.Id} already. Give {id} another name.");
            if (asset == null) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<T>(), path);
            return asset;
        }

        private static void MakeFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        // ---- TEMP icons, until the painted picture is put over the file ----

        private static readonly string[][] Letters =
        {
            new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." }, // T
            new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" }, // E
            new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" }, // M
            new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." }, // P
        };

        /// <summary>Draws a flat shape with the word TEMP for every item that has no picture yet. Never touches a picture that is there.</summary>
        internal static void MakeIcons(IEnumerable<(string id, string shape, GearRarity rarity)> wanted)
        {
            var made = new List<(string path, bool big)>();
            foreach (var (id, shape, rarity) in wanted)
            {
                string path = $"{IconFolder}/item_{id}.png";
                if (File.Exists(Path.GetFullPath(path))) continue;
                File.WriteAllBytes(Path.GetFullPath(path), Draw(shape, rarity));
                made.Add((path, rarity is GearRarity.Rare or GearRarity.Legendary));
            }
            if (made.Count == 0) return;
            AssetDatabase.Refresh();
            foreach (var (path, big) in made)
            {
                var importer = AssetImporter.GetAtPath(path);
                importer.userData = big ? PixelArtImporter.BigSmoothMarker : PixelArtImporter.SmoothMarker;
                importer.SaveAndReimport();
            }
        }

        internal static byte[] Draw(string shape, GearRarity rarity)
        {
            const int size = 256;
            var fill = rarity switch
            {
                GearRarity.Uncommon => new Color32(96, 160, 88, 255), GearRarity.Rare => new Color32(72, 120, 190, 255),
                GearRarity.Legendary => new Color32(214, 150, 48, 255), _ => new Color32(140, 130, 120, 255),
            };
            bool In(int x, int y) // y from the top
            {
                int cx = x - 128, cy = y - 128;
                bool Box(int l, int t, int r, int b) => x >= l && x < r && y >= t && y < b;
                return shape switch
                {
                    "Helmet" => (cx * cx + (y - 140) * (y - 140) < 92 * 92 && y < 140) || Box(20, 140, 236, 176),
                    "Chest" => Box(64, 40, 192, 226) || Box(22, 40, 234, 100),
                    "Legs" => Box(58, 26, 198, 90) || Box(58, 26, 120, 230) || Box(136, 26, 198, 230),
                    "Boots" => Box(78, 30, 152, 220) || Box(78, 160, 226, 220),
                    "Tool" => Box(112, 60, 144, 244) || Box(40, 22, 216, 92),
                    "Tackle" => Box(24, 90, 232, 220) || (Box(88, 46, 168, 90) && !Box(104, 62, 152, 90)),
                    "Ring1" => cx * cx + cy * cy < 104 * 104 && cx * cx + cy * cy > 62 * 62,
                    "Charm" => Math.Abs(cx) + Math.Abs(cy) < 110,
                    "Bottle" => Box(104, 14, 152, 80) || (cx * cx + (y - 160) * (y - 160) < 80 * 80),
                    "Bucket" => y >= 60 && y < 236 && Math.Abs(cx) < 100 - (y - 60) / 5,
                    "Cauldron" => (cx * cx + (y - 130) * (y - 130) < 100 * 100 && y > 60) || Box(20, 50, 236, 76) || Box(50, 200, 76, 246) || Box(180, 200, 206, 246),
                    _ => cx * cx + cy * cy < 100 * 100,
                };
            }
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (In(x, y)) pixels[(size - 1 - y) * size + x] = fill;
            // The word, on a dark band across the middle.
            for (int y = 98; y < 158; y++) for (int x = 18; x < 238; x++) pixels[(size - 1 - y) * size + x] = new Color32(30, 24, 20, 255);
            for (int n = 0; n < 4; n++)
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                        if (Letters[n][row][col] == '#')
                            for (int y = 0; y < 6; y++)
                                for (int x = 0; x < 8; x++)
                                    pixels[(size - 1 - (107 + row * 6 + y)) * size + 30 + n * 52 + col * 8 + x] = new Color32(255, 255, 255, 255);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            return png;
        }
    }
}
