using System;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What the bar at the bottom says about a running fight: what is wrong, or else the XP of an hour at the pace of now, and in a dungeon that of the whole run.
    /// It never counts down to a fall, because the player asked for that to go.
    /// </summary>
    public static class FightOutlook
    {
        private const double Hour = 3600;

        /// <param name="number">Writes an amount the way the bar writes its other numbers.</param>
        public static string Line(CombatManager combat, SkillDatabase database, Func<double, string> number) =>
            combat == null || !combat.IsActive || combat.CurrentEnemy == null ? "" : combat.ReadAtOnce(() => LineOf(combat, database, number));

        private static string LineOf(CombatManager combat, SkillDatabase database, Func<double, string> number)
        {
            string trained = combat.IsGuarded(combat.ActiveSkillId) ? "defence" : combat.ActiveSkillId; // behind the guard most of it goes there
            double xp = combat.XpAtThisPace(trained);
            if (xp <= 0) return "";
            if (combat.CanBeCrushedHere) return "One blow can take all your health here: your armor is far too weak";
            if (combat.PotionTooWeak) return $"{combat.NextPotion.DisplayName}s are too weak here: you can fall at any time";
            string name = database?.Get(trained)?.DisplayName ?? CombatManager.StyleName(trained);
            double run = RunSeconds(combat, database);
            if (combat.IsLostSoon && !(run > 0 && combat.EstimatedSecondsToFall >= run)) return combat.TooStrongNow.TrimEnd('.');
            return run > 0 ? $"About {number(xp * run / Hour)} {name} XP for the whole dungeon" : $"{number(xp)} {name} XP / hr";
        }

        /// <summary>True when the player should do something about it: they would fall within the hour, or before the dungeon is done.</summary>
        public static bool IsLosing(CombatManager combat, SkillDatabase database)
        {
            if (combat == null || !combat.IsActive || combat.CurrentEnemy == null) return false;
            return combat.ReadAtOnce(() =>
            {
                double run = RunSeconds(combat, database);
                return combat.CanBeCrushedHere || combat.PotionTooWeak || combat.EstimatedSecondsToFall < (run > 0 ? Math.Min(run, Hour) : Hour);
            });
        }

        // How long a whole dungeon run takes at the pace of the estimate; 0 in a combat area, where a fight never ends by itself.
        private static double RunSeconds(CombatManager combat, SkillDatabase database)
        {
            var dungeon = string.IsNullOrEmpty(combat.ActiveDungeonId) ? null : database?.Dungeons.FirstOrDefault(d => d != null && d.Id == combat.ActiveDungeonId);
            return dungeon == null || combat.WinsAtThisPace <= 0 ? 0 : dungeon.Waves.Sum(w => w.Count) / combat.WinsAtThisPace * Hour;
        }
    }
}
