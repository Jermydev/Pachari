using System.Collections.Generic;
using System.Linq;
using Pachari.Game;

namespace Pachari.Tests
{
    /// <summary>
    /// Every text of the main story with its place, for the tests that look at what is told when: act 4 begins at 40, its quests follow by their
    /// number, each page stands behind its quest or its step, and the act ends at 49. What is read about a person after act 4 comes after that.
    /// </summary>
    internal static class StoryPlaces
    {
        public const double Quest = .5, End = 9, People = 9.5;

        public static double Of(FireScene page, IReadOnlyList<QuestDefinition> quests, int place) =>
            page.Act * 10 + (page.IsAtBeginning ? 0 : page.IsAtEnd ? End : quests.Single(q => q.Id == page.AfterQuestId).Step * Quest) + .01 * (place + 1);

        public static IReadOnlyList<FireScene> Pages() => new FireNights(new QuestJournal(null, null, null, null)).All;

        public static IEnumerable<(string name, double place, string text)> All()
        {
            foreach (var act in StoryTexts.Acts)
            {
                yield return ($"opening {act.Key}", act.Key * 10, act.Value.opening);
                yield return ($"ending {act.Key}", act.Key * 10 + End, act.Value.ending);
            }
            var quests = StoryQuests.Build();
            var pages = Pages();
            for (int i = 0; i < pages.Count; i++) yield return (pages[i].Title, Of(pages[i], quests, i), pages[i].Text);
            foreach (var quest in quests) yield return (quest.Id, quest.ActNumber * 10 + quest.Step * Quest, quest.Title + ". " + quest.Description);
            foreach (var page in PeoplePages.All) yield return ($"person {page.id} {page.afterAct}", page.afterAct * 10 + People, page.text);
        }

        /// <summary>All that is told in an act, but for the pages about the people.</summary>
        public static string Act(int act) => string.Join("\n\n", All().Where(t => t.place >= act * 10 && t.place < act * 10 + People && !t.name.StartsWith("person")).OrderBy(t => t.place).Select(t => t.text));
    }
}
