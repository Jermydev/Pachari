using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Adds the monster hunter's two charms and the three theme dungeons on top of what is already there (it never rebuilds
    /// anything else): The Clockmaker's Cellar, The Frostbound Crypt and the Temple of the Buried Sun, with their enemies,
    /// chests and weapons. Safe to run again. If FrontierContentGenerator is ever run whole it rewrites the dungeon list, so
    /// run this one after it. All pictures are painted files.
    /// </summary>
    public static class FightContentGenerator
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const string ItemsRoot = "Assets/Pachari/Data/Items";
        private const string FrontierArt = "Assets/Pachari/Resources/Pachari/Frontier";
        public static readonly string[] DungeonIds = { "clockwork_cellar", "frostbound_crypt", "buried_sun" };

        private static SkillDatabase db;
        private static Dictionary<string, ItemDefinition> items;
        private static List<ItemDefinition> added;

        [MenuItem("Pachari/Generate Fight Content")]
        public static void Generate()
        {
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            db.ClearIndex();
            items = db.AllItems.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First());
            added = new List<ItemDefinition>();

            // The hunter's charms: between the crafted necklaces of their level, with a little more gold from enemies.
            Charm("hunters_compass", "Garrick's Compass", 2000, 30, 10, 5);
            Charm("trophy_necklace", "Garrick's Trophy Necklace", 6000, 70, 20, 10);

            const CombatDamageType Melee = CombatDamageType.Melee, Ranged = CombatDamageType.Ranged, Magic = CombatDamageType.Magic, Fire = CombatDamageType.Fire, Earth = CombatDamageType.Earth;
            var dungeons = new[]
            {
                new DungeonDefinition("clockwork_cellar", "The Clockmaker's Cellar", 45, "Defeat Old Tock, the Clock King to win the Clockmaker's Strongbox.", new[]
                    {
                        new DungeonWaveDefinition(Foe("windup_mouse", "Wind-up Mouse", 42, 225, 15, 8, 6, Melee, Magic, 2.6f, 500), 2),
                        new DungeonWaveDefinition(Foe("tin_soldier", "Tin Soldier", 44, 265, 18, 11, 5, Ranged, Magic, 3.2f, 560), 2),
                        new DungeonWaveDefinition(Foe("cuckoo_sentry", "Cuckoo Sentry", 46, 290, 17, 7, 9, Ranged, Melee, 2.9f, 600), 1),
                        new DungeonWaveDefinition(Foe("music_box_dancer", "Music Box Dancer", 48, 300, 19, 6, 11, Magic, Ranged, 3.1f, 640), 1),
                        new DungeonWaveDefinition(Foe("clock_king", "Old Tock, the Clock King", 52, 700, 20, 11, 8, Melee, Magic, 3.7f, 1620, true), 1)
                    },
                    Loot(("dungeon_coins", 39, 4, 9), ("silver_bar", 30, 3, 6), ("stormglass_shard", 15, 2, 4), ("large_health_potion", 7, 1, 2),
                        Weapon("mainspring_sabre", "Tock's Mainspring Saber", 3600, "melee", 45, 22), Weapon("coilspring_bow", "Coilspring Bow", 3600, "ranged", 45, 21),
                        Weapon("pendulum_staff", "Pendulum Staff", 3600, "magic", 45, 21)), Chest("clockwork_cellar_chest", "Clockmaker's Strongbox")),

                new DungeonDefinition("frostbound_crypt", "The Frostbound Crypt", 65, "Defeat Hroth, the Winter King to win the Frozen Coffer.", new[]
                    {
                        new DungeonWaveDefinition(Foe("snow_shade", "Snow Shade", 62, 385, 24, 8, 17, Magic, Ranged, 3.0f, 900), 2),
                        new DungeonWaveDefinition(Foe("frozen_squire", "Frozen Squire", 64, 410, 23, 17, 9, Melee, Magic, 3.3f, 950), 1),
                        new DungeonWaveDefinition(Foe("icebone_archer", "Icebone Archer", 66, 400, 25, 11, 12, Ranged, Melee, 3.0f, 1000), 1),
                        new DungeonWaveDefinition(Foe("glacier_golem", "Glacier Golem", 70, 470, 27, 20, 8, Melee, Ranged, 3.9f, 1080), 1),
                        new DungeonWaveDefinition(Foe("winter_king", "Hroth, the Winter King", 74, 1020, 31, 14, 15, Earth, Melee, 3.8f, 2700, true), 1)
                    },
                    Loot(("cobalt_bar", 39, 4, 9), ("moonpetal_elixir", 30, 3, 6), ("starfall_core", 15, 2, 4), ("ancient_dragon_scale", 7, 1, 2),
                        Weapon("winterbite", "Hroth's Winter Axe", 6400, "melee", 65, 32), Weapon("whitewind_bow", "Whitewind Bow", 6400, "ranged", 65, 28),
                        Weapon("rime_crosier", "Rime Crosier", 6400, "magic", 65, 29)), Chest("frostbound_crypt_chest", "Frozen Coffer")),

                new DungeonDefinition("buried_sun", "Temple of the Buried Sun", 88, "Defeat Neferis, the Buried Sun to win the Sun Queen's Casket.", new[]
                    {
                        new DungeonWaveDefinition(Foe("sun_scarab", "Sun Scarab", 84, 540, 32, 18, 14, Melee, Ranged, 2.9f, 1500), 2),
                        new DungeonWaveDefinition(Foe("dune_viper", "Dune Viper", 86, 560, 34, 14, 17, Ranged, Melee, 3.0f, 1580), 1),
                        new DungeonWaveDefinition(Foe("linen_guardian", "Linen Guardian", 89, 620, 34, 20, 15, Melee, Magic, 3.7f, 1680), 1),
                        new DungeonWaveDefinition(Foe("jackal_lancer", "Jackal Lancer", 92, 620, 36, 19, 18, Melee, Ranged, 3.2f, 1780), 1),
                        new DungeonWaveDefinition(Foe("sun_queen", "Neferis, the Buried Sun", 97, 1270, 41, 16, 19, Fire, Magic, 4.0f, 4300, true), 1)
                    },
                    Loot(("starmetal_bar", 39, 4, 9), ("rift_silk", 30, 3, 6), ("phoenix_feather", 15, 2, 4), ("divine_health_potion", 7, 1, 2),
                        Weapon("sunfang_khopesh", "Sunfang Khopesh", 12000, "melee", 88, 43), Weapon("dunewind_bow", "Dunewind Bow", 12000, "ranged", 88, 33),
                        Weapon("sun_scepter", "Scepter of the Buried Sun", 12000, "magic", 88, 35)), Chest("buried_sun_chest", "Sun Queen's Casket"))
            };

            db.EditorSetCombatContent(db.EditorCatalog.Where(i => i != null).Concat(added).Distinct().ToList(), db.CombatAreas,
                db.Dungeons.Where(d => !DungeonIds.Contains(d.Id)).Concat(dungeons).OrderBy(d => d.RecommendedLevel).ToList(), db.CombatBackdrop, db.DungeonBackdrop);
            ChestWeaponsGenerator.Apply(db);
            EditorUtility.SetDirty(db);
            ItemTexts.Apply(db); // the story's texts, which no generator writes itself
            AssetDatabase.SaveAssets();
            Debug.Log("Fight content generated.");
        }

        private static ItemDefinition Item(string id, Action<ItemDefinition> fill)
        {
            string path = $"{ItemsRoot}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null) { item = ScriptableObject.CreateInstance<ItemDefinition>(); AssetDatabase.CreateAsset(item, path); }
            fill(item);
            if (!PaintedIcons.Assign(item)) throw new InvalidOperationException("No painted icon for " + id);
            EditorUtility.SetDirty(item);
            items[id] = item;
            added.Add(item);
            return item;
        }

        private static ItemDefinition Chest(string id, string name) => Item(id, i => i.EditorInit(id, name, 0));

        private static (ItemDefinition item, int percent, int from, int to) Weapon(string id, string name, int value, string style, int level, int power) => (Item(id, i =>
        {
            i.EditorInitEquipment(id, name, value, style, EquipmentSlot.Tool, 4 + level / 15, 3 + level / 20, 0);
            i.EditorSetCombatStats(power, 0);
            i.EditorSetRequiredSkillLevel(level);
        }), 3, 1, 1);

        private static void Charm(string id, string name, int value, int level, int power, int goldPercent) => Item(id, i =>
        {
            i.EditorInitEquipment(id, name, value, "combat", EquipmentSlot.Charm, 0, 0, 0);
            i.EditorSetCombatStats(power, power);
            i.EditorSetRequiredSkillLevel(level);
            i.EditorSetGear(GearRarity.None, "", new[] { new GearPerkAmount(GearPerk.EnemyGold, goldPercent) });
        });

        private static CombatDropDefinition[] Loot((string id, int percent, int from, int to) a, (string id, int percent, int from, int to) b,
            (string id, int percent, int from, int to) c, (string id, int percent, int from, int to) d, params (ItemDefinition item, int percent, int from, int to)[] weapons) =>
            new[] { a, b, c, d }.Select(x => (item: items[x.id], x.percent, x.from, x.to)).Concat(weapons)
                .Select(x => new CombatDropDefinition(x.item, x.percent, x.from, x.to)).ToArray();

        private static CombatEnemyDefinition Foe(string id, string name, int level, int health, int attack, int armour, int ward,
            CombatDamageType type, CombatDamageType weakness, float interval, int xp, bool boss = false) =>
            new(id, name, level, health, attack, armour, ward, type, weakness, type, interval, xp,
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{FrontierArt}/{id}.png") ?? throw new InvalidOperationException("Missing picture: " + id), null, boss);
    }
}
