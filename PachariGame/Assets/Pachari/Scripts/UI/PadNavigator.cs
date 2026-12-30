using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Lets a controller reach everything a mouse can click, on every screen, without the screens knowing. The stick or
    /// the cross goes to the nearest clickable thing in that direction, A clicks it, and hover boxes open for it as if the
    /// mouse rested there. What counts as clickable is the same list that gives buttons their movement (UiFeel) and the names
    /// of items that open a window; the ring around it is UiFeel's too. Things under an open window cannot be reached, just as
    /// with the mouse.
    /// The arrow keys and Enter work the same way. Tab goes through the same places one after another.
    /// </summary>
    public sealed class PadNavigator
    {
        private readonly VisualElement root;
        private readonly List<VisualElement> spots = new();
        private readonly List<Rect> places = new();
        private readonly HashSet<ScrollView> showing = new(); // lists of which at least one spot can be seen
        private VisualElement current, pointed, cameFrom, menu, beforeMenu, lastParent;
        private Rect lastPlace, cameFromPlace;
        private ScrollView scrolling;
        private float checkIn;
        private bool menuWasOpen, menuStays;
        private float shownAt = float.NegativeInfinity, coveredAt = float.NegativeInfinity, pressedAt = float.NegativeInfinity;
        private const float FirstPress = 0.25f, OwnDoing = 1f, PartOfAPage = 0.4f, SamePlace = 30f;
        internal Func<float> Clock = () => Time.realtimeSinceStartup;
        private bool IsFirstPress => Clock() - shownAt < FirstPress;
        // Something opened over the player by itself, such as a friend's call: a press that was on its way must not answer it.
        private bool IsTooSoon => IsFirstPress || Clock() - coveredAt < FirstPress;

        /// <summary>On the one thing of a screen where the controller should begin.</summary>
        public const string StartClass = "pad-start";

        /// <summary>A controller is in use (and not the mouse).</summary>
        public bool Active { get; private set; }
        public event Action ActiveChanged;
        /// <summary>A was pressed on a text field: time for the on-screen keyboard.</summary>
        public event Action<TextField> TextWanted;
        /// <summary>A was pressed on something that only knows clicks: a card, a row, a button.</summary>
        public event Action<VisualElement> Chosen;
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
            else if (Current != null) PointAt(Current);
            else
            {
                // The first press only shows where we are, or it would choose something nobody has seen yet.
                shownAt = Clock();
                if (First(s => s.ClassListContains(StartClass)) is { } start) Go(start); else Recover();
            }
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
            else
            {
                lastPlace = current.worldBound;
                if (menu != null && !IsShown(menu)) menu = null; // left without going back, so nothing leads there any more
            }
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
            if (!pad || !IsFirstPress) Move(way);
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
            if (current.GetFirstAncestorOfType<ElementWheel>() is { } wheel) { Go(wheel.Beside(current, way)); return true; }
            if (way.x != 0f && current is Slider slider) { slider.value += way.x * (slider.highValue - slider.lowValue) / 20f; return true; }
            if (way.x != 0f && current is SliderInt steps) { steps.value += (int)way.x; return true; }

            Gather();
            if (menu != null && !menuStays && IsShown(menu) && menu.Contains(current)) spots.RemoveAll(s => !menu.Contains(s)); // B leaves a menu, not the stick
            var home = ScrollOf(current);
            places.Clear();
            showing.Clear();
            foreach (var spot in spots)
            {
                var scroll = ScrollOf(spot);
                if (scroll != null && scroll.contentViewport.worldBound.Contains(spot.worldBound.center)) showing.Add(scroll);
                places.Add(scroll == null || scroll == home ? spot.worldBound : PadSpots.AtEdge(spot.worldBound, scroll.contentViewport.worldBound));
            }
            // From one item name to the next they count in full, or a list of them would be jumped over.
            bool linksCount = way.y < 0f || UiFeel.IsItemLink(current);
            float Further(int i)
            {
                if (IsInTip(spots[i])) return IsInTip(current) ? 0f : PadSpots.OnTop;
                // The top bar is above: from the first skill the way right led there, and not to the tree beside it.
                if (way.x != 0f && IsInTopBar(spots[i]) && !IsInTopBar(current)) return float.PositiveInfinity;
                float more = !linksCount && UiFeel.IsItemLink(spots[i]) ? PadSpots.ByTheWay : 0f;
                var scroll = ScrollOf(spots[i]);
                if (scroll == home || scroll != null && (scroll.parent == current.parent || IsFoot(current.parent) && scroll.parent == current.parent.parent)) return more; // a list right above its buttons, as in the panel of a recipe, is one thing with them
                // Down leads to what is below, never into a list that stands beside this one.
                if (way.y != 0f && scroll != null && IsBeside(scroll.contentViewport.worldBound, current.worldBound)) return float.PositiveInfinity;
                // Where only words can be seen, as over the pieces of a raid boss on a small screen, there is no better way in.
                if (scroll != null && showing.Contains(scroll) && !scroll.contentViewport.worldBound.Contains(spots[i].worldBound.center)) more += PadSpots.OutOfSight;
                return home != null ? more + PadSpots.OutOfTheList : more;
            }
            foreach (int at in PadSpots.Ahead(current.worldBound, places, way, Further))
                if (spots[at] != current && CanReach(spots[at])) { Go(spots[at]); return true; }
            return way.y != 0f && ReadOn(way.y);
        }

        // Nothing more to choose that way, but perhaps to read: a story, a help page.
        private bool ReadOn(float down)
        {
            if (ListToScroll() is not { } text) return false;
            var before = text.scrollOffset;
            text.scrollOffset += new Vector2(0f, down * text.contentViewport.layout.height * PartOfAPage);
            return text.scrollOffset != before;
        }

        /// <summary>For a row of buttons that belongs to the list beside or above it.</summary>
        internal const string FootClass = "list-foot";
        private static bool IsFoot(VisualElement row) => row != null && row.ClassListContains(FootClass);

        // The beginner tips stand over the page, beside what they are about.
        private static bool IsInTip(VisualElement spot) => spot.parent?.parent?.name == "guide-tip";

        private VisualElement topBar;
        private bool IsInTopBar(VisualElement spot) => (topBar ??= root.Q("header"))?.Contains(spot) == true;

        private static bool IsBeside(Rect list, Rect here) => list.xMax <= here.xMin || list.xMin >= here.xMax;

        /// <summary>Goes to something, scrolling it into view.</summary>
        public void Go(VisualElement spot)
        {
            if (spot == null) return;
            current = spot;
            lastParent = spot.parent;
            if (!spot.focusable) spot.focusable = true;
            for (var scroll = ScrollOf(spot); scroll != null; scroll = ScrollOf(scroll)) scroll.ScrollTo(spot);
            spot.Focus();
            lastPlace = spot.worldBound;
            scrolling = null;
            checkIn = 0.15f;
            if (Active) PointAt(spot);
        }

        /// <summary>Goes to where one would begin in a menu that was just opened. When it closes, the player is back where they were.</summary>
        public void GoIntoMenu(VisualElement opened)
        {
            if (menu == opened) return; // already in it
            // From one menu into the next (More, then Settings): back means where the first one was opened.
            var from = Current == null || menu != null && !menuStays && menu.Contains(Current) ? beforeMenu : Current;
            OnceLaidOut(opened, () =>
            {
                if (Start(opened) is { } start) { (menu, beforeMenu, menuStays) = (opened, from, false); Go(start); }
                else if (Current == null && IsShown(from)) Go(from); // nothing in it to choose, such as no messages
            });
        }

        /// <summary>
        /// Goes to the part of the page that belongs to what was just chosen, such as the buttons for an item of the bank: with a
        /// long list between them nobody would get there. Back leads to the list again (see LeavePart), and so does the last button
        /// when it goes away.
        /// </summary>
        public void GoIntoPart(VisualElement part)
        {
            var from = Current;
            OnceLaidOut(part, () =>
            {
                if (from != Current || Start(part) is not { } start) return;
                (menu, beforeMenu, menuStays) = (part, from, true);
                Go(start);
            });
        }

        /// <summary>Back to where GoIntoPart came from. False if the player is not in such a part.</summary>
        public bool LeavePart()
        {
            if (menu == null || !menuStays || Current == null || !menu.Contains(Current) || !IsShown(beforeMenu)) return false;
            menu = null;
            Go(beforeMenu);
            return true;
        }

        /// <summary>Goes to the first thing inside a page that was just opened.</summary>
        public void GoInside(VisualElement window)
        {
            OnceLaidOut(window, () => { if (First(spot => window.Contains(spot)) is { } first) Go(first); });
        }

        /// <summary>Goes to where one would begin on what is on top now: its main button, else the first thing that does more than close it.</summary>
        /// <param name="back">Where to go when the windows are closed that lie over it now.</param>
        public void GoToStart(VisualElement back = null)
        {
            if (back != null) (cameFrom, cameFromPlace) = (back, back.worldBound);
            if (Start(null) is { } start) Go(start);
        }

        // Within that window, or anywhere.
        private VisualElement Start(VisualElement window) =>
            First(s => window == null || window.Contains(s), s => s.ClassListContains(StartClass), s => s.ClassListContains("button--primary"),
                s => UiFeel.KindOf(s) != ClickKind.Close && !s.ClassListContains("help-mark"), s => UiFeel.KindOf(s) != ClickKind.Close, _ => true);

        private bool Recover()
        {
            VisualElement next = null;
            if (menu != null && (!IsShown(menu) || menuStays && !IsShown(current) && First(menu.Contains) == null))
            {
                if (beforeMenu != null && CanReach(beforeMenu)) next = beforeMenu;
                else if (IsShown(beforeMenu)) current = beforeMenu; // the menu made way for a window, which leads back there too
                menu = null;
            }
            bool covered = IsShown(current); // still there, so a window opened over it
            if (covered) (cameFrom, cameFromPlace) = (current, current.worldBound);
            if (covered && Clock() - pressedAt > OwnDoing) coveredAt = Clock();
            if (next == null && Focused is { } focused && focused != current && CanReach(focused)) next = focused; // the screen chose a place itself
            else if (next == null && covered)
            {
                var window = Hit(current.worldBound.center);
                while (window?.parent != null && !window.parent.Contains(current)) window = window.parent;
                next = Start(window);
            }
            else if (next == null && IsShown(cameFrom) && CanReach(cameFrom)) next = cameFrom; // the window closed: back to what opened it
            // It may have been drawn anew meanwhile (a slot, after another helmet was put on): then what stands in its place now.
            else if (next == null && cameFrom != null && !IsShown(cameFrom)) next = Best(s => (s.worldBound.center - cameFromPlace.center).sqrMagnitude < SamePlace * SamePlace, s => (s.worldBound.center - cameFromPlace.center).sqrMagnitude);
            // Its neighbours first: beside a "Pay" that is done lies the gold, not the "+10" of the list above it.
            if (next == null && !covered && IsShown(lastParent)) next = Best(s => lastParent.Contains(s) && !UiFeel.IsItemLink(s), s => (s.worldBound.center - lastPlace.center).sqrMagnitude);
            next ??= lastPlace.width > 0f ? Nearest(lastPlace.center, current != null && UiFeel.IsItemLink(current)) : Start(null);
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

        // From a button that went away on to another button, not to the name of an item, whose box would open over the page.
        private VisualElement Nearest(Vector2 point, bool links)
        {
            float Far(VisualElement s) => (s.worldBound.center - point).sqrMagnitude;
            return Best(s => links || !UiFeel.IsItemLink(s), Far) ?? Best(_ => true, Far);
        }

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
            if (spot == null || IsPadMoving() && IsTooSoon)
            {
                // The focus was lost (the mouse clicked on nothing): the first press only shows where we are.
                evt.StopPropagation();
                if (current == null || !CanReach(current)) Recover(); else Go(current);
                return;
            }
            current = spot;
            pressedAt = Clock();
            if (spot is TextField field) { if (IsPadMoving()) TextWanted?.Invoke(field); return; }
            // Switches and drop-downs know what A means. Cards and rows only know clicks, and some Buttons listen for one too.
            if (IsField(spot)) return;
            SendClick(spot);
            if (IsPadMoving()) Chosen?.Invoke(spot);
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
                if (spot is not Button || StripOf(spot) == strip || StripOf(spot).childCount < 2 || !IsTab(spot)) continue;
                int shared = current?.panel == null ? 0 : Depth(current.FindCommonAncestor(spot));
                if (shared <= best || !CanReach(spot)) continue;
                (strip, best) = (StripOf(spot), shared);
            }
            if (strip == null) return false;
            var tabs = spots.FindAll(s => s is Button && StripOf(s) == strip);
            int now = tabs.FindIndex(IsChosen);
            var next = tabs[now < 0 ? 0 : (now + step + tabs.Count) % tabs.Count];
            Go(next); // before the click: a page that draws its tabs anew looks at where the focus was, and else the search starts from here
            Click(next);
            if (IsShown(next)) Go(next);
            return true;
        }

        // A tab with a dot for something new stands in a box of its own.
        private static VisualElement StripOf(VisualElement tab) => tab.parent.ClassListContains("tab-with-dot") ? tab.parent.parent : tab.parent;
        private static bool IsTab(VisualElement button) => UiFeel.IsTab(button) || HasEnding(StripOf(button), "tabs");
        private static bool IsChosen(VisualElement tab) => HasEnding(tab, "selected") || HasEnding(tab, "active") || HasEnding(tab, "--on");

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
                if (IsSpot(child) && child.worldBound.width > 1f) spots.Add(child);
                if (!field && child is not Button) Gather(child); // a card can have buttons of its own
            }
        }

        private static bool IsField(VisualElement element) => element is TextField or Toggle or Slider or SliderInt or DropdownField;

        /// <summary>Whether the controller can stand on exactly this. The name of a building is for the mouse: the building itself does the same.</summary>
        public static bool IsSpot(VisualElement element) => !element.ClassListContains("town-tag") && (IsField(element) || UiFeel.IsClickable(element) || UiFeel.IsItemLink(element));

        /// <summary>The thing the controller can be on that this belongs to.</summary>
        private static VisualElement Spot(VisualElement element)
        {
            for (var e = element; e != null; e = e.hierarchy.parent) if (IsSpot(e)) return e;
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
            for (var e = element; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.display == DisplayStyle.None || e.ClassListContains(UiFeel.LeaveClass)) return false;
            return true;
        }

        // A message that comes and goes by itself covers nothing: the controller stays where it is and presses through it. Else a
        // press just then would land on what lies beside it. Nor does a menu that is fading out.
        private VisualElement Hit(Vector2 point)
        {
            var top = root.panel?.Pick(point);
            if (!IsPassing(top)) return top;
            under.Clear();
            root.panel.PickAll(point, under);
            return under.Find(e => !IsPassing(e));
        }

        private readonly List<VisualElement> under = new();

        private static bool IsPassing(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent) if (e.ClassListContains("content-toast") || e.ClassListContains(UiFeel.LeaveClass)) return true;
            return false;
        }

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
            // As with the mouse, a card is left or entered together with the button on it, or its box would stay open for good.
            if (pointed?.panel != null)
                for (var left = pointed; left != null && left != root && (spot == null || !left.Contains(spot)); left = left.parent)
                {
                    using var leave = PointerLeaveEvent.GetPooled(Pointer(left, EventType.MouseMove));
                    leave.target = left;
                    left.SendEvent(leave);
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
