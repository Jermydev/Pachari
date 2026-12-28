using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The large card at the right of the gathering pages and Hunting: what runs now with everything about it, or one line that says how to
    /// start. It keeps its place like the panel of a crafting page, and both stay in view while the squares scroll.
    /// </summary>
    public partial class MainScreenController
    {
        private const float SideGap = 14f, SideLeast = 320f, ActiveHeight = 190f, LowActiveHeight = 120f;

        private VisualElement gatherPanel;
        private ActionCard gatherCard; // what the panel shows, null while nothing of this skill runs
        private Button gatherStopAfter;
        private string gatherSkillId;  // whose panel it is, null while there is none

        private static bool IsGatherPage(SkillDefinition skill) => skill?.Id is "woodcutting" or "mining" or "herbalism" or "hunting";
        private bool HasGatherCard => !AllCardsLarge && IsGatherPage(selected);

        private void SetupSidePanels()
        {
            gatherPanel?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            gatherPanel = null;
            gatherCard = null;
            gatherSkillId = null;
            if (actionsBrowser == null || skillDetail is not ScrollView scroll) return;
            gatherPanel = Div("gather-panel");
            gatherPanel.name = "gather-panel";
            SetDisplay(gatherPanel, false);
            actionsBrowser.Add(gatherPanel);
            scroll.verticalScroller.valueChanged -= OnSkillPageScrolled;
            scroll.verticalScroller.valueChanged += OnSkillPageScrolled;
            foreach (var part in new[] { scroll.contentViewport, actionsBrowser, craftingPanels, gatherPanel })
                part?.RegisterCallback<GeometryChangedEvent>(OnSidePanelMoved);
        }

        private void OnSkillPageScrolled(float _) => PlaceSidePanels();
        private void OnSidePanelMoved(GeometryChangedEvent _) => PlaceSidePanels();

        /// <summary>The panel at the right is never higher than the page shows, and comes along when the page is scrolled.</summary>
        private void PlaceSidePanels()
        {
            if (skillDetail is not ScrollView scroll || actionsBrowser == null) return;
            float view = scroll.contentViewport.layout.height, high = actionsBrowser.layout.height;
            if (float.IsNaN(view) || view <= 0f || float.IsNaN(high)) return;
            float begins = scroll.contentContainer.WorldToLocal(actionsBrowser.worldBound.position).y;
            foreach (var panel in new[] { craftingPanels, gatherPanel })
            {
                if (panel == null || !IsShown(panel)) continue;
                if (phoneLayout) { panel.style.maxHeight = panel.style.top = StyleKeyword.Null; if (craftingSelectedIcon != null) craftingSelectedIcon.style.height = StyleKeyword.Null; continue; }
                float least = SideLeast;
                float other = panel == craftingPanels && IsShown(craftingActivePanel)
                    // Not its real height: that would go round in circles. In a low window it is drawn smaller (Low.uss).
                    ? mainScreen != null && mainScreen.ClassListContains(LowScreenClass) ? LowActiveHeight : ActiveHeight * (1f + LettersLarger * .6f) : 0f;
                least += other;
                float most = Mathf.Floor(Mathf.Max(least, view - begins - SideGap));
                // The large picture gives way first when there is little room for the words. It only looks at the window and not at the page,
                // whose height it changes itself.
                if (panel == craftingPanels && craftingSelectedIcon != null)
                    craftingSelectedIcon.style.height = other > 0f ? 64f : Mathf.Round(Mathf.Clamp((view - 540f) * .45f, 64f, 150f));
                float top = Mathf.Round(Mathf.Clamp(scroll.scrollOffset.y - begins + SideGap, 0f, Mathf.Max(0f, high - panel.layout.height)));
                // Between two pixels the height of the running work differs by one with each layout: following it would never end.
                var before = panel.style.maxHeight;
                if (before.keyword != StyleKeyword.Undefined || Mathf.Abs(before.value.value - most) > 2f) panel.style.maxHeight = most;
                if (panel.style.top != top) panel.style.top = top;
            }
            // The large card lies beside the squares and not in their column, so the page has to know its height.
            var lowest = HasGatherCard && gatherPanel?.layout.height > 0f ? new StyleLength(Mathf.Ceil(gatherPanel.layout.height)) : new StyleLength(StyleKeyword.Null);
            if (actionsBrowser.style.minHeight != lowest) actionsBrowser.style.minHeight = lowest;
        }

        // Called with the cards of the page.
        private void RefreshGatherCard()
        {
            if (gatherPanel == null) return;
            bool has = HasGatherCard;
            actionsBrowser.EnableInClassList("actions-browser--side", has);
            SetDisplay(gatherPanel, has);
            RefreshAreaDots();
            if (!has)
            {
                gatherPanel.Clear();
                gatherCard = null;
                gatherSkillId = null;
                PlaceSidePanels();
                return;
            }
            var runs = runner?.Current?.Skill == selected ? runner.Current : null;
            if (gatherSkillId != selected.Id || gatherCard?.Action != runs) FillGatherPanel(runs);
            if (gatherCard != null) RefreshCard(runs, gatherCard);
            RefreshGatherStopAfter();
        }

        private void FillGatherPanel(SkillAction action)
        {
            gatherSkillId = selected.Id;
            gatherCard = null;
            gatherStopAfter = null;
            gatherPanel.Clear();
            gatherPanel.EnableInClassList("gather-panel--idle", action == null);
            if (action == null)
            {
                var picture = new Image { image = selected.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                picture.AddToClassList("gather-panel__skill");
                gatherPanel.Add(picture);
                gatherPanel.Add(Words(HowToGather(selected.Id), "gather-panel__line"));
                return;
            }
            gatherCard = MakeCard(action, false);
            // It is no button: a click on it must not stop the work.
            gatherCard.Root.RemoveFromClassList("action-card");
            gatherCard.Root.AddToClassList("gather-card");
            gatherPanel.Add(gatherCard.Root);
            var stop = new Button(() => runner?.Stop()) { name = "gather-stop", text = "Stop" };
            gatherStopAfter = new Button(() => { if (gatherCard != null) ShowStopAfter(WorkOf(gatherCard.Action)); })
                { name = "gather-stop-after", tooltip = "The work ends by itself after an amount or at a level, even while you are away" };
            foreach (var button in new[] { stop, gatherStopAfter })
            {
                button.AddToClassList("button");
                button.AddToClassList("gather-panel__button");
                gatherPanel.Add(button);
            }
        }

        internal static string HowToGather(string skillId) => skillId switch
        {
            "woodcutting" => "Click a tree to start chopping.",
            "mining" => "Click an ore to start mining.",
            "herbalism" => "Click a plant to start gathering.",
            "hunting" => "Click an animal to start hunting.",
            _ => ""
        };

        private void RefreshGatherStopAfter()
        {
            if (gatherStopAfter == null || gatherCard == null || currentSession == null) return;
            string text = StopAfterText(currentSession.WorkGoals.For(gatherCard.Action.Id));
            if (gatherStopAfter.text != text) gatherStopAfter.text = text;
        }

        // Every frame while the bar moves.
        private void MoveGatherBar(float progress)
        {
            if (gatherCard == null || gatherCard.Action != runner?.Current) return;
            SetMovingFill(gatherCard.BarFill, progress);
            RefreshCardTime(gatherCard.Action, gatherCard);
        }
    }
}
