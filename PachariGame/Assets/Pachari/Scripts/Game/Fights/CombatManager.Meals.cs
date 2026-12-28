using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>What the meal of the player does in a fight: more XP for its style, and quicker hits for as long as it works.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>The percentages of the meal that works now for a skill, set by the session. The copies that play a run out have none: a meal can be over before the run is.</summary>
        public Func<string, (int xp, int speed)> Meal;

        // While something looks ahead. A meal ends after minutes, so nothing that is promised for longer may count on its speed.
        private bool looksAhead;

        internal int MealXp(string skillId) => Meal?.Invoke(skillId).xp ?? 0;
        private int MealSpeed(string style) => looksAhead ? 0 : Meal?.Invoke(style).speed ?? 0;

        /// <summary>From one blow of the player to the next without the meal: for every estimate of a fight.</summary>
        private float LastingAttackInterval
        {
            get
            {
                looksAhead = true;
                try { return PlayerAttackInterval; }
                finally { looksAhead = false; }
            }
        }

        /// <summary>The most speed any meal gives a style. A guest's game does not say what the player ate, so the host lets this much pass.</summary>
        internal static int MostMealSpeed(SkillDatabase database, string style)
        {
            int most = 0;
            foreach (var item in database.AllItems)
                if (item != null && item.HasSkillBuff && item.SkillBuffSkillId == style) most = Math.Max(most, item.SkillBuffActionSpeedPercent);
            return most;
        }
    }
}
