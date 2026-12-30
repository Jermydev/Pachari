using System;
using Pachari.Save;

namespace Pachari.Game
{
    public partial class GameSession
    {
        public OfflineReport ApplyOfflineProgress(DateTime lastSavedUtc, DateTime nowUtc)
        {
            var count = BeginAway(lastSavedUtc, nowUtc);
            count.Count(nowUtc, null);
            return count.Report;
        }

        /// <summary>The time away as something that can be counted a piece at a time. Until it is over the session may not be played, shown or saved.</summary>
        internal AwayCount BeginAway(DateTime lastSavedUtc, DateTime nowUtc) => new(this, lastSavedUtc, nowUtc);

        internal sealed class AwayCount
        {
            private readonly GameSession session;
            private readonly DateTime beganUtc;
            private readonly Action<OfflineReport, DateTime> maxed;
            private readonly Action<OfflineReport> closest;
            private readonly OfflineProgress.OfflineCount count;
            private readonly MealLeft meal; // as it was when the time away began
            private readonly float taskBonus; // the same for the bonus of the camp's tasks
            private readonly DateTime leftUtc;
            private readonly long workGoldBefore;
            private UnityEngine.Random.State dice;
            private bool hasDice;

            public OfflineReport Report => count.Report;
            /// <summary>How much of it is counted, from 0 to 1.</summary>
            public float Part => count.Part;

            public AwayCount(GameSession session, DateTime lastSavedUtc, DateTime nowUtc)
            {
                (this.session, beganUtc, workGoldBefore) = (session, nowUtc, session.workGoldAll);
                maxed = session.WatchMaxedWhileAway(lastSavedUtc);
                closest = session.WatchClosestFight();
                (meal, leftUtc) = (session.mealAtSave ?? session.MealNow, lastSavedUtc);
                session.mealAtSave = null;
                session.SetMeal(meal, meal.Seconds);
                // At each midnight on the way the day's bounties and camp tasks change, so work counts for the day it was done.
                count = new OfflineProgress.OfflineCount(session.Runner, session.Skills, session.Inventory, lastSavedUtc, nowUtc, session.Combat, session.NewDayAway);
                if (meal.Seconds > 0) count.StopAt(meal.Seconds, () => session.SetMeal(meal, 0));
                taskBonus = session.Goals.TakeBonusAtSave();
                session.Goals.SetBonusAway(taskBonus);
                if (taskBonus > 0) count.StopAt(taskBonus, () => session.Goals.SetBonusAway(0));
            }

            /// <summary>Counts on. False when the time for this piece was up first; the next call goes on from there.</summary>
            /// <param name="nowUtc">The time now. What went by while it counted is counted as well, once.</param>
            /// <param name="isTimeUp">Asked again and again; null counts everything in one go.</param>
            public bool Count(DateTime nowUtc, Func<bool> isTimeUp)
            {
                // The game's dice roll on for other things between two pieces, so the count keeps its own place in them.
                var others = UnityEngine.Random.state;
                if (hasDice) UnityEngine.Random.state = dice;
                session.Brews.Asleep = true; // they wait while the game is closed
                bool isOver;
                try { isOver = count.Count(nowUtc, isTimeUp); }
                finally { session.Brews.Asleep = false; }
                if (!isOver)
                {
                    (dice, hasDice) = (UnityEngine.Random.state, true);
                    UnityEngine.Random.state = others;
                    return false;
                }
                Finish(Report, nowUtc);
                return true;
            }

            private void Finish(OfflineReport report, DateTime nowUtc)
            {
                session.Combat.OldArrowRule = session.Combat.OldRuneRule = false; // from here on the time is played with this game
                session.Combat.LeaveClosedElement();
                session.BrewWhileAway(report);
                session.Goals.SetBonusAway(taskBonus - Math.Max(0, (beganUtc - leftUtc).TotalSeconds)); // what went by since then is taken off below
                report.StoppedFight = session.StoppedFight;
                session.StoppedFight = null; // told once
                session.Bounties.Tick(nowUtc.ToLocalTime());
                session.Goals.NewDayAway(nowUtc);
                string actionSkill = report.Action?.Skill?.Id;
                session.Statistics.RecordTime(actionSkill, report.TimeActive.TotalSeconds, offline: true);
                if (report.Fight is { } fight)
                {
                    session.Statistics.RecordTime(fight.Style, fight.SecondsFought, offline: true);
                    session.Statistics.RecordTime("defence", fight.SecondsFought, offline: true);
                }
                // By the old rule a planted farm never stood still.
                session.Statistics.RecordTime("farming", session.Farming.OldRule ? session.Farming.HasGrowingPlots ? report.TimeAway.TotalSeconds : 0 : session.Farming.GrowingSeconds(leftUtc, nowUtc), offline: true);
                report.WorkGold = session.workGoldAll - workGoldBefore;
                long farmingXp = session.Skills.GetXp("farming");
                void OnHarvest(string itemId, long amount) => report.AddHarvest(itemId, amount);
                double mealLeft = meal.Seconds - Math.Max(0, (nowUtc - leftUtc).TotalSeconds);
                session.Farming.Harvested += OnHarvest;
                try
                {
                    if (meal.Seconds > 0 && mealLeft < 0 && session.Farming.OldRule)
                    {
                        // What came in by itself before the meal ended came in with it.
                        session.SetMeal(meal, meal.Seconds);
                        session.Farming.PayOldRule(leftUtc.AddSeconds(meal.Seconds));
                    }
                    session.SetMeal(meal, mealLeft);
                    session.Farming.Tick(nowUtc);
                }
                finally { session.Farming.Harvested -= OnHarvest; }
                report.RipePlots = session.Farming.RipePlots;
                report.FarmingXpGained = session.Skills.GetXp("farming") - farmingXp;
                report.HarvestGold = session.workGoldAll - workGoldBefore - report.WorkGold;
                maxed(report, nowUtc);
                closest(report);
                // What runs out by itself was set to the moment the profile was read.
                float counted = (float)Math.Max(0, (nowUtc - beganUtc).TotalSeconds);
                if (counted <= 0) return;
                session.Goals.Tick(counted, nowUtc);
                session.Merchant.Tick(counted);
            }
        }
    }
}
