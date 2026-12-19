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
    /// The raid gear and shards (who gives what is in RaidCatalog), and the placeholder pictures of the bosses and
    /// their trophies. Safe to run again: it only sets its own items. Each weapon makes a player about 8 to 12% stronger
    /// than the crafted one of its level (RaidBalanceTests measures it).
    /// </summary>
    public static class RaidContentGenerator
    {
        public static readonly Color Mire = new(.42f, .55f, .30f), Tide = new(.30f, .60f, .70f),
            Cinder = new(.82f, .42f, .22f), Night = new(.48f, .38f, .68f), Stone = new(.60f, .58f, .54f);

        private const string ShardFolder = "Assets/Pachari/Data/Items/Raids";
        private const string GearFolder = "Assets/Pachari/Data/Equipment";
        private const string PictureFolder = "Assets/Pachari/Resources/Pachari/Raids";
        private const string NeighbourPicture = "Assets/Pachari/Resources/Pachari/Frontier/ancient_dragon.png";

        private static readonly (string id, string name, int value)[] Shards =
        {
            ("mirejaw_shard", "Mirejaw Shard", 20), ("tidemother_shard", "Tidemother Shard", 45),
            ("cinderhorn_shard", "Cinderhorn Shard", 80), ("nightmaw_shard", "Nightmaw Shard", 130),
        };

        // Id, name, skill it is worn for, level, power, guard, XP %, speed %, potion use %. XP and speed are those of
        // the crafted piece of that level, so the gain is all in the power and guard.
        private static readonly (string id, string name, string skill, int level, int power, int guard, int xp, int speed, int potion)[] Gear =
        {
            ("mirejaw_cleaver", "Mirejaw Cleaver", "melee", 30, 18, 0, 2, 2, 0),
            ("mirejaw_bow", "Mirejaw Bow", "ranged", 30, 15, 0, 2, 1, 0),
            ("mirejaw_staff", "Mirejaw Staff", "magic", 30, 16, 0, 2, 1, 0),
            ("mirejaw_shield", "Mirejaw Shield", "defence", 30, 0, 9, 3, 3, 0),
            ("tidemother_sabre", "Tidemother Sabre", "melee", 50, 24, 0, 3, 2, 0),
            ("tidemother_bow", "Tidemother Bow", "ranged", 50, 22, 0, 3, 2, 0),
            ("tidemother_staff", "Tidemother Staff", "magic", 50, 23, 0, 3, 3, 0),
            ("tidemother_charm", "Tidemother Charm", "combat", 50, 16, 17, 2, 0, 3),
            ("cinderhorn_greatsword", "Cinderhorn Greatsword", "melee", 70, 34, 0, 4, 3, 0),
            ("cinderhorn_bow", "Cinderhorn Bow", "ranged", 70, 29, 0, 3, 2, 0),
            ("cinderhorn_staff", "Cinderhorn Staff", "magic", 70, 31, 0, 3, 2, 0),
            ("cinderhorn_shield", "Cinderhorn Shield", "defence", 70, 0, 28, 5, 3, 0),
            ("nightmaw_blade", "Nightmaw Blade", "melee", 90, 44, 0, 4, 3, 0),
            ("nightmaw_bow", "Nightmaw Bow", "ranged", 90, 34, 0, 4, 3, 0),
            ("nightmaw_staff", "Nightmaw Staff", "magic", 90, 36, 0, 4, 3, 0),
            ("nightmaw_charm", "Nightmaw Charm", "combat", 90, 38, 38, 4, 0, 6),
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
                TempArt.Ensure(shard);
            }
            foreach (var piece in Gear)
            {
                var item = Asset($"{GearFolder}/{piece.skill}", piece.id, piece.name);
                // Sells for what its shards sell for, so making gear never prints gold.
                int value = Shards.First(s => s.id == RaidCatalog.ForGear(piece.id).ShardId).value * RaidCatalog.ShardsForGear;
                item.EditorInitEquipment(piece.id, piece.name, value, piece.skill,
                    piece.skill == "combat" ? EquipmentSlot.Charm : EquipmentSlot.Tool, piece.xp, piece.speed, 0);
                item.EditorSetRequiredSkillLevel(piece.level);
                item.EditorSetCombatStats(piece.power, piece.guard);
                var potion = new SerializedObject(item);
                potion.FindProperty("autoPotionThresholdBonus").intValue = piece.potion;
                potion.ApplyModifiedPropertiesWithoutUndo();
                TempArt.Ensure(item);
                EditorUtility.SetDirty(item);
            }
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
            DrawPictures();
        }

        // Placeholder pictures ---------------------------------------------------------------------

        private static void DrawPictures()
        {
            if (!AssetDatabase.IsValidFolder(PictureFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(PictureFolder).Replace('\\', '/'), Path.GetFileName(PictureFolder));
            foreach (var (boss, color) in new[]
                     {
                         ("mirejaw", Mire), ("tidemother", Tide), ("cinderhorn", Cinder), ("nightmaw", Night), (RaidCatalog.Giant.Id, Stone)
                     })
            {
                // 64 pixels drawn large, the size of the enemies' pictures; the trophy is a plaque with the same head.
                TempArt.SavePicture($"{PictureFolder}/{boss}.png", NeighbourPicture, 64, 4, color, (x, y) => IsHead(boss, x - 31.5f, y - 38f));
                TempArt.SavePicture($"{PictureFolder}/trophy_{boss}.png", NeighbourPicture, 64, 2, color, (x, y) =>
                {
                    float dx = x - 31.5f, dy = y - 38f;
                    bool plaque = Mathf.Abs(dx) <= 26f - Mathf.Max(0, -dy - 4f) * .8f && dy is >= -23f and <= 23f;
                    return plaque && !(IsHead(boss, dx * 1.7f, dy * 1.7f) ^ IsHead(boss, dx * 1.45f, dy * 1.45f));
                });
            }
        }

        // Flat heads, up to 24 pixels around the middle, with holes for the eyes.
        private static bool IsHead(string boss, float dx, float dy)
        {
            float side = Mathf.Abs(dx);
            bool eye = (side - 8f) * (side - 8f) + (dy - 4f) * (dy - 4f) <= 7f;
            if (eye) return false;
            bool round = dx * dx / 400f + dy * dy / 300f <= 1f;
            switch (boss)
            {
                case "mirejaw": // a wide jaw with teeth
                    return (dx * dx / 570f + (dy - 2f) * (dy - 2f) / 210f <= 1f && !(dy is < -2f and > -6f && side <= 18f && (int)(side / 3f) % 2 == 0));
                case "tidemother": // a crown of three waves
                    return round || (dy is >= 8f and <= 23f && Mathf.Abs(Mathf.Repeat(dx + 8f, 16f) - 8f) <= (23f - dy) * .5f && side <= 20f);
                case "cinderhorn": // two big horns
                    return dx * dx / 260f + dy * dy / 320f <= 1f || (dy >= 2f && dy <= 23f && Mathf.Abs(side - 14f - (dy - 2f) * .35f) <= (23f - dy) * .28f);
                case "nightmaw": // pointed ears and an open mouth
                    return (round || (dy >= 8f && dy <= 23f && Mathf.Abs(side - 13f) <= (23f - dy) * .45f)) && !(dx * dx / 90f + (dy + 8f) * (dy + 8f) / 22f <= 1f);
                default: // a square block of stone
                    return side <= 21f && Mathf.Abs(dy) <= 19f && !(dy is < -7f and > -10f && side <= 11f);
            }
        }
    }
}
