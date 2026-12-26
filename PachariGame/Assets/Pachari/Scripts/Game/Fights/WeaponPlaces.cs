using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What to say to somebody who wants to fight without a weapon of the style. A knight has his fists, but there is no archer without a bow
    /// and no mage without a staff, and the first quest for a fight comes minutes after the start.
    /// </summary>
    internal static class WeaponPlaces
    {
        /// <summary>How <see cref="Needed"/> begins. A friend's game sends it as words, and the party page knows it by this.</summary>
        public const string NeededStart = "To fight as a ";

        /// <summary>"To fight as a Ranger you need a bow or a crossbow. Make a Roughwood Bow with Woodworking (level 1, from 5 × Pine Logs), then start the fight again."</summary>
        public static string Needed(SkillDatabase database, string style)
        {
            string need = $"{NeededStart}{CombatManager.StyleName(style)} you need {(style == "ranged" ? "a bow or a crossbow" : style == "magic" ? "a staff or a wand" : NewMaces.IsOn ? "a sword, a spear or a mace" : "a sword or a spear")}.";
            return First(database, style) is { } first ? $"{need} Make {first}, then start the fight again." : need;
        }

        // The weapon that is made with the lowest level, and what it is made of.
        private static string First(SkillDatabase database, string style)
        {
            if (database == null) return null;
            var recipe = database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat).SelectMany(s => s.Actions)
                .Where(a => a?.Item != null && !a.IsOneOff && a.Item.EquipmentSkillId == style && a.Item.CombatPower > 0 && a.Item.Fits(style, EquipmentSlot.Tool))
                .OrderBy(a => a.Item.RequiredSkillLevel).ThenBy(a => a.RequiredLevel).ThenByDescending(a => a.Item.CombatPower).FirstOrDefault();
            if (recipe == null) return null;
            string from = string.Join(" and ", recipe.Ingredients.Where(i => i.item != null).Select(i => $"{i.quantity} × {i.item.DisplayName}"));
            return $"{ItemCatalog.WithArticle(recipe.Item.DisplayName)} with {recipe.Skill.DisplayName} (level {recipe.RequiredLevel}{(from.Length > 0 ? $", from {from}" : "")})";
        }
    }
}
