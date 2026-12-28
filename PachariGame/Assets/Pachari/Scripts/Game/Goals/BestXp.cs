using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Which open gathering action gives this player the most XP per hour now, with their tool, gear and bonuses.</summary>
    public static class BestXp
    {
        /// <summary>XP per hour for this player, or 0 for what they cannot do now: a level or a rod is missing.</summary>
        public static double PerHour(GameSession session, SkillAction action)
        {
            if (session == null || action?.Skill == null || !action.IsUnlocked(session.Skills) || !session.Runner.HasTool(action)) return 0;
            return PerHour(session.Runner, action);
        }

        /// <summary>What an hour of it gives with everything that works now, whether it can be begun or not.</summary>
        public static double PerHour(ActionRunner runner, SkillAction action)
        {
            double seconds = runner?.DurationFor(action) ?? 0;
            // Many rounds at once, so whole numbers of XP hide no small bonus.
            return seconds <= 0 ? 0 : runner.ExperienceFor(action, 1000) * 3.6 / seconds;
        }

        /// <summary>The best one, or null when there is nothing to compare yet. Making bait is crafting and does not count.</summary>
        public static SkillAction For(GameSession session, SkillDefinition skill)
        {
            if (session == null || skill == null || skill.Group != SkillGroup.Gathering || skill.Id == "farming") return null;
            SkillAction best = null;
            double most = 0;
            int open = 0;
            foreach (var action in skill.Actions)
            {
                if (action == null || action.Ingredients.Count > 0) continue;
                double rate = PerHour(session, action);
                if (rate <= 0) continue;
                open++;
                if (rate > most) { most = rate; best = action; }
            }
            return open > 1 ? best : null;
        }
    }
}
