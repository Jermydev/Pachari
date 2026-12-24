using System.Linq;
using Pachari.Save;

namespace Pachari.Game
{
    /// <summary>What the developer tools of the story need from the journal (see GameSession.StoryTools).</summary>
    public sealed partial class QuestJournal
    {
        /// <summary>As if everything before this act had been done and nothing after it. Pays nothing and tells nothing: GoOnFromHere does that when the rest of the game has followed.</summary>
        internal void PutAtAct(int act)
        {
            progress.Clear();
            foreach (var quest in QuestDefinitions.Where(q => q.ActNumber < act)) progress.Add(quest.Id, new QuestProgressEntry { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal });
            (LastActWaits, ActNews, StoryFrom, LastMessage) = (false, 0, 0, "");
            FindStop();
            LookForLevels();
        }

        internal void GoOnFromHere() { if (TakeNext() == null) Changed?.Invoke(); }

        /// <summary>Does all that the quest of now asks for, also a level that it waits for, and claims it as the player would. False when it stays open, for example with a full bank.</summary>
        internal bool FinishNow()
        {
            if (Current is not { } quest) return false;
            if (!progress.ContainsKey(quest.Id)) Begin(quest);
            var entry = progress[quest.Id];
            entry.parts = quest.Parts.Select(p => new QuestPartEntry { key = p.Key, count = p.Count }).ToList();
            entry.progress = quest.Goal;
            if (quest.Objective == QuestObjectiveKind.EnemyDefeats) entry.rewardStyle ??= BestStyle;
            return TryClaim(quest.Id);
        }
    }
}
