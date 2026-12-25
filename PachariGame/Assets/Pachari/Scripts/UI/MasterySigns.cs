using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// The small sign for each kind of bonus in the Mastery window, all in this one place. A painted sign only has to be put into
    /// Resources/Pachari/Mastery under the name below. Until it is there, a picture that the game already has stands in for it.
    /// </summary>
    public static class MasterySigns
    {
        public const string Folder = "Pachari/Mastery/";

        /// <summary>The kind of bonus, the name of its painted sign, and the picture that stands in for it (null: something the skill makes or finds).</summary>
        public static readonly IReadOnlyList<(GearPerk perk, string sign, string standIn)> All = new[]
        {
            (GearPerk.Xp, "xp", "item:apprentice_spell_book"), (GearPerk.Speed, "faster", "item:hawk_feather"), (GearPerk.Yield, "more_items", null),
            (GearPerk.Save, "no_materials", "item:coal"), (GearPerk.Gold, "gold", "item:old_coin"), (GearPerk.Again, "counts_twice", "special:second_wind"),
            (GearPerk.Insight, "double_xp", "item:candle_cap"),
            // Two kinds that share a sign: gold from enemies, and a crop that comes twice.
            (GearPerk.EnemyGold, "gold", "item:old_coin"), (GearPerk.Double, "more_items", null),
        };

        private static readonly Dictionary<string, Texture2D> painted = new();

        /// <summary>The painted sign, or null as long as there is none.</summary>
        public static Texture2D Painted(GearPerk perk)
        {
            foreach (var (kind, sign, _) in All)
            {
                if (kind != perk) continue;
                if (!painted.TryGetValue(sign, out var picture)) painted[sign] = picture = Resources.Load<Texture2D>(Folder + sign);
                return picture;
            }
            return null;
        }

        /// <summary>The painted sign or its stand-in.</summary>
        public static Texture2D Of(GearPerk perk, string skillId, SkillDatabase database)
        {
            if (Painted(perk) is { } sign) return sign;
            foreach (var (kind, _, standIn) in All)
                if (kind == perk && standIn != null) return BossRuleCard.PictureOf(database, standIn);
            foreach (var (skill, _, picture) in LevelGoalCatalog.Titles)
                if (skill == skillId) return BossRuleCard.PictureOf(database, picture);
            return null;
        }
    }
}
