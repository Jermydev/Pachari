using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The debug tools of the story, below those of the skills: back to the beginning, one quest further, or to any act.</summary>
    public partial class MainScreenController
    {
        private DropdownField debugAct;
        private static string DebugActName(int act) => act > QuestJournal.LastActNumber ? "The end" : $"Act {act}";

        private void SetUpStoryTools(VisualElement tools)
        {
            tools.Q("debug-story")?.RemoveFromHierarchy();
            var section = new VisualElement { name = "debug-story" };
            section.Add(Words("DEBUG · STORY", "debug__title"));
            var row = Div("debug__row");
            Button Tool(string name, string text, string tip, System.Action act)
            {
                var button = new Button(() => { if (currentSession != null) act(); }) { name = name, text = text, tooltip = "Developer test: " + tip };
                button.AddToClassList("button");
                button.AddToClassList("debug__button");
                row.Add(button);
                return button;
            }
            Tool("debug-story-finish", "Finish this quest", "finish the main quest you are on, with its rewards", FinishStoryQuest);
            Tool("debug-story-reset", "Reset story", "start the main story again from Act 1", () => AskToGoToAct(1));
            debugAct = new DropdownField { name = "debug-story-act", choices = Enumerable.Range(1, GameSession.EndOfTheStory).Select(DebugActName).ToList(), index = 0, tooltip = "The act to go to" };
            debugAct.AddToClassList("debug__act");
            row.Add(debugAct);
            Tool("debug-story-go", "Go to this act", "jump to the beginning of the act you picked", () => AskToGoToAct(debugAct.index + 1));
            section.Add(row);
            tools.Add(section);
        }

        private void AskToGoToAct(int act)
        {
            bool isEnd = act > QuestJournal.LastActNumber;
            AskFirst(act == 1 ? "Start the story again from Act 1?" : isEnd ? "Go to the end of the story?" : $"Go to the beginning of Act {act}?",
                (act == 1 ? "All main quests are open again and nothing counts as read." : isEnd ? "All main quests count as done, without their rewards." : "Earlier main quests count as done, without their rewards. Later ones start over.")
                + " Your items, gold, skills and town stay as they are.", "Cancel", act == 1 ? "Start again" : "Go there", () => GoToActNow(act));
        }

        private void GoToActNow(int act)
        {
            if (currentSession == null) return;
            RemoveActEnding();
            SetDebugSkillsOpen(false);
            currentSession.GoToAct(act);
            storyAct = 0;
            storyScrolls.Clear();
            ShowQuests();
            RefreshQuestView();
            RefreshFireSign();
            RefreshQuestNavigation();
            // The first act has its prologue and its beginning by itself, as in a new game.
            if (StorySwitch.IsOn && act > 1 && act <= QuestJournal.LastActNumber)
                Read(currentSession.Fire.AtBeginningOf(act).Select(FireLeaf).Prepend(BeginningLeaf(act, "Close")).ToList());
        }

        private void FinishStoryQuest()
        {
            var quests = currentSession.Quests;
            if (IsActEndingOpen) return;
            if (quests.ActNews > 0) { ShowActEnding(); return; } // first what has just ended
            if (quests.LastActWaits) { ShowQuests(); BeginLastAct(); return; }
            string name = quests.Current?.Title;
            ShowNotice(name == null ? "Every main quest is done." : currentSession.FinishQuestNow() ? $"Finished: {name}." : quests.LastMessage, listed: false);
        }
    }
}
