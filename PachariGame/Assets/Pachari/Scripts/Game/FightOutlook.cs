using System;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What the bar at the bottom says about a running fight. An hourly number is only true for a fight that lasts the hour.
    /// Otherwise it says how long the player would last and what they would get until then, or, for a dungeon, what one run gives.
    /// </summary>
    public static class FightOutlook
    {
        private const double Hour = 3600;

        /// <param name="number">Writes an amount the way the bar writes its other numbers.</param>
        public static string Line(CombatManager combat, SkillDatabase database, Func<double, string> number)
        {
            if (combat == null || !combat.IsActive || combat.CurrentEnemy == null) return "";
            // The game's own estimate: the XP of the next hour, counting only the time the player still stands.
            double xp = combat.EstimatedXpPerHour(combat.ActiveSkillId), standing = combat.EstimatedSecondsToFall;
            if (xp <= 0) return "";
            if (combat.CanBeCrushedHere) return "One blow can take all your health here: your armor is far too weak";
            if (combat.PotionTooWeak) return $"{combat.NextPotion.DisplayName}s are too weak here: you can fall at any time";
            string name = database?.Get(combat.ActiveSkillId)?.DisplayName ?? CombatManager.StyleName(combat.ActiveSkillId);
            double run = RunSeconds(combat, database);
            if (run > 0 && standing >= run) return $"About {number(xp / Math.Min(1, standing / Hour) * run / Hour)} {name} XP for the whole dungeon";
            return standing >= Hour ? $"{number(xp)} {name} XP / hr" : $"At this level you'd last about {Span(standing)} and get about {number(xp)} {name} XP";
        }

        /// <summary>True when the player should do something about it: they would fall within the hour, or before the dungeon is done.</summary>
        public static bool IsLosing(CombatManager combat, SkillDatabase database)
        {
            if (combat == null || !combat.IsActive || combat.CurrentEnemy == null) return false;
            double run = RunSeconds(combat, database);
            return combat.CanBeCrushedHere || combat.PotionTooWeak || combat.EstimatedSecondsToFall < (run > 0 ? Math.Min(run, Hour) : Hour);
        }

        // How long a whole dungeon run takes at the pace of the estimate; 0 in a combat area, where a fight never ends by itself.
        private static double RunSeconds(CombatManager combat, SkillDatabase database)
        {
            var dungeon = string.IsNullOrEmpty(combat.ActiveDungeonId) ? null : database?.Dungeons.FirstOrDefault(d => d != null && d.Id == combat.ActiveDungeonId);
            double winsAnHour = combat.EstimatedKillsPerHour / Math.Min(1, combat.EstimatedSecondsToFall / Hour);
            return dungeon == null || winsAnHour <= 0 ? 0 : dungeon.Waves.Sum(w => w.Count) / winsAnHour * Hour;
        }

        private static string Span(double seconds) => seconds < 90 ? $"{Math.Max(1, (int)seconds)} s" : $"{(int)Math.Round(seconds / 60)} min";
    }
}
