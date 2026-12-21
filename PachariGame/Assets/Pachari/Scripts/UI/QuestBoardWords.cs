using System.Linq;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.UI
{
    /// <summary>What the Quest Board says beside the story's own texts. Each thing once: the numbers of goods stand in their own lines.</summary>
    internal static class QuestBoardWords
    {
        private const string NextOpens = "What comes next opens when all of these are done.";

        /// <summary>The line above the cards: what just happened, or else what the tab shows. Never both.</summary>
        public static string Status(QuestJournal journal, QuestJournalView view)
        {
            if (view == QuestJournalView.Completed) return "Quests you have finished and claimed.";
            if (!string.IsNullOrEmpty(journal.LastMessage)) return News(journal);
            if (view == QuestJournalView.All) return "Every quest so far, done and open. Later ones show up when their time comes.";
            if (journal.IsAllDone) return "";
            // The opening is told where the act begins; after that the cards need the room (the journal keeps it).
            var first = journal.Definitions.First(q => q.ActNumber == journal.CurrentActNumber);
            return first.Stop == journal.CurrentStop ? $"{first.ActOpening} {NextOpens}" : NextOpens;
        }

        // How an act ends fills a window of its own, so the line only says that it did.
        private static string News(QuestJournal journal)
        {
            string news = journal.LastMessage;
            var ended = journal.Definitions.FirstOrDefault(q => q.IsActFinal && news.StartsWith(journal.EndingOf(q)));
            return ended == null ? news : $"{ended.ActTitle} complete!{news.Substring(journal.EndingOf(ended).Length)}";
        }

        /// <summary>The number beside the title: of the quests on this tab, and never of those that are still hidden.</summary>
        public static string Count(QuestJournal journal, QuestJournalView view)
        {
            int open = journal.GetActiveOrAvailable().Count(), done = journal.GetCompleted().Count();
            return view == QuestJournalView.All ? $"{done} done, {open} open"
                : view == QuestJournalView.Completed ? $"{done} done"
                : $"{journal.GetActiveOrAvailable().Count(q => !journal.IsLeftBehind(q))} active";
        }

        /// <summary>Where in the story a quest stands.</summary>
        public static string Place(QuestJournal journal, QuestDefinition quest) => $"ACT {quest.ActNumber}  ·  QUEST {quest.Step}" +
            (!journal.IsLeftBehind(quest) ? "" : quest.ActNumber < journal.CurrentActNumber ? "  ·  FROM AN EARLIER ACT" : "  ·  FROM EARLIER");

        /// <summary>How far a running quest is and where its work lies. Empty when it asks for goods: each has its own line with its numbers.</summary>
        public static string Progress(QuestDefinition quest, int done, string where) =>
            quest.Parts.Count > 0 ? "" : NextSteps.ProgressText(quest, done) + (where != null ? $"  ·  {where}" : "");

        /// <summary>"needs a rod from Woodworking 15, you are 12", for a fish that no rod of the player brings up; null for anything else.</summary>
        public static string Rod(GameSession session, SkillDatabase database, string itemId)
        {
            if (ItemPlaces.RodMissingFor(session, database, itemId) is not { } made) return null;
            int level = session.Skills.GetLevel(made.skill.Id);
            return $"needs a rod from {made.skill.DisplayName} {made.level}" + (level < made.level ? $", you are {level}" : "");
        }
    }
}
