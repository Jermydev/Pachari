using System;
using Pachari.Skills;

namespace Pachari.Game
{
    // The bound relic follows the profile, independent of the bank and equipment slots.
    public static class PachariRelic
    {
        public const int Step = 100;
        public static int Growth(PlayerSkills skills, SkillDatabase database)
        {
            if (skills == null || database == null) return 0;
            int gained = 0;
            foreach (var skill in database.Skills)
                if (skill != null) gained += Math.Max(0, skills.GetLevel(skill.Id) - XpTable.MinLevel);
            return gained;
        }

        public static int Level(PlayerSkills skills, SkillDatabase database) => 1 + Growth(skills, database) / Step;
        public static int Bonus(PlayerSkills skills, SkillDatabase database) => Level(skills, database) - 1;
        public static int MaximumGrowth(SkillDatabase database) =>
            database.Skills.Count * (XpTable.MaxLevel - XpTable.MinLevel);

        public static int Stage(int growth, int maximum) => growth >= maximum && maximum > 0 ? 5 :
            growth >= 1200 ? 4 : growth >= 800 ? 3 : growth >= 400 ? 2 : growth >= 100 ? 1 : 0;

        public static string Rank(int stage) => stage switch
        {
            0 => "Dormant Shard", 1 => "First Light", 2 => "Warm Light",
            3 => "Steady Light", 4 => "Crown of Dusk", _ => "Everstar"
        };

        public static int NextEvolution(int stage, int maximum) => Math.Min(maximum, stage switch
        {
            0 => 100, 1 => 400, 2 => 800, 3 => 1200, _ => maximum
        });
    }
}