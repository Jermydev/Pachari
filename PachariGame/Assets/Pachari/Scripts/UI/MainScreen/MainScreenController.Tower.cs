using System;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Endless Tower on the main screen: the way in from the dungeon list, and its page (TowerView).</summary>
    public partial class MainScreenController
    {
        private TowerView towerView;
        private Button towerPin;
        private EndlessTower boundTower;
        private Button towerButton;
        private SkillDefinition towerBackTo;
        private string waitingForTower = ""; // what the player was doing when the notice about waiting was last shown
        private string towerGearStyle;
        private bool towerDirty;
        private float towerTimer;

        private void SetupTower(VisualElement root)
        {
            var campView = root.Q("camp-view");
            if (campView == null) return;
            root.Q("tower-view")?.RemoveFromHierarchy();
            towerView = new TowerView(database, () =>
            {
                if (towerBackTo != null) Select(towerBackTo); else ShowCamp();
            });
            campView.parent.Insert(campView.parent.IndexOf(campView) + 1, towerView.Element);
            towerPin = new Button(() => { TogglePin(GoalKind.Tower, "tower", boundTower.BestFloor + 1); towerDirty = true; }) { tooltip = "Show this goal under Goals in the top bar" };
            towerPin.AddToClassList("button");
            towerPin.AddToClassList("goal-pin");
            towerView.AddBesideEnter(towerPin);
            ArrangeForPhone();
        }

        private void BindTower(GameSession session)
        {
            boundTower = session.Tower;
            boundTower.Changed += OnTowerChanged;
            boundTower.Ended += OnTowerEnded;
            boundTower.Told += OnTowerTold;
            towerView?.Bind(session);
            towerDirty = true;
            var extras = combatPanel?.DungeonExtras;
            if (extras == null || extras.childCount > 0) return;
            extras.AddToClassList("dungeon-extras");
            towerButton = new Button(ShowTower) { name = "tower-open" };
            var together = new Button(() => OpenParty(true)) { name = "dungeons-together-open", text = "Go with your party" };
            foreach (var button in new[] { towerButton, together })
            {
                button.AddToClassList("button");
                button.AddToClassList("dungeon-extras__button");
                button.AddToClassList("word-button");
                extras.Add(button);
            }
        }

        private void UnbindTower()
        {
            if (boundTower == null) return;
            boundTower.Changed -= OnTowerChanged;
            boundTower.Ended -= OnTowerEnded;
            boundTower.Told -= OnTowerTold;
            boundTower = null;
            towerBackTo = null;
            if (towerView == null) return;
            towerView.Visible = false;
            towerView.Bind(null);
        }

        private void ShowTower()
        {
            if (towerView == null) return;
            towerBackTo = selected ?? towerBackTo;
            ClearNavSelection();
            towerView.Visible = true;
            itemToastStack?.AddToClassList(phoneLayout ? "item-toast-stack--header" : "item-toast-stack--bar"); // not over the next floor
            PlaceContentToasts();
        }

        private void TickTower(float deltaSeconds)
        {
            towerTimer -= deltaSeconds;
            if (boundTower == null || (!towerDirty && towerTimer > 0f)) return;
            towerTimer = boundTower.IsRunning ? .1f : 1f;
            towerDirty = false;
            string doing = boundTower.IsRunning ? currentSession?.ActiveSkillId ?? "" : "";
            // Also when they start something new while they are up there: it would look stuck otherwise.
            if (doing != waitingForTower && doing.Length > 0 && doing != "farming") ShowNotice(currentSession.Combat.IsActive ? "Your own fight begins again from the start when you leave the Endless Tower" : "Your other work waits until you leave the Endless Tower", listed: false);
            waitingForTower = doing;
            if (towerView != null && towerView.Visible) FollowGearStyle(ref towerGearStyle, boundTower.Style);
            towerView?.Refresh();
            if (towerPin != null) towerPin.text = currentSession?.Pins.IsPinned(GoalKind.Tower, "tower", boundTower.BestFloor + 1) == true ? "Unpin goal" : $"Pin floor {boundTower.BestFloor + 1} as goal";
            if (towerButton == null) return;
            towerButton.text = boundTower.IsRunning ? $"The Endless Tower · you are on floor {boundTower.Floor.Number}"
                : boundTower.BestFloor > 0 ? $"The Endless Tower · best floor {boundTower.BestFloor}" : $"The Endless Tower · from level {TowerCatalog.MinimumLevel}";
        }

        private void OnTowerChanged() => towerDirty = true;

        private void OnTowerTold(string message) => ShowNotice(message);

        private void OnTowerEnded(TowerResult result)
        {
            notifications.AddEvent($"Endless Tower: {result.Floors} {(result.Floors == 1 ? "floor" : "floors")} beaten", DateTime.Now);
            if (towerView == null || !towerView.Visible) ShowNotice($"You are out of the Endless Tower. You beat {result.Floors} {(result.Floors == 1 ? "floor" : "floors")}", listed: false);
            QueueForecastRefresh();
        }
    }
}
