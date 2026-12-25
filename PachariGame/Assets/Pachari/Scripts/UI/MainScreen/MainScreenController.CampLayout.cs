using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Where the parts of the camp screen sit. The picture fills the whole screen part. The name of the page and how many sit at
    /// the fire stand at the top, above the flame. Wooden panels lie over the dark corners: today's goals (top left), trading and
    /// chat (bottom left), and at the top right one under the other the friends beside the question mark, hosting and inviting,
    /// and the ways to raids, requests and trophies. The middle stays free for the players at the fire, and so does the bottom
    /// right, where messages pop up.
    /// </summary>
    public partial class MainScreenController
    {
        private const float NarrowCamp = 1310f; // below this the wide panels would reach the players in front
        private FoldPanel campGoalPanel, campTalkPanel, campHostPanel;
        private VisualElement campName;
        private ScrollView campTalk;

        private void ArrangeCamp(VisualElement root)
        {
            var campView = root.Q("camp-view");
            var actions = campView?.Q(className: "camp__actions");
            var stageHost = campView?.Q("camp-stage-host");
            var goals = campView?.Q("camp-goals");
            if (actions == null || stageHost == null || goals == null) return;

            if (campView.Q("camp-panels") == null) // the screen can be set up again on the same root
            {
                campView.Insert(0, stageHost); // behind everything
                var panels = new VisualElement { name = "camp-panels", pickingMode = PickingMode.Ignore };
                panels.AddToClassList("camp-panels");
                var left = Column("camp-panels__column", panels);
                var right = Column("camp-panels__column", panels);
                right.AddToClassList("camp-panels__column--right");
                campView.Add(panels);

                var goalPanel = new FoldPanel("camp-goals", "Today's camp tasks");
                goalPanel.Body.Add(goals);
                goalPanel.RegisterCallback<GeometryChangedEvent>(_ => KeepSignsClear());
                left.Add(goalPanel);
                campTalkPanel = new FoldPanel("camp-talk", "Trade and chat");
                campTalkPanel.AddToClassList("fold-panel--bottom");
                campTalkPanel.RegisterCallback<GeometryChangedEvent>(_ => KeepSignsClear());
                left.Add(campTalkPanel);

                var name = new VisualElement { name = "camp-name", pickingMode = PickingMode.Ignore };
                name.AddToClassList("camp-name");
                var words = new Label("Your camp") { pickingMode = PickingMode.Ignore };
                words.AddToClassList("camp-name__title");
                name.Add(words);
                name.Add(campView.Q("camp-count"));
                name.RegisterCallback<GeometryChangedEvent>(_ => KeepSignsClear());
                campView.Add(name);

                var top = new VisualElement { name = "camp-top" }; // the button Friends comes in here, and the question mark of the page lies over its end
                top.AddToClassList("camp-top");
                right.Add(top);
                var campPanel = new FoldPanel("camp-host", "Play with friends");
                campPanel.Body.Add(campView.Q(className: "camp__header"));
                right.RegisterCallback<GeometryChangedEvent>(_ => KeepSignsClear());
                right.Add(campPanel);
                right.Add(CampAskPart());
                right.Add(PartyBanner());
                // With little room the panels get narrower before they lie over a player.
                campView.RegisterCallback<GeometryChangedEvent>(e => campView.EnableInClassList("camp--narrow", e.newRect.width < NarrowCamp));
            }
            campName = campView.Q("camp-name");
            campGoalPanel = campView.Q<FoldPanel>("camp-goals-panel");
            campTalkPanel = campView.Q<FoldPanel>("camp-talk-panel");
            campHostPanel = campView.Q<FoldPanel>("camp-host-panel");
            campTalkPanel.Body.Clear();
            campTalk = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; // a small screen has no room for all of it
            campTalk.AddToClassList("camp-talk__scroll");
            campTalkPanel.Body.Add(campTalk);
            if (tradeRow != null) campTalk.Add(tradeRow);
            if (chatPanel != null) campTalkPanel.Body.Add(chatPanel); // below what scrolls: what to say is always in reach
            RefreshCampTalk();

            static VisualElement Column(string style, VisualElement parent)
            {
                var column = new VisualElement { pickingMode = PickingMode.Ignore };
                column.AddToClassList(style);
                parent.Add(column);
                return column;
            }
        }

        /// <summary>Trading and chat need campmates; alone the panel is not there at all.</summary>
        private void RefreshCampTalk()
        {
            if (campTalk == null) return;
            bool any = false;
            foreach (var part in campTalk.Children()) any |= part.style.display != DisplayStyle.None;
            any |= chatPanel != null && chatPanel.style.display != DisplayStyle.None;
            SetDisplay(campTalkPanel, any);
            ShortenCampTasks();
            KeepSignsClear();
        }

        // On a low page there is no room for the tasks in full with the chat under them: then a task is its title, the count and the bar.
        // With larger text what the player gave stands on its hover card instead (see Low.uss). The panels stay as wide as they are, so nobody at the fire moves.
        private bool AreCampTasksShort => !phoneLayout && mainScreen != null && mainScreen.ClassListContains(LowScreenClass) && IsShown(campTalkPanel);

        private void ShortenCampTasks() => campGoalPanel?.EnableInClassList("camp-goals--short", AreCampTasksShort);

        // On a small screen the panels reach as far as the signs of the players beside them, so the signs move aside: on the
        // left for the wider of the two panels, also when the other one is folded away.
        private void KeepSignsClear() =>
            camp?.KeepClear(Mathf.Max(SideTaken(campGoalPanel), SideTaken(campTalkPanel)),
                campHostPanel?.parent is { } right ? right.layout.width + 18f : 0f, NamePlace());

        private static float SideTaken(FoldPanel panel) => IsShown(panel) && panel.layout.width > 0f ? panel.layout.xMax + 18f : 0f;

        // It is held by its middle, which its layout does not say.
        private Rect NamePlace()
        {
            if (campName == null) return Rect.zero;
            var at = campName.layout;
            return new Rect(at.x - at.width / 2f, at.y, at.width, at.height);
        }

        // The short way from the fire to raids and dungeons together.
        private VisualElement PartyBanner()
        {
            var banner = new Button(() => OpenParty()) { name = "camp-party", tooltip = "Raids and dungeons with the players in your camp" };
            banner.AddToClassList("camp-party");
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("camp-party__picture");
            var text = new Label("Raids and dungeons") { pickingMode = PickingMode.Ignore };
            text.AddToClassList("camp-party__text");
            banner.Add(picture);
            banner.Add(text);
            return banner;
        }
    }
}
