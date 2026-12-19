using System;
using System.IO;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Adds the Act 4 content on top of what is already there (it never rebuilds anything else): the short dungeon
    /// "The Hollow Throne", its boss, its chest and the Sealkeeper's Lantern charm. Safe to run again. If
    /// FrontierContentGenerator is ever run whole it rewrites the dungeon list, so run this one after it.
    /// The boss picture and the charm icon are TEMP placeholders drawn here in code.
    /// </summary>
    public static class Act4ContentGenerator
    {
        public const string DungeonId = "hollow_throne";
        public const string BossId = "hollow_sovereign";
        public const string CharmId = "sealkeepers_lantern";
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const string ItemsRoot = "Assets/Pachari/Data/Items";
        private const string FrontierArt = "Assets/Pachari/Resources/Pachari/Frontier";

        // Boss numbers, measured with the playtest tool at 100 fights each (level 99 fighter, divine potions).
        // The first version (147 attack every 3.45 seconds) was a cliff: one hit was often more than the auto-potion line (200 life),
        // so one point of attack moved melee from 75% to 10%. Now it makes smaller hits (about 160 each, every 1.2 seconds).
        // It is weak to melee and resists ranged: archers take less from every hit (the guard rules) so they needed that help, and still
        // win far more often than the others. Full level 95 crafted set with the diamond necklace (60 fights each): melee 58%, mage 53%, archer 100%.
        // Level 90 gear: melee 7%, mage 43%, archer 86%. Cloth and leather guard barely differs between tiers, so only melee drops much.
        public static int BossHealth = 8000, BossAttack = 132, BossArmour = 55, BossWard = 85;
        public static float BossInterval = 1.2f;
        public static CombatDamageType BossType = CombatDamageType.Magic, BossWeakness = CombatDamageType.Melee, BossResistance = CombatDamageType.Ranged;

        [MenuItem("Pachari/Generate Act 4 Content")]
        public static void Generate()
        {
            var db = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            db.ClearIndex();
            var items = db.AllItems.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());

            // The charm: a level 95 combat charm, a step above the Sunstone Pendant.
            string charmPath = $"{ItemsRoot}/{CharmId}.asset";
            var charm = AssetDatabase.LoadAssetAtPath<ItemDefinition>(charmPath);
            if (charm == null) { charm = ScriptableObject.CreateInstance<ItemDefinition>(); AssetDatabase.CreateAsset(charm, charmPath); }
            charm.EditorInitEquipment(CharmId, "Sealkeeper's Lantern", 9000, "combat", EquipmentSlot.Charm, 4 + 95 / 15, 3 + 95 / 20, 0);
            charm.EditorSetCombatStats(6, 5);
            charm.EditorSetRequiredSkillLevel(95);
            PaintedIcons.Assign(charm);
            EditorUtility.SetDirty(charm);

            string chestPath = $"{ItemsRoot}/{DungeonId}_chest.asset";
            var chest = AssetDatabase.LoadAssetAtPath<ItemDefinition>(chestPath);
            if (chest == null) { chest = ScriptableObject.CreateInstance<ItemDefinition>(); AssetDatabase.CreateAsset(chest, chestPath); }
            chest.EditorInit(DungeonId + "_chest", "Hollow Reliquary", 0);
            chest.EditorSetIcon(items["starfall_raid_chest"].Icon);
            EditorUtility.SetDirty(chest);

            var portrait = BossPortrait();
            var sentinel = db.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == "star_sentinel");
            var boss = new CombatEnemyDefinition(BossId, "The Hollow Sovereign", 99, BossHealth, BossAttack, BossArmour, BossWard,
                BossType, BossWeakness, BossResistance, BossInterval, 90000, portrait, null, true);
            var drops = new[]
            {
                new CombatDropDefinition(items["starfall_core"], 46, 4, 9), new CombatDropDefinition(items["ancient_dragon_scale"], 30, 3, 6),
                new CombatDropDefinition(items["worldheart_bar"], 16, 2, 4), new CombatDropDefinition(items["divine_health_potion"], 7, 1, 2),
                new CombatDropDefinition(items["solstice"], 1)
            };
            var waves = new[] { new DungeonWaveDefinition(sentinel, 3), new DungeonWaveDefinition(boss, 1) };
            var dungeon = new DungeonDefinition(DungeonId, "The Hollow Throne", 95,
                "Defeat The Hollow Sovereign to bank the Hollow Reliquary.", waves, drops, chest);

            db.EditorSetCombatContent(db.EditorCatalog.Where(i => i != null).Concat(new[] { charm, chest }).Distinct().ToList(), db.CombatAreas,
                db.Dungeons.Where(d => d.Id != DungeonId).Append(dungeon).ToList(), db.CombatBackdrop, db.DungeonBackdrop);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("Act 4 content generated.");
        }

        // A hooded figure on a throne with glowing eyes and the word TEMP across the front, 248 by 248 like the other bosses.
        private static Texture2D BossPortrait()
        {
            string path = $"{FrontierArt}/{BossId}.png";
            string full = Path.GetFullPath(path);
            if (!File.Exists(full))
            {
                const int size = 248;
                var pixels = new Color[size * size];
                Color robe = new(.17f, .14f, .26f), edge = new(.07f, .06f, .11f), glow = new(.98f, .86f, .45f), throne = new(.30f, .27f, .36f);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - 124f, dy = y;
                        bool seat = (Mathf.Abs(dx) <= 92f && y >= 20 && y <= 150 && (Mathf.Abs(dx) >= 70f || y >= 128)) || (Mathf.Abs(dx) <= 100f && y >= 8 && y <= 30);
                        bool body = y >= 24 && y <= 168 && Mathf.Abs(dx) <= 24f + (168f - y) * .28f;
                        bool head = (dx * dx) / (34f * 34f) + ((y - 190f) * (y - 190f)) / (40f * 40f) <= 1f;
                        bool crown = y >= 222 && y <= 238 && Mathf.Abs(dx) <= 38f && ((int)(dx + 40f) / 12) % 2 == 0;
                        Color c = Color.clear;
                        if (seat) c = throne;
                        if (body || head) c = robe;
                        if (crown) c = glow;
                        pixels[y * size + x] = c;
                    }
                foreach (float ex in new[] { 112f, 136f })
                    for (int y = 184; y < 194; y++) for (int x = (int)ex - 5; x < (int)ex + 5; x++) pixels[y * size + x] = glow;
                // A dark plate behind the word so it reads against the throne.
                for (int y = 62; y < 112; y++) for (int x = 66; x < 190; x++) pixels[y * size + x] = edge;
                var copy = (Color[])pixels.Clone();
                for (int y = 1; y < size - 1; y++)
                    for (int x = 1; x < size - 1; x++)
                        if (pixels[y * size + x].a == 0 && (pixels[y * size + x - 1].a > 0 || pixels[y * size + x + 1].a > 0 || pixels[(y - 1) * size + x].a > 0 || pixels[(y + 1) * size + x].a > 0))
                            copy[y * size + x] = edge;
                pixels = copy;
                string[][] font = {
                    new[] { "111", "010", "010", "010", "010" }, new[] { "111", "100", "110", "100", "111" },
                    new[] { "101", "111", "111", "101", "101" }, new[] { "111", "101", "111", "100", "100" } };
                for (int letter = 0; letter < 4; letter++)
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            if (font[letter][row][col] == '1')
                                for (int py = 0; py < 7; py++) for (int px = 0; px < 7; px++)
                                    pixels[(70 + (4 - row) * 7 + py) * size + 72 + letter * 28 + col * 7 + px] = Color.white;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.SetPixels(pixels);
                File.WriteAllBytes(full, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                string neighbour = Path.GetFullPath($"{FrontierArt}/astral_hydra.png.meta");
                string meta = File.ReadAllText(neighbour);
                int start = meta.IndexOf("guid: ", StringComparison.Ordinal) + 6, end = meta.IndexOf('\n', start);
                File.WriteAllText(full + ".meta", meta.Substring(0, start) + Guid.NewGuid().ToString("N") + meta.Substring(end));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
