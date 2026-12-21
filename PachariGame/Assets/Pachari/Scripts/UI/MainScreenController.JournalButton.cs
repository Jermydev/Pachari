using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Journal's button in the top bar. It opens a window over the page you are on, and has a number while whole treasure maps wait.</summary>
    public partial class MainScreenController
    {
        private VisualElement journalRow;
        private Label journalRowCount;

        private VisualElement CreateJournalRow()
        {
            journalRow = CreateNavRow("J", "badge--journal", "Journal", JournalPicture("journal"), out journalRowCount);
            journalRow.AddToClassList("nav-half");
            journalRow.RegisterCallback<ClickEvent>(_ => ShowJournal());
            RefreshJournalButton();
            return journalRow;
        }

        private void RefreshJournalButton()
        {
            if (journalRowCount == null || currentSession == null) return;
            int maps = currentSession.Maps.WholeMaps;
            SetNavCount(journalRowCount, maps > 9 ? "9+" : maps > 0 ? $"{maps}" : "",
                maps > 0 ? $"Journal\n{(maps == 1 ? "A treasure map is" : $"{maps} treasure maps are")} whole. Find out where to dig!" : "Journal\nTreasure maps, stories and secret recipes", true);
        }
    }
}
