using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>The running fight for the time the player was away.</summary>
    public sealed partial class CombatManager
    {
        /// <summary>
        /// Runs the running fight for the time the player was away, by the same rules as live play, just in coarse steps.
        /// It stops when the player falls, the bank is full or a dungeon was run as often as the player wants. Falling while away costs no XP and no
        /// gear: the fight just ends. Returns null when no fight was running.
        /// </summary>
        public CombatAwayReport SimulateAway(double seconds)
        {
            if (!IsActive || CurrentEnemy == null || seconds <= 0) return null;
            var fight = new AwayFight(this);
            fight.Count(seconds, null, null);
            return fight.Report;
        }

        /// <summary>The running fight as something that can be counted a piece at a time; null when no fight is running.</summary>
        internal AwayFight BeginAway() => IsActive && CurrentEnemy != null ? new AwayFight(this) : null;

        /// <summary>
        /// The fight of the time away. Between two pieces it stands still in the middle, so nothing else may use this fight until it is over.
        /// </summary>
        internal sealed class AwayFight
        {
            private readonly CombatManager combat;
            private readonly long styleXpBefore, defenceXpBefore;
            private int nextStop;
            private const double SameMoment = .001;

            public CombatAwayReport Report { get; }
            /// <summary>The seconds that are counted.</summary>
            public double Fought { get; private set; }

            public AwayFight(CombatManager combat)
            {
                this.combat = combat;
                Report = new CombatAwayReport
                {
                    Style = combat.ActiveSkillId, Location = combat.ActiveLocationName, EnemyName = combat.CurrentEnemy.DisplayName,
                    IsDungeon = combat.activeDungeon != null, Chest = combat.activeDungeon?.Chest,
                };
                Report.WornPotion = combat.RunPotion;
                styleXpBefore = combat.skills.GetXp(combat.ActiveSkillId);
                defenceXpBefore = combat.skills.GetXp("defence");
                Report.StyleLevelBefore = combat.skills.GetLevel(combat.ActiveSkillId);
                combat.EnemyDefeated += Kill;
                combat.ArrowsOut += OutOfArrows;
                if (combat.Goals != null) combat.Goals.Reached += AtGoal;
                combat.away = Report;
                combat.stillFor = 0; // nobody watches a boss change
                combat.awayDied = combat.isCleared = false;
            }

            private void Kill(string _) => Report.Kills++;
            private void AtGoal(WorkGoal goal) => Report.Goal = goal;
            private void OutOfArrows(ItemDefinition _) => Report.ArrowsOutAfter = Fought;

            /// <summary>Counts on. False when the time for this piece was up first; the next call goes on from there.</summary>
            /// <param name="seconds">All the time away. It may have grown since the last piece.</param>
            /// <param name="stops">What happens on the way, and how many seconds in: a new day, the end of a meal. The first one first.</param>
            /// <param name="isTimeUp">Asked before every step; null counts everything in one go.</param>
            public bool Count(double seconds, IReadOnlyList<(double at, Action then)> stops, Func<bool> isTimeUp)
            {
                bool isOver = false;
                try
                {
                    // Two second steps keep the potion wait and the respawn pause close to live play, and 48 hours quick to run.
                    while (Fought < seconds && combat.IsActive)
                    {
                        // Only between two whole steps: the last one is shorter, and time that is added later has to go into it.
                        if (isTimeUp != null && isTimeUp()) return false;
                        do
                        {
                            while (stops != null && nextStop < stops.Count && Fought + SameMoment >= stops[nextStop].at) stops[nextStop++].then();
                            double until = stops != null && nextStop < stops.Count ? Math.Min(seconds, stops[nextStop].at) : seconds;
                            float step = (float)Math.Min(AwayStepSeconds, until - Fought);
                            combat.Tick(step);
                            Fought += step;
                        }
                        while (Fought < seconds && seconds - Fought < AwayStepSeconds && combat.IsActive);
                    }
                    isOver = true;
                }
                finally { if (isOver || isTimeUp == null) Leave(); }
                Finish();
                combat.RestedSince(seconds - Fought);
                return true;
            }

            private void Leave()
            {
                combat.EnemyDefeated -= Kill;
                combat.ArrowsOut -= OutOfArrows;
                combat.away = null;
                if (combat.Goals != null) combat.Goals.Reached -= AtGoal;
            }

            private void Finish()
            {
                Report.SecondsFought = Fought;
                Report.Stop = combat.awayDied ? CombatAwayStop.Defeated
                    : combat.IsActive ? CombatAwayStop.StillFighting
                    : combat.pendingLoot.Count > 0 ? CombatAwayStop.BankFull
                    : Report.Goal != null ? Report.Goal.why != null ? CombatAwayStop.TooWeakToWin : CombatAwayStop.GoalReached
                    : combat.isCleared ? CombatAwayStop.DungeonCleared
                    : CombatAwayStop.Stopped;
                Report.StyleXp = combat.skills.GetXp(Report.Style) - styleXpBefore;
                Report.DefenceXp = combat.skills.GetXp("defence") - defenceXpBefore;
                Report.StyleLevelAfter = combat.skills.GetLevel(Report.Style);

                if (Report.Stop != CombatAwayStop.StillFighting) Report.EnemyName = combat.CurrentEnemy?.DisplayName ?? Report.EnemyName;
            }
        }
    }
}
