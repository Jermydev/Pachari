using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>What a quest tells, to read again at any time: before it is done, while it runs and after it was handed in.</summary>
    public partial class MainScreenController
    {
        private VisualElement readFrom; // the button that opened the text: whoever plays with keys is back there afterwards

        // Only of quests the story has come to: a later one gives nothing away.
        private bool HasStoryText(QuestDefinition quest) => !string.IsNullOrEmpty(quest.Description) && currentSession.Quests.HasComeTo(quest.Id);

        /// <summary>The button on a quest card. Null while the story is switched off.</summary>
        private Button ReadQuestButton(QuestDefinition quest)
        {
            if (!HasStoryText(quest)) return null;
            Button button = null;
            button = SmallButton("Read the story", () => ReadQuest(quest, button));
            button.name = "read-" + quest.Id;
            button.tooltip = "Read what this quest tells again";
            button.AddToClassList("quest-card__read");
            return button;
        }

        private void ReadQuest(QuestDefinition quest, VisualElement from = null)
        {
            if (IsActEndingOpen || !HasStoryText(quest)) return;
            readFrom = from;
            Read(new[] { new ActLeaf { Draw = button => OpenActWindow($"ACT {quest.ActNumber}", quest.Title, null, button).Add(StoryWords(quest.Description, QuestFace(quest, small: true), "act-ending__text")) } });
        }
    }
}
