using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Lets a controller reach everything a mouse can click, on every screen, without the screens knowing. The stick or
    /// the cross goes to the nearest clickable thing in that direction, A clicks it, and hover boxes open for it as if the
    /// mouse rested there. What counts as clickable is the same list that gives buttons their movement (UiFeel), and the
    /// ring around it is UiFeel's too. Things under an open window cannot be reached, just as with the mouse.
    /// The arrow keys and Enter work the same way. Tab goes through the same places one after another.
    /// </summary>
    public sealed class PadNavigator
    {
        private readonly VisualElement root;
        private readonly List<VisualElement> spots = new();
        private readonly List<Rect> places = new();
        private VisualElement current, pointed, cameFrom, menu, beforeMenu;
        private Rect lastPlace;
        private ScrollView scrolling;
        private float checkIn;
        private bool menuWasOpen;

        /// <summary>A controller is in use (and not the mouse).</summary>
        public bool Active { get; private set; }
        public event Action ActiveChanged;
        /// <summary>A was pressed on a text field: time for the on-screen keyboard.</summary>
        public event Action<TextField> TextWanted;
        /// <summary>Whether the controller itself is what moves; the arrow keys and Enter send the same events.</summary>
        public Func<bool> IsPadMoving = () => false;

        /// <summary>Where the player is, or null.</summary>
        public VisualElement Current => IsShown(current) ? current : null;

        public PadNavigator(VisualElement root)
        {
            this.root = root;
            root.RegisterCallback<NavigationMoveEvent>(OnMove, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(e => { if (e.deltaPosition.sqrMagnitude > 0f) SetActive(false); }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(_ => SetActive(false), TrickleDown.TrickleDown);
        }

        public void SetActive(bool on)
        {
            if (Active == on) return;
            Active = on;
            if (!on) PointAt(null);
            else if (Current == null) Recover();
            else PointAt(Current);
            ActiveChanged?.Invoke();
        }

        /// <summary>Every frame: while a controller is in use, finds a new place when the current one is gone or covered by a window.</summary>
        public void Tick(float deltaSeconds)
        {
            if (!Active) { menuWasOpen = false; return; }
            menuWasOpen = IsMenuOpen;
            if (menuWasOpen || (checkIn -= deltaSeconds) > 0) return;
            checkIn = 0.15f;
            if (current == null || !CanReach(current)) Recover();
            else lastPlace = current.worldBound;
        }

        /// <summary>A drop-down list is open. It has its own moves, A and B; the rest waits until it closes.</summary>
        public bool IsMenuOpen => HasMenu(root) || HasMenu(root.panel?.visualTree);

        /// <summary>As IsMenuOpen, and still true in the frame in which B closed it.</summary>
        public bool WasMenuOpen => menuWasOpen || IsMenuOpen;

        private static bool HasMenu(VisualElement place)
        {
            if (place == null) return false;
            for (int i = place.childCount - 1; i >= 0; i--) if (place[i].ClassListContains("unity-base-dropdown")) return true;
            return false;
        }

        // Moving ----------------------------------------------------------------------------------

        private void OnMove(NavigationMoveEvent evt)
        {
            if (IsMenuOpen) return;
            bool pad = IsPadMoving();
            var way = evt.direction switch
            {
                NavigationMoveEvent.Direction.Left => Vector2.left,
                NavigationMoveEvent.Direction.Right => Vector2.right,
                NavigationMoveEvent.Direction.Up => Vector2.down, // the screen counts downwards
                NavigationMoveEvent.Direction.Down => Vector2.up,
                _ => Vector2.zero,
            };
            if (evt.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous)
            {
                if (!Step(evt.direction == NavigationMoveEvent.Direction.Next ? 1 : -1)) return;
                evt.StopPropagation();
                root.focusController?.IgnoreEvent(evt);
                return;
            }
            if (way == Vector2.zero || (!pad && IsTyping)) return; // while typing, the arrow keys belong to the text
            evt.StopPropagation();
            root.focusController?.IgnoreEvent(evt);
            if (pad) SetActive(true);
            Move(way);
        }

        /// <summary>The Tab key: the next or previous place in the order of the page. What lies under an open window is skipped, so Tab stays inside the window.</summary>
        private bool Step(int by)
        {
            Gather();
            spots.RemoveAll(s => !s.canGrabFocus);
            if (spots.Count == 0) return false;
            int at = spots.IndexOf(Focused ?? current);
            if (at < 0 && by < 0) at = spots.Count;
            for (int i = 0; i < spots.Count; i++)
            {
                at = (at + by + spots.Count) % spots.Count;
                if (spots[at] == Focused || !CanReach(spots[at])) continue;
                Go(spots[at]);
                return true;
            }
            return false;
        }

        public bool IsTyping => Focused is TextField;
        private VisualElement Focused => Spot(root.focusController?.focusedElement as VisualElement);

        public bool Move(Vector2 way)
        {
            if (Focused is { } focused) current = focused; // the mouse or the Tab key may have put it elsewhere
            if (current == null || !CanReach(current)) return Recover();
            if (cameFrom != null && CanReach(cameFrom)) cameFrom = null; // no window is open any more
            if (way.x != 0f && current is Slider slider) { slider.value += way.x * (slider.highValue - slider.lowValue) / 20f; return true; }
            if (way.x != 0f && current is SliderInt steps) { steps.value += (int)way.x; return true; }

            Gather();
            if (menu != null && IsShown(menu) && menu.Contains(current)) spots.RemoveAll(s => !menu.Contains(s)); // B leaves a menu, not the stick
            var home = ScrollOf(current);
            places.Clear();
            foreach (var spot in spots)
            {
                var scroll = ScrollOf(spot);
                places.Add(scroll == null || scroll == home ? spot.worldBound : PadSpots.AtEdge(spot.worldBound, scroll.contentViewport.worldBound));
            }
            foreach (int at in PadSpots.Ahead(current.worldBound, places, way))
                if (spots[at] != current && CanReach(spots[at])) { Go(spots[at]); return true; }
            return false;
        }

        /// <summary>Goes to something, scrolling it into view.</summary>
        public void Go(VisualElement spot)
        {
            if (spot == null) return;
            current = spot;
            if (!spot.focusable) spot.focusable = true;
            for (var scroll = ScrollOf(spot); scroll != null; scroll = ScrollOf(scroll)) scroll.ScrollTo(spot);
            spot.Focus();
            lastPlace = spot.worldBound;
            scrolling = null;
            checkIn = 0.15f;
            if (Active) PointAt(spot);
        }

        /// <summary>Goes to the first thing inside a menu that was just opened. When it closes, the player is back where they were.</summary>
        public void GoIntoMenu(VisualElement opened)
        {
            (menu, beforeMenu) = (opened, Current);
            GoInside(opened);
        }

        /// <summary>Goes to the first thing inside a page that was just opened.</summary>
        public void GoInside(VisualElement window)
        {
            // Its place on the screen is only known after it has been laid out.
            window?.schedule.Execute(() => { if (First(spot => window.Contains(spot)) is { } first) Go(first); }).StartingIn(30);
        }

        private bool Recover()
        {
            VisualElement next = null;
            if (menu != null && !IsShown(menu))
            {
                if (beforeMenu != null && CanReach(beforeMenu)) next = beforeMenu;
                menu = null;
            }
            bool covered = IsShown(current); // still there, so a window opened over it
            if (next == null && Focused is { } focused && focused != current && CanReach(focused)) next = focused; // the screen chose a place itself
            else if (next == null && covered)
            {
                cameFrom = current;
                var window = Hit(current.worldBound.center);
                while (window?.parent != null && !window.parent.Contains(current)) window = window.parent;
                next = First(s => window == null || window.Contains(s), s => s.ClassListContains("button--primary"), s => UiFeel.KindOf(s) != ClickKind.Close, _ => true);
            }
            else if (next == null && IsShown(cameFrom) && CanReach(cameFrom)) next = cameFrom; // the window closed: back to what opened it
            next ??= lastPlace.width > 0f ? Nearest(lastPlace.center) : First(_ => true);
            if (next == null) { current = null; return false; }
            Go(next);
            return true;
        }

        // Reading order: the topmost row first, from the left.
        private VisualElement First(Predicate<VisualElement> fits) => Best(fits, s => s.worldBound.yMin + s.worldBound.xMin * 0.1f);

        /// <summary>The first that fits the first wish, or else the second, and so on.</summary>
        private VisualElement First(Predicate<VisualElement> among, params Predicate<VisualElement>[] wishes)
        {
            foreach (var wish in wishes) if (First(s => among(s) && wish(s)) is { } found) return found;
            return null;
        }

        private VisualElement Nearest(Vector2 point) => Best(_ => true, s => (s.worldBound.center - point).sqrMagnitude);

        private VisualElement Best(Predicate<VisualElement> fits, Func<VisualElement, float> order)
        {
            Gather();
            var fitting = spots.FindAll(fits);
            fitting.Sort((a, b) => order(a).CompareTo(order(b)));
            return fitting.Find(CanReach);
        }

        // Pressing --------------------------------------------------------------------------------

        private void OnSubmit(NavigationSubmitEvent evt)
        {
            if (IsMenuOpen) return;
            if (IsPadMoving()) SetActive(true);
            var spot = Spot(evt.target as VisualElement);
            if (spot == null)
            {
                // The focus was lost (the mouse clicked on nothing): the first press only shows where we are.
                evt.StopPropagation();
                if (current == null || !CanReach(current)) Recover(); else Go(current);
                return;
            }
            current = spot;
            if (spot is TextField field) { if (IsPadMoving()) TextWanted?.Invoke(field); return; }
            // Switches and drop-downs know what A means. Cards and rows only know clicks, and some Buttons listen for one too.
            if (UiFeel.IsClickable(spot)) SendClick(spot);
        }

        /// <summary>Does what a mouse click on it would do.</summary>
        public static void Click(VisualElement spot)
        {
            if (spot is Button button)
            {
                using var submit = NavigationSubmitEvent.GetPooled();
                submit.target = button;
                button.SendEvent(submit); // comes back through OnSubmit, which adds the click
                return;
            }
            SendClick(spot);
        }

        private static void SendClick(VisualElement spot)
        {
            using var click = ClickEvent.GetPooled(Pointer(spot, EventType.MouseUp));
            click.target = spot;
            spot.SendEvent(click);
        }

        /// <summary>Presses the topmost reachable one of these (windows on top come last in the tree). False if there is none.</summary>
        public bool PressTop(Predicate<Button> fits)
        {
            Gather();
            for (int i = spots.Count - 1; i >= 0; i--)
                if (spots[i] is Button button && fits(button) && CanReach(button)) { Click(button); return true; }
            return false;
        }

        // Tabs ------------------------------------------------------------------------------------

        /// <summary>The next (1) or previous (-1) tab of the row that belongs to where the player is. False without tabs.</summary>
        public bool SwitchTab(int step)
        {
            Gather();
            VisualElement strip = null;
            int best = -1;
            foreach (var spot in spots)
            {
                if (spot is not Button || spot.parent == strip || spot.parent.childCount < 2 || !IsTab(spot)) continue;
                int shared = current?.panel == null ? 0 : Depth(current.FindCommonAncestor(spot));
                if (shared <= best || !CanReach(spot)) continue;
                (strip, best) = (spot.parent, shared);
            }
            if (strip == null) return false;
            var tabs = spots.FindAll(s => s is Button && s.parent == strip);
            int now = tabs.FindIndex(IsChosen);
            var next = tabs[now < 0 ? 0 : (now + step + tabs.Count) % tabs.Count];
            lastPlace = next.worldBound;
            current = next; // if the click builds the row anew, the search starts from here
            Click(next);
            if (IsShown(next)) Go(next);
            return true;
        }

        private static bool IsTab(VisualElement button) => UiFeel.IsTab(button) || HasEnding(button.parent, "tabs");
        private static bool IsChosen(VisualElement tab) => HasEnding(tab, "selected") || HasEnding(tab, "active");

        private static bool HasEnding(VisualElement element, string ending)
        {
            foreach (var name in element.GetClasses()) if (name.EndsWith(ending, StringComparison.Ordinal)) return true;
            return false;
        }

        private static int Depth(VisualElement element)
        {
            int depth = 0;
            for (; element != null; element = element.parent) depth++;
            return depth;
        }

        // Scrolling -------------------------------------------------------------------------------

        /// <summary>The right stick: scrolls the list the player is in, or else the largest one on the screen.</summary>
        public void Scroll(Vector2 by)
        {
            if (by == Vector2.zero) { scrolling = null; return; }
            scrolling ??= ListToScroll();
            if (scrolling != null) scrolling.scrollOffset += by;
        }

        private ScrollView ListToScroll()
        {
            for (var s = ScrollOf(Current); s != null; s = ScrollOf(s)) if (CanScroll(s)) return s;
            ScrollView largest = null;
            float most = 0f;
            foreach (var s in root.Query<ScrollView>().ToList())
            {
                var place = s.contentViewport.worldBound;
                float size = place.width * place.height;
                if (size <= most || !IsShown(s) || !CanScroll(s) || !Holds(s, Hit(place.center))) continue;
                (largest, most) = (s, size);
            }
            return largest;
        }

        private static bool CanScroll(ScrollView s)
        {
            var (content, window) = (s.contentContainer.layout, s.contentViewport.layout);
            return content.height > window.height + 1f || content.width > window.width + 1f;
        }

        // What is on the screen ---------------------------------------------------------------------

        private void Gather()
        {
            spots.Clear();
            Gather(root);
        }

        private void Gather(VisualElement element)
        {
            for (int i = 0; i < element.hierarchy.childCount; i++)
            {
                var child = element.hierarchy[i];
                if (child is Scroller || !child.enabledSelf || child.resolvedStyle.display == DisplayStyle.None
                    || child.resolvedStyle.visibility == Visibility.Hidden) continue;
                bool field = IsField(child);
                if ((field || UiFeel.IsClickable(child)) && child.worldBound.width > 1f) spots.Add(child);
                if (!field && child is not Button) Gather(child); // a card can have buttons of its own
            }
        }

        private static bool IsField(VisualElement element) => element is TextField or Toggle or Slider or SliderInt or DropdownField;

        /// <summary>The thing the controller can be on that this belongs to.</summary>
        private static VisualElement Spot(VisualElement element)
        {
            for (var e = element; e != null; e = e.hierarchy.parent) if (IsField(e) || UiFeel.IsClickable(e)) return e;
            return null;
        }

        private static ScrollView ScrollOf(VisualElement element)
        {
            for (var e = element?.hierarchy.parent; e != null; e = e.hierarchy.parent) if (e is ScrollView scroll) return scroll;
            return null;
        }

        private static bool IsShown(VisualElement element)
        {
            if (element?.panel == null || element.worldBound.width <= 1f) return false;
            for (var e = element; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        private VisualElement Hit(Vector2 point) => root.panel?.Pick(point);

        private static bool Holds(VisualElement spot, VisualElement hit) => hit != null && (hit == spot || spot.Contains(hit));

        private static readonly Vector2[] Corners = { new(.5f, .25f), new(.5f, .75f), new(.25f, .5f), new(.75f, .5f) };

        /// <summary>Whether the mouse could click it: nothing lies over it. In a list, scrolled out of view is fine.</summary>
        public bool CanReach(VisualElement spot)
        {
            if (!IsShown(spot) || !spot.enabledInHierarchy) return false;
            var place = spot.worldBound;
            if (ScrollOf(spot) is { } scroll)
            {
                var window = scroll.contentViewport.worldBound;
                if (!window.Contains(place.center))
                    return Holds(scroll, Hit(new Vector2(Mathf.Clamp(place.center.x, window.xMin + 3f, window.xMax - 3f),
                        Mathf.Clamp(place.center.y, window.yMin + 3f, window.yMax - 3f))));
            }
            if (Holds(spot, Hit(place.center))) return true;
            // The middle may be a gap (town buildings have the shape of their picture): try a few other points.
            foreach (var corner in Corners) if (Holds(spot, Hit(place.min + Vector2.Scale(place.size, corner)))) return true;
            return false;
        }

        // Hover boxes -------------------------------------------------------------------------------

        private void PointAt(VisualElement spot)
        {
            if (pointed == spot) return;
            if (pointed?.panel != null)
            {
                using var leave = PointerLeaveEvent.GetPooled(Pointer(pointed, EventType.MouseMove));
                leave.target = pointed;
                pointed.SendEvent(leave);
            }
            pointed = spot;
            if (spot?.panel == null) return;
            using var enter = PointerEnterEvent.GetPooled(Pointer(spot, EventType.MouseMove));
            enter.target = spot;
            spot.SendEvent(enter);
        }

        private static Event Pointer(VisualElement spot, EventType type) => new() { type = type, mousePosition = spot.worldBound.center, clickCount = 1 };
    }
}
