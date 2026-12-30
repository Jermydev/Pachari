using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The top bar: the badges at the right, and the More menu that holds everything needed less often.</summary>
    public partial class MainScreenController
    {
        private VisualElement headerMoreMenu;
        private Button headerMoreButton, headerSkillStats, headerPachari;

        // What lives in the More menu, from often to seldom used, with its sign. The last two are for developers.
        private static readonly (string id, string sign)[] MoreMenuButtons =
        {
            ("header-statistics", "menu_you"), ("header-titles", "menu_titles"), ("header-skill-stats", "menu_statistics"), ("notifications-button", "menu_notifications"),
            ("header-help", null), ("header-music", "menu_music"), ("sound-button", "menu_settings"), ("profiles-button", "menu_profiles"),
            ("debug-button", null), ("debug-skills-button", null),
        };

        private void SetupHeader(VisualElement root)
        {
            headerMoreMenu = root.Q("header-more-menu");
            headerMoreButton = root.Q<Button>("header-more");
            headerSkillStats = root.Q<Button>("header-skill-stats");
            headerPachari = root.Q<Button>("header-pachari");
            if (headerMoreMenu == null || headerMoreButton == null) return;
            if (root.Q("header-help") == null)
            {
                var help = new Button(ShowHelpTopics) { name = "header-help", text = "Help", tooltip = "Short cards about every part of the game" };
                help.AddToClassList("button");
                help.AddToClassList("header-new-button");
                headerMoreMenu.Add(help);
            }
            if (root.Q("header-titles") == null)
            {
                var titles = new Button(() => ShowRecords("titles")) { name = "header-titles", text = "Titles", tooltip = "Choose the title after your name" };
                titles.AddToClassList("button");
                titles.AddToClassList("header-new-button");
                headerMoreMenu.Add(titles);
            }
            foreach (var (id, sign) in MoreMenuButtons)
            {
                var button = root.Q<Button>(id);
                if (button == null) continue;
                button.RemoveFromHierarchy();
                headerMoreMenu.Add(button);
                if (sign != null) Signs.PutOn(button, Signs.Of(sign));
                else if (id == "header-help" && button.childCount == 0) button.Add(Words("?", "button__sign--word"));
                button.clicked += () => SetMoreMenuOpen(false);
            }
            AddHeaderPicture(headerMoreButton, "header-picture--more");
            var bar = root.Q("header");
            bar.RegisterCallback<GeometryChangedEvent>(e =>
            {
                bar.EnableInClassList("header--compact", e.newRect.width < 1790);
                bar.EnableInClassList("header--stack", e.newRect.width < 1540); // nine buttons and all the badges need this much side by side
                bar.EnableInClassList("header--tight", e.newRect.width < 1060); // only the phone's bar cares (MainScreen.Phone.uss)
                eventCard?.EnableInClassList("event-card--low", bar.ClassListContains("header--stack")); // the bar is two rows high
                if (IsMoreMenuOpen) PlaceUnder(headerMoreMenu, headerMoreButton);
                if (IsGoalsOpen) PlaceUnder(goalPanel, goalFold);
            });
            mainScreen.UnregisterCallback<GeometryChangedEvent>(OnScreenSized);
            mainScreen.RegisterCallback<GeometryChangedEvent>(OnScreenSized);
            headerMoreMenu.BringToFront();
            headerMoreButton.clicked += () => SetMoreMenuOpen(!IsMoreMenuOpen);
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                var target = e.target as VisualElement;
                if (target != null && target != headerMoreButton && !headerMoreButton.Contains(target) && !headerMoreMenu.Contains(target))
                    SetMoreMenuOpen(false);
            }, TrickleDown.TrickleDown);
            var statistics = root.Q<Button>("header-statistics");
            if (statistics != null) { statistics.text = "You"; statistics.tooltip = "Your levels, records, titles, achievements and statistics"; statistics.clicked += () => ShowRecords("you"); }
            if (headerSkillStats != null) headerSkillStats.clicked += () => { if (selected != null) ShowRecords("skill", selected.Id); };
            if (headerPachari != null)
            {
                headerPachari.clicked += ShowPachari;
                headerRelicArt = new RelicImage();
                headerRelicArt.AddToClassList("relic-gem");
                headerPachari.Add(headerRelicArt);
            }
            SetupBarMotion(root);
            RefreshHeader();
        }

        /// <summary>A screen with fewer lines than this gives lists their room by making heads and pickers smaller (Low.uss).</summary>
        internal const float LowScreenLines = 1000f;
        private const string LowScreenClass = "screen--low";
        private void OnScreenSized(GeometryChangedEvent e) => mainScreen.EnableInClassList(LowScreenClass, e.newRect.height < LowScreenLines); // a phone always has

        private bool IsMoreMenuOpen => IsShown(headerMoreMenu) && !IsFadingOut(headerMoreMenu);

        /// <summary>The things on the right of the top bar have their frames always, or only under the mouse (WoodTheme.uss).</summary>
        private void FrameHeader()
        {
            uiRoot?.Q("header")?.EnableInClassList("header--framed", phoneLayout || GameSettings.ShowEverything);
            mainScreen?.EnableInClassList("screen--everything", GameSettings.ShowEverything); // the names of all things in the bank (Painted.uss)
        }

        private void SetMoreMenuOpen(bool open)
        {
            if (headerMoreMenu == null || open == IsMoreMenuOpen) return;
            if (open) PlaceUnder(headerMoreMenu, headerMoreButton);
            FadeMenu(headerMoreMenu, open, on => SetDisplay(headerMoreMenu, on));
        }

        private static VisualElement AddHeaderPicture(Button button, string picture)
        {
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("header-picture");
            image.AddToClassList(picture);
            button.Insert(0, image);
            return image;
        }

        private void RefreshHeader()
        {
            if (headerSkillStats != null) headerSkillStats.style.display = selected != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (headerPachari != null) headerPachari.text = playerSkills != null && database != null
                ? $"Lv {PachariRelic.Level(playerSkills, database)}" : "";
        }
    }
}
