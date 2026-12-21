using System.Linq;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.UI
{
    /// <summary>What the Quest Board says beside the story's own texts. Each thing once: the numbers of goods stand in their own lines.</summary>
    internal static class QuestBoardWords
    {
        private const string NextOpens = "What comes next opens when all of these are done.", LastOne = "This is the last quest of the story.";

        /// <summary>The line above the cards: what just happened, or else what the tab shows. Never both.</summary>
        public static string Status(QuestJournal journal, QuestJournalView view)
        {
            if (view == QuestJournalView.Completed) return "Quests you have finished and claimed.";
            if (!string.IsNullOrEmpty(journal.LastMessage)) return News(journal);
            if (view == QuestJournalView.All) return "Every quest so far, done and open. Later ones show up when their time comes.";
            if (journal.IsAllDone) return "";
            // How the act begins is told in one sentence, and only at its start: the cards need the room. "Read" beside it opens the whole text.
            var first = journal.Definitions.First(q => q.ActNumber == journal.CurrentActNumber);
            string next = NextLine(journal);
            return first.Stop == journal.CurrentStop ? $"{BookText.FirstSentence(first.ActOpening)} {next}" : next;
        }

        // Nothing opens after the last quest, nor while only quests left behind wait.
        private static string NextLine(QuestJournal journal)
        {
            int last = journal.Definitions[^1].Stop;
            return journal.CurrentStop < last ? NextOpens : journal.CurrentStop == last ? LastOne : "";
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

        /// <summary>
        /// "also needs Fishing 61 and a Redwood Rod": what is still missing for goods beside the level of their own skill. Null when nothing is.
        /// </summary>
        public static string Also(GameSession session, SkillDatabase database, string itemId, long count)
        {
            var (levels, rods) = QuestGoods.AlsoMissing(session, database, itemId, count);
            var names = levels.Select(l => $"{l.skill.DisplayName} {l.level}").Concat(rods.Select(r => ItemCatalog.WithArticle(r.DisplayName))).ToList();
            return names.Count == 0 ? null : "also needs " + (names.Count == 1 ? names[0] : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}");
        }
    }
}
