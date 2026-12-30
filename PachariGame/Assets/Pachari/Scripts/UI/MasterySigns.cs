using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// The picture of each bonus the player can choose in the Mastery window, all in this one place. A painted one only has to be put
    /// into Resources/Pachari/Mastery under the name below. Until it is there, a picture that the game already has stands in for it.
    /// </summary>
    public static class MasterySigns
    {
        public const string Folder = "Pachari/Mastery/";
        /// <summary>A step of the road where the player has not chosen yet.</summary>
        public static Texture2D YourChoice => Resources.Load<Texture2D>(Folder + "your_choice");

        /// <summary>The bonus by its name, the name of its painted sign, and the picture that stands in for it. No two of one skill are the same.</summary>
        private static readonly Dictionary<string, (string sign, string standIn)> Signs = new()
        {
            ["Quick Hands"] = ("quick_hands", "item:hawk_feather"), ["Full Baskets"] = ("full_baskets", "item:meadow_keeper_basket"),
            ["Nothing Wasted"] = ("nothing_wasted", "item:coal"), ["Full Shelves"] = ("full_shelves", "event:leftover_stock"),
            ["Watchful Eye"] = ("watchful_eye", "special:aimed_shot"), ["Rich Soil"] = ("rich_soil", "item:plant_food"),
            ["Good Student"] = ("good_student", "item:apprentice_spell_book"), ["Good Trader"] = ("good_trader", "item:old_coin"),
            ["Second Wind"] = ("second_wind", "special:second_wind"), ["Deep Focus"] = ("deep_focus", "item:candle_cap"),
        };

        // The material that a craft saves with "Nothing Wasted"; Smithing keeps the coal.
        private static readonly Dictionary<string, string> Materials = new()
        {
            ["woodworking"] = "item:oak_logs", ["cooking"] = "item:wheat", ["alchemy"] = "item:mint", ["leatherworking"] = "item:cow_leather", ["weaving"] = "item:cotton_thread",
            ["runecarving"] = "item:quartz",
        };

        public static Texture2D Of(MasteryOption option, string skillId, SkillDatabase database) =>
            option == null ? null : Named(option.Name, database, option.Perk == GearPerk.Save && Materials.TryGetValue(skillId ?? "", out string material) ? material : null);

        /// <summary>The picture beside a bonus that a step gives without a choice.</summary>
        public static Texture2D Of(GearPerk perk, SkillDatabase database) =>
            Named(perk switch { GearPerk.Speed => "Quick Hands", GearPerk.Yield => "Full Baskets", GearPerk.EnemyGold => "Good Trader", _ => "Good Student" }, database);

        /// <summary>The picture of a sum in the list of bonuses. What only a choice can give has the sign of the one that was taken, as on the road.</summary>
        public static Texture2D Of(GearPerk perk, string skillId, MasteryChoices choices, SkillDatabase database)
        {
            var taken = perk is GearPerk.Xp or GearPerk.Speed or GearPerk.Yield or GearPerk.EnemyGold ? null
                : MasteryChoiceCatalog.ForSkill(skillId).Select(c => c.Option(choices.PickOf(c))).FirstOrDefault(o => o?.Perk == perk);
            return taken != null ? Of(taken, skillId, database) : Of(perk, database);
        }

        private static Texture2D Named(string name, SkillDatabase database, string standIn = null) =>
            Signs.TryGetValue(name, out var sign) ? Resources.Load<Texture2D>(Folder + sign.sign) ?? BossRuleCard.PictureOf(database, standIn ?? sign.standIn) : null;
    }

    /// <summary>
    /// The pictures along the road of a skill, no two the same. A title shows its badge and a dye its cloth. The other steps show something
    /// the skill makes, finds or fights with at about that level, so they rise with it; the end of the road has the best of all.
    /// They come from the skill's own actions and gear, so they stay right when those change.
    /// </summary>
    public static class MasteryPictures
    {
        private static readonly Dictionary<string, Dictionary<int, Texture2D>> Known = new();
        private static SkillDatabase knownFor;

        /// <summary>The picture of a step, or null for one with a choice: that shows a question mark, and then what was chosen (MasterySigns).</summary>
        public static Texture2D Of(SkillDatabase database, MasteryStep step)
        {
            if (database == null || step == null) return null;
            if (knownFor != database) { Known.Clear(); knownFor = database; }
            if (!Known.TryGetValue(step.SkillId, out var road)) Known[step.SkillId] = road = Build(database, step.SkillId);
            return road.TryGetValue(step.Level, out var picture) ? picture : null;
        }

        private static Dictionary<int, Texture2D> Build(SkillDatabase database, string skillId)
        {
            var road = new Dictionary<int, Texture2D>();
            var steps = MasteryRoad.For(database, skillId);
            var titles = TitleCatalog.For(database);
            // What is on the road for sure, or can come onto it with a choice.
            var used = new HashSet<Texture2D>();
            foreach (var choice in MasteryChoiceCatalog.ForSkill(skillId)) { used.Add(MasterySigns.Of(choice.First, skillId, database)); used.Add(MasterySigns.Of(choice.Second, skillId, database)); }
            var last = steps.LastOrDefault();
            foreach (var step in steps)
            {
                if (step == last || step.Choice != null) continue;
                var picture = Wardrobe.Find(step.Goal?.LookId) is { } dye ? ClothOf(dye, database) : MainScreenController.TitlePicture(titles.Find(step.Goal?.TitleId), database);
                if (picture != null && used.Add(picture)) road[step.Level] = picture;
            }

            var things = ThingsOf(database, skillId).Where(t => t.item?.Icon != null).ToList();
            void Take(int stepLevel, IEnumerable<(int level, ItemDefinition item, bool typical)> from)
            {
                if (from.FirstOrDefault(t => !used.Contains(t.item.Icon)).item is not { } found) return;
                used.Add(found.Icon);
                road[stepLevel] = found.Icon;
            }
            if (last != null) Take(last.Level, things.OrderByDescending(t => t.typical).ThenByDescending(t => t.level).ThenByDescending(t => t.item.BaseValue));
            int before = 0;
            foreach (var step in steps.Where(s => s.Choice == null && !road.ContainsKey(s.Level)).ToList())
            {
                // The best one up to this level, and better than the one before.
                Take(step.Level, things.Where(t => t.level <= step.Level).OrderByDescending(t => t.level > before).ThenByDescending(t => t.typical).ThenByDescending(t => t.level).ThenByDescending(t => t.item.BaseValue));
                if (road.TryGetValue(step.Level, out var now)) before = things.Where(t => t.item.Icon == now).Select(t => t.level).DefaultIfEmpty(before).Min();
            }
            return road;
        }

        public static Texture2D ClothOf(LookItem dye, SkillDatabase database) => FigureDye.Cloth(dye, BossRuleCard.PictureOf(database, "item:cotton_cloth"));

        // Everything ordinary that a skill works with, and whether it is the kind that stands for the skill best.
        private static IEnumerable<(int level, ItemDefinition item, bool typical)> ThingsOf(SkillDatabase database, string skillId)
        {
            if (database.Get(skillId) is not { } skill) yield break;
            if (skill.Group == SkillGroup.Combat)
            {
                foreach (var gear in database.EquipmentFor(skillId))
                    if (gear != null && gear.GearRarity == GearRarity.None && IsWeaponOf(skillId, gear.Id) && database.FindSourceAction(gear.Id) != null) yield return (gear.RequiredSkillLevel, gear, true);
                yield break;
            }
            foreach (var crop in skill.Crops) yield return (crop.RequiredLevel, crop.ProduceItem, true);
            var brewed = skillId == "herbalism" ? new HashSet<ItemDefinition>(database.Get("alchemy").Actions.SelectMany(a => a.Ingredients).Select(i => i.item)) : null;
            foreach (var action in skill.Actions)
            {
                if (action == null || action.IsSecret || action.IsOneOff || action.IsSupply || action.MakesSpecialGear) continue;
                // A water stands for its largest ordinary fish.
                var item = action.CatchesFromTool ? action.CatchTableFor(action.RequiredToolTier).Where(c => c.item != null && !c.junk && !c.rare).OrderByDescending(c => c.xp).Select(c => c.item).FirstOrDefault() : action.Item;
                if (item == null) continue;
                yield return (action.RequiredLevel, item, skillId switch
                {
                    "mining" => item.Id.EndsWith("_ore", System.StringComparison.Ordinal),
                    "herbalism" => brewed.Contains(item),
                    "smithing" => item.Id.EndsWith("_bar", System.StringComparison.Ordinal),
                    "woodworking" => action.Category == "Bows",
                    "cooking" => action.Category == "Hearty Recipes",
                    "alchemy" => action.Category == "Health Potions",
                    "leatherworking" => item.Id.EndsWith("_body", System.StringComparison.Ordinal),
                    "weaving" => item.Id.EndsWith("_robe", System.StringComparison.Ordinal),
                    "runecarving" => action.Category == "Staves",
                    _ => true,
                });
            }
        }

        private static bool IsWeaponOf(string skillId, string item) => item != null && skillId switch
        {
            "melee" => item.EndsWith("_sword", System.StringComparison.Ordinal),
            "ranged" => item.EndsWith("bow", System.StringComparison.Ordinal) && !item.EndsWith("_crossbow", System.StringComparison.Ordinal),
            "magic" => item.EndsWith("_staff", System.StringComparison.Ordinal),
            _ => item.EndsWith("_shield", System.StringComparison.Ordinal),
        };
    }
}
