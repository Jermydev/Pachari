using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Where the parts of the camp screen sit. The picture fills the whole screen part, and three wooden panels lie over its
    /// dark corners: today's goals (top left), the camp itself with inviting (top right), trading and chat (bottom left).
    /// Each folds away. The middle stays free for the players at the fire, and so does the bottom right, where messages pop up.
    /// </summary>
    public partial class MainScreenController
    {
        private FoldPanel campTalkPanel;
        private ScrollView campTalk;

        private void ArrangeCamp(VisualElement root)
        {
            var campView = root.Q("camp-view");
            var actions = campView?.Q(className: "camp__actions");
            var stageHost = campView?.Q("camp-stage-host");
            var goals = campView?.Q("camp-goals");
            if (actions == null || stageHost == null || goals == null) return;

            // THE OLD RAID LINE: raids moved to the Party screen, so the line gets no place here. Delete these two lines with it.
            var raidLine = campView.Q("camp-raids");
            if (raidLine != null) raidLine.style.display = DisplayStyle.None;

            if (campView.Q("camp-panels") == null) // the screen can be set up again on the same root
            {
                campView.Insert(0, stageHost); // behind everything
                var panels = new VisualElement { name = "camp-panels", pickingMode = PickingMode.Ignore };
                panels.AddToClassList("camp-panels");
                var left = Column("camp-panels__column", panels);
                var right = Column("camp-panels__column", panels);
                right.AddToClassList("camp-panels__column--right");
                campView.Add(panels);

                var goalPanel = new FoldPanel("camp-goals", "Today's camp goals");
                goalPanel.Body.Add(goals);
                left.Add(goalPanel);
                campTalkPanel = new FoldPanel("camp-talk", "Trade and chat");
                campTalkPanel.AddToClassList("fold-panel--bottom");
                campTalkPanel.RegisterCallback<GeometryChangedEvent>(_ => KeepSignsClear());
                left.Add(campTalkPanel);

                var campPanel = new FoldPanel("camp-host", "Your camp");
                campPanel.Body.Add(campView.Q(className: "camp__header"));
                right.Add(campPanel);
                right.Add(PartyBanner());
            }
            campTalkPanel = campView.Q<FoldPanel>("camp-talk-panel");
            campTalkPanel.Body.Clear();
            campTalk = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; // a small screen has no room for all of it
            campTalk.AddToClassList("camp-talk__scroll");
            campTalkPanel.Body.Add(campTalk);
            if (tradeRow != null) campTalk.Add(tradeRow);
            if (chatPanel != null) campTalk.Add(chatPanel);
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
            SetDisplay(campTalkPanel, any);
            KeepSignsClear();
        }

        // On a small screen the panel reaches as far as the sign of the player in front of it, so the sign moves aside.
        private void KeepSignsClear() =>
            camp?.KeepClear(IsShown(campTalkPanel) && !campTalkPanel.Folded ? campTalkPanel.layout.xMax + 18f : 0f);

        // The short way from the fire to raids and dungeons together.
        private VisualElement PartyBanner()
        {
            var banner = new Button(OpenPartyScreen) { name = "camp-party", tooltip = "Raids and dungeons with the players in your camp" };
            banner.AddToClassList("camp-party");
            var picture = new VisualElement { pickingMode = PickingMode.Ignore };
            picture.AddToClassList("camp-party__picture");
            var text = new Label("Raids and dungeons") { pickingMode = PickingMode.Ignore };
            text.AddToClassList("camp-party__text");
            banner.Add(picture);
            banner.Add(text);
            return banner;
        }

        /// <summary>The one place the camp opens the Party screen from.</summary>
        private void OpenPartyScreen()
        {
            bool opened = false;
            ShowParty(ref opened);
            if (opened) return;
            raidView?.ShowPage(false); // until there is a Party screen: the raid page
            ShowRaids();
        }

        /// <summary>The Party screen's own part fills this in and sets <paramref name="opened"/>.</summary>
        partial void ShowParty(ref bool opened);
    }
}
