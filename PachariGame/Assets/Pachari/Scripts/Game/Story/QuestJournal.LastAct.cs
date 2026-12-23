using System;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// The last act begins when the player opens it. After the end of the act before, a sign on the Quest Board waits for a click, and until then its quests
    /// stay hidden like those of any later act. Only the end of that act sets it: a save that has none of this stands past it already.
    /// </summary>
    public sealed partial class QuestJournal
    {
        private static int FinalAct => QuestDefinitions[^1].ActNumber;
        private static int LastActOpens => QuestDefinitions.First(q => q.ActNumber == FinalAct).Opens;

        /// <summary>The act before the last one is over, and the player has not opened the last one yet.</summary>
        public bool LastActWaits { get; private set; }

        /// <summary>"Act 12: The Top Button", for the sign and the hint.</summary>
        public static string LastActName => $"Act {FinalAct}: {QuestDefinitions[^1].ActTitle}";
        public static int LastActNumber => FinalAct;

        /// <summary>As far as the story has been told. The quests go by this: an act that waits is still ahead.</summary>
        internal int ToldStop => LastActWaits ? Math.Min(CurrentStop, LastActOpens - 1) : CurrentStop;

        /// <summary>The player has read how the last act begins: its quests begin now.</summary>
        public void BeginLastAct()
        {
            if (!LastActWaits) return;
            LastActWaits = false;
            if (TakeNext() == null) Changed?.Invoke();
        }

        /// <summary>
        /// After the quests and the news of the acts. A save from when the last act began by itself can have been closed before anybody read that: if nothing
        /// was done in it yet, it waits now, too. Whoever has done anything there goes on.
        /// </summary>
        internal void RestoreLastAct(bool waits)
        {
            var begun = progress.Values.Where(p => Find(p.id).ActNumber == FinalAct).ToList();
            bool isTouched = begun.Any(p => p.claimed || (p.parts.Count == 0 ? p.progress > 0 : p.parts.Any(part => part.count > 0 && !part.key.StartsWith("level:"))));
            LastActWaits = (waits || ActNews == FinalAct - 1) && IsActFinished(FinalAct - 1) && !isTouched;
            if (!LastActWaits) return;
            foreach (var entry in begun) progress.Remove(entry.id);
            LookForLevels();
        }
    }
}
