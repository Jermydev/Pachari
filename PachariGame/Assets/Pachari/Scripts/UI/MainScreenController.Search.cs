using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The magnifying glass in the top bar and its window. EverythingSearch finds things; this opens the right page for each.</summary>
    public partial class MainScreenController
    {
        private Button searchBox;
        private VisualElement searchWindow;
        private TextField searchField;
        private ScrollView searchList;
        private EverythingSearch everything;
        private readonly HashSet<SearchGroup> searchWhole = new();
        private readonly List<(VisualElement row, Action open)> searchRows = new();
        private int searchChosen;
        // Set by the town library, so a found item opens on its own page there.
        private Action<ItemDefinition> readInLibrary;
        private bool IsSearchOpen => searchWindow != null;

        private void SetupSearch(VisualElement root)
        {
            var more = root.Q<Button>("header-more");
            if (more == null) return;
            searchBox?.RemoveFromHierarchy();
            searchBox = new Button(ShowSearch) { name = "header-search", tooltip = "Search: find items, recipes, monsters, quests and everything else" };
            searchBox.AddToClassList("button");
            searchBox.AddToClassList("header-new-button");
            searchBox.AddToClassList("header-picture-button");
            searchBox.AddToClassList("header-search");
            AddHeaderPicture(searchBox, "header-picture--search");
            more.parent.Insert(more.parent.IndexOf(more), searchBox);
        }

        private void CloseSearch()
        {
            searchWindow?.RemoveFromHierarchy();
            searchWindow = null;
            searchField = null;
            searchList = null;
            everything = null;
            searchRows.Clear();
            searchWhole.Clear();
        }

        private void ShowSearch()
        {
            if (uiRoot == null || currentSession == null || database == null) return;
            CloseSearch();
            HideEquipmentTooltip();
            everything = new EverythingSearch(currentSession, database);
            var shade = searchWindow = RecordElement(uiRoot, new VisualElement { name = "search-window" }, "shade");
            shade.AddToClassList("search-shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseSearch(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("search-panel");
            var top = RecordElement(panel, new VisualElement(), "header");
            searchField = new TextField { name = "search-field", maxLength = 40 };
            searchField.AddToClassList("search-field");
            searchField.textEdition.placeholder = "Find an item, monster, page, setting...";
            searchField.textEdition.hidePlaceholderOnFocus = false;
            top.Add(searchField);
            RecordButton(top, "Close", CloseSearch);
            searchList = RecordElement(panel, new ScrollView(ScrollViewMode.Vertical), "list");
            searchField.RegisterValueChangedCallback(_ => { searchWhole.Clear(); searchChosen = 0; DrawSearch(); });
            panel.RegisterCallback<KeyDownEvent>(OnSearchKey, TrickleDown.TrickleDown);
            // The arrows choose a result; they must not also move the focus out of the box.
            panel.RegisterCallback<NavigationMoveEvent>(e => { e.StopPropagation(); panel.focusController?.IgnoreEvent(e); }, TrickleDown.TrickleDown);
            DrawSearch();
            searchField.Focus();
        }

        private void OnSearchKey(KeyDownEvent e)
        {
            switch (e.keyCode)
            {
                case KeyCode.Escape: CloseSearch(); break;
                case KeyCode.DownArrow: ChooseSearchRow(searchChosen + 1); break;
                case KeyCode.UpArrow: ChooseSearchRow(searchChosen - 1); break;
                case KeyCode.Return or KeyCode.KeypadEnter:
                    if (searchChosen >= 0 && searchChosen < searchRows.Count) searchRows[searchChosen].open();
                    break;
                default: return;
            }
            e.StopPropagation();
        }

        private void ChooseSearchRow(int index)
        {
            if (searchRows.Count == 0) return;
            searchChosen = (index + searchRows.Count) % searchRows.Count;
            for (int i = 0; i < searchRows.Count; i++) searchRows[i].row.EnableInClassList("search-row--chosen", i == searchChosen);
            searchList.ScrollTo(searchRows[searchChosen].row);
        }

        private void DrawSearch()
        {
            if (searchList == null) return;
            searchList.Clear();
            searchRows.Clear();
            string text = searchField.value.Trim();
            if (text.Length == 0)
            {
                RecordLabel(searchList, "Type part of a name. Use the arrow keys to choose and Enter to open it.", "empty");
                return;
            }
            var results = everything.Find(text, searchWhole);
            foreach (var (group, found, more) in results.Groups)
            {
                RecordLabel(searchList, EverythingSearch.GroupName(group), "section");
                foreach (var entry in found)
                {
                    var chosen = entry;
                    AddSearchRow(entry.Name, entry.Note, entry.Icon, () => OpenFound(chosen));
                    if (group == SearchGroup.Items) GearLook.MarkName(searchRows[searchRows.Count - 1].row.Q<Label>(className: "search-row__name"), database.FindItem(entry.Id));
                }
                if (more > 0)
                {
                    var whole = group;
                    AddSearchRow($"Show {more:N0} more", "", null, () =>
                    {
                        int at = searchChosen;
                        searchWhole.Add(whole);
                        DrawSearch();
                        ChooseSearchRow(at);
                    });
                }
            }
            if (results.Count == 0) RecordLabel(searchList, "Nothing has that name.", "empty");
            if (everything.HiddenItems > 0) RecordLabel(searchList, "Monster drops you have not found yet are not shown.", "empty");
            ChooseSearchRow(Math.Min(searchChosen, searchRows.Count - 1));
        }

        private void AddSearchRow(string title, string note, Texture2D icon, Action open)
        {
            var row = new Button(open) { focusable = false }; // the typing stays in the box
            row.AddToClassList("records-row");
            row.AddToClassList("search-row");
            var image = RecordElement(row, new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }, "icon");
            image.AddToClassList("search-row__icon");
            RecordLabel(row, title, "name").AddToClassList("search-row__name");
            RecordLabel(row, note, "note");
            searchList.Add(row);
            searchRows.Add((row, open));
        }

        // ---- Opening what was found ----

        private void OpenFound(SearchEntry entry)
        {
            CloseEverythingOpen();
            switch (entry.Group)
            {
                case SearchGroup.Skills:
                    Select(database.Get(entry.Id));
                    break;
                case SearchGroup.Items:
                    ShowItemInfo(database.FindItem(entry.Id));
                    break;
                case SearchGroup.Recipes:
                    OpenRecipe(entry);
                    break;
                case SearchGroup.Monsters:
                    ShowRecords("monster", entry.Id);
                    break;
                case SearchGroup.Areas:
                    ShowFightingPage(entry.Style);
                    combatPanel?.ShowArea(entry.Id, entry.Extra);
                    break;
                case SearchGroup.Dungeons:
                    if (entry.Extra == "raid") OpenParty(false, entry.Id);
                    else if (entry.Extra == "tower") ShowTower();
                    else { ShowFightingPage(); combatPanel?.ShowDungeon(entry.Id); }
                    break;
                case SearchGroup.Quests:
                    if (entry.Extra == EverythingSearch.FireKey) { ReadFire(currentSession.Fire.Find(entry.Id)); break; }
                    ShowQuests();
                    var quests = currentSession.Quests;
                    if (quests.IsLeftBehind(quests.Definitions.FirstOrDefault(q => q.Id == entry.Id))) showLeftBehind = true;
                    SetQuestView(quests.GetProgress(entry.Id)?.claimed == true ? QuestJournalView.Completed
                        : quests.GetActiveOrAvailable().Any(q => q.Id == entry.Id) ? QuestJournalView.Active
                        : QuestJournalView.All);
                    PointOut(questView, entry.Name);
                    break;
                case SearchGroup.Town:
                    ShowTown();
                    town?.Select(entry.Id);
                    break;
                case SearchGroup.Shop:
                    OpenShopAt(entry);
                    break;
                case SearchGroup.Pages:
                    OpenPage(entry);
                    break;
            }
        }

        private void ShowFightingPage() => ShowFightingPage(currentSession.CampStyle);
        private void ShowFightingPage(string style) => Select(database.Get(style.Length > 0 ? style : currentSession.CampStyle) ?? database.Get("melee"));

        private void OpenRecipe(SearchEntry entry)
        {
            var skill = database.Get(entry.Extra);
            if (skill == null) return;
            var action = database.FindAction(entry.Id);
            if (action != null && IsCraftingSkill(skill)) selectedCraftingRecipeIds[skill.Id] = action.Id;
            else if (action != null && action.Category.Length > 0) actionCategoryBySkill[skill.Id] = action.Category;
            if (action?.CatchesFromTool == true) fishingAreaId = action.Id; // the very spot, shallow or deep
            openedCard = action; // shown even when the low cards are folded away
            Select(skill);
            PointOut(skillDetail, entry.Name, action?.Item?.DisplayName); // most cards carry the name of what they give
        }

        private void OpenShopAt(SearchEntry entry)
        {
            ShowShop();
            // Gear and seeds carry the key of their skill's tab; an upgrade finds its tab through its skill.
            shopSelectedCategory = entry.Extra == "upgrade" && ToolUpgrades.Find(database, entry.Id) is { } upgrade ? ShopTabs.KeyFor(upgrade) : entry.Extra;
            if (entry.Extra == "outfit") triedLookId = entry.Id;
            RefreshShopView();
            PointOut(shopView, entry.Name, ToolUpgrades.Find(database, entry.Id)?.DisplayName);
        }

        /// <summary>Scrolls to the thing with this name on the page that just opened and lights it up for a moment. A controller stands on it at once.</summary>
        private void PointOut(VisualElement page, string name, string orName = null)
        {
            page?.schedule.Execute(() =>
            {
                var label = page.Query<Label>().Where(l => (l.text == name || orName != null && l.text == orName) && l.resolvedStyle.display != DisplayStyle.None && l.worldBound.width > 0).ToList()
                    .FirstOrDefault(l => l.GetFirstAncestorOfType<ScrollView>() != null);
                if (label == null) return;
                // Climb from the name to its card: a recipe card, the first thing that has others of its kind beside it, or what lies in the list itself (its "parent" is the ScrollView).
                VisualElement card = label;
                var scroll = label.GetFirstAncestorOfType<ScrollView>();
                while (!card.ClassListContains("action-card") && card.parent != scroll && card.parent != scroll.contentContainer && !card.parent.Children().Any(other => other != card && other.GetClasses().Any(c => !c.StartsWith("unity-") && card.ClassListContains(c))))
                    card = card.parent;
                scroll.ScrollTo(card);
                LightUp(card);
                if (pad?.Active == true && PadNavigator.IsSpot(card) && pad.CanReach(card)) pad.Go(card);
            }).StartingIn(80);
        }

        private const long LitFor = 4000; // milliseconds: a new page has to be looked over first

        // Many cards have a picture as their frame, which hides the colours of the class. So a line of gold lies on top.
        internal static void LightUp(VisualElement thing)
        {
            thing.Q(className: "search-found__line")?.RemoveFromHierarchy(); // asked for twice in a row
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("search-found__line");
            thing.Add(line);
            thing.AddToClassList("search-found");
            thing.schedule.Execute(() =>
            {
                if (line.parent != thing) return;
                line.RemoveFromHierarchy();
                thing.RemoveFromClassList("search-found");
            }).StartingIn(LitFor);
        }

        /// <summary>Closes the windows that lie over the page, so the page itself can be seen.</summary>
        private void CloseEverythingOpen()
        {
            CloseSearch();
            CloseMusic();
            CloseHelp();
            CloseItemInfo();
            CloseRequests();
            CloseFriend();
            CloseStopAfter();
            CloseBankTabWindow();
            CloseSoldLately();
            CloseClockIcon();
            CloseFightWindow(); // contracts and special attacks
            if (bonusModal != null) SetDisplay(bonusModal, false);
            CloseGearSets();
            CloseShortcuts();
            CloseRecords();
            ClosePachari();
            CloseMerchant();
            CloseSkillMastery();
            CloseSkillEquipmentPicker();
            while (combatPanel?.CloseTopWindow() == true) { }
            SetSoundPanelOpen(false);
            SetNotificationsOpen(false);
            if (IsGoalsOpen) SetGoalsOpen(false);
            SetCompletionOpen(false);
            SetDebugSkillsOpen(false);
            SetMoreMenuOpen(false);
        }
    }
}
