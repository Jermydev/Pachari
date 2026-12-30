using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The gathering pages and Hunting are their painting: all that can be gathered stands far away on the ridge (Ridge), and one thing stands large in front, on the
    /// floor of the painting, with its numbers, Stop and Stop after beside it. That is what runs, or else what the player did last, with one button to start it.
    /// The front keeps its place at the lower end of the page, the ridge scrolls above it. The panel of a crafting page is placed here too.
    /// </summary>
    public partial class MainScreenController
    {
        private const float SideGap = 14f, SideLeast = 320f, ActiveHeight = 190f, LowActiveHeight = 120f;

        private VisualElement gatherPanel;
        private ActionCard gatherCard;    // what stands in front, null when nothing here can be done yet
        private Button gatherStopAfter;
        private bool gatherRuns;          // whether it was drawn as running
        private string gatherSkillId;     // whose page it is, null while there is none

        private static bool IsGatherPage(SkillDefinition skill) => skill?.Id is "woodcutting" or "mining" or "herbalism" or "hunting";
        private bool HasGatherCard => !AllCardsLarge && IsGatherPage(selected);

        private void SetupSidePanels()
        {
            gatherPanel?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            gatherPanel = null;
            gatherCard = null;
            gatherSkillId = null;
            SetupBench();
            if (actionsBrowser == null || skillDetailHost == null || skillDetail is not ScrollView scroll) return;
            gatherPanel = Div("gather-panel");
            gatherPanel.name = "gather-panel";
            gatherPanel.pickingMode = PickingMode.Ignore;
            SetDisplay(gatherPanel, false);
            skillDetailHost.Insert(skillDetailHost.IndexOf(skillDetail) + 1, gatherPanel);
            scroll.verticalScroller.valueChanged -= OnSkillPageScrolled;
            scroll.verticalScroller.valueChanged += OnSkillPageScrolled;
            foreach (var part in new[] { scroll.contentViewport, actionsBrowser, craftingPanels })
                part?.RegisterCallback<GeometryChangedEvent>(OnSidePanelMoved);
            skillDetailHost.RegisterCallback<GeometryChangedEvent>(OnGatherPageSized);
        }

        private void OnSkillPageScrolled(float _) => PlaceSidePanels();
        private void OnSidePanelMoved(GeometryChangedEvent _) => PlaceSidePanels();
        private void OnGatherPageSized(GeometryChangedEvent _) { if (HasGatherCard || HasBench) FitCardsToWidth(actionList); }

        /// <summary>The panel of a crafting page is never higher than the page shows, and comes along when the page is scrolled.</summary>
        private void PlaceSidePanels()
        {
            if (skillDetail is not ScrollView scroll || actionsBrowser == null || craftingPanels == null || !IsShown(craftingPanels)) return;
            var panel = craftingPanels;
            float view = scroll.contentViewport.layout.height, high = actionsBrowser.layout.height;
            if (float.IsNaN(view) || view <= 0f || float.IsNaN(high)) return;
            if (phoneLayout) { panel.style.maxHeight = panel.style.top = StyleKeyword.Null; if (craftingSelectedIcon != null) craftingSelectedIcon.style.height = StyleKeyword.Null; return; }
            float begins = scroll.contentContainer.WorldToLocal(actionsBrowser.worldBound.position).y;
            float other = IsShown(craftingActivePanel)
                // Not its real height: that would go round in circles. In a low window it is drawn smaller (Low.uss).
                ? mainScreen != null && mainScreen.ClassListContains(LowScreenClass) ? LowActiveHeight : ActiveHeight * (1f + LettersLarger * .6f) : 0f;
            float most = Mathf.Floor(Mathf.Max(SideLeast + other, view - begins - SideGap));
            // The large picture gives way first when there is little room for the words. It only looks at the window and not at the page,
            // whose height it changes itself.
            if (craftingSelectedIcon != null) craftingSelectedIcon.style.height = other > 0f ? 64f : Mathf.Round(Mathf.Clamp((view - 540f) * .45f, 64f, 150f));
            float top = Mathf.Round(Mathf.Clamp(scroll.scrollOffset.y - begins + SideGap, 0f, Mathf.Max(0f, high - panel.layout.height)));
            // Between two pixels the height of the running work differs by one with each layout: following it would never end.
            var before = panel.style.maxHeight;
            if (before.keyword != StyleKeyword.Undefined || Mathf.Abs(before.value.value - most) > 2f) panel.style.maxHeight = most;
            if (panel.style.top != top) panel.style.top = top;
        }

        // Called with the cards of the page.
        private void RefreshGatherCard()
        {
            if (gatherPanel == null) return;
            bool has = HasGatherCard, open = has || HasBench || !phoneLayout && selected?.Id is "fishing" or "farming"; // the painting is the ground of the page
            UseBench(HasBench);
            if (open != skillDetailHost.ClassListContains("skill-detail-host--place"))
            {
                skillDetailHost.EnableInClassList("skill-detail-host--place", open);
                RefreshNextGoal(true); // it stands elsewhere on these pages
            }
            SetDisplay(gatherPanel, has);
            RefreshAreaDots();
            if (!has)
            {
                if (!HasBench) skillDetail.style.marginBottom = StyleKeyword.Null; // also in Farming and Fishing, which have no front
                if (gatherSkillId == null) return;
                gatherPanel.Clear();
                gatherCard = null;
                gatherSkillId = null;
                return;
            }
            var runs = runner?.Current?.Skill == selected ? runner.Current : null;
            if (runs != null) lastPlaceBySkill[selected.Id] = runs.Id;
            var shown = runs ?? PlaceToShow();
            if (gatherSkillId != selected.Id || gatherCard?.Action != shown || gatherRuns != (runs != null)) FillGatherPanel(shown, runs != null);
            if (gatherCard != null) RefreshCard(shown, gatherCard);
            RefreshGatherStopAfter();
        }

        // Its own memory: the forecast also writes down things the player never did (the first of the list).
        private readonly Dictionary<string, string> lastPlaceBySkill = new();

        /// <summary>While nothing runs: what the player did last here, or the best that can be done here.</summary>
        private SkillAction PlaceToShow()
        {
            var open = cards.Keys.Where(a => a.Skill == selected && a.IsUnlocked(playerSkills)).ToList();
            return lastPlaceBySkill.TryGetValue(selected.Id, out string last) && open.FirstOrDefault(a => a.Id == last) is { } same
                ? same : open.OrderByDescending(a => a.RequiredLevel).FirstOrDefault();
        }

        private void FillGatherPanel(SkillAction action, bool runs)
        {
            bool hadFocus = gatherPanel.panel?.focusController?.focusedElement is VisualElement focused && gatherPanel.Contains(focused);
            gatherSkillId = selected.Id;
            gatherRuns = runs;
            gatherCard = null;
            gatherStopAfter = null;
            gatherPanel.Clear();
            if (action == null)
            {
                gatherPanel.Add(Words("Nothing here for you yet.", "gather-panel__line"));
                return;
            }
            var ground = Div("gather-panel__ground");
            ground.pickingMode = PickingMode.Ignore;
            gatherPanel.Add(ground);
            gatherCard = MakeCard(action, false, true);
            // It is no button: a click on it must not stop the work.
            gatherCard.Root.RemoveFromClassList("action-card");
            gatherCard.Root.AddToClassList("gather-card");
            // Two finds stand under each other, more of them side by side, or the card is higher than its place.
            gatherCard.Root.EnableInClassList("gather-card--many", gatherCard.Root.Query(className: "action-card__need").ToList().Count > 2);
            if (gatherCard.Root.Q(className: "landscape") is { } picture) gatherPanel.Add(picture);
            var side = Div("gather-panel__side");
            side.pickingMode = PickingMode.Ignore;
            gatherPanel.Add(side);
            SoftShade.Behind(side);
            side.Add(gatherCard.Root);
            var row = Div("gather-panel__buttons");
            side.Add(row);
            var main = runs ? new Button(() => runner?.Stop()) { name = "gather-stop", text = "Stop" }
                : new Button(() => { if (gatherCard != null) OnCardClicked(gatherCard.Action); }) { name = "gather-start", text = VerbOf(selected.Id) };
            if (!runs) main.AddToClassList("button--primary");
            gatherStopAfter = new Button(() => { if (gatherCard != null) ShowStopAfter(WorkOf(gatherCard.Action)); })
                { name = "gather-stop-after", tooltip = "The work ends by itself after an amount or at a level, even while you are away" };
            foreach (var button in new[] { main, gatherStopAfter })
            {
                button.AddToClassList("button");
                button.AddToClassList("gather-panel__button");
                row.Add(button);
            }
            gatherStopAfter.AddToClassList("word-button");
            SizeFront();
            // The keyboard and the controller stay on the button that was pressed.
            if (!hadFocus) return;
            main.Focus();
            if (pad?.Active == true) pad.Go(main);
        }

        internal static string VerbOf(string skillId) => skillId switch { "woodcutting" => "Chop", "mining" => "Mine", "herbalism" => "Pick", "hunting" => "Hunt", _ => "Start" };

        private void RefreshGatherStopAfter()
        {
            if (gatherStopAfter == null || gatherCard == null || currentSession == null) return;
            string text = StopAfterText(currentSession.WorkGoals.For(gatherCard.Action.Id));
            if (gatherStopAfter.text != text) gatherStopAfter.text = text;
        }

        // Every frame while the bar moves.
        private void MoveGatherBar(float progress)
        {
            MoveBenchBar(progress);
            MoveFishingBar(progress);
            if (gatherCard == null || gatherCard.Action != runner?.Current) return;
            SetMovingFill(gatherCard.BarFill, progress);
        }

        // ---- The ridge ----

        private const float PlaceStep = 158f, PlaceStepMost = 216f, PlacePictureLeast = 100f, PlacePictureMost = 190f, PlaceWords = 50f, FrontLeast = 284f, FrontMost = 440f;
        private const int MostOnARidge = 9;

        private readonly List<VisualElement> ridges = new();
        private float frontHeight;

        /// <summary>
        /// All places in as few rows as they fit in, each row on ground of its own, and below them the front with what is left of the page.
        /// </summary>
        private void LayOutRidges(VisualElement container, float width)
        {
            var places = container.Children().Where(c => c.ClassListContains("action-card")).ToList();
            float host = skillDetailHost.layout.height, larger = 1f + LettersLarger;
            if (places.Count == 0 || float.IsNaN(host) || host <= 0f) return;
            int fit = Mathf.Clamp(Mathf.FloorToInt(width / (PlaceStep * (1f + LettersLarger * .45f))), 1, MostOnARidge);
            int rows = Mathf.CeilToInt(places.Count / (float)fit), inARow = Mathf.CeilToInt(places.Count / (float)rows);
            float step = Mathf.Floor(Mathf.Min(width / inARow, PlaceStepMost * (1f + LettersLarger * .2f)));
            float begins = skillDetail is ScrollView scroll ? scroll.contentContainer.WorldToLocal(container.worldBound.position).y : 0f;
            if (float.IsNaN(begins)) begins = 0f;
            float words = Mathf.Ceil(PlaceWords * larger), least = Mathf.Ceil(FrontLeast * (1f + LettersLarger * .7f));
            float picture = Mathf.Floor(Mathf.Clamp(Mathf.Min(step - 8f, (host - begins - least) / rows - words), PlacePictureLeast, PlacePictureMost));
            for (int i = 0; i < places.Count; i++)
            {
                int row = i / inARow, inThisRow = Mathf.Min(inARow, places.Count - row * inARow);
                SetSize(places[i], step, picture + words);
                SetPlace(places[i], Mathf.Floor((width - inThisRow * step) / 2f) + i % inARow * step, row * (picture + words));
                if (i % inARow > 0) continue;
                var ground = RidgeOf(row, container);
                SetSize(ground, inThisRow * step + 76f, 46f);
                SetPlace(ground, Mathf.Floor((width - inThisRow * step) / 2f) - 38f, row * (picture + words) + picture - 14f);
            }
            for (int i = rows; i < ridges.Count; i++) ridges[i].RemoveFromHierarchy();
            if (container.style.height != rows * (picture + words)) container.style.height = rows * (picture + words);
            frontHeight = Mathf.Round(Mathf.Clamp(host - begins - rows * (picture + words), least, Mathf.Max(least, FrontMost)));
            SizeFront();
        }

        private VisualElement RidgeOf(int row, VisualElement container)
        {
            while (ridges.Count <= row) { var made = Div("ridge"); made.pickingMode = PickingMode.Ignore; ridges.Add(made); }
            if (ridges[row].parent != container) container.Insert(0, ridges[row]); // behind the places
            return ridges[row];
        }

        private static void SetPlace(VisualElement part, float left, float top)
        {
            if (part.style.position != Position.Absolute) part.style.position = Position.Absolute;
            if (part.style.left != left) part.style.left = left;
            if (part.style.top != top) part.style.top = top;
        }

        private void SizeFront()
        {
            if (gatherPanel == null || frontHeight <= 0f || !HasGatherCard) return;
            if (gatherPanel.style.height != frontHeight) gatherPanel.style.height = frontHeight;
            if (skillDetail.style.marginBottom != frontHeight) skillDetail.style.marginBottom = frontHeight;
            if (gatherPanel.Children().FirstOrDefault(c => c.ClassListContains("landscape")) is { } picture) SetSize(picture, frontHeight - 26f, frontHeight - 26f);
        }
    }
}
