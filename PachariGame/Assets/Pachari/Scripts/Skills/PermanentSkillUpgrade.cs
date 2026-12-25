using System.Collections.Generic;
using System.Linq;

namespace Pachari.Skills
{
    /// <summary>A permanent skill bonus that is earned automatically at its level milestone.</summary>
    public sealed class SkillMasteryMilestone
    {
        public string Id { get; }
        public string SkillId { get; }
        public string SkillName { get; }
        public string DisplayName { get; }
        public int Tier { get; }
        public int RequiredLevel { get; }
        public int XpBonusPercent { get; }
        public int SpeedBonusPercent { get; }
        public int YieldBonusPercent { get; }

        internal SkillMasteryMilestone(string skillId, string skillName, int tier, int requiredLevel,
            int xpBonus, int speedBonus, int yieldBonus)
        {
            SkillId = skillId;
            SkillName = skillName;
            Tier = tier;
            // Keep the old IDs so milestones already saved by earlier builds remain earned.
            Id = $"upgrade.{skillId}.{tier}";
            DisplayName = $"{skillName} Mastery {Roman(tier)}";
            RequiredLevel = requiredLevel;
            XpBonusPercent = xpBonus;
            SpeedBonusPercent = speedBonus;
            YieldBonusPercent = yieldBonus;
        }

        public string EffectSummary => $"+{XpBonusPercent}% XP · {SpeedBonusPercent}% faster · {YieldBonusPercent}% more items";

        private static string Roman(int tier) => tier switch
        {
            1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => "V"
        };
    }

    /// <summary>Shared milestone definitions for the existing skill database.</summary>
    public static class SkillMasteryCatalog
    {
        // Together with the level goals of these skills (30, 50, 70 and 99) a reward comes about every ten levels. The saved names
        // count the steps from 1 to 5, so a level can change here without a save losing anything.
        private static readonly int[] Levels = { 10, 20, 40, 60, 85 };

        public static IReadOnlyList<SkillMasteryMilestone> ForSkill(SkillDatabase database, string skillId)
        {
            var skill = database?.Get(skillId);
            if (skill == null || skill.Group == SkillGroup.Combat)
                return System.Array.Empty<SkillMasteryMilestone>();

            var milestones = new List<SkillMasteryMilestone>(Levels.Length);
            for (int index = 0; index < Levels.Length; index++)
                milestones.Add(new SkillMasteryMilestone(skill.Id, skill.DisplayName, index + 1, Levels[index], 2, 1, 1));
            return milestones;
        }

        public static IEnumerable<SkillMasteryMilestone> All(SkillDatabase database)
        {
            if (database == null) yield break;
            foreach (var skill in database.Skills)
                if (skill != null)
                    foreach (var milestone in ForSkill(database, skill.Id))
                        yield return milestone;
        }

        public static SkillMasteryMilestone Find(SkillDatabase database, string milestoneId) =>
            string.IsNullOrEmpty(milestoneId) ? null : All(database).FirstOrDefault(milestone => milestone.Id == milestoneId);
    }
}
