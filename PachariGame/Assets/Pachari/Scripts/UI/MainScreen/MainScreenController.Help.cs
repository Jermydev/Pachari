using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The question marks: one for all pages, always at the same place at the top right, and one in the head of a window, left of
    /// what closes it. Each opens a short window with a few cards. The words are in HelpBook. The first
    /// time a page is seen its help opens by itself, never while the beginner tips run, never during a fight and never over
    /// another window, and "Tutorials" in the settings stops that and the tips. Until it is read, its question mark glows.
    /// </summary>
    public partial class MainScreenController
    {
        private const float HelpLookSeconds = .25f, HelpWaitSeconds = .9f;

        private VisualElement helpWindow, helpCards;
        private Label helpTitle, helpNote;
        private Button helpTopics;
        private Toggle settingsHelpToggle;
        private string helpPageNow;
        private float helpNextLook, helpPageSince;
        private readonly List<(Button button, string page)> helpMarks = new();
        private Button pageHelp;        // the one of the page that is open; the others belong to windows
        private ScrollView helpScroll;  // the page of a skill
        private VisualElement helpDungeons, helpFightGear, helpTown; // asked for four times a second: searching the whole screen each time took 2 ms
        private bool IsHelpOpen => helpWindow != null;

        private void SetupHelp(VisualElement root)
        {
            foreach (var old in root.Query<Button>(className: "help-mark").ToList()) old.RemoveFromHierarchy(); // the screen can be set up again on the same root
            helpMarks.Clear();
            (helpDungeons, helpFightGear, helpTown) = (root.Q("encounter-modal"), root.Q("combat-equipment-modal"), root.Q("town-view"));

            // One layer over whatever page is open, so its question mark cannot stand anywhere else. The heads of the pages leave
            // that corner free (Comfort.uss).
            root.Q("page-help")?.RemoveFromHierarchy();
            var layer = Div("page-help");
            layer.name = "page-help";
            layer.pickingMode = PickingMode.Ignore;
            root.Q("bank-view")?.parent.Add(layer);
            pageHelp = Mark(layer);
            pageHelp.AddToClassList("help-mark--page");
            if (helpScroll != null) helpScroll.verticalScroller.valueChanged -= MoveHelpAlong;
            helpScroll = root.Q<ScrollView>("skill-detail");
            if (helpScroll != null) helpScroll.verticalScroller.valueChanged += MoveHelpAlong;

            Mark(root.Q("encounter-modal")?.Q(className: "encounter-modal__header"), before: "encounter-modal-close", page: "dungeons");
            Mark(root.Q("camp-trade-card"), corner: true, page: "trade");
            Mark(root.Q("equipment-drawer")?.Q(className: "equipment-drawer__header"), before: "equipment-close", page: "gear");
            Mark(root.Q("skill-equipment-modal")?.Q(className: "encounter-modal__header"), before: "skill-equipment-close", page: "gear");
            Mark(root.Q("combat-equipment-modal")?.Q(className: "encounter-modal__header"), before: "combat-equipment-close", page: "fightgear");
            Mark(goalPanel, corner: true, page: "next");

            settingsHelpToggle?.RemoveFromHierarchy();
            settingsHelpToggle = new Toggle("Tutorials") { name = "settings-tutorials", value = GameSettings.Tutorials,
                tooltip = "Help that opens on a new page, and the beginner tips. The ? button always works." };
            settingsHelpToggle.AddToClassList("settings-panel__toggle");
            settingsHelpToggle.RegisterValueChangedCallback(e => SetTutorials(e.newValue));
            if (settingsGuideButton?.parent is { } settings) settings.Insert(settings.IndexOf(settingsGuideButton), settingsHelpToggle);

            Button Mark(VisualElement host, string before = null, bool corner = false, string page = null)
            {
                if (host == null) return null;
                var mark = HelpMark(page);
                if (corner) mark.AddToClassList("help-mark--corner");
                helpMarks.Add((mark, page));
                int at = before == null ? -1 : host.IndexOf(host.Q(before));
                if (at >= 0) host.Insert(at, mark); else host.Add(mark);
                return mark;
            }
        }

        private void SetTutorials(bool on)
        {
            GameSettings.Tutorials = on;
            if (on) return;
            CloseHelp();
            HideGuide();
        }

        /// <summary>A question mark; without a page it opens the help for what is on the screen.</summary>
        private Button HelpMark(string page, Action before = null)
        {
            var mark = new Button(() => { before?.Invoke(); ShowHelp(page ?? HelpPageNow() ?? "next"); }) { text = "?", tooltip = "What can I do here?" };
            mark.AddToClassList("button");
            mark.AddToClassList("help-mark");
            return mark;
        }

        // The page of a skill scrolls, and its question mark and its eye go with the head of the page instead of lying over the cards.
        private void MoveHelpAlong(float _ = 0f)
        {
            if (pageHelp == null) return;
            bool onWork = LivelyTouches.IsShown(helpScroll);
            pageHelp.EnableInClassList("help-mark--work", onWork); // on a phone the scroll bar of that page runs through the corner
            float up = !IsSceneBare && onWork ? helpScroll.scrollOffset.y : 0f;
            if (up != -pageHelp.style.translate.value.y.value) pageHelp.style.translate = up == 0f ? StyleKeyword.Null : new Translate(0f, -up);
            if (eyeMark == null) return;
            eyeMark.style.translate = pageHelp.style.translate;
            SetDisplay(eyeMark, selected != null && LivelyTouches.IsShown(skillDetailHost) && catalog is not { Visible: true } && !phoneLayout);
        }

        /// <summary>The help that fits what is on the screen now; null when there is none.</summary>
        private string HelpPageNow()
        {
            if (currentSession == null) return null;
            if (IsShown(tradeWindow)) return "trade";
            if (IsRequestsOpen) return "requests";
            if (IsFriendOpen) return "friends";
            if (IsShown(helpDungeons)) return "dungeons";
            if (IsShown(helpFightGear)) return "fightgear";
            if (IsShown(skillEquipmentModal) || IsShown(equipmentDrawer)) return "gear";
            if (towerView != null && towerView.Visible) return "tower";
            if (raidView != null && raidView.Visible) return raidView.ShowsDungeons ? "party" : "raids";
            if (bank != null && bank.Visible) return "bank";
            if (camp != null && camp.Visible) return "camp";
            if (IsShown(helpTown)) return "town";
            if (IsShown(questView)) return "quests";
            if (IsShown(shopView)) return "shop";
            if (selected == null) return null;
            if (IsCombatSkill(selected.Id)) return "combat";
            return selected.Id == "farming" ? "farming" : IsAlchemyShown ? "alchemy" : IsCraftingSkill(selected) ? "crafting" : "gathering";
        }

        // Called from Update. Waits until the page has been looked at for a moment, so paging through does not set it off.
        private void TickHelp()
        {
            MoveHelpAlong(); // another page may have opened
            if (Time.unscaledTime < helpNextLook) return;
            helpNextLook = Time.unscaledTime + HelpLookSeconds;
            string page = HelpPageNow();
            if (pageHelp != null) SetDisplay(pageHelp, page != null && catalog is not { Visible: true });
            GlowHelpMarks(page);
            if (IsHelpOpen || currentSession == null || phoneLayout) return;
            if (page != helpPageNow) { helpPageNow = page; helpPageSince = Time.unscaledTime; return; }
            if (page == null || HelpSeen.Has(page) || Time.unscaledTime - helpPageSince < HelpWaitSeconds) return;
            // A page looked at while tutorials are off counts as seen: turning them on again brings no pile of old windows.
            if (!GameSettings.Tutorials) { HelpSeen.Add(page); return; }
            if (currentSession.Guide.HoldsHelpBack || IsHelpUnwelcome(page)) return;
            ShowHelp(page, byItself: true);
        }

        // The ? of a page whose help was not read yet glows: while the beginner tips run, and in a fight, nothing opens by itself. Not with tutorials off.
        private void GlowHelpMarks(string now)
        {
            foreach (var (button, page) in helpMarks)
                button.EnableInClassList("help-mark--new", GameSettings.Tutorials && (page ?? now) is { } about && !HelpSeen.Has(about));
        }

        private bool IsHelpUnwelcome(string page) =>
            combat != null && combat.IsActive || currentSession.Raids.IsFighting || currentSession.Tower.IsRunning
            || page != "trade" && IsShortcutBlocked()
            || currentSession.UnseenFinds.Count > 0 || IsShown(gearMoment) || IsShown(bonusModal) || IsSearchOpen || IsItemInfoOpen || IsRequestsOpen || IsFriendOpen || IsStopAfterOpen || IsBankTabWindowOpen || IsSoldLatelyOpen || IsMusicOpen || IsRecordsOpen || IsGearWindowOpen || IsFightWindowOpen || IsPartyCallOpen || IsTradeCallOpen || IsPeddlerCallOpen || IsMoreMenuOpen || IsGoalsOpen || IsSoundPanelOpen || IsNotificationsOpen
            || IsCompletionOpen || relicOverlay != null || shortcutWindow != null || leaveQuestion != null || IsShown(merchantModal) || IsShown(skillMasteryModal) || eventCardOpen;

        private void CloseHelp()
        {
            helpWindow?.RemoveFromHierarchy();
            helpWindow = null;
        }

        private void ShowHelp(string page, bool byItself = false)
        {
            if (uiRoot == null || HelpBook.Find(page) == null) return;
            CloseHelp();
            SetGoalsOpen(false);
            HideEquipmentTooltip();
            var shade = helpWindow = RecordElement(uiRoot, new VisualElement { name = "help-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseHelp(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("help-panel");
            var header = RecordElement(panel, new VisualElement(), "header");
            helpTitle = RecordLabel(header, "", "title");
            RecordButton(header, "Close", CloseHelp).name = "help-close";
            helpCards = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; // the list of all help is longer than a small screen
            helpCards.AddToClassList("help-cards");
            panel.Add(helpCards);
            var foot = Div("help-foot");
            helpNote = Words("", "help-foot__note");
            foot.Add(helpNote);
            helpTopics = new Button(ShowHelpTopics) { text = "All help", name = "help-topics" };
            helpTopics.AddToClassList("button");
            foot.Add(helpTopics);
            panel.Add(foot);
            DrawHelp(page);
            helpNote.text = byItself ? "This opened by itself because the page is new to you. The ? button opens it again." : "";
        }

        private void DrawHelp(string page)
        {
            var help = HelpBook.Find(page);
            HelpSeen.Add(page);
            helpTitle.text = help.Name;
            helpNote.text = "";
            SetDisplay(helpTopics, true);
            helpCards.Clear();
            foreach (var card in help.Cards)
            {
                var row = Div("help-card");
                var pictures = Div("help-card__pictures");
                foreach (string picture in card.Pictures)
                    if (HelpPicture(picture) is { } texture)
                    {
                        var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                        image.AddToClassList("help-card__picture");
                        pictures.Add(image);
                    }
                pictures.EnableInClassList("help-card__pictures--one", pictures.childCount == 1);
                row.Add(pictures);
                var words = Div("help-card__words");
                words.Add(Words(card.Title, "help-card__title"));
                words.Add(Words(card.Text, "help-card__text"));
                row.Add(words);
                helpCards.Add(row);
            }
        }

        private void ShowHelpTopics()
        {
            if (!IsHelpOpen) ShowHelp("next");
            helpTitle.text = "All help";
            helpNote.text = "";
            SetDisplay(helpTopics, false);
            helpCards.Clear();
            var list = Div("help-topics");
            foreach (var page in HelpBook.Pages.Where(p => HasDesk || p.Id != HelpBook.BesideWork))
            {
                string id = page.Id;
                var button = new Button(() => DrawHelp(id)) { name = "help-topic-" + id };
                button.AddToClassList("records-row");
                button.AddToClassList("help-topic");
                var picture = page.Cards.SelectMany(c => c.Pictures).Select(HelpPicture).FirstOrDefault(t => t != null);
                var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.AddToClassList("help-topic__picture");
                button.Add(image);
                button.Add(Words(page.Name, "help-topic__name"));
                list.Add(button);
            }
            helpCards.Add(list);
        }

        private Texture2D HelpPicture(string picture)
        {
            int at = picture.IndexOf(':');
            string kind = picture[..at], id = picture[(at + 1)..];
            return kind switch
            {
                "item" or "skill" or "slot" or "special" or "sign" => BossRuleCard.PictureOf(database, picture),
                "look" => LookArt.Outfit(id),
                "friend" => FriendPicture(id),
                "journal" => JournalPicture(id),
                "pet" => Resources.Load<Texture2D>("Pachari/Pets/" + id),
                "boss" => RaidCatalog.Bosses.FirstOrDefault(b => b.Id == id) is { } boss ? RaidView.PictureOf(boss) : null,
                "nav" => id switch
                {
                    "bank" => bankIcon, "quests" => questIcon, "shop" => shopIcon, "camp" => campIcon, "town" => townIcon,
                    "party" => Resources.Load<Texture2D>("Pachari/Party/nav_party"), _ => null,
                },
                _ => null,
            };
        }
    }
}
