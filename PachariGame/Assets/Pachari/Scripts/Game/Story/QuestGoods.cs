using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Which work brings the goods a quest asks for.</summary>
    public static class QuestGoods
    {
        /// <summary>The skill an item comes from and the level it needs there: made, gathered, caught, grown or found beside a hunt. Null when no work brings it.</summary>
        public static (SkillDefinition skill, int level)? MakerOf(SkillDatabase database, string itemId)
        {
            (SkillDefinition skill, int level)? best = null;
            void Consider(SkillDefinition skill, int level)
            {
                if (best == null || level < best.Value.level) best = (skill, level);
            }
            foreach (var skill in database.Skills.Where(s => s != null && s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                    if (action.Item?.Id == itemId || action.Byproducts.Any(b => b.item?.Id == itemId) || action.RodTables.Any(t => t.catches != null && t.catches.Any(c => c.item?.Id == itemId)))
                        Consider(skill, action.RequiredLevel);
                foreach (var crop in skill.Crops.Where(c => c?.ProduceItem?.Id == itemId)) Consider(skill, crop.RequiredLevel);
            }
            return best;
        }
    }
}
