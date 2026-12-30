using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The search in the journal. While something is typed, what was found takes the place of the page; an empty box brings the page
    /// back. EverythingSearch finds things; this opens the right page for each.
    /// </summary>
    public partial class MainScreenController
    {
        private TextField searchField;
        private ScrollView searchList;
        private EverythingSearch everything;
        private readonly HashSet<SearchGroup> searchWhole = new();
        private readonly List<(VisualElement row, Action open)> searchRows = new();
        private int searchChosen;
        // Set by the town library, so a found item opens on its own page there.
        private Action<ItemDefinition> readInLibrary;

        /// <summary>Something is typed, so the journal shows what was found.</summary>
        private bool IsSearching => IsJournalOpen && searchField?.value.Trim().Length > 0;
        /// <summary>Also while the box is still empty but waits for a word.</summary>
        private bool IsSearchOpen => IsSearching || IsJournalOpen && IsSearchFocused;
        private bool IsSearchFocused => searchField?.panel?.focusController.focusedElement is VisualElement focus && (focus == searchField || searchField.Contains(focus));

        private VisualElement JournalSearchBox()
        {
            var box = Div("journal__search");
            box.Add(Div("header-picture", "header-picture--search", "journal__search-picture"));
            searchField = new TextField { name = "journal-search", maxLength = 40 };
            searchField.AddToClassList("search-field");
            searchField.textEdition.placeholder = "Search everything";
            searchField.textEdition.hidePlaceholderOnFocus = false;
            searchField.RegisterValueChangedCallback(_ => OnSearchTyped());
            searchField.RegisterCallback<KeyDownEvent>(OnSearchKey, TrickleDown.TrickleDown);
            // While there are results the arrows choose one of them; they must not also move the focus out of the box.
            searchField.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (!IsSearching) return;
                e.StopPropagation();
                searchField.focusController?.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);
            (everything, searchList) = (null, null);
            searchRows.Clear();
            searchWhole.Clear();
            box.Add(searchField);
            NameSearchKey();
            return box;
        }

        /// <summary>The way of the keyboard and the controller: the journal as it was left, ready to type.</summary>
        private void ShowSearch()
        {
            if (uiRoot == null || currentSession == null || database == null) return;
            ShowJournal(journalTab);
            searchField.Focus();
        }

        private void OnSearchTyped()
        {
            searchWhole.Clear();
            searchChosen = 0;
            bool open = searchList != null;
            if (IsSearching)
            {
                if (!open)
                {
                    HideEquipmentTooltip();
                    everything = new EverythingSearch(currentSession, database); // anew for each search: things are found all the time
                    journalBody.Clear();
                    searchList = RecordElement(journalBody, new ScrollView(ScrollViewMode.Vertical) { name = "journal-found" }, "list");
                    DrawJournalTabs();
                }
                DrawSearch();
            }
            else if (open)
            {
                ClearJournalSearch();
                DrawJournal();
            }
        }

        private void ClearJournalSearch()
        {
            searchField?.SetValueWithoutNotify("");
            (everything, searchList) = (null, null);
            searchRows.Clear();
        }

        private void OnSearchKey(KeyDownEvent e)
        {
            if (!IsSearching) return;
            switch (e.keyCode)
            {
                case KeyCode.DownArrow: ChooseSearchRow(searchChosen + 1); break;
                case KeyCode.UpArrow: ChooseSearchRow(searchChosen - 1); break;
                case KeyCode.Return or KeyCode.KeypadEnter:
                    if (searchChosen >= 0 && searchChosen < searchRows.Count) searchRows[searchChosen].open?.Invoke();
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
            // On the page of the sets the search is first of all a search for a set, and shows every one.
            SearchGroup? here = journalTab == JournalTab.Sets ? SearchGroup.Journal : null;
            var whole = here is { } page ? searchWhole.Append(page).ToHashSet() : searchWhole;
            var results = everything.Find(searchField.value, whole, here);
            foreach (var (group, found, more) in results.Groups)
            {
                RecordLabel(searchList, EverythingSearch.GroupName(group), "section");
                foreach (var entry in found)
                {
                    var chosen = entry;
                    AddSearchRow(entry.Name, entry.Note, entry.Icon, entry.IsHidden, () => OpenFound(chosen));
                    var item = entry.IsHidden ? null : group == SearchGroup.Items ? database.FindItem(entry.Id) : group == SearchGroup.Recipes ? database.FindAction(entry.Id)?.Item : null;
                    RegisterItemTooltip(searchRows[^1].row, item);
                    if (group == SearchGroup.Items && !entry.IsHidden) GearLook.MarkName(searchRows[searchRows.Count - 1].row.Q<Label>(className: "search-row__name"), database.FindItem(entry.Id));
                }
                if (more > 0)
                {
                    var all = group;
                    AddSearchRow($"Show {more:N0} more", "", null, false, () =>
                    {
                        int at = searchChosen;
                        searchWhole.Add(all);
                        DrawSearch();
                        ChooseSearchRow(at);
                    });
                }
            }
            if (results.Count == 0) RecordLabel(searchList, "Nothing has that name.", "empty");
            ChooseSearchRow(Math.Min(searchChosen, searchRows.Count - 1));
        }

        private void AddSearchRow(string title, string note, Texture2D icon, bool unknown, Action open)
        {
            var row = new Button(open) { focusable = false }; // the typing stays in the box
            row.AddToClassList("records-row");
            row.AddToClassList("search-row");
            if (unknown) row.Add(UnknownPicture("records-icon", "search-row__icon"));
            else RecordElement(row, new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }, "icon").AddToClassList("search-row__icon");
            var name = RecordLabel(row, title, "name");
            name.AddToClassList("search-row__name");
            name.EnableInClassList("unknown-name", unknown);
            RecordLabel(row, note, "note");
            searchList.Add(row);
            searchRows.Add((row, open));
        }

        /// <summary>The sign for "not found yet" where the picture of a thing would be, on the phone three question marks.</summary>
        private VisualElement UnknownPicture(params string[] styles)
        {
            var box = Div("unknown-picture");
            foreach (string style in styles) box.AddToClassList(style);
            if (!phoneLayout && Signs.NotFoundYet is { } sign) box.Add(Signs.Picture(sign, "unknown-picture__sign"));
            else box.Add(Plain(Words(Finds.Unknown, "unknown-picture__marks")));
            return box;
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
                case SearchGroup.Journal:
                    OpenInJournal(entry);
                    break;
                case SearchGroup.Items:
                    if (entry.IsHidden) ShowSetWith(entry.Id); else ShowItemInfo(database.FindItem(entry.Id));
                    break;
                case SearchGroup.Recipes:
                    OpenRecipe(entry);
                    break;
                case SearchGroup.Monsters:
                    if (entry.IsHidden) GoToMonster(entry.Id); else ShowRecords("monster", entry.Id);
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
                    PreferOwnTown();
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

        private void OpenInJournal(SearchEntry entry)
        {
            if (entry.Extra == EverythingSearch.StoryKey) { storyShown = entry.Id; ShowJournal(JournalTab.Stories); }
            else if (entry.Extra == EverythingSearch.PersonKey) ShowPerson(entry.Id);
            else if (currentSession.ItemSets.Find(entry.Id) is { } set) ShowSet(set);
        }

        // Where an unknown item is missing says enough: its name stays out of it.
        private void ShowSetWith(string itemId)
        {
            var set = currentSession.ItemSets.All.FirstOrDefault(s => s.Kind == SetKind.Items && s.Pieces.Contains(itemId));
            if (set != null) ShowSet(set); else ShowJournal(JournalTab.Sets);
        }

        /// <summary>To the place where a monster lives, for one that was never met: its page in the monster book would name it.</summary>
        private void GoToMonster(string enemyId)
        {
            if (currentSession.Book.PlacesOf(enemyId).FirstOrDefault() is not { } place) return;
            ShowFightingPage();
            if (place.IsDungeon) combatPanel?.ShowDungeon(place.Id); else combatPanel?.ShowArea(place.Id);
        }

        private void ShowFightingPage() => ShowFightingPage("");
        private void ShowFightingPage(string style)
        {
            string looked = lastClass;
            Select(database.Get(style.Length > 0 ? style : phoneLayout ? currentSession.CampStyle : ClassNow) ?? database.Get("melee"));
            if (style.Length == 0 && !phoneLayout && IsBeforeFirstFight) lastClass = looked; // a link is no choice of a class
        }

        private void OpenRecipe(SearchEntry entry)
        {
            var skill = database.Get(entry.Extra);
            if (skill == null) return;
            var action = database.FindAction(entry.Id);
            if (action != null && IsCraftingSkill(skill)) wantedRecipe = action;
            else if (action != null && action.Category.Length > 0) actionCategoryBySkill[skill.Id] = action.Category;
            if (action?.CatchesFromTool == true) fishingAreaId = action.Id; // the very spot, shallow or deep
            openedCard = action; // shown even when the low cards are folded away
            Select(skill);
            // Most cards carry the name of what they give. The square of a locked animal only says its level.
            bool hidden = HasGatherCard && action?.IsUnlocked(playerSkills) == false;
            PointOut(skillDetail, entry.RealName, hidden ? $"Level {action.RequiredLevel}" : action?.Item?.DisplayName);
        }

        private void OpenShopAt(SearchEntry entry)
        {
            // Gear and seeds carry the key of their skill's tab; an upgrade finds its tab through its skill.
            ShowShopOn(entry.Extra == "upgrade" && ToolUpgrades.Find(database, entry.Id) is { } upgrade ? ShopTabs.KeyFor(upgrade) : entry.Extra);
            if (entry.Extra == "upgrade" && ToolUpgrades.Find(database, entry.Id) is { } wanted) OpenShopRowOf(wanted);
            if (entry.Extra == "outfit") triedLookId = entry.Id;
            RefreshShopView();
            PointOut(shopView, entry.RealName, ToolUpgrades.Find(database, entry.Id)?.DisplayName);
        }

        /// <summary>Scrolls to the thing with this name on the page that just opened and lights it up for a moment. A controller stands on it at once.</summary>
        private void PointOut(VisualElement page, string name, string orName = null)
        {
            OnceLaidOut(page, () =>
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
            }, 80);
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
            CloseMusic();
            CloseHelp();
            CloseItemInfo();
            CloseRequests();
            CloseFriend();
            CloseStopAfter();
            CloseBankTabWindow();
            CloseSoldLately();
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
