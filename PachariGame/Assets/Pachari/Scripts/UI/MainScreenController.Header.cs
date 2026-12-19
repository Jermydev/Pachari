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

        // What lives in the More menu, from often to seldom used. The last two are for developers.
        private static readonly string[] MoreMenuButtons =
        {
            "header-statistics", "header-skill-stats", "notifications-button", "sound-button", "profiles-button",
            "debug-button", "debug-skills-button",
        };

        private void SetupHeader(VisualElement root)
        {
            headerMoreMenu = root.Q("header-more-menu");
            headerMoreButton = root.Q<Button>("header-more");
            headerSkillStats = root.Q<Button>("header-skill-stats");
            headerPachari = root.Q<Button>("header-pachari");
            if (headerMoreMenu == null || headerMoreButton == null) return;
            foreach (var id in MoreMenuButtons)
            {
                var button = root.Q<Button>(id);
                if (button == null) continue;
                button.RemoveFromHierarchy();
                headerMoreMenu.Add(button);
                button.clicked += () => headerMoreMenu.style.display = DisplayStyle.None;
            }
            AddHeaderPicture(headerMoreButton, "header-picture--more");
            var bar = root.Q("header");
            bar.RegisterCallback<GeometryChangedEvent>(e =>
            {
                bar.EnableInClassList("header--compact", e.newRect.width < 1700);
                bar.EnableInClassList("header--stack", e.newRect.width < 1230);
                if (headerMoreMenu.style.display == DisplayStyle.Flex) PlaceUnder(headerMoreMenu, headerMoreButton);
                if (IsGoalsOpen) PlaceUnder(goalPanel, goalFold);
            });
            headerMoreMenu.BringToFront();
            headerMoreButton.clicked += () =>
            {
                bool open = headerMoreMenu.resolvedStyle.display == DisplayStyle.None;
                if (open) PlaceUnder(headerMoreMenu, headerMoreButton);
                SetDisplay(headerMoreMenu, open);
            };
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                var target = e.target as VisualElement;
                if (target != null && target != headerMoreButton && !headerMoreButton.Contains(target) && !headerMoreMenu.Contains(target))
                    headerMoreMenu.style.display = DisplayStyle.None;
            }, TrickleDown.TrickleDown);
            var statistics = root.Q<Button>("header-statistics");
            if (statistics != null) statistics.clicked += () => ShowRecords("stats");
            if (headerSkillStats != null) headerSkillStats.clicked += () => { if (selected != null) ShowRecords("skill", selected.Id); };
            if (headerPachari != null)
            {
                headerPachari.clicked += ShowPachari;
                headerRelicArt = new RelicImage();
                headerRelicArt.AddToClassList("relic-gem");
                headerPachari.Add(headerRelicArt);
            }
            RefreshHeader();
        }

        private static void AddHeaderPicture(Button button, string picture)
        {
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("header-picture");
            image.AddToClassList(picture);
            button.Insert(0, image);
        }

        private void RefreshHeader()
        {
            if (headerSkillStats != null) headerSkillStats.style.display = selected != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (headerPachari != null) headerPachari.text = playerSkills != null && database != null
                ? $"Lv {PachariRelic.Level(playerSkills, database)}" : "";
        }
    }
}
