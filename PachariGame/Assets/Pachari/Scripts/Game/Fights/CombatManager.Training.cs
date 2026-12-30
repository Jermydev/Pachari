using System;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>How long a fighting level takes, for a player who has not begun to fight: the forecast of a running fight, asked beforehand.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>
        /// The open place where this style reaches the level soonest with what the player wears and carries now, and the seconds
        /// it takes. Only fights the player can hold that long count. When there is none, the one they hold longest, with endless
        /// seconds: better gear comes first. Null when no fight is open.
        /// </summary>
        public (CombatAreaDefinition area, CombatEnemyDefinition enemy, double seconds)? WayToLevel(string style, int level) => WithNext(() => WayTo(style, level));
        private (CombatAreaDefinition area, CombatEnemyDefinition enemy, double seconds)? WayTo(string style, int level)
        {
            if (database == null || skills == null) return null;
            style = ValidStyle(style);
            double xp = XpTable.XpForLevel(Math.Min(level, XpTable.MaxLevel)) - skills.GetXp(style);
            if (xp <= 0) return null;
            (CombatAreaDefinition, CombatEnemyDefinition, double)? best = null;
            double least = double.PositiveInfinity, longest = -1;
            // The estimates are about the current fight, so each enemy takes its place for a moment. Nobody is told.
            var fight = (ActiveSkillId, CurrentEnemy, activeArea, activeDungeon, IsActive, playerHealth);
            try
            {
                (ActiveSkillId, activeDungeon, IsActive) = (style, null, true);
                playerHealth = PlayerMaximumHealth;
                foreach (var area in database.CombatAreas)
                {
                    if (area == null || !CanEnter(area.RequiredLevel, style) || Gate(area.Id).Length > 0) continue;
                    activeArea = area;
                    foreach (var enemy in area.Enemies.Where(e => e != null && CanEnter(e.Level, style)))
                    {
                        CurrentEnemy = enemy;
                        var pace = Pace;
                        if (pace.style <= 0) continue;
                        double seconds = xp / pace.style * pace.seconds, standing = EstimatedSecondsToFall;
                        if (standing < seconds || PotionTooWeak || CanBeCrushedHere)
                        {
                            if (!double.IsInfinity(least) || standing <= longest) continue;
                            longest = standing;
                            best = (area, enemy, double.PositiveInfinity);
                        }
                        else if (seconds < least)
                        {
                            least = seconds;
                            best = (area, enemy, seconds);
                        }
                    }
                }
            }
            finally { (ActiveSkillId, CurrentEnemy, activeArea, activeDungeon, IsActive, playerHealth) = fight; }
            return best;
        }
    }
}
