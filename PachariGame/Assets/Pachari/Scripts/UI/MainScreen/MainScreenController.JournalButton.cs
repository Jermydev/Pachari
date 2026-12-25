using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Journal's button in the top bar. It opens a window over the page you are on, and has a number while whole treasure maps or the rewards of finished sets wait, and a dot when there is something new about the people of the story.</summary>
    public partial class MainScreenController
    {
        private VisualElement journalRow;
        private Label journalRowCount;

        private VisualElement CreateJournalRow()
        {
            journalRow = CreateNavRow("J", "badge--journal", "Journal", JournalPicture("journal"), out journalRowCount);
            journalRow.AddToClassList("nav-half");
            journalRow.RegisterCallback<ClickEvent>(_ => ShowJournal(TabThatWaits()));
            RefreshJournalButton();
            return journalRow;
        }

        private JournalTab TabThatWaits() => currentSession == null ? journalTab : currentSession.Maps.HasMap ? JournalTab.Map
            : currentSession.ItemSets.ReadyCount > 0 ? JournalTab.Sets : currentSession.People.HasAnyNews ? JournalTab.People : journalTab;

        private void RefreshJournalButton()
        {
            if (journalRowCount == null || currentSession == null) return;
            int maps = currentSession.Maps.WholeMaps, sets = currentSession.ItemSets.ReadyCount, waiting = maps + sets;
            bool news = currentSession.People.HasAnyNews;
            string about = maps > 0 ? $"{(maps == 1 ? "A treasure map is" : $"{maps} treasure maps are")} whole. Find out where to dig!" : "";
            if (sets > 0) about += (about == "" ? "" : "\n") + (sets == 1 ? "A finished set has a reward for you" : $"{sets} finished sets have a reward for you");
            if (news) about += (about == "" ? "" : "\n") + "There is something new to read about the people you met";
            SetNavCount(journalRowCount, waiting > 9 ? "9+" : waiting > 0 ? $"{waiting}" : "", "Journal\n" + (about == "" ? StorySwitch.IsOn ? "Treasure maps, sets, stories, people and secret recipes" : "Treasure maps, sets, stories and secret recipes" : about), true);
            // Something to read is no number of things to do: a dot is enough.
            ShowNavDot(journalRowCount, news && waiting == 0);
        }

        /// <summary>Call it after SetNavCount, and only where there is no number.</summary>
        private static void ShowNavDot(Label count, bool shown)
        {
            count.EnableInClassList("nav-tile__count--dot", shown);
            if (shown) count.style.display = DisplayStyle.Flex;
        }
    }
}
