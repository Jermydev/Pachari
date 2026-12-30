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
    /// The raid gear and shards (who gives what is in RaidCatalog). The boss and trophy pictures are painted files in
    /// Resources/Pachari/Raids. Safe to run again: it only sets its own items. Each weapon makes a player about 8 to 12% stronger
    /// than the crafted one of its level (RaidBalanceTests measures it).
    /// </summary>
    public static class RaidContentGenerator
    {
        private const string ShardFolder = "Assets/Pachari/Data/Items/Raids";
        private const string GearFolder = "Assets/Pachari/Data/Equipment";

        private static readonly (string id, string name, int value)[] Shards =
        {
            ("mirejaw_shard", "Mirejaw Shard", 20), ("tidemother_shard", "Tidemother Shard", 45),
            ("galeshriek_shard", "Galeshriek Shard", 62),
            ("cinderhorn_shard", "Cinderhorn Shard", 80), ("nightmaw_shard", "Nightmaw Shard", 130),
            ("duskwyrm_shard", "Duskwyrm Shard", 165),
        };

        // Id, name, skill it is worn for, level, power, guard, XP %, speed %, potion use %. A weapon has the XP and speed of the found weapons
        // of the dungeons (4 + level / 15 and 3 + level / 20), and no raid weapon is weaker than one of its kind that a player gets alone up to its level.
        // Shields and charms have those of the crafted piece of that level.
        public static readonly (string id, string name, string skill, int level, int power, int guard, int xp, int speed, int potion)[] Gear =
        {
            ("mirejaw_cleaver", "Mirejaw Cleaver", "melee", 30, 21, 0, 6, 4, 0),
            ("mirejaw_bow", "Mirejaw Bow", "ranged", 30, 19, 0, 6, 4, 0),
            ("mirejaw_staff", "Mirejaw Staff", "magic", 30, 20, 0, 6, 4, 0),
            ("mirejaw_shield", "Mirejaw Shield", "defence", 30, 0, 10, 3, 3, 0),
            ("tidemother_sabre", "Tidemother Saber", "melee", 50, 28, 0, 7, 5, 0),
            ("tidemother_bow", "Tidemother Bow", "ranged", 50, 31, 0, 7, 5, 0),
            ("tidemother_staff", "Tidemother Staff", "magic", 50, 32, 0, 7, 5, 0),
            ("tidemother_charm", "Tidemother Charm", "combat", 50, 16, 17, 2, 0, 3),
            ("galeshriek_spear", "Galeshriek Spear", "melee", 60, 36, 0, 8, 6, 0),
            ("galeshriek_bow", "Galeshriek Bow", "ranged", 60, 33, 0, 8, 6, 0),
            ("galeshriek_staff", "Galeshriek Staff", "magic", 60, 36, 0, 8, 6, 0),
            ("galeshriek_shield", "Galeshriek Shield", "defence", 60, 0, 25, 4, 3, 0),
            ("cinderhorn_greatsword", "Cinderhorn Greatsword", "melee", 70, 40, 0, 8, 6, 0),
            ("cinderhorn_bow", "Cinderhorn Bow", "ranged", 70, 36, 0, 8, 6, 0),
            ("cinderhorn_staff", "Cinderhorn Staff", "magic", 70, 42, 0, 8, 6, 0),
            ("cinderhorn_shield", "Cinderhorn Shield", "defence", 70, 0, 31, 5, 3, 0),
            ("nightmaw_blade", "Nightmaw Blade", "melee", 90, 54, 0, 10, 7, 0),
            ("nightmaw_bow", "Nightmaw Bow", "ranged", 90, 42, 0, 10, 7, 0),
            ("nightmaw_staff", "Nightmaw Staff", "magic", 90, 53, 0, 10, 7, 0),
            ("nightmaw_charm", "Nightmaw Charm", "combat", 90, 38, 38, 4, 0, 6),
            ("duskwyrm_greatsword", "Duskwyrm Greatsword", "melee", 99, 58, 0, 10, 7, 0),
            ("duskwyrm_bow", "Duskwyrm Bow", "ranged", 99, 44, 0, 10, 7, 0),
            ("duskwyrm_staff", "Duskwyrm Staff", "magic", 99, 58, 0, 10, 7, 0),
            ("duskwyrm_shield", "Duskwyrm Shield", "defence", 99, 0, 50, 6, 3, 0),
            // The second weapons, so that every kind has its rare and legendary ones.
            ("mirejaw_greatsword", "Mirejaw Greatsword", "melee", 30, 21, 0, 6, 4, 0),
            ("mirejaw_crossbow", "Mirejaw Crossbow", "ranged", 30, 20, 0, 6, 4, 0),
            ("tidemother_wand", "Tidemother Wand", "magic", 50, 32, 0, 7, 5, 0),
            ("tidemother_shield", "Tidemother Shield", "defence", 50, 0, 18, 4, 3, 0),
            ("tidemother_maul", "Tidemother Anchor", "melee", 50, 28, 0, 7, 5, 0), // waits behind NewMauls
            ("galeshriek_crossbow", "Galeshriek Crossbow", "ranged", 60, 33, 0, 8, 6, 0),
            ("galeshriek_wand", "Galeshriek Wand", "magic", 60, 36, 0, 8, 6, 0),
            ("cinderhorn_spear", "Cinderhorn Spear", "melee", 70, 45, 0, 8, 6, 0),
            ("cinderhorn_crossbow", "Cinderhorn Crossbow", "ranged", 70, 37, 0, 8, 6, 0),
            ("nightmaw_crossbow", "Nightmaw Crossbow", "ranged", 90, 43, 0, 10, 7, 0),
            ("nightmaw_shield", "Nightmaw Shield", "defence", 90, 0, 40, 6, 3, 0),
            ("duskwyrm_spear", "Duskwyrm Spear", "melee", 99, 64, 0, 10, 7, 0),
            ("duskwyrm_crossbow", "Duskwyrm Crossbow", "ranged", 99, 45, 0, 10, 7, 0),
            ("duskwyrm_wand", "Duskwyrm Wand", "magic", 99, 58, 0, 10, 7, 0),
        };

        [MenuItem("Pachari/Refresh Raid Gear and Pictures")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            var items = database.EditorCatalog.Where(i => i != null).ToList();
            ItemDefinition Asset(string folder, string id, string name)
            {
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{folder}/{name}.asset");
                if (item == null) AssetDatabase.CreateAsset(item = ScriptableObject.CreateInstance<ItemDefinition>(), $"{folder}/{name}.asset");
                if (!items.Contains(item)) items.Add(item);
                return item;
            }
            foreach (var (id, name, value) in Shards)
            {
                var shard = Asset(ShardFolder, id, name);
                shard.EditorInit(id, name, value);
                PaintedIcons.Assign(shard);
            }
            foreach (var piece in Gear)
            {
                var item = Asset($"{GearFolder}/{piece.skill}", piece.id, piece.name);
                // Sells for what its shards sell for, so making gear never prints gold.
                int value = Shards.First(s => s.id == piece.id.Split('_')[0] + "_shard").value * RaidCatalog.ShardsForGear;
                item.EditorInitEquipment(piece.id, piece.name, value, piece.skill,
                    piece.skill == "combat" ? EquipmentSlot.Charm : EquipmentSlot.Tool, piece.xp, piece.speed, 0);
                item.EditorSetRequiredSkillLevel(piece.level);
                item.EditorSetCombatStats(piece.power, piece.guard);
                var potion = new SerializedObject(item);
                potion.FindProperty("autoPotionThresholdBonus").intValue = piece.potion;
                potion.ApplyModifiedPropertiesWithoutUndo();
                if (!PaintedIcons.Assign(item)) throw new System.InvalidOperationException("No painted icon for " + piece.id);
                EditorUtility.SetDirty(item);
            }
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
        }
    }
}
