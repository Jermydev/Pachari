using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.UI
{
    /// <summary>What the Quest Board says beside the story's own texts. Each thing once: the numbers of goods stand in their own lines.</summary>
    internal static class QuestBoardWords
    {
        private const string NextOpens = "What comes next opens when all of these are done.", LastOne = "This is the last quest of the story.", LastQuest = "This is the last quest.",
            ActWaits = "The last act begins when you open it.";

        /// <summary>The line above the cards: what just happened, or else what the tab shows. Never both.</summary>
        public static string Status(QuestJournal journal, QuestJournalView view)
        {
            if (view == QuestJournalView.Completed) return "Quests you have finished and claimed.";
            if (!string.IsNullOrEmpty(journal.LastMessage)) return News(journal);
            if (view == QuestJournalView.All) return "Every quest so far, done and open. Later ones show up when their time comes.";
            if (journal.IsAllDone) return "";
            // How the act begins is told in one sentence, and only at its start: the cards need the room. "Read" beside it opens the whole text.
            if (journal.LastActWaits) return ActWaits;
            var first = journal.Definitions.First(q => q.ActNumber == journal.CurrentActNumber);
            string next = NextLine(journal);
            return StorySwitch.IsOn && first.Stop == journal.CurrentStop ? $"{BookText.FirstSentence(first.ActOpening)} {next}" : next;
        }

        /// <summary>
        /// What a quest asks for, on its card while the story is switched off. Empty when it asks for goods and the like: those have their own lines.
        /// </summary>
        public static string Plain(SkillDatabase database, QuestDefinition quest)
        {
            if (quest.Objective == QuestObjectiveKind.Parts) return "";
            if (quest.Objective == QuestObjectiveKind.SkillActions) return $"Work in {database.Get(quest.SkillId)?.DisplayName ?? quest.SkillId} {quest.Goal:N0} times.";
            string times = quest.Goal == 1 ? "" : $" {quest.Goal:N0} times";
            if (string.IsNullOrEmpty(quest.TargetEnemyId)) return quest.Goal == 1 ? "Win a fight. Any enemy counts." : $"Win {quest.Goal:N0} fights. Any enemy counts.";
            if (NextSteps.EnemyOf(database, quest.TargetEnemyId) is { enemy: { } enemy, area: { } area }) return $"Beat {enemy.DisplayName}{times} in {area.DisplayName}.";
            foreach (var dungeon in database.Dungeons.Where(d => d != null))
                if (dungeon.Waves.FirstOrDefault(w => w?.Enemy != null && w.Enemy.Id == quest.TargetEnemyId) is { } wave) return $"Beat {wave.Enemy.DisplayName}{times} in {dungeon.DisplayName}.";
            return "";
        }

        // Nothing opens after the last quest, nor while only quests left behind wait.
        private static string NextLine(QuestJournal journal)
        {
            int last = journal.Definitions[^1].Stop;
            if (journal.CurrentStop >= last) return journal.CurrentStop == last ? StorySwitch.IsOn ? LastOne : LastQuest : "";
            // A quest that takes its time does not hold the next ones up yet.
            var slow = journal.GetActiveOrAvailable().FirstOrDefault(q => q.Stop > journal.CurrentStop);
            return slow == null ? NextOpens : $"What comes next opens when these are done. {slow.Title} has time.";
        }

        // How an act ends fills a window of its own, so the line only says that it did.
        internal static string News(QuestJournal journal)
        {
            string news = journal.LastMessage;
            var ended = journal.Definitions.FirstOrDefault(q => q.IsActFinal && news.StartsWith(journal.EndingOf(q)));
            return ended == null ? news : $"{ended.ActTitle} complete!{news.Substring(journal.EndingOf(ended).Length)}";
        }

        /// <summary>The number beside the title: of the quests on this tab, and never of those that are still hidden.</summary>
        public static string Count(QuestJournal journal, QuestJournalView view)
        {
            int open = journal.GetActiveOrAvailable().Count(), done = journal.GetCompleted().Count();
            return view == QuestJournalView.All ? $"{done} done in the whole story, {open} open"
                : view == QuestJournalView.Completed ? $"{done} done in the whole story"
                : $"{journal.GetActiveOrAvailable().Count(q => !journal.IsLeftBehind(q))} active";
        }

        // ---- Where the story stands: for the main story button of the board, and for the journal ----

        /// <summary>"Act 1: One Fire".</summary>
        public static string ActName(QuestJournal journal, int act) => $"Act {act}: {journal.Definitions.First(q => q.ActNumber == act).ActTitle}";

        /// <summary>How many quests an act has, and how many of them are done: every quest is one card on the board.</summary>
        public static (int done, int all) ActCount(QuestJournal journal, int act)
        {
            var quests = journal.Definitions.Where(q => q.ActNumber == act).ToList();
            return (quests.Count(q => journal.GetProgress(q.Id)?.claimed == true), quests.Count);
        }

        /// <summary>"7 of 27 quests done".</summary>
        public static string CountText(QuestJournal journal, int act) => ActCount(journal, act) is var (done, all) ? $"{done} of {all} quests done" : "";

        /// <summary>The quests of now, the one to name first in front: a finished one that waits to be claimed, and one that may take its time last.</summary>
        public static IReadOnlyList<QuestDefinition> Now(QuestJournal journal) =>
            journal.GetActiveOrAvailable().Where(q => !journal.IsLeftBehind(q)).OrderBy(q => IsClaimable(journal, q) ? 0 : 1).ThenBy(q => q.Stop).ToList();

        private static bool IsClaimable(QuestJournal journal, QuestDefinition quest) => journal.GetProgress(quest.Id) is { claimed: false } state && state.progress >= quest.Goal;

        /// <summary>The name of the quest of now, or what there is when no quest is open. A later quest is never named.</summary>
        public static string QuestName(QuestJournal journal) => Now(journal).FirstOrDefault()?.Title
            ?? (journal.LastActWaits ? "The last act waits for you" : StorySwitch.IsOn ? "The story is finished" : "Every quest is done");

        /// <summary>Beside the name: what the quest waits for, and how many others are open.</summary>
        public static string Beside(QuestJournal journal)
        {
            var now = Now(journal);
            if (now.Count == 0)
            {
                int left = journal.GetActiveOrAvailable().Count();
                return left == 0 ? "" : left == 1 ? "1 quest from earlier is open" : $"{left} quests from earlier are open";
            }
            string waits = IsClaimable(journal, now[0]) ? "Done! Claim your reward"
                : journal.MarkOf(now[0]) == QuestMark.Ready ? "You can hand something over"
                : journal.WaitingFor(now[0]) != null ? journal.UnlockReason(now[0]) : "";
            string others = now.Count == 1 ? "" : $"and {now.Count - 1} more";
            return waits.Length > 0 && others.Length > 0 ? $"{others}  ·  {waits}" : others + waits;
        }

        /// <summary>The act of a quest, on its card.</summary>
        public static string Place(QuestJournal journal, QuestDefinition quest) => $"ACT {quest.ActNumber}" +
            (!journal.IsLeftBehind(quest) ? "" : quest.ActNumber < journal.CurrentActNumber ? "  ·  FROM AN EARLIER ACT" : "  ·  FROM EARLIER");

        /// <summary>How far a running quest is and where its work lies. Empty when it asks for goods: each has its own line with its numbers.</summary>
        public static string Progress(QuestDefinition quest, int done, string where) =>
            quest.Parts.Count > 0 ? "" : NextSteps.ProgressText(quest, done) + (where != null ? $"  ·  {where}" : "");

        /// <summary>
        /// "Large Empty Bottle needs Smithing 52" and "also needs a Redwood Rod": what is still missing for goods beside their own level. Null when nothing is.
        /// </summary>
        public static string Also(GameSession session, SkillDatabase database, string itemId, long count)
        {
            var (levels, rods) = QuestGoods.AlsoMissing(session, database, itemId, count);
            var lines = levels.Select(l => Needs(l.item, l.skill, l.level)).ToList();
            foreach (var rod in rods.Where(r => levels.All(l => l.item != r))) lines.Add($"also needs {ItemCatalog.WithArticle(rod.DisplayName)}");
            return lines.Count == 0 ? null : string.Join("  ·  ", lines);
        }

        /// <summary>"Coal needs Mining 10", "Yew Logs need Woodcutting 27".</summary>
        public static string Needs(ItemDefinition item, SkillDefinition skill, int level) =>
            $"{item.DisplayName} {(item.DisplayName.EndsWith("s") && !item.DisplayName.EndsWith("ss") ? "need" : "needs")} {skill.DisplayName} {level}";
    }
}
