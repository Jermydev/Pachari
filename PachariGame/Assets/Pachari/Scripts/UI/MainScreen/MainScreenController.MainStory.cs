using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The main story button of the Quest Board: the act, the name of the quest of now in large letters, and how many quests of the act are done.
    /// It stands on every tab of the board and leads to the quests of the story. The journal says the same on the page of an act.
    /// </summary>
    public partial class MainScreenController
    {
        private Button storyTabButton;
        private Label storyTabAct, storyTabCount, storyTabQuest, storyTabBeside;
        private VisualElement storyTabFill;

        private void SetUpMainStory(VisualElement root)
        {
            storyTabButton = root.Q<Button>("quest-tab-story");
            if (storyTabButton == null || storyTabButton.childCount > 0) return;
            storyTabButton.Add(Words("Quests", "quest-story-tab__name")); // all it says on a computer, where the act stands at the right of the head
            var top = Div("quest-story-tab__line");
            top.Add(storyTabAct = Words("", "quest-story-tab__act"));
            top.Add(storyTabCount = Words("", "quest-story-tab__count"));
            var middle = Div("quest-story-tab__line");
            middle.Add(storyTabQuest = Words("", "quest-story-tab__quest"));
            middle.Add(storyTabBeside = Words("", "quest-story-tab__beside"));
            storyTabButton.Add(top);
            storyTabButton.Add(middle);
            var (bar, fill) = ActBar();
            storyTabFill = fill;
            storyTabButton.Add(bar);
            foreach (var part in storyTabButton.Query<VisualElement>().ToList().Where(e => e != storyTabButton)) part.pickingMode = PickingMode.Ignore;
            storyTabButton.clicked += () => SetQuestView(QuestJournalView.Active);
        }

        private void RefreshMainStory()
        {
            if (storyTabButton == null) return;
            var journal = currentSession.Quests;
            int act = journal.CurrentActNumber;
            storyTabButton.EnableInClassList("quest-story-tab--selected", boardTab == BoardTab.Story);
            storyTabAct.text = $"{(StorySwitch.IsOn ? "MAIN STORY" : "MAIN QUESTS")}  ·  {QuestBoardWords.ActName(journal, act).ToUpperInvariant()}";
            storyTabCount.text = QuestBoardWords.CountText(journal, act);
            storyTabQuest.text = QuestBoardWords.QuestName(journal);
            storyTabBeside.text = QuestBoardWords.Beside(journal);
            SetDisplay(storyTabBeside, storyTabBeside.text.Length > 0);
            storyTabFill.style.width = ActShare(act);
        }

        private Length ActShare(int act) => QuestBoardWords.ActCount(currentSession.Quests, act) is var (done, all) ? Length.Percent(100f * done / all) : 0f;

        private static (VisualElement bar, VisualElement fill) ActBar()
        {
            var bar = Div("act-bar");
            var fill = Div("act-bar__fill");
            bar.Add(fill);
            return (bar, fill);
        }

        /// <summary>On the page of an act in the journal: the quest of now, when it is the act of now, and how far the act is.</summary>
        private VisualElement ActProgress(int act)
        {
            var journal = currentSession.Quests;
            var part = Div("act-progress");
            if (act == journal.CurrentActNumber) part.Add(Words(QuestBoardWords.QuestName(journal), "act-progress__quest"));
            part.Add(Words(QuestBoardWords.CountText(journal, act), "act-progress__count"));
            var (bar, fill) = ActBar();
            fill.style.width = ActShare(act);
            part.Add(bar);
            return part;
        }
    }
}
