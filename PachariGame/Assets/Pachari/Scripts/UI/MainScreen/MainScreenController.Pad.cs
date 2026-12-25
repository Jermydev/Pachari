using System.Collections.Generic;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Playing with a controller, on a Steam Deck or a PC: the buttons, the bar that names them, and the Deck's keyboard.
    /// How the cursor travels is in PadNavigator, which button does what in PadButtons.
    /// </summary>
    public partial class MainScreenController
    {
        private const float PadScrollSpeed = 1400f;

        private PadNavigator pad;
        private VisualElement padRoot, padHints;
        private bool padHintsPlayStation, padHintsInGame, padHintsDrink;
        private SkillDefinition padLastSkill;
        private GameSession padSession;

        private void SetupPad(VisualElement root)
        {
            if (padRoot != root)
            {
                padRoot = root;
                pad = new PadNavigator(root) { IsPadMoving = () => PadButtons.IsMoving(Gamepad.current) };
                pad.ActiveChanged += OnPadActiveChanged;
                pad.TextWanted += OpenPadKeyboard;
                pad.Chosen += OnPadChosen;
                padHints = new VisualElement { name = "pad-hints", pickingMode = PickingMode.Ignore };
                padHints.AddToClassList("pad-hints");
                SetDisplay(padHints, false);
                root.Add(padHints);
            }
            PlatformServices.Registered -= OnPadPlatform;
            PlatformServices.Registered += OnPadPlatform;
            OnPadPlatform();
        }

        private void UnbindPad()
        {
            PlatformServices.Registered -= OnPadPlatform;
            UnityEngine.Cursor.visible = true;
        }

        /// <summary>On a Steam Deck the game starts with the controller in hand and larger text. A small laptop screen gets the larger text too.</summary>
        private void OnPadPlatform()
        {
            if (!PlatformServices.Current.IsHandheld)
            {
                if (!Application.isMobilePlatform && GameSettings.IsSmallScreen(Display.main.systemHeight) && GameSettings.UseHandheldDefaults()) LoadSettingsValues();
                return;
            }
            if (GameSettings.UseHandheldDefaults()) LoadSettingsValues();
            pad.SetActive(true);
        }

        private void TickPad(float deltaSeconds)
        {
            if (pad == null || game.IsCounting) return;
            if (Gamepad.current is { } device)
            {
                if (!pad.Active && PadButtons.IsMoving(device)) pad.SetActive(true); // with nothing chosen, the first press comes to nobody
                // A list that is open (a drop-down) has its own A and B.
                if (!pad.WasMenuOpen)
                    foreach (var entry in PadButtons.All)
                        if (entry.button(device).wasPressedThisFrame) { pad.SetActive(true); DoPadAction(entry.action); }
                var scroll = PadButtons.Scroll(device);
                if (scroll != Vector2.zero) pad.SetActive(true);
                pad.Scroll(scroll * (PadScrollSpeed * deltaSeconds));
            }
            if (pad.Active && (padHintsPlayStation != PadButtons.IsPlayStation(Gamepad.current) || padHintsInGame != (currentSession != null) || padHintsDrink != HasPotionInFight)) FillPadHints();
            if (padSession != currentSession)
            {
                padSession = currentSession;
                // A profile was opened: start at its skill, or in the window that says what happened meanwhile. Or it was left, and the
                // title screen is back. Once the screen has been laid out.
                if (pad.Active) uiRoot.schedule.Execute(() => { if (!pad.Active) return; if (currentSession == null || IsWindowOpen()) pad.GoToStart(SkillRowNow()); else GoToSkill(); }).StartingIn(60);
            }
            // The card was drawn anew or taken away: nobody can leave it any more, so its box would stay.
            if (pad.Active && itemHover?.Anchor is { panel: null }) HideEquipmentTooltip();
            pad.Tick(deltaSeconds);
        }

        private void DoPadAction(PadAction action)
        {
            // As the key: on any page and in the small window. Outside a fight the stick is pressed in by accident, so nothing happens.
            if (action == PadAction.Drink) { if (StandsInAFight) RunFromPad(Shortcuts.Potion); return; }
            if (stripOn) { if (action == PadAction.Back) SetSmallWindow(false); return; } // the pages are hidden behind the small window
            if (action == PadAction.Back) { GoBack(); return; }
            if (currentSession == null) return; // the title screen only has slots and windows
            switch (action)
            {
                case PadAction.PreviousTab: SwitchTabOrSkill(-1); break;
                case PadAction.NextTab: SwitchTabOrSkill(1); break;
                case PadAction.PreviousPage: NextPage(-1); break;
                case PadAction.NextPage: NextPage(1); break;
                case PadAction.Bank: RunFromPad(Shortcuts.Bank); if (!IsShortcutBlocked()) pad.GoInside(PageNow()); break;
                case PadAction.Search: SearchHere(); break;
                case PadAction.Settings:
                    RunFromPad(Shortcuts.Settings);
                    if (IsSoundPanelOpen) pad.GoIntoMenu(soundPanel);
                    break;
                case PadAction.Records: RunFromPad(Shortcuts.Records); break;
            }
        }

        // The same actions as the keyboard shortcuts. Windows that need an answer first stay.
        private void RunFromPad(string shortcut) { if (!IsShortcutBlocked()) RunShortcut(shortcut); }

        private void OnPadChosen(VisualElement spot)
        {
            // An item of the bank: on to its buttons, which are under the whole list.
            if (bank != null && bank.Visible && bank.ItemAt(spot) != null) { pad.GoIntoPart(uiRoot.Q("bank-item")); return; }
            if (spot == equipmentToggle) { pad.GoIntoPart(equipmentDrawer); return; }
            if (spot.ClassListContains("place-tile") || spot.ClassListContains("back-to-places") || spot.ClassListContains("class-card")) { PadToFights(); return; } // the list gives way to another one
            // A menu that this opened, once the press has done its work: into it, or the stick would go on under it.
            var before = MenuOpenNow();
            OnceLaidOut(uiRoot, () =>
            {
                if (MenuOpenNow() is { } opened && opened != before) pad.GoIntoMenu(opened);
            });
        }

        private VisualElement MenuOpenNow() => IsSoundPanelOpen ? soundPanel : IsNotificationsOpen ? notificationsPanel : IsCompletionOpen ? completionPanel
            : IsGoalsOpen ? goalPanel : IsMoreMenuOpen ? headerMoreMenu : IsFishingMenuOpen ? fishingMenu : null;

        // The list of rods or baits. A click beside it closes it; for the controller B does.
        private bool IsFishingMenuOpen => fishingMenu?.panel != null && fishingMenu.worldBound.width > 1f && pad.CanReach(fishingMenu);

        private VisualElement CallNow() => IsPartyCallOpen ? partyPopup : IsTradeCallOpen ? tradeCall : null;

        /// <summary>B: closes the topmost menu or window; with none open, goes to the skill list.</summary>
        private void GoBack()
        {
            if (pad.IsTyping) PlatformServices.Current.CloseKeyboard();
            // In the library, Back goes one step back; a menu over it closes first.
            bool menu = IsSoundPanelOpen || IsNotificationsOpen || IsCompletionOpen || IsDebugSkillsOpen || IsGoalsOpen || IsMoreMenuOpen;
            if (!menu && pad.PressTop(b => b.text == "Back")) return;
            if (IsFishingMenuOpen) { CloseFishingMenu(); return; }
            // A friend calls: the first B leads there from anywhere on the page, and only there it means "Not now".
            if (!IsWindowOpen() && CallNow() is { } call && !call.Contains(pad.Current)) { if (!pad.LeavePart()) pad.GoIntoPart(call); return; }
            if (!IsShortcutBlocked() && CloseTopWindow()) return;
            if (pad.PressTop(UiFeel.IsWindowClose) || pad.LeavePart()) return;
            if (IsShown(tradeWindow)) { pad.Go(tradeCancel); return; } // a friend waits there: B only shows the way out
            if (currentSession == null) pad.GoToStart(); // on the title screen away from "Confirm delete"
            else if (!IsWindowOpen()) GoToSkill(); // a window that wants an answer stays
        }

        /// <summary>From the places to the enemies of one and back: the controller goes on where one would click next.</summary>
        private void PadToFights()
        {
            if (pad?.Active != true) return;
            OnceLaidOut(uiRoot, () => { if (combatPanel?.NextSpot is { } next && pad.CanReach(next)) pad.Go(next); });
        }

        /// <summary>The page changed by itself, as when a raid begins or ends: the buttons of before are gone, so the controller begins anew.</summary>
        private void PadToNewPage()
        {
            if (pad?.Active == true) uiRoot.schedule.Execute(() => { if (pad.Active && !IsWindowOpen()) pad.GoToStart(); }).StartingIn(200);
        }

        private void GoToSkill()
        {
            if (SkillRowNow() is { } row) pad.Go(row);
        }

        private VisualElement SkillRowNow()
        {
            if (currentSession == null) return null;
            if (selected != null && IsCombatSkill(selected.Id)) return PlaceOfClass(selected.Id);
            if (selected != null && rows.TryGetValue(selected.Id, out var row)) return row.Root;
            foreach (var any in rows.Values) return any.Root;
            return null;
        }

        // A window lies over the page when the buttons of the top bar cannot be reached.
        private bool IsWindowOpen() => bankRow != null && !pad.CanReach(bankRow);

        // In the skill list the shoulder buttons go from skill to skill, in a page from tab to tab.
        private void SwitchTabOrSkill(int step)
        {
            bool inList = pad.Current != null && skillList != null && skillList.Contains(pad.Current);
            if (inList && selected != null || !pad.SwitchTab(step)) NextSkill(step);
        }

        private void NextSkill(int step)
        {
            if (IsWindowOpen() || selected == null) return; // a page without tabs, such as Town, stays
            var order = new List<SkillRow>();
            foreach (var row in rows.Values) if (skillList.Contains(row.Root)) order.Add(row);
            order.Sort((a, b) => a.Root.worldBound.yMin.CompareTo(b.Root.worldBound.yMin));
            // After the last skill comes Combat, which stands in the top bar, and then the first one again.
            int count = order.Count + (combatRow != null ? 1 : 0), now = order.FindIndex(r => r.Skill == selected);
            if (now < 0 && combatRow != null && IsCombatSkill(selected.Id)) now = order.Count;
            int next = now < 0 ? 0 : (now + step + count) % count;
            if (next == order.Count) { ShowCombatPage(); pad.Go(SkillRowNow()); return; }
            Select(order[next].Skill);
            pad.Go(order[next].Root);
        }

        /// <summary>The triggers go round the main pages: the skill last looked at, then the buttons of the top bar from left to right.</summary>
        private void NextPage(int step)
        {
            if (IsWindowOpen()) return;
            if (selected != null && (combatRow == null || !IsCombatSkill(selected.Id))) padLastSkill = selected;
            var tiles = new List<VisualElement>();
            foreach (var tile in new[] { combatRow, campRow, townRow, bankRow, questRow, shopRow, partyRow }) if (tile != null) tiles.Add(tile);
            tiles.Sort((a, b) => a.worldBound.xMin.CompareTo(b.worldBound.xMin));
            int count = tiles.Count + 1;
            int now = tiles.FindIndex(t => t.ClassListContains("skill-row--selected")) + 1; // 0: on a skill
            int next = (now + step + count) % count;
            if (next > 0) { PadNavigator.Click(tiles[next - 1]); pad.Go(tiles[next - 1]); pad.GoInside(PageNow()); return; }
            foreach (var row in rows.Values)
                if (skillList.Contains(row.Root) && (padLastSkill == null || row.Skill == padLastSkill)) { Select(row.Skill); pad.Go(row.Root); return; }
        }

        private VisualElement PageNow()
        {
            if (skillDetailHost != null)
                foreach (var page in skillDetailHost.parent.Children())
                    if (page != equipmentDrawer && page != skillList && page.style.display != DisplayStyle.None) return page;
            return null;
        }

        /// <summary>Y: the search box of this page if it has one, else the one of the journal, which finds everything.</summary>
        private void SearchHere()
        {
            if (VisibleSearch() is { } here) { Type(here); return; }
            RunFromPad(Shortcuts.Search);
            OnceLaidOut(uiRoot, () => Type(VisibleSearch()));

            void Type(TextField box)
            {
                if (box == null) return;
                pad.Go(box);
                OpenPadKeyboard(box);
            }
        }

        private TextField VisibleSearch()
        {
            foreach (var field in uiRoot.Query<TextField>().ToList())
                if (((field.name ?? "").EndsWith("search") || field.ClassListContains("records-search")) && pad.CanReach(field)) return field;
            return null;
        }

        // The keyboard covers part of the screen, so Steam is told where the field is. Without Steam the player has a keyboard.
        private void OpenPadKeyboard(TextField field)
        {
            float width = field.panel?.visualTree.layout.width ?? 0f;
            if (width <= 0f) return;
            float scale = Screen.width / width;
            var at = field.worldBound;
            PlatformServices.Current.OpenKeyboard(new RectInt((int)(at.xMin * scale), (int)(at.yMin * scale), (int)(at.width * scale), (int)(at.height * scale)));
        }

        private void OnPadActiveChanged()
        {
            UnityEngine.Cursor.visible = !pad.Active;
            ShowPadHints();
            RefreshTooltipMore(itemHover?.Anchor);
            padRoot.EnableInClassList("pad-on", pad.Active); // the main screen leaves room for the bar
            if (!pad.Active) return;
            FillPadHints();
            padHints.BringToFront();
        }

        // The small window is no higher than the bar itself.
        private void ShowPadHints() { if (padHints != null) SetDisplay(padHints, pad.Active && !stripOn); }

        private void FillPadHints()
        {
            padHintsPlayStation = PadButtons.IsPlayStation(Gamepad.current);
            padHintsInGame = currentSession != null;
            padHintsDrink = HasPotionInFight;
            padHints.Clear();
            foreach (var (button, does) in PadButtons.Hints(padHintsPlayStation))
            {
                if (!padHintsInGame && does is not ("Choose" or "Back")) continue; // the title screen has no pages
                if (!padHintsDrink && does == "Drink") continue;
                padHints.Add(Words(button, "pad-hints__key"));
                padHints.Add(Words(does, "pad-hints__text"));
            }
            // Nothing to press here. The texts lay over the end of long menus, and the stick jumped over every line behind them.
            foreach (var word in padHints.Children()) word.pickingMode = PickingMode.Ignore;
        }
    }
}
