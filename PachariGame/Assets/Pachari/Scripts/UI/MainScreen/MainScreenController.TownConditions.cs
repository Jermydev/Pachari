using System.Collections.Generic;
using System.Linq;
using Pachari.Game;

namespace Pachari.UI
{
    /// <summary>What the next level of a building waits for (see <see cref="TownConditions"/>): the words in the town and in the building's window, and the message when it is reached.</summary>
    public partial class MainScreenController
    {
        private Dictionary<string, (int level, string words)> townWaits = new();
        private GameSession townWaitsOf;

        /// <summary>Looked up now and then, since levels, acts and finds come from everywhere.</summary>
        /// <param name="tell">Say what can be raised now. Not after a building rose: its own message says what that opens.</param>
        private void RefreshTownConditions(bool tell)
        {
            if (currentSession == null) return;
            var now = new Dictionary<string, (int level, string words)>();
            foreach (var building in TownCatalog.Buildings)
                if (TownConditions.Holding(currentSession, building.Id) is { } hold) now[building.Id] = (hold.Level, hold.Describe(currentSession));
            bool known = townWaitsOf == currentSession; // another profile has its own past
            var before = townWaits;
            (townWaits, townWaitsOf) = (now, currentSession);
            if (shownHost == null) town?.ShowWaiting(now.ToDictionary(w => w.Key, w => w.Value.words));
            if (town?.SelectedId is { } open && before.GetValueOrDefault(open) != now.GetValueOrDefault(open)) MarkRebuildDirty();
            if (!known || !tell) return;
            foreach (var (id, waited) in before)
                if (!now.ContainsKey(id) && currentSession.Town.GetLevel(id) + 1 == waited.level) ShowNotice(TownReady(id, waited.level));
        }

        private static string TownReady(string buildingId, int level) =>
            level == 1 ? $"You can rebuild the {TownCatalog.Find(buildingId).Name} in the town now." : $"You can raise the {TownCatalog.Find(buildingId).Name} to level {level} now.";

        private void ShowTownCondition(TownHold hold)
        {
            SetDisplay(rebuildCondition, hold != null);
            SetDisplay(rebuildConditionGo, hold != null);
            rebuildConditionText.text = hold?.Describe(rebuildSession) ?? "";
            if (hold != null) rebuildConditionGo.text = hold.First.WayThere(rebuildSession).words;
        }

        private void GoToTownCondition()
        {
            if (rebuildSession != null && TownConditions.Holding(rebuildSession, town?.SelectedId) is { } hold) OpenFound(hold.First.WayThere(rebuildSession).link);
        }
    }
}
