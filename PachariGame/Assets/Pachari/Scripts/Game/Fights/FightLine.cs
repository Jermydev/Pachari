using System;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>How <see cref="FightLine{T}"/> waits.</summary>
    internal static class FightLines
    {
        /// <summary>Outside of Play Mode a page is looked at once, so nothing waits there; a test may say otherwise.</summary>
        internal static bool? Waits;
        internal static bool CanWait => Waits ?? UnityEngine.Application.isPlaying;
        /// <summary>Milliseconds of work in each picture.</summary>
        internal static double Patience = CombatManager.PatienceInTheFight;
    }

    /// <summary>
    /// A line about the fight that goes on. After new gear, a new level or the last potion of a kind it takes a moment to work it out again. The line of before stays until then, so
    /// the fight does not stand still, but never for longer than <see cref="LongestWait"/>: then it is worked out at once.
    /// </summary>
    public sealed class FightLine<T>
    {
        /// <summary>Seconds. So long an old line may stand there. Only a fight that changes faster than it can be worked out gets that far.</summary>
        internal const double LongestWait = 2;

        private (CombatManager, CombatEnemyDefinition, DungeonDefinition, string) fight;
        private double? waitsSince;
        private bool isKnown;

        public T Shown { get; private set; }

        /// <summary>What is shown is the line of before: ask again with the next picture.</summary>
        public bool IsWaiting => waitsSince != null;

        /// <summary>The next line is worked out at once.</summary>
        public void Forget() => (isKnown, waitsSince) = (false, null);

        /// <summary>Works on the line of now. True when it is shown.</summary>
        /// <param name="now">The clock of the screen, in seconds.</param>
        public bool Read(CombatManager combat, double now, Func<T> read)
        {
            var of = (combat, combat.CurrentEnemy, combat.ActiveDungeon, combat.ActiveSkillId);
            bool mayStay = FightLines.CanWait && isKnown && of.Equals(fight) && !(waitsSince is { } since && (now < since || now - since >= LongestWait));
            T line;
            if (!mayStay) line = combat.ReadAtOnce(read);
            else if (!combat.ReadSoon(read, out line, FightLines.Patience)) { waitsSince ??= now; return false; }
            (Shown, fight, isKnown, waitsSince) = (line, of, true, null);
            return true;
        }
    }
}
