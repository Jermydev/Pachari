using System;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Keyboard shortcuts: the keys come in here, the table (Shortcuts) says which action it is and RunShortcut does it.
    /// A controller can call RunShortcut with the same names. Also the page in Settings to change the keys.
    /// </summary>
    public partial class MainScreenController
    {
        private const string ShortcutsKey = "pachari.shortcuts";
        private Shortcuts shortcuts;
        private VisualElement shortcutKeys;      // where the key presses are heard: the whole screen
        private VisualElement shortcutWindow;
        private ScrollView shortcutList;
        private string shortcutWaiting;          // the action that gets the next key pressed
        private KeyCode shortcutHeld;            // pressed just now: it must not also type into a box that just opened
        private Button settingsShortcutsButton;

        private void SetupShortcuts(VisualElement root)
        {
            shortcuts = new Shortcuts(database, PlayerPrefs.GetString(ShortcutsKey, ""));
            StopShortcuts();
            // With nothing selected a key press goes to the very top of the panel, above this screen.
            shortcutKeys = root.panel?.visualTree ?? root;
            shortcutKeys.RegisterCallback<KeyDownEvent>(OnShortcutKeyDown, TrickleDown.TrickleDown);
            shortcutKeys.RegisterCallback<KeyUpEvent>(OnShortcutKeyUp, TrickleDown.TrickleDown);

            settingsShortcutsButton?.RemoveFromHierarchy();
            settingsShortcutsButton = new Button(ShowShortcuts) { name = "settings-shortcuts", text = "Keyboard shortcuts" };
            settingsShortcutsButton.AddToClassList("button");
            settingsShortcutsButton.AddToClassList("settings-panel__guide-button");
            settingsShortcutsButton.AddToClassList("settings-shortcuts");
            var heading = root.Q<Label>("settings-interface-heading");
            heading?.parent.Insert(heading.parent.IndexOf(heading) + 1, settingsShortcutsButton);
            NameSearchKey();
        }

        private void StopShortcuts()
        {
            shortcutKeys?.UnregisterCallback<KeyDownEvent>(OnShortcutKeyDown, TrickleDown.TrickleDown);
            shortcutKeys?.UnregisterCallback<KeyUpEvent>(OnShortcutKeyUp, TrickleDown.TrickleDown);
            shortcutKeys = null;
            shortcutHeld = KeyCode.None;
        }

        private void NameSearchKey()
        {
            if (searchField?.parent is not { } box) return;
            string key = shortcuts?.KeyOf(Shortcuts.Search).Text ?? "";
            box[0].tooltip = $"Search{(key.Length > 0 ? $" ({key})" : "")}\nFind items, recipes, monsters, quests, pages and settings"; // on the magnifier: at the box it would lie over the results
        }

        private void OnShortcutKeyUp(KeyUpEvent e) { if (e.keyCode == shortcutHeld) shortcutHeld = KeyCode.None; }

        private void OnShortcutKeyDown(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape && phoneLayout) { Swallow(e); return; } // the phone's back button, which PhoneBack hears
            if (currentSession == null) return;
            // A press comes as the key and then as its letter, and repeats while held.
            if (shortcutHeld != KeyCode.None)
            {
                if (e.keyCode == shortcutHeld || e.keyCode == KeyCode.None) { Swallow(e); return; }
                shortcutHeld = KeyCode.None;
            }
            if (e.keyCode == KeyCode.None) return;
            if (shortcutWaiting != null) { TakeShortcutKey(e); return; }
            // Help and the item window can lie on top of a window that waits for an answer: Escape closes them first.
            bool closesTop = e.keyCode == KeyCode.Escape && (IsHelpOpen || IsItemInfoOpen || IsShown(gearMoment) || IsSkillPartyOpen || IsPetGiftOpen || IsActEndingOpen || IsShown(welcomeModal));
            if (e.altKey || e.commandKey || IsShortcutBlocked() && !closesTop) return;

            var focused = shortcutKeys.focusController?.focusedElement as VisualElement;
            bool typing = IsTyping(focused);
            if (e.keyCode == KeyCode.Escape)
            {
                // The first Escape leaves a text box. In the search of the journal it empties the box, and an empty one closes the journal.
                if (typing && !IsSearchFocused) focused.Blur();
                else if (!RunShortcut(Shortcuts.Close)) return;
            }
            else
            {
                if (typing || phoneLayout) return;
                var action = shortcuts.ActionFor(new KeyChord(e.keyCode, e.shiftKey, e.ctrlKey));
                if (action == null) return;
                RunShortcut(action.Id);
            }
            shortcutHeld = e.keyCode;
            Swallow(e);
        }

        private static void Swallow(EventBase e)
        {
            e.StopImmediatePropagation();
            (e.target as VisualElement)?.focusController?.IgnoreEvent(e);
        }

        /// <summary>True in a text box and in an open drop-down list: their keys are their own.</summary>
        private static bool IsTyping(VisualElement focused)
        {
            for (var e = focused; e != null; e = e.parent)
                if (e.ClassListContains("unity-base-text-field") || e.ClassListContains("unity-base-dropdown")) return true;
            return false;
        }

        private static bool IsShown(VisualElement element) => element != null && element.resolvedStyle.display != DisplayStyle.None;

        /// <summary>Windows that need an answer first: welcome back, death, the first language choice and a trade. A legendary find and welcome back are closed with Escape as well (see closesTop).</summary>
        private bool IsShortcutBlocked() =>
            IsShown(gearMoment) || IsSkillPartyOpen || IsPetGiftOpen || IsActEndingOpen || IsShown(welcomeModal) || combatPanel?.IsDeathShown == true || IsShown(firstLanguageModal) || IsShown(tradeWindow);

        /// <summary>Does what a shortcut does. False when there was nothing to do. The ids are in <see cref="Shortcuts"/>.</summary>
        internal bool RunShortcut(string id)
        {
            if (currentSession == null || database == null) return false;
            if (id == Shortcuts.Close) return CloseTopWindow();
            if (id == Shortcuts.Potion) { DrinkPotionNow(); return true; }
            // Help explains what is open, so it leaves everything open.
            if (id == Shortcuts.Help) { if (IsHelpOpen) CloseHelp(); else ShowHelp(HelpPageNow() ?? "next"); return true; }
            bool wasMusic = IsMusicOpen, wasRecords = IsRecordsOpen, wasSettings = IsSoundPanelOpen;
            CloseEverythingOpen();
            switch (id)
            {
                case Shortcuts.Search: ShowSearch(); break;
                case Shortcuts.Music: if (!wasMusic) ShowMusic(); break;
                case Shortcuts.Records: if (!wasRecords) ShowRecords("you"); break;
                case Shortcuts.Settings:
                    if (wasSettings) break;
                    SetSoundPanelOpen(true);
                    if (soundPanel != null && headerMoreButton != null) PlaceUnder(soundPanel, headerMoreButton); // its own button is inside the closed menu
                    break;
                case Shortcuts.Combat: ShowCombatPage(); break;
                case Shortcuts.Camp: ShowCamp(); break;
                case Shortcuts.Town: OpenTown(); break;
                case Shortcuts.Bank: ShowBank(); break;
                case Shortcuts.Quests: ShowQuests(); break;
                case Shortcuts.Shop: ShowShop(); break;
                case Shortcuts.Party: OpenParty(); break;
                case Shortcuts.Library:
                    ShowTown();
                    readInLibrary?.Invoke(database.FindItem("pine_logs"));
                    break;
                default:
                    var skill = shortcuts.Find(id)?.SkillId is { } skillId ? database.Get(skillId) : null;
                    if (skill == null) return false;
                    Select(skill);
                    break;
            }
            return true;
        }

        // In a raid, a dungeon together or the tower; null in an ordinary fight or none.
        private RaidFighter PartyFighter => currentSession?.Raids.Fighter ?? currentSession?.Tower.Fighter;

        /// <summary>The player stands in a fight of any kind.</summary>
        private bool StandsInAFight => PartyFighter is { } fighter ? !fighter.IsDown : currentSession?.Combat is { IsActive: true, IsDead: false };

        /// <summary>And DrinkPotionNow would find something to drink.</summary>
        private bool HasPotionInFight
        {
            get
            {
                if (!StandsInAFight) return false;
                if (PartyFighter == null) return currentSession.Combat.NextPotion != null;
                var potion = database.FindItem(currentSession.Equipment.GetItemId("combat", EquipmentSlot.Potion));
                return potion != null && potion.HealingAmount > 0 && currentSession.Inventory.Count(potion.Id) > 0;
            }
        }

        private void DrinkPotionNow()
        {
            var fighter = PartyFighter;
            ShowNotice(fighter != null ? fighter.DrinkNow() : currentSession.Combat.DrinkNow(), listed: false);
        }

        /// <summary>Closes the window on top, one at a time. False when none is open.</summary>
        private bool CloseTopWindow()
        {
            if (uiRoot?.Q<ElementWheel>() is { } wheel) wheel.Close(); // it lies over all of the page
            else if (leaveQuestion != null) CloseLeaveQuestion();
            else if (IsSkillPartyOpen) CloseSkillParty();
            else if (IsPetGiftOpen) ClosePetGift();
            else if (IsActEndingOpen) CloseActEnding();
            else if (IsShown(gearMoment)) CloseGearMoment();
            else if (IsShown(welcomeModal) && !IsHelpOpen && !IsItemInfoOpen) CloseWelcome();
            else if (IsShown(bonusModal)) SetDisplay(bonusModal, false);
            else if (IsMusicOpen) CloseMusic();
            else if (IsHelpOpen) CloseHelp();
            else if (IsItemInfoOpen) CloseItemInfo();
            else if (IsRequestsOpen) CloseRequests();
            else if (IsFriendOpen) CloseFriend();
            else if (shortcutWindow != null) CloseShortcuts();
            else if (IsStopAfterOpen) CloseStopAfter();
            else if (IsBankTabWindowOpen) CloseBankTabWindow();
            else if (IsSoldLatelyOpen) CloseSoldLately();
            else if (IsGearWindowOpen) CloseGearSets();
            else if (IsSearching) { ClearJournalSearch(); DrawJournal(); }
            else if (IsFightWindowOpen) CloseFightWindow();
            else if (IsPartyCallOpen) RefusePartyCall();
            else if (IsPeddlerCallOpen) ForgetPeddlerCall();
            else if (IsTradeCallOpen) RefuseTradeCall();
            else if (IsRecordsOpen) CloseRecords();
            else if (relicOverlay != null) ClosePachari();
            else if (IsMoreMenuOpen) SetMoreMenuOpen(false);
            else if (IsGoalsOpen) SetGoalsOpen(false);
            else if (IsSoundPanelOpen) SetSoundPanelOpen(false);
            else if (IsNotificationsOpen) SetNotificationsOpen(false);
            else if (IsCompletionOpen) SetCompletionOpen(false);
            else if (IsDebugSkillsOpen) SetDebugSkillsOpen(false);
            else if (IsShown(merchantModal)) CloseMerchant();
            else if (IsShown(skillEquipmentModal)) CloseSkillEquipmentPicker();
            else if (IsShown(skillMasteryModal)) CloseSkillMastery();
            else if (combatPanel?.CloseTopWindow() == true) { }
            else if (eventCardOpen && eventResultHide == null && IsShown(eventCard)) OpenEventCard(false); // the open event card hangs over every page
            else if (IsShown(uiRoot?.Q("library-panel")) && IsShown(uiRoot.Q("town-view"))) uiRoot.Q("library-panel").style.display = DisplayStyle.None;
            else if (IsSceneBare) SetSceneBare(false);
            // The rest has a Close button of its own: a raid or tower result, an item's pop-up, a panel on a page.
            else if (pad != null && pad.PressTop(UiFeel.IsWindowClose)) { }
            else if (IsFightPage && combatPanel?.GoBackToPlaces() == true) PadToFights();
            else return false;
            return true;
        }

        // ---- The page in Settings ----

        private void CloseShortcuts()
        {
            shortcutWindow?.RemoveFromHierarchy();
            shortcutWindow = null;
            shortcutList = null;
            shortcutWaiting = null;
        }

        private void ShowShortcuts()
        {
            if (uiRoot == null) return;
            CloseShortcuts();
            SetSoundPanelOpen(false);
            var shade = shortcutWindow = RecordElement(uiRoot, new VisualElement { name = "shortcuts-window", focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseShortcuts(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("shortcuts-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Keyboard shortcuts", "title");
            RecordButton(header, "Reset to standard", () => { shortcuts.Reset(); KeepShortcuts(); }).name = "shortcuts-reset";
            RecordButton(header, "Close", CloseShortcuts).name = "shortcuts-close";
            RecordLabel(panel, "Click a key to change it, then press the new one. Backspace takes the key away. Escape always closes the window on top. Shortcuts rest while you type.", "note")
                .AddToClassList("gear-window__note");
            shortcutList = RecordElement(panel, new ScrollView(ScrollViewMode.Vertical), "list");
            DrawShortcuts();
            shade.Focus();
        }

        private void DrawShortcuts()
        {
            if (shortcutList == null) return;
            var at = shortcutList.scrollOffset;
            shortcutList.Clear();
            RecordLabel(shortcutList, "Pages", "section");
            var pages = Grid();
            RecordLabel(shortcutList, "Skills", "section");
            var skills = Grid();
            foreach (var action in shortcuts.Actions)
            {
                string id = action.Id;
                var row = RecordElement(action.SkillId == null ? pages : skills, new VisualElement(), "row");
                row.AddToClassList("shortcuts-row");
                var body = RecordElement(row, new VisualElement(), "body");
                RecordLabel(body, action.Name, "name");
                var doubles = shortcuts.Doubles(id);
                if (doubles.Count > 0)
                    RecordLabel(body, $"Same key as {string.Join(" and ", doubles.ConvertAll(d => d.Name))}. {shortcuts.ActionFor(shortcuts.KeyOf(id)).Name} opens.", "note").AddToClassList("shortcuts-warning");
                string key = shortcuts.KeyOf(id).Text;
                var button = RecordButton(row, shortcutWaiting == id ? "Press a key" : key.Length > 0 ? key : "None", () => { shortcutWaiting = shortcutWaiting == id ? null : id; DrawShortcuts(); });
                button.name = "shortcut-" + id;
                button.AddToClassList("shortcuts-key");
                button.EnableInClassList("records-selected", shortcutWaiting == id);
            }
            shortcutList.scrollOffset = at;
            shortcutWindow?.Focus();

            VisualElement Grid()
            {
                var grid = new VisualElement();
                grid.AddToClassList("shortcuts-grid");
                shortcutList.Add(grid);
                return grid;
            }
        }

        // The key for the action that waits for one. Escape keeps the old key.
        private void TakeShortcutKey(KeyDownEvent e)
        {
            Swallow(e);
            bool clear = e.keyCode is KeyCode.Backspace or KeyCode.Delete;
            if (e.keyCode != KeyCode.Escape && !clear)
            {
                if (e.altKey || e.commandKey || !Shortcuts.CanUse(e.keyCode)) return; // Shift alone, Enter, arrows: wait for another
                shortcuts.Set(shortcutWaiting, new KeyChord(e.keyCode, e.shiftKey, e.ctrlKey));
            }
            else if (clear) shortcuts.Set(shortcutWaiting, default);
            shortcutWaiting = null;
            shortcutHeld = e.keyCode;
            KeepShortcuts();
        }

        private void KeepShortcuts()
        {
            PlayerPrefs.SetString(ShortcutsKey, shortcuts.Save());
            NameSearchKey();
            DrawShortcuts();
        }
    }
}
