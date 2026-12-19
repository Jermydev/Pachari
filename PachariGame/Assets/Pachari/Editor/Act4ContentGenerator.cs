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
    /// The boss picture and the charm icon are painted files.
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

        // The painted picture (1024 px) is a file in Resources/Pachari/Frontier; nothing is drawn here any more.
        private static Texture2D BossPortrait() =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{FrontierArt}/{BossId}.png");
    }
}
