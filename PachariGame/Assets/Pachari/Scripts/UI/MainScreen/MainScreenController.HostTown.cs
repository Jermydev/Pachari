using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The host's town while the player is a guest in their camp: the town page shows it instead of the player's own, with
    /// what each building still wants and how much of it guests may give (see <see cref="TownGiftSync"/>). A button leads to the
    /// player's own town and back. The people and their quests are the player's own in both.
    /// </summary>
    public partial class MainScreenController
    {
        private TownGiftSync townLink;
        private TownGifts townGiftsOf;     // the one whose words are heard now
        private HostTown shownHost;        // whose town is on the page; null for the player's own
        private bool prefersOwnTown;
        private Button hostTownSwitch;
        private Label giftsOnTheWay;

        private void SetupHostTown(VisualElement townRoot)
        {
            townRoot.Q("town-switch")?.RemoveFromHierarchy();
            hostTownSwitch = new Button(SwitchTown) { name = "town-switch", enableRichText = false };
            hostTownSwitch.AddToClassList("button");
            hostTownSwitch.AddToClassList("town__switch");
            SetDisplay(hostTownSwitch, false);
            townRoot.Q(className: "town__header").Add(hostTownSwitch);
            townRoot.Q("town-gifts")?.RemoveFromHierarchy();
            giftsOnTheWay = new Label { name = "town-gifts", enableRichText = false };
            giftsOnTheWay.AddToClassList("town__gifts");
            SetDisplay(giftsOnTheWay, false);
            townRoot.Q(className: "town__header").Add(giftsOnTheWay);
            ListenToHostTown(game != null ? game.TownGifts : null);
        }

        private void ListenToHostTown(TownGiftSync link)
        {
            if (townLink != null) { townLink.Changed -= OnHostTownChanged; townLink.Told -= OnTownGiftTold; }
            townLink = link;
            if (townLink != null) { townLink.Changed += OnHostTownChanged; townLink.Told += OnTownGiftTold; }
        }

        private void ListenToTownGifts(TownGifts gifts)
        {
            if (townGiftsOf != null) { townGiftsOf.Told -= OnTownGiftTold; townGiftsOf.Changed -= MarkRebuildDirty; }
            townGiftsOf = gifts;
            if (townGiftsOf != null) { townGiftsOf.Told += OnTownGiftTold; townGiftsOf.Changed += MarkRebuildDirty; }
        }

        private void OnTownGiftTold(string text) => ShowNotice(PlainNames(text));

        private void OnHostTownChanged()
        {
            RefreshHostTown();
            MarkRebuildDirty();
        }

        /// <summary>A name in a title: one line, and nothing that looks like a style.</summary>
        private static string ShortName(string name)
        {
            name = PlainNames(name ?? "").Trim();
            return name.Length > 14 ? name.Substring(0, 13).TrimEnd() + "…" : name;
        }

        /// <summary>Puts the town on the page that belongs there: the host's for a guest, unless they look at their own.</summary>
        private void RefreshHostTown()
        {
            var host = currentSession != null ? townLink?.Host : null;
            if (host == null) prefersOwnTown = false; // the next camp starts with the host's town
            var show = prefersOwnTown ? null : host;
            RefreshGiftsOnTheWay();
            if (hostTownSwitch != null)
            {
                SetDisplay(hostTownSwitch, host != null);
                hostTownSwitch.parent.EnableInClassList("town__header--guest", show != null);
                if (host != null) hostTownSwitch.text = show != null ? "Go to my town" : $"Go to {ShortName(host.Name)}'s town";
            }
            if (town == null || currentSession == null) return;
            string owner = show != null ? $"{ShortName(show.Name)}'s town" : host != null ? "Your town" : "Town";
            town.ShowOwner(owner);
            if (show != shownHost)
            {
                shownHost = show;
                town.Bind(show != null ? show.Levels : currentSession.Town);
                RefreshTownMarks();
                MarkRebuildDirty();
            }
            if (show == null) { RefreshTownConditions(false); return; }
            town.ShowWaiting(show.Waiting.ToDictionary(id => id, _ => WaitsAtTheHost(show)));
            town.MarkPayable(TownCatalog.Buildings.Where(b => show.NeedsOf(b.Id).Any(n => townLink.CanGive(n) > 0)).Select(b => b.Id).ToList());
        }

        private static string WaitsAtTheHost(HostTown host) => $"{ShortName(host.Name)} can't raise this yet.";

        private void SwitchTown()
        {
            prefersOwnTown = !prefersOwnTown;
            town?.Select(null);
            RefreshHostTown();
            RefreshTownRebuild();
        }

        /// <summary>The Town button: a guest sees the host's town, also after a look at their own.</summary>
        private void OpenTown()
        {
            prefersOwnTown = false;
            RefreshHostTown();
            ShowTown();
        }

        /// <summary>For links about the player's own buildings.</summary>
        private void PreferOwnTown()
        {
            prefersOwnTown = true;
            RefreshHostTown();
        }

        /// <summary>The window of a building in the host's town, below the people who are there.</summary>
        private void ShowHostBuilding(TownCatalog.Building building, HostTown host)
        {
            int level = host.Levels.GetLevel(building.Id);
            bool waits = host.Waiting.Contains(building.Id), unknown = waits && level == 0;
            string name = ShortName(host.Name);
            SetDisplay(rebuildCondition, waits);
            SetDisplay(rebuildConditionGo, false);
            rebuildConditionText.text = WaitsAtTheHost(host);
            rebuildTitle.text = unknown ? TownView.Unknown : building.Name;
            rebuildTitle.EnableInClassList("town-unknown", unknown);
            SetDisplay(rebuildLevelRow, !unknown);
            SetDisplay(rebuildPin, false);
            rebuildLevel.text = level >= TownCatalog.MaxLevel ? $"Level {level} / {TownCatalog.MaxLevel}: fully rebuilt" : $"Level {level} / {TownCatalog.MaxLevel}, going to level {level + 1}";
            SetDisplay(rebuildNow, !unknown);
            rebuildNow.text = $"For {name} now: {TownBonuses.Describe(building.Id, level)}";
            SetDisplay(rebuildNext, level < TownCatalog.MaxLevel && !unknown);
            rebuildNext.text = level < TownCatalog.MaxLevel ? "Next level: " + TownBonuses.Describe(building.Id, level + 1) : "";
            var needs = host.NeedsOf(building.Id).ToList();
            SetDisplay(rebuildScroll.Q<Label>(className: "town-rebuild__section"), needs.Count > 0);
            rebuildNote.text = needs.Count > 0 ? $"Guests can give up to {100 - TownState.HostPercent}% of each good. The rest and all the gold come from {name}."
                : TownBonuses.IsShared(building.Id) && level > 0 ? "You use this level while you are in the camp, if yours is lower." : "";
            SetDisplay(rebuildNote, rebuildNote.text.Length > 0);
            while (rebuildRows.Count < needs.Count) AddRebuildRow();
            for (int i = 0; i < rebuildRows.Count; i++)
            {
                var row = rebuildRows[i];
                SetDisplay(row.Root, i < needs.Count);
                if (i < needs.Count) ShowHostNeed(row, needs[i], name);
            }
        }

        private void ShowHostNeed(RebuildRow row, HostNeed need, string hostName)
        {
            var item = need.IsGold ? null : database?.FindItem(need.Item);
            long left = need.Count - need.Given, have = need.IsGold ? 0 : currentSession.CountToGive(need.Item), can = townLink.CanGive(need);
            bool isGiving = townLink.IsGiving(need.Building, need.Item);
            row.Name.text = need.IsGold ? "Gold" : item?.DisplayName ?? "Something new";
            row.Name.userData = item;
            row.Amount.text = $"{need.Given:N0} / {need.Count:N0}";
            row.Fill.style.width = Length.Percent(100f * Mathf.Clamp01((float)need.Given / need.Count));
            row.Root.EnableInClassList("town-need--done", left == 0);
            var (sourceLine, sourceTip) = item == null ? ("", "") : NeedSource(item.Id);
            row.Source.text = sourceLine;
            row.Source.tooltip = sourceTip;
            SetDisplay(row.Source, sourceLine.Length > 0);
            row.Guests.text = left == 0 ? "" : need.IsGold ? $"Only {hostName} can pay the gold" : need.Room == 0 ? $"Guests gave their share. The rest is up to {hostName}" : $"Guests can still give {need.Room:N0}";
            SetDisplay(row.Guests, row.Guests.text.Length > 0);
            bool locked = item != null && have > 0 && TradeRules.IsItemLocked(currentSession, need.Item);
            SetDisplay(row.Give, !need.IsGold);
            row.Give.text = left == 0 ? "Done" : isGiving ? "Giving…" : locked ? "Locked" : can > 0 ? currentSession.IsInUse(need.Item) ? GiveInUse : $"Give {can:N0}" : $"You have {have:N0}";
            Allow(row.Give, left == 0 ? "This part is done." : isGiving ? $"Waiting for {hostName}'s game." : locked ? null : need.Room == 0 ? "Guests can't give more of this." : item == null ? "Your game doesn't know this yet." : can > 0 ? null : "You have none to give yet.");
            row.Give.userData = need;
        }

        private void GiveToHost(HostNeed need)
        {
            if (townLink == null || currentSession == null || database?.FindItem(need.Item) is not { } item) return;
            if (TradeRules.IsItemLocked(currentSession, need.Item)) { ShowNotice(TradeRules.LockedMessage(item.DisplayName)); return; }
            long count = townLink.CanGive(need);
            void Give()
            {
                // The host's town may have changed while the question was open.
                if (townLink?.Host?.Needs.FirstOrDefault(n => n.Building == need.Building && n.Item == need.Item) is { } now) townLink.Give(now, count);
                RefreshTownRebuild();
            }
            if (count > 0 && currentSession.IsInUse(need.Item)) AskToGiveInUse(need.Item, count, Give);
            else Give();
        }

        /// <summary>For the player's own building: what guests have given, and what this player's own gifts to other towns wait for.</summary>
        private string GuestsPart(string buildingId, int need, TownNeed asked)
        {
            long guests = rebuildSession.Town.GivenByGuests(buildingId, need);
            return guests <= 0 ? "" : $"From guests: {guests:N0} of up to {TownState.MostFromGuests(asked):N0}";
        }

        /// <summary>
        /// A line in the town's box as long as a gift waits for a host who went away before their game had it. Not while it is only
        /// on its way for a moment.
        /// </summary>
        private void RefreshGiftsOnTheWay()
        {
            if (giftsOnTheWay == null) return;
            var waiting = currentSession?.TownGifts.Held.Where(g => townLink?.IsWaiting(g) != false).ToList();
            bool any = waiting is { Count: > 0 };
            SetDisplay(giftsOnTheWay, any);
            if (!any) return;
            var goods = waiting.Where(g => g.host == waiting[0].host).GroupBy(g => g.item).Select(g => $"{g.Sum(x => x.count):N0} {database?.FindItem(g.Key)?.DisplayName ?? g.Key}").ToList();
            int others = waiting.Select(g => g.host).Distinct().Count() - 1;
            string text = $"On the way to {ShortName(waiting[0].name)}'s town: {string.Join(", ", goods.Take(3))}{(goods.Count > 3 ? " and more" : "")}. It gets there when you meet again."
                + (others > 0 ? $" Gifts for {(others == 1 ? "another town wait" : $"{others} other towns wait")}, too." : "");
            if (giftsOnTheWay.text != text) giftsOnTheWay.text = text;
        }
    }
}
