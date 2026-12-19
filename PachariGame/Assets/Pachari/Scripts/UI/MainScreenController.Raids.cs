using System;
using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Raids on the main screen: a line on the camp screen with the countdown and the trophies, and the raid page (RaidView).</summary>
    public partial class MainScreenController
    {
        private RaidView raidView;
        private Raids boundRaids;
        private Label campRaidCountdown, campRaidTrophies;
        private VisualElement campRaidShelf;
        private string raidGearStyle;
        private bool raidsDirty;
        private float raidsTimer;

        private void SetupRaids(VisualElement root)
        {
            var campView = root.Q("camp-view");
            if (campView == null) return;
            root.Q("raid-view")?.RemoveFromHierarchy();
            root.Q("camp-raids")?.RemoveFromHierarchy();

            raidView = new RaidView(database, ShowCamp) { TitleAfterName = TitleAfterName };
            raidView.ItemHovered += ShowEquipmentTooltip;
            raidView.ItemHoverEnded += HideEquipmentTooltip;
            campView.parent.Insert(campView.parent.IndexOf(campView) + 1, raidView.Element);

            var strip = new VisualElement { name = "camp-raids" };
            strip.AddToClassList("camp-raids");
            campView.Add(strip); // ArrangeCamp gives it its place
            AddLabel("camp-goals__title").text = "WEEKEND RAIDS";
            campRaidCountdown = AddLabel("camp-raids__countdown");
            campRaidShelf = new VisualElement();
            campRaidShelf.AddToClassList("camp-raids__shelf");
            strip.Add(campRaidShelf);
            campRaidTrophies = AddLabel("camp-raids__trophies");
            if (Debug.isDebugBuild)
                AddButton("camp-raids-test", "Debug: raids any day", () => { if (boundRaids != null) boundRaids.OpenForTesting = !boundRaids.OpenForTesting; });
            AddButton("camp-dungeons-open", "Dungeons together", ShowDungeonsTogether);
            AddButton("camp-raids-open", "Raids", () => { raidView.ShowPage(false); ShowRaids(); }).AddToClassList("button--primary");

            Label AddLabel(string style)
            {
                var label = new Label();
                label.AddToClassList(style);
                strip.Add(label);
                return label;
            }
            Button AddButton(string name, string text, Action clicked)
            {
                var button = new Button(clicked) { name = name, text = text };
                button.AddToClassList("button");
                button.AddToClassList("camp-raids__button");
                strip.Add(button);
                return button;
            }
        }

        private void BindRaids(GameSession session)
        {
            boundRaids = session.Raids;
            boundRaids.Changed += OnRaidsChanged;
            boundRaids.Opened += OnRaidsOpened;
            boundRaids.FightStarted += OnRaidFightStarted;
            boundRaids.FightEnded += OnRaidFightEnded;
            boundRaids.Told += OnRaidTold;
            raidView?.Bind(session);
            campRaidShelf?.Clear();
            raidsDirty = true;
        }

        private void UnbindRaids()
        {
            if (boundRaids == null) return;
            boundRaids.Changed -= OnRaidsChanged;
            boundRaids.Opened -= OnRaidsOpened;
            boundRaids.FightStarted -= OnRaidFightStarted;
            boundRaids.FightEnded -= OnRaidFightEnded;
            boundRaids.Told -= OnRaidTold;
            boundRaids = null;
            if (raidView == null) return;
            raidView.Visible = false;
            raidView.Bind(null);
        }

        private void ShowRaids()
        {
            if (raidView == null) return;
            ClearNavSelection();
            campRow.AddToClassList("skill-row--selected");
            raidView.Visible = true;
            itemToastStack?.AddToClassList("item-toast-stack--header");
        }

        private void ShowDungeonsTogether()
        {
            raidView?.ShowPage(true);
            ShowRaids();
        }

        private void TickRaids(float deltaSeconds)
        {
            raidsTimer -= deltaSeconds;
            if (boundRaids == null || (!raidsDirty && raidsTimer > 0f)) return;
            raidsTimer = boundRaids.IsFightOn ? .1f : 1f;
            raidsDirty = false;
            if (raidView != null && raidView.Visible) FollowGearStyle(ref raidGearStyle, boundRaids.Style);
            raidView?.Refresh();
            if (camp == null || !camp.Visible || campRaidCountdown == null) return;
            campRaidCountdown.text = RaidView.Countdown(boundRaids);
            campRaidCountdown.EnableInClassList("camp-raids__countdown--open", boundRaids.IsOpen);
            int trophies = boundRaids.TrophyCount;
            campRaidTrophies.text = trophies == 0 ? "" : $"+{trophies * RaidCatalog.TrophyXpPercent}% XP";
            campRaidTrophies.tooltip = "Raid trophies: more gathering and crafting XP";
            if (campRaidShelf.childCount == trophies) return;
            campRaidShelf.Clear();
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant).Where(b => boundRaids.HasTrophy(b.Id)))
            {
                var picture = new Image { image = RaidView.TrophyPicture(boss.Id), scaleMode = ScaleMode.ScaleToFit };
                picture.AddToClassList("camp-raids__trophy");
                campRaidShelf.Add(picture);
            }
        }

        private void OnRaidsChanged() => raidsDirty = true;
        private void OnRaidTold(string message) => ShowNotice(PlainNames(message)); // it may name another player

        private void OnRaidFightStarted()
        {
            ShowRaids();
            if (!string.IsNullOrEmpty(currentSession?.ActiveSkillId)) ShowNotice("Your other work waits until the fight is over", listed: false);
        }

        private void OnRaidsOpened()
        {
            const string message = "The weekend raids are open until Sunday night";
            ShowNotice(message, listed: false);
            notifications.AddEvent(message, DateTime.Now);
        }

        private void OnRaidFightEnded(RaidResult result)
        {
            string message = result.Boss.IsDungeon ? result.Won ? $"{result.Boss.Name} is cleared!" : $"Your group is out of {result.Boss.Name}"
                : result.Won ? $"{result.Boss.Name} is beaten!" : $"The fight with {result.Boss.Name} is over";
            notifications.AddEvent(message, DateTime.Now);
            // Someone who looked away in the meantime finds the result on the raid page.
            if (raidView == null || !raidView.Visible) ShowNotice(message + ". See the raid page in your camp", listed: false);
            QueueForecastRefresh();
        }
    }
}
