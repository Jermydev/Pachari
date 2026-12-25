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
    /// The town screen's rebuild panel: for the selected building, what its next level asks for (a bar for
    /// each need, with a button to give what is in the bank) and what the building gives now and next.
    /// </summary>
    public partial class MainScreenController
    {
        private sealed class RebuildRow
        {
            public VisualElement Root, Fill;
            public Label Name, Amount, Source, Guests;
            public Image Picture;
            public Button Give;
            public ItemDefinition Item => Name.userData as ItemDefinition;
        }

        private VisualElement rebuildPanel, rebuildList;
        private ScrollView rebuildScroll;
        private VisualElement rebuildLevelRow, rebuildCondition;
        private Label rebuildConditionText;
        private Button rebuildConditionGo;
        private Label rebuildTitle, rebuildLevel, rebuildNow, rebuildNext, rebuildNote;
        private readonly List<RebuildRow> rebuildRows = new();
        private GameSession rebuildSession;
        private bool rebuildDirty;
        private string rebuildBuilding;

        private void SetupTownRebuild(VisualElement townRoot)
        {
            townRoot.Q("town-rebuild")?.RemoveFromHierarchy();
            rebuildRows.Clear();
            rebuildPanel = new VisualElement { name = "town-rebuild" };
            rebuildPanel.AddToClassList("town-rebuild");
            rebuildPanel.style.display = DisplayStyle.None;
            var head = new VisualElement();
            head.AddToClassList("town-rebuild__head");
            rebuildTitle = new Label();
            rebuildTitle.AddToClassList("town-rebuild__title");
            var close = new Button(() => town?.Select(null)) { text = "×", tooltip = "Close" };
            close.AddToClassList("button");
            close.AddToClassList("town-rebuild__close");
            head.Add(rebuildTitle);
            rebuildPin = new Button(PinRebuildGoal) { tooltip = "Show this goal under Goals in the top bar" };
            rebuildPin.AddToClassList("button");
            rebuildPin.AddToClassList("goal-pin");
            head.Add(close);
            rebuildLevel = new Label();
            rebuildLevel.AddToClassList("town-rebuild__level");
            var levelRow = Div("town-rebuild__level-row"); // the pin is for the building, not for a quest above it
            levelRow.Add(rebuildLevel);
            levelRow.Add(rebuildPin);
            rebuildLevelRow = levelRow;
            rebuildCondition = Div("town-rebuild__condition");
            rebuildCondition.Add(rebuildConditionText = Words("", "town-rebuild__condition-text"));
            rebuildCondition.Add(rebuildConditionGo = new Button(GoToTownCondition) { name = "town-condition-go", enableRichText = false });
            rebuildConditionGo.AddToClassList("button");
            rebuildNow = new Label();
            rebuildNow.AddToClassList("town-rebuild__bonus");
            rebuildNext = new Label();
            rebuildNext.AddToClassList("town-rebuild__bonus");
            rebuildNext.AddToClassList("town-rebuild__bonus--next");
            var needsTitle = new Label("To rebuild it, give:");
            needsTitle.AddToClassList("town-rebuild__section");
            rebuildList = Div("town-rebuild__list");
            rebuildNote = new Label();
            rebuildNote.AddToClassList("town-rebuild__note");
            // The people, their quests and four needs are too tall for a small screen (a Steam Deck): all below the title scrolls together.
            rebuildScroll = new ScrollView(ScrollViewMode.Vertical) { name = "town-rebuild-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            rebuildScroll.AddToClassList("town-rebuild__scroll");
            foreach (var part in new VisualElement[] { TownPeoplePart(), levelRow, rebuildCondition, rebuildNow, rebuildNext, needsTitle, rebuildList, rebuildNote })
                rebuildScroll.Add(part);
            rebuildPanel.Add(head);
            rebuildPanel.Add(rebuildScroll);
            rebuildPanel.RegisterCallback<GeometryChangedEvent>(e => { if (Mathf.Abs(e.newRect.width - e.oldRect.width) > 1f) ReserveForPanel(); });
            townRoot.Q(className: "town__body").Add(rebuildPanel);
            rebuildPanel.schedule.Execute(() => { if (rebuildDirty && !IsBoardPressed) RefreshTownRebuild(); }).Every(250);
        }

        private void BindTownRebuild(GameSession session)
        {
            UnbindTownRebuild();
            rebuildSession = session;
            session.Town.LevelChanged += OnRebuildLevelChanged;
            session.Town.ProgressChanged += OnRebuildProgressChanged;
            session.Town.SharedChanged += MarkRebuildDirty;
            session.GoldChanged += OnRebuildGoldChanged;
            session.Inventory.Changed += OnRebuildInventoryChanged;
            session.Inventory.Marks.Changed += MarkRebuildDirty;
            if (town != null) town.SelectionChanged += RefreshTownRebuild;
            ListenToTownGifts(session.TownGifts);
            RefreshTownConditions(true);
            RefreshHostTown();
            RefreshTownRebuild();
            questsDirty = true; // the marks of the people come with the next look at the quests
        }

        private void UnbindTownRebuild()
        {
            if (rebuildSession == null) return;
            rebuildSession.Town.LevelChanged -= OnRebuildLevelChanged;
            rebuildSession.Town.ProgressChanged -= OnRebuildProgressChanged;
            rebuildSession.Town.SharedChanged -= MarkRebuildDirty;
            rebuildSession.GoldChanged -= OnRebuildGoldChanged;
            rebuildSession.Inventory.Changed -= OnRebuildInventoryChanged;
            rebuildSession.Inventory.Marks.Changed -= MarkRebuildDirty;
            if (town != null) town.SelectionChanged -= RefreshTownRebuild;
            rebuildSession = null;
            ListenToTownGifts(null);
            shownHost = null;
            prefersOwnTown = false;
            ForgetTownPeople();
            HideRebuildPanel();
        }

        private void HideRebuildPanel()
        {
            if (rebuildPanel != null) rebuildPanel.style.display = DisplayStyle.None;
            SetRebuildSide(false);
        }

        // On the left a long list needs the whole height: the town's box and the hunter's step aside as long as it is open.
        private void SetRebuildSide(bool onLeft)
        {
            rebuildPanel?.EnableInClassList("town-rebuild--left", onLeft);
            uiRoot?.Q("town-view")?.EnableInClassList("town--window-left", onLeft);
        }

        private void MarkRebuildDirty() => rebuildDirty = true;
        private void OnRebuildProgressChanged(string id) => rebuildDirty = true;
        private void OnRebuildGoldChanged(long gold) => rebuildDirty = true;
        private void OnRebuildInventoryChanged(string id, long count) => rebuildDirty = true;

        private void OnRebuildLevelChanged(string id, int level)
        {
            rebuildDirty = true;
            var building = TownCatalog.Find(id);
            if (building == null) return;
            string message = $"{building.Name} rebuilt: level {level}. {TownBonuses.Describe(id, level)}";
            if (id == TownConditions.Hall && level > 0) message += level == 1 ? WhatTheHallOpens() : $". Now the other buildings can go up to level {level}";
            ShowNotice(message);
        }

        // The first level of the hall opens the ruins, but some of them wait for a skill as well: said only while that is so for this player.
        private string WhatTheHallOpens()
        {
            var ruins = TownCatalog.Buildings.Where(b => rebuildSession.Town.GetLevel(b.Id) == 0).ToList();
            if (ruins.Count == 0) return "";
            var skill = ruins.SelectMany(b => TownConditions.Holding(rebuildSession, b.Id)?.Missing ?? Array.Empty<TownCondition>()).FirstOrDefault(c => c.Kind == TownConditionKind.Skill);
            return skill == null ? ". Now the other ruins can be rebuilt" : $". Now other ruins can be rebuilt. Some of them also need a skill at level {skill.Count}";
        }

        private void RefreshTownRebuild()
        {
            rebuildDirty = false;
            var building = TownCatalog.Find(town?.SelectedId);
            if (rebuildPanel == null || rebuildSession == null || building == null)
            {
                HideRebuildPanel();
                town?.SetReserved(0f, false);
                rebuildBuilding = null;
                return;
            }
            // Selecting another building starts a fresh list.
            if (rebuildBuilding != building.Id)
            {
                rebuildList.Clear();
                rebuildRows.Clear();
                rebuildScroll.scrollOffset = Vector2.zero;
                townPerson = null;
            }
            rebuildBuilding = building.Id;
            RefreshTownPeople(building);

            rebuildPanel.style.display = DisplayStyle.Flex;
            if (shownHost != null)
            {
                ShowHostBuilding(building, shownHost);
                ReserveForPanel();
                return;
            }
            var state = rebuildSession.Town;
            int level = state.GetLevel(building.Id);
            var waits = TownConditions.Holding(rebuildSession, building.Id);
            bool unknown = waits != null && level == 0; // nothing but what it waits for, and whoever is there
            ShowTownCondition(waits);
            rebuildTitle.text = unknown ? TownView.Unknown : building.Name;
            rebuildTitle.EnableInClassList("town-unknown", unknown);
            SetDisplay(rebuildLevelRow, !unknown);
            SetDisplay(rebuildNow, !unknown);
            RefreshRebuildPin(level);
            rebuildLevel.text = level >= TownCatalog.MaxLevel ? $"Level {level} / {TownCatalog.MaxLevel}: fully rebuilt"
                : $"Level {level} / {TownCatalog.MaxLevel}, going to level {level + 1}";
            rebuildNow.text = "Now: " + TownBonuses.Describe(building.Id, level);
            SetDisplay(rebuildNext, level < TownCatalog.MaxLevel && !unknown);
            rebuildNext.text = level < TownCatalog.MaxLevel ? "Next level: " + TownBonuses.Describe(building.Id, level + 1) : "";
            int shared = state.SharedLevel(building.Id);
            rebuildNote.text = shared > level ? $"In the host's camp you use their level {shared} for this."
                : TownBonuses.IsShared(building.Id) ? "Campmates use your level for this while they are in your camp." : "";
            var needs = unknown ? Array.Empty<TownNeed>() : state.NextNeeds(building.Id);
            if (unknown) rebuildNote.text = state.NextNeeds(building.Id).Select((_, i) => state.Given(building.Id, i)).Any(given => given > 0) ? "What you gave here stays given." : "";
            SetDisplay(rebuildNote, rebuildNote.text.Length > 0);

            SetDisplay(rebuildScroll.Q<Label>(className: "town-rebuild__section"), needs.Count > 0);
            while (rebuildRows.Count < needs.Count) AddRebuildRow();
            for (int i = 0; i < rebuildRows.Count; i++)
            {
                var row = rebuildRows[i];
                SetDisplay(row.Root, i < needs.Count);
                if (i >= needs.Count) continue;
                var need = needs[i];
                long given = state.Given(building.Id, i), left = Math.Max(0, need.Count - given);
                long have = need.IsGold ? rebuildSession.Gold : rebuildSession.CountToGive(need.ItemId);
                long canGive = Math.Min(left, have);
                row.Name.text = need.IsGold ? "Gold" : database?.FindItem(need.ItemId)?.DisplayName ?? need.ItemId;
                row.Guests.text = GuestsPart(building.Id, i, need);
                SetDisplay(row.Guests, row.Guests.text.Length > 0);
                SetDisplay(row.Give, true);
                row.Amount.text = $"{given:N0} / {need.Count:N0}";
                row.Fill.style.width = Length.Percent(100f * Mathf.Clamp01((float)given / need.Count));
                row.Root.EnableInClassList("town-need--done", left == 0);
                ShowNeededItem(row, need.IsGold ? null : database.FindItem(need.ItemId), need.IsGold);
                row.Give.text = left == 0 ? "Done" : canGive > 0 ? $"Give {canGive:N0}" : $"You have {have:N0}";
                if (left > 0 && canGive > 0 && !need.IsGold && rebuildSession.IsLocked(need.ItemId)) row.Give.text = "Locked";
                else if (left > 0 && canGive > 0 && !need.IsGold && rebuildSession.IsInUse(need.ItemId)) row.Give.text = GiveInUse; // asks first
                if (left > 0 && waits != null) row.Give.text = $"You have {have:N0}";
                bool kept = left > 0 && have == 0 && !need.IsGold && rebuildSession.Inventory.Count(need.ItemId) > 0;
                if (kept) row.Give.text = "In a gear set";
                Allow(row.Give, left == 0 ? "This part is done." : waits != null ? rebuildConditionText.text : canGive > 0 ? null : kept ? "Your last one belongs to a saved gear set, so it stays." : "You have none to give yet.");
                string buildingId = building.Id;
                int need_ = i;
                row.Give.userData = (buildingId, need_);
            }
            ReserveForPanel();
        }

        // It lies over the picture, on the side where the building is not.
        private void ReserveForPanel()
        {
            if (town?.SelectedId is not { } id || rebuildPanel.style.display == DisplayStyle.None) return;
            float width = rebuildPanel.resolvedStyle.width;
            bool onLeft = town.IsOnRight(id, isTownWide);
            SetRebuildSide(onLeft);
            town.SetReserved((float.IsNaN(width) || width <= 0f ? 360f : width) + 16f, onLeft);
        }

        private readonly Dictionary<string, (string line, string places)> needSources = new();

        private void ShowNeededItem(RebuildRow row, ItemDefinition item, bool isGold)
        {
            row.Name.userData = item;
            if (item != null && item == townCountItem) RefreshTownCountLine();
            row.Picture.image = item != null ? ItemImage(item) : null;
            row.Picture.EnableInClassList("town-need__picture--gold", isGold);
            row.Root.EnableInClassList("town-need--no-item", item == null);
            if (item == null) row.Root.RemoveFromClassList("town-need--lit");
            row.Source.text = item == null ? "" : NeedSource(item.Id).line;
            SetDisplay(row.Source, row.Source.text.Length > 0);
        }

        // The item card says more under a need of the town: the places themselves, and not only the skill.
        private string PlacesFor(VisualElement anchor, ItemDefinition item) => IsTownNeed(anchor) ? NeedSource(item.Id).places : "";
        private static bool IsTownNeed(VisualElement anchor) => ItemHover.WholeOf(anchor).ClassListContains("town-need");

        // And how many the player has: the bank says that in its slot. It counts on while the card is open.
        private Label townCount;
        private ItemDefinition townCountItem;

        private void ShowTownCount(VisualElement anchor, ItemDefinition item)
        {
            townCount = null;
            if (!IsTownNeed(anchor) || currentSession == null) return;
            townCountItem = item;
            var line = Div("equipment-tooltip__stat");
            line.Add(townCount = Words("", "equipment-tooltip__stat-value"));
            townCount.name = "town-count";
            equipmentTooltipStats.Add(line);
            RefreshTownCountLine();
        }

        private void RefreshTownCountLine()
        {
            if (townCount?.panel != null && currentSession != null) townCount.text = $"You have {currentSession.Inventory.Count(townCountItem.Id):N0}";
        }

        /// <summary>Where a needed good comes from, in the item library's own words: a short line for the row, and at most four for the item card.</summary>
        private (string line, string places) NeedSource(string itemId)
        {
            if (needSources.TryGetValue(itemId, out var known)) return known;
            var item = database?.FindItem(itemId);
            var found = item == null ? null : ItemCatalog.GetVisualProvenance(item, database).FirstOrDefault(g => g.Title == "Found in");
            var entries = found?.Entries.Where(e => e.Details.Count > 0).ToList();
            if (entries == null || entries.Count == 0) return needSources[itemId] = ("", "");
            string Cut(string text) => text.Length > 64 ? text.Substring(0, 61) + "..." : text;
            string line = Cut($"{entries[0].Name}: {entries[0].Details[0]}");
            const int most = 4;
            var places = entries.Take(entries.Count > most ? most - 1 : most).Select(e => Cut($"{e.Name}: {e.Details[0]}")).ToList();
            if (entries.Count > most) places.Add($"and {entries.Count - places.Count} more");
            return needSources[itemId] = (line, string.Join("\n", places));
        }

        private void AddRebuildRow()
        {
            var row = new RebuildRow { Root = new VisualElement(), Fill = new VisualElement(), Name = new Label(), Amount = new Label(), Source = new Label { enableRichText = false }, Guests = new Label { enableRichText = false }, Picture = Picture(null, "town-need__picture"), Give = new Button() };
            row.Source.AddToClassList("town-need__source");
            row.Guests.AddToClassList("town-need__source");
            row.Guests.AddToClassList("town-need__guests");
            row.Root.AddToClassList("town-need");
            row.Name.AddToClassList("town-need__name");
            row.Amount.AddToClassList("town-need__amount");
            row.Name.AddToClassList(UiFeel.ItemLinkClass);
            row.Source.AddToClassList("town-need__where");
            // Picture, name and the line below open the same thing, so they light up together.
            ItemHover.MarkRow(row.Root, () => row.Item, row.Picture, row.Name, row.Source);
            foreach (var about in new VisualElement[] { row.Picture, row.Name, row.Source })
            {
                about.RegisterCallback<ClickEvent>(_ => { if (row.Item is { } item) ShowItemInfo(item); });
                about.RegisterCallback<PointerEnterEvent>(_ => row.Root.EnableInClassList("town-need--lit", row.Item != null && !phoneLayout));
                about.RegisterCallback<PointerLeaveEvent>(_ => row.Root.RemoveFromClassList("town-need--lit"));
            }
            row.Give.AddToClassList("button");
            row.Give.AddToClassList("town-need__give");
            row.Fill.AddToClassList("town-need__fill");
            var line = new VisualElement();
            line.AddToClassList("town-need__line");
            line.Add(row.Name);
            line.Add(row.Amount);
            var track = new VisualElement();
            track.AddToClassList("town-need__track");
            track.Add(row.Fill);
            var head = Div("town-need__head");
            var words = Div("town-need__words");
            words.Add(line);
            words.Add(track);
            head.Add(row.Picture);
            head.Add(words);
            row.Root.Add(head);
            row.Root.Add(row.Source);
            row.Root.Add(row.Guests);
            row.Root.Add(row.Give);
            var captured = row;
            row.Give.clicked += () =>
            {
                if (captured.Give.userData is HostNeed wanted) { GiveToHost(wanted); return; }
                if (captured.Give.userData is not ValueTuple<string, int> target || rebuildSession == null) return;
                var needs = rebuildSession.Town.NextNeeds(target.Item1);
                if (target.Item2 < needs.Count && !needs[target.Item2].IsGold && rebuildSession.IsLocked(needs[target.Item2].ItemId))
                {
                    ShowNotice(TradeRules.LockedMessage(captured.Name.text));
                    return;
                }
                if (target.Item2 < needs.Count && !needs[target.Item2].IsGold && rebuildSession.IsInUse(needs[target.Item2].ItemId))
                {
                    string itemId = needs[target.Item2].ItemId;
                    long count = Math.Min(rebuildSession.Town.Remaining(target.Item1, target.Item2), rebuildSession.CountToGive(itemId));
                    AskToGiveInUse(itemId, count, () =>
                    {
                        // A guest's gift can have finished the level meanwhile. Then another good stands at that place.
                        var now = rebuildSession?.Town.NextNeeds(target.Item1);
                        if (now != null && target.Item2 < now.Count && now[target.Item2].ItemId == itemId) rebuildSession.DonateToTown(target.Item1, target.Item2, count, alsoInUse: true);
                        RefreshTownRebuild();
                    });
                    return;
                }
                rebuildSession.DonateToTown(target.Item1, target.Item2, long.MaxValue);
                RefreshTownRebuild();
            };
            rebuildRows.Add(row);
            rebuildList.Add(row.Root);
        }
    }
}
