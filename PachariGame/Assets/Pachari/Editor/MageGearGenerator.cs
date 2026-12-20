using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// The mage's one handed side: a wand at every step where there is a staff, and ten spell books for the other hand.
    /// Wands are carved in Woodworking from the same logs as the staff of that level, books are bound in Weaving from cloth
    /// and leather. Safe to run again: it only sets its own items and recipes. What a wand and a book do in a fight is in
    /// MageWeapons, and MageWeaponTests measures that the two together are worth the staff.
    /// </summary>
    public static class MageGearGenerator
    {
        // The power of each wand; everything else (logs, level, price, small bonuses) comes from the staff of the same wood.
        private static readonly (string wood, string staffRecipe, int power)[] Wands =
        {
            ("Pine", "woodworking.pine_staff", 1), ("Birch", "woodworking.ashen_staff", 5), ("Oak", "woodworking.oak_staff", 8),
            ("Yew", "woodworking.yew_staff", 10), ("Maple", "woodworking.maple_staff", 13), ("Ash", "woodworking.ash_staff", 15),
            ("Redwood", "woodworking.redwood_staff", 16), ("Cedar", "woodworking.cedar_staff", 19), ("Ironwood", "woodworking.ironwood_staff", 21),
            ("Elderwood", "woodworking.elderwood_staff", 23), ("Starwood", "woodworking.starwood_staff", 26),
        };

        // Name, level, power, the cloth of its pages, the leather of its cover and what it looks like.
        private static readonly (string name, int level, int power, string cloth, string leather, string text)[] Books =
        {
            ("Apprentice Spell Book", 1, 2, "cotton_cloth", "chicken_leather", "Half of the pages are doodles. The other half is magic."),
            ("Book of Sparks", 10, 4, "linen_cloth", "pig_leather", "It crackles when you turn a page too fast."),
            ("Frostbound Tome", 20, 6, "hemp_cloth", "cow_leather", "The clasp is ice and never melts."),
            ("Book of Whispering Winds", 30, 8, "silk_cloth", "deer_leather", "Leave it open and it reads itself aloud."),
            ("Emberscript Tome", 40, 10, "frostlace_cloth", "fox_leather", "The letters glow like coals in the dark."),
            ("Tome of the Deep Tide", 50, 12, "moonweave_cloth", "bear_leather", "Always a little damp. The words come and go with the tide."),
            ("Book of Thorns", 60, 14, "stormweave_cloth", "eagle_leather", "Hold it with care. It holds you back."),
            ("Stormcaller Codex", 70, 16, "spidersilk_cloth", "moose_leather", "Thunder answers each time it is opened."),
            ("Voidbound Grimoire", 85, 19, "starsilk_cloth", "manticore_leather", "The last page is missing, and it misses you too."),
            ("Worldheart Codex", 95, 22, "worldweave_cloth", "thunderbird_leather", "It beats softly, like a heart."),
        };

        private const string GearFolder = "Assets/Pachari/Data/Equipment/magic", ActionFolder = "Assets/Pachari/Data/Actions";
        public const string BookCategory = "Spell Books";
        public static string BookId(string name) => name.ToLowerInvariant().Replace(' ', '_');
        public static IEnumerable<(string id, int level)> AllBooks => Books.Select(b => (BookId(b.name), b.level));

        [MenuItem("Pachari/Refresh Wands and Spell Books")]
        public static void Refresh()
        {
            Apply(AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            AssetDatabase.SaveAssets();
        }

        public static void Apply(SkillDatabase database)
        {
            database.ClearIndex();
            SkillDefinition woodworking = database.Get("woodworking"), weaving = database.Get("weaving");
            foreach (var (wood, staffRecipe, power) in Wands)
            {
                var recipe = database.FindAction(staffRecipe);
                var staff = recipe.Item;
                string id = $"{wood.ToLowerInvariant()}_wand", name = wood == "Ash" ? "Ashen Wand" : $"{wood} Wand";
                var wand = Asset<ItemDefinition>(GearFolder, name);
                wand.EditorInitEquipment(id, name, staff.BaseValue, "magic", EquipmentSlot.Tool, staff.SkillXpBonusPercent, staff.ActionSpeedBonusPercent, 0);
                wand.EditorSetRequiredSkillLevel(staff.RequiredSkillLevel);
                wand.EditorSetCombatStats(power, 0);
                Finish(database, wand);
                var carve = Asset<SkillAction>(ActionFolder + "/Woodworking", $"Carve {wood} Wand");
                carve.EditorInit($"woodworking.{id}", $"Carve {name}", woodworking, recipe.RequiredLevel, recipe.Duration, Written(recipe), wand);
                carve.EditorSetRecipe(recipe.Ingredients);
                carve.EditorSetCategory("Wands");
                EditorUtility.SetDirty(carve);
                AddRecipe(woodworking, carve);
            }
            foreach (var (name, level, power, cloth, leather, text) in Books)
            {
                string id = BookId(name);
                ItemDefinition pages = database.FindItem(cloth), cover = database.FindItem(leather);
                var ingredients = new[] { new RecipeIngredient(pages, 2), new RecipeIngredient(cover, 1) };
                var book = Asset<ItemDefinition>(GearFolder, name);
                int value = Mathf.RoundToInt(ingredients.Sum(i => i.item.BaseValue * i.quantity) * 1.15f) + 1;
                book.EditorInitEquipment(id, name, value, "magic", EquipmentSlot.Book, 1 + level / 30, 0, 0);
                book.EditorSetRequiredSkillLevel(level);
                book.EditorSetCombatStats(power, 0);
                book.EditorSetDescription(text);
                Finish(database, book);
                // Pays like a pair of shoes from the same cloth.
                var shoes = database.FindAction($"weaving.{cloth}_shoes");
                var bind = Asset<SkillAction>(ActionFolder + "/Weaving", $"Bind {name}");
                bind.EditorInit($"weaving.{id}", $"Bind {name}", weaving, level, shoes.Duration, Written(shoes), book);
                bind.EditorSetRecipe(ingredients);
                bind.EditorSetCategory(BookCategory);
                EditorUtility.SetDirty(bind);
                AddRecipe(weaving, bind);
            }
            database.ClearIndex();
        }

        // The XP as written in the recipe, before the curve and the pace are applied.
        private static int Written(SkillAction action) => new SerializedObject(action).FindProperty("xp").intValue;

        private static T Asset<T>(string folder, string name) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) AssetDatabase.CreateAsset(asset = ScriptableObject.CreateInstance<T>(), path);
            return asset;
        }

        private static void Finish(SkillDatabase database, ItemDefinition item)
        {
            PaintedIcons.Assign(item);
            EditorUtility.SetDirty(item);
            var items = database.EditorCatalog.Where(i => i != null).ToList();
            if (items.Contains(item)) return;
            items.Add(item);
            database.EditorSetCombatContent(items, database.CombatAreas, database.Dungeons, database.CombatBackdrop, database.DungeonBackdrop);
        }

        // Beside the others of its kind, in the order of their level.
        private static void AddRecipe(SkillDefinition skill, SkillAction recipe)
        {
            var actions = skill.Actions.Where(a => a != null && a != recipe).ToList();
            int at = actions.FindLastIndex(a => a.Category == recipe.Category && a.RequiredLevel <= recipe.RequiredLevel);
            if (at < 0) at = actions.FindIndex(a => a.Category == recipe.Category) is >= 0 and var first ? first - 1 : actions.Count - 1;
            actions.Insert(at + 1, recipe);
            if (actions.SequenceEqual(skill.Actions)) return;
            skill.EditorSetActions(actions);
            EditorUtility.SetDirty(skill);
        }
    }
}
