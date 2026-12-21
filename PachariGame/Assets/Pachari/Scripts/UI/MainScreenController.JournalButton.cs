using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Journal's button in the top bar. It opens a window over the page you are on, and has a number while whole treasure maps or the rewards of finished sets wait.</summary>
    public partial class MainScreenController
    {
        private VisualElement journalRow;
        private Label journalRowCount;

        private VisualElement CreateJournalRow()
        {
            journalRow = CreateNavRow("J", "badge--journal", "Journal", JournalPicture("journal"), out journalRowCount);
            journalRow.AddToClassList("nav-half");
            journalRow.RegisterCallback<ClickEvent>(_ => ShowJournal(currentSession?.ItemSets.ReadyCount > 0 && !currentSession.Maps.HasMap ? JournalTab.Sets : journalTab)); // to what waits
            RefreshJournalButton();
            return journalRow;
        }

        private void RefreshJournalButton()
        {
            if (journalRowCount == null || currentSession == null) return;
            int maps = currentSession.Maps.WholeMaps, sets = currentSession.ItemSets.ReadyCount, waiting = maps + sets;
            string about = maps > 0 ? $"{(maps == 1 ? "A treasure map is" : $"{maps} treasure maps are")} whole. Find out where to dig!" : "";
            if (sets > 0) about += (about == "" ? "" : "\n") + (sets == 1 ? "A finished set has a reward for you" : $"{sets} finished sets have a reward for you");
            SetNavCount(journalRowCount, waiting > 9 ? "9+" : waiting > 0 ? $"{waiting}" : "", "Journal\n" + (about == "" ? "Treasure maps, sets, stories and secret recipes" : about), true);
        }
    }
}
