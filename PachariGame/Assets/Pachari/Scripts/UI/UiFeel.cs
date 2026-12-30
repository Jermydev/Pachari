using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>What a click was on, so it can sound right.</summary>
    public enum ClickKind { None, Button, Card, Tab, Close }

    /// <summary>
    /// The small movements of the whole interface, from one place: things press down and bounce back, a line
    /// slides from the old tab to the new one, windows and lists fade in, and a ring shows where the keyboard
    /// or controller is. It listens at the root and goes by class names, so new screens get it without any code:
    ///   any Button            presses, bounces and lights up (Feel.uss)
    ///   class "clickable"     does the same for something that is not a Button
    ///   a class ending in "tab" or "category" makes a Button a tab; its chosen one has a class
    ///                         ending in --selected or --active
    /// Everything runs only after an input, never while the screen is idle, and the movements are USS transitions.
    /// </summary>
    public sealed class UiFeel
    {
        /// <summary>On the root while screen effects are on. Every movement in the stylesheet needs it.</summary>
        public const string OnClass = "feel";
        private const string PressedClass = "is-pressed", WideClass = "is-wide", KeysClass = "feel-keys";
        private const string EnterClass = "feel-in", EnterSoftClass = "feel-in-soft", GoClass = "feel-in--go";
        /// <summary>On a menu that is closing and still fades out.</summary>
        public const string LeaveClass = "feel-out";
        private const long EnterMs = 220, SlideMs = 170, LeaveMs = 130;
        private const float WideFrom = 320f, ShortBelow = 80f;

        // Things that are clicked but are not Buttons, besides "clickable".
        private static readonly string[] ClickableClasses =
        {
            "friend-link", "clickable", "skill-row", "action-card", "bank-slot", "total-badge", "completion-row", "town-building", "town-tag",
            "catalog-category", "catalog-slot", "fishing-area", "fishing-spot", "fishing-picker", "fishing-menu__row", "raid-card",
            "raid-dungeon", "goal-box__row--quest",
        };

        private readonly VisualElement root, ring, line;
        private readonly List<VisualElement> stages = new();
        private readonly List<bool> stageHoldsWindows = new();
        private int windowsOpen;
        private ClickKind lastKind;
        private VisualElement lastClicked;
        private HashSet<VisualElement> visible = new(), visibleBefore = new();
        private readonly HashSet<VisualElement> opensByClass = new();
        private readonly List<VisualElement> entering = new();
        private readonly IVisualElementScheduledItem scanTimer, goTimer, doneTimer, ringTimer, slideTimer, glideTimer, slideDoneTimer;
        private VisualElement pressed, held, clickedTab;
        private Rect tabFrom, tabTo;
        private VisualElement tabStrip;
        private bool keys;
        private Rect ringAt;
        // Set by a click and done in Scan, so the start of a movement is drawn before its end is set.
        private bool slideWanted;
        private VisualElement softenWanted;
        private readonly List<(VisualElement element, Action hide)> leaving = new();
        private readonly IVisualElementScheduledItem leaveTimer;
        private bool showQueued, scanQueued;

        /// <summary>A click landed on something clickable. Raised after the click has done its work.</summary>
        public event Action<ClickKind, VisualElement> Clicked;

        /// <summary>
        /// Once the click has had its effect: what was clicked, and whether windows opened (above 0) or closed (below 0).
        /// Also raised when a key closed something, with no target.
        /// </summary>
        public event Action<ClickKind, VisualElement, int> Settled;

        /// <summary>A click on something greyed out.</summary>
        public event Action<VisualElement> Refused;

        /// <summary>When the player last clicked or pressed a key (unscaled seconds): tells their own doing from the game's.</summary>
        public float LastInput { get; private set; } = float.NegativeInfinity;

        /// <summary>The mouse moved onto another thing that can be clicked.</summary>
        public event Action<VisualElement> Hovered;
        private VisualElement hovered, lastOver;

        public UiFeel(VisualElement root)
        {
            this.root = root;
            line = Overlay("feel-line");
            ring = Overlay("feel-ring");
            scanTimer = Timer(Scan); goTimer = Timer(Go); doneTimer = Timer(Done);
            slideTimer = Timer(Slide); glideTimer = Timer(Glide); slideDoneTimer = Timer(() => line.style.display = DisplayStyle.None);
            leaveTimer = Timer(HideLeft);
            root.RegisterCallback<ShowEvent>(_ => { showQueued = false; ShowOpened(); });
            ringTimer = ring.schedule.Execute(FollowFocus).Every(100); ringTimer.Pause();

            root.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_ => Release(), TrickleDown.TrickleDown);
            root.RegisterCallback<PointerLeaveEvent>(_ => { Release(); hovered = lastOver = null; });
            root.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            root.RegisterCallback<ClickEvent>(OnClick, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(OnSubmit, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationMoveEvent>(_ => SetKeys(true), TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(e =>
            {
                LastInput = Time.unscaledTime;
                NoteOpen();
                if (e.keyCode == KeyCode.Tab) SetKeys(true);
                ScanSoon(); // Escape and shortcuts open and close things too
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(_ => { if (keys) ShowRing(); }, TrickleDown.TrickleDown);
        }

        /// <summary>Movement on or off (Settings, "Screen effects"). The focus ring and the colours stay either way.</summary>
        public bool Moving
        {
            get => root.ClassListContains(OnClass);
            set => root.EnableInClassList(OnClass, value);
        }

        /// <summary>The children of these are watched: whichever becomes visible after a click fades in.</summary>
        /// <param name="windows">True if they open over the game (they sound like it), false for the screens themselves.</param>
        public void Watch(VisualElement stage, bool windows)
        {
            if (stage == null || stages.Contains(stage)) return;
            stages.Add(stage);
            stageHoldsWindows.Add(windows);
            foreach (var child in stage.Children())
            {
                if (child.pickingMode == PickingMode.Ignore || !IsOpen(child)) continue;
                visible.Add(child);
                if (windows) windowsOpen++;
            }
        }

        // Before an input does its work: what the game opened by itself meanwhile (a find, the merchant) stands there already. Taken for
        // something this input opened, it would vanish and fade in.
        private void NoteOpen()
        {
            if (scanQueued) return;
            visible.Clear();
            windowsOpen = 0;
            for (int i = 0; i < stages.Count; i++)
                foreach (var child in stages[i].Children())
                {
                    if (child.pickingMode == PickingMode.Ignore || !IsOpen(child)) continue;
                    visible.Add(child);
                    if (stageHoldsWindows[i]) windowsOpen++;
                }
        }

        /// <summary>Looks at what changed before the next frame is drawn, as after a click.</summary>
        public void Settle() => ScanSoon();

        private VisualElement Overlay(string name)
        {
            var element = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            element.AddToClassList(name);
            element.style.display = DisplayStyle.None;
            root.Add(element);
            return element;
        }

        private IVisualElementScheduledItem Timer(Action action)
        {
            var timer = root.schedule.Execute(action);
            timer.Pause();
            return timer;
        }

        // ---- what is clickable ------------------------------------------------------------------

        /// <summary>The thing a click on this element would press: a Button, or something with a clickable class.</summary>
        public static VisualElement ClickTarget(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent) if (IsClickable(e)) return e;
            return null;
        }

        /// <summary>The player steers with the keyboard or controller now, and not with the mouse.</summary>
        internal static bool ByKeys(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent) if (e.ClassListContains(KeysClass)) return true;
            return false;
        }

        /// <summary>Whether a click on exactly this does something: a Button, or something with a clickable class.</summary>
        public static bool IsClickable(VisualElement element)
        {
            if (element is Button) return true;
            foreach (var name in ClickableClasses) if (element.ClassListContains(name)) return true;
            return false;
        }

        /// <summary>
        /// The name or picture of an item that opens its window. The mouse feels nothing special there (it is no button), but the
        /// controller has to be able to stand on it, or that window would be for the mouse only.
        /// </summary>
        public const string ItemLinkClass = "item-link";
        public static bool IsItemLink(VisualElement element) => element.ClassListContains(ItemLinkClass) && !IsClickable(element);

        public static bool IsTab(VisualElement element)
        {
            if (element is not Button) return false;
            foreach (var name in element.GetClasses())
                if (name.EndsWith("tab", StringComparison.Ordinal) || name.EndsWith("category", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>The chosen tab in the same row as this one, or null.</summary>
        public static VisualElement ChosenTab(VisualElement strip)
        {
            if (strip == null) return null;
            foreach (var child in strip.Children())
                foreach (var name in child.GetClasses())
                    if (name.EndsWith("--selected", StringComparison.Ordinal) || name.EndsWith("--active", StringComparison.Ordinal)) return child;
            return null;
        }

        public static ClickKind KindOf(VisualElement target)
        {
            if (target == null) return ClickKind.None;
            if (target is not Button button) return ClickKind.Card;
            if (IsTab(button)) return ClickKind.Tab;
            string text = button.text;
            return text is "×" or "X" or "x" || text == "Close" || (button.name ?? "").EndsWith("-close", StringComparison.Ordinal)
                ? ClickKind.Close : ClickKind.Button;
        }

        /// <summary>On a cross that throws something away (a goal, an event) instead of only closing a window.</summary>
        public const string TakesAway = "takes-away";

        /// <summary>What Escape and the B button may press: it closes something that was opened and loses nothing.</summary>
        public static bool IsWindowClose(Button button) => KindOf(button) == ClickKind.Close && !button.ClassListContains(TakesAway);

        // ---- input ------------------------------------------------------------------------------

        private void OnMove(PointerMoveEvent evt)
        {
            if (evt.target == lastOver) return;
            lastOver = evt.target as VisualElement;
            var target = ClickTarget(lastOver);
            if (target == hovered) return;
            hovered = target;
            if (pressed != null && pressed != target) Release();
            if (target != null && target.enabledInHierarchy) Hovered?.Invoke(target);
        }

        private void OnDown(PointerDownEvent evt)
        {
            LastInput = Time.unscaledTime;
            NoteOpen();
            SetKeys(false);
            Release();
            clickedTab = null;
            Hold(null);
            // Any other button works when it goes down and presses nothing. What it opens has to fade in now: found only when the
            // button came up again, a window stood there in full, vanished and faded in.
            if (evt.button != 0) { ScanSoon(); return; }
            var target = ClickTarget(evt.target as VisualElement);
            if (target == null) return;
            if (!target.enabledInHierarchy) { Refused?.Invoke(target); return; }
            Hold(target);
            // A wide row shrinks less, or its ends would jump.
            target.EnableInClassList(WideClass, target.layout.width > WideFrom);
            if (IsTab(target)) RememberTab(target);
            // Buttons set :active by themselves.
            if (target is Button) return;
            pressed = target;
            target.AddToClassList(PressedClass);
        }

        private void Release()
        {
            pressed?.RemoveFromClassList(PressedClass);
            pressed = null;
        }

        // A button that rebuilds its own row (a shop tab) is gone before its click is announced, so letting go of it
        // counts as the click. The work itself is done later in the frame, after the button has done its own.
        private void OnUp(PointerUpEvent evt)
        {
            Release();
            var target = held;
            Hold(null);
            if (target != null && target.worldBound.Contains(evt.position)) Click(target);
        }

        // A pressed Button takes the mouse for itself, so the root never hears it being let go: ask the button.
        private void Hold(VisualElement target)
        {
            held?.UnregisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            held = target;
            held?.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
        }

        private void OnClick(ClickEvent evt)
        {
            Release();
            ShowSoon(); // a card does its work only now, after it was let go
            var target = ClickTarget(evt.target as VisualElement);
            if (target == null || target != lastClicked) Click(target); // not already counted when it was let go
        }

        private void Click(VisualElement target)
        {
            AfterClick(target);
            // The list of tabs is often rebuilt by the click, so its places were noted when the button went down.
            slideWanted = clickedTab != null && target == clickedTab;
            clickedTab = null;
        }

        private void OnSubmit(NavigationSubmitEvent evt)
        {
            LastInput = Time.unscaledTime;
            NoteOpen();
            SetKeys(true);
            AfterClick(ClickTarget(evt.target as VisualElement));
        }

        private void AfterClick(VisualElement target)
        {
            ScanSoon();
            if (target == null) return;
            lastKind = KindOf(target);
            lastClicked = target;
            Clicked?.Invoke(lastKind, target);
        }

        // ---- tabs -------------------------------------------------------------------------------

        private void RememberTab(VisualElement tab)
        {
            var chosen = ChosenTab(tab.parent);
            if (chosen == null || chosen == tab) return;
            clickedTab = tab;
            tabStrip = tab.parent;
            tabFrom = root.WorldToLocal(chosen.worldBound);
            tabTo = root.WorldToLocal(tab.worldBound);
        }

        private void SlideLine()
        {
            if (!Moving) return;
            SoftenAfter(tabStrip);
            if (Mathf.Abs(tabFrom.yMax - tabTo.yMax) > 4f) return; // another row: a line across the screen would confuse
            line.RemoveFromClassList("feel-line--go");
            line.style.display = DisplayStyle.Flex;
            line.style.left = tabFrom.xMin; line.style.width = tabFrom.width;
            line.style.top = tabTo.yMax - 3f;
            line.BringToFront();
            slideTimer.ExecuteLater(0);
        }

        private void Slide()
        {
            // A style set from code only glides if the glide was already on the frame before, so this takes two steps.
            line.AddToClassList("feel-line--go");
            glideTimer.ExecuteLater(0);
        }

        private void Glide()
        {
            line.style.left = tabTo.xMin; line.style.width = tabTo.width;
            slideDoneTimer.ExecuteLater(SlideMs);
        }

        // What a tab row shows sits after it: next to it, or next to the box the row is in.
        private void SoftenAfter(VisualElement strip)
        {
            for (var e = strip; e?.parent != null && e.parent != root; e = e.parent)
            {
                bool any = false;
                for (int i = e.parent.IndexOf(e) + 1; i < e.parent.childCount; i++)
                {
                    var next = e.parent[i];
                    if (!IsOpen(next) || next.layout.height < ShortBelow) continue;
                    Enter(next, EnterSoftClass);
                    any = true;
                }
                if (any) return;
            }
        }

        // ---- windows and screens fading in --------------------------------------------------------

        /// <summary>For a screen that stays open while what it shows changes, such as going from skill to skill.</summary>
        public void Soften(VisualElement element)
        {
            softenWanted = element;
            ScanSoon();
        }

        private bool IsOpen(VisualElement element)
        {
            if (IsLeaving(element)) return false;
            // Some menus open with a class instead ("sound-panel--open").
            foreach (var name in element.GetClasses())
                if (name.EndsWith("--open", StringComparison.Ordinal)) { opensByClass.Add(element); return true; }
            if (opensByClass.Contains(element)) return false;
            // What the code just set counts; the resolved style only catches up later in the frame.
            var inline = element.style.display;
            return inline.keyword == StyleKeyword.Undefined ? inline.value != DisplayStyle.None
                : element.resolvedStyle.display != DisplayStyle.None;
        }

        // A window that is made anew to show something else (another tab, another page of it) is still the same window: it does not blink.
        private static bool TakesOver(VisualElement opened, HashSet<VisualElement> shownBefore)
        {
            if (string.IsNullOrEmpty(opened.name)) return false;
            foreach (var before in shownBefore) if (before.panel == null && before.name == opened.name) return true;
            return false;
        }

        // The click's own work is done by now but nothing of it has been drawn, so what it opened starts out unseen.
        // (The timers alone can be a frame late: then a window stood there in full, vanished and faded in.)
        private sealed class ShowEvent : EventBase<ShowEvent> { }

        private void ScanSoon()
        {
            scanQueued = true;
            scanTimer.ExecuteLater(0);
            ShowSoon();
        }

        // Sent while an event is being handled it waits for that one to be finished.
        private void ShowSoon()
        {
            if (!Moving || showQueued || root.panel == null) return;
            showQueued = true;
            using var show = ShowEvent.GetPooled();
            show.target = root;
            root.SendEvent(show);
        }

        private void ShowOpened()
        {
            if (!Moving) return;
            foreach (var stage in stages)
                foreach (var child in stage.Children())
                    if (child.pickingMode != PickingMode.Ignore && !visible.Contains(child) && IsOpen(child) && !TakesOver(child, visible)) Enter(child, EnterClass);
            if (softenWanted != null && IsOpen(softenWanted)) Enter(softenWanted, EnterSoftClass);
            softenWanted = null;
        }

        /// <summary>Fades a menu out and then calls hide, which really closes it. It counts as closed from now on.</summary>
        public void Leave(VisualElement element, Action hide)
        {
            if (IsLeaving(element)) return;
            if (!Moving || element.panel == null) { hide(); return; }
            element.AddToClassList(LeaveClass);
            leaving.Add((element, hide));
            leaveTimer.ExecuteLater(LeaveMs);
        }

        public bool IsLeaving(VisualElement element)
        {
            foreach (var one in leaving) if (one.element == element) return true;
            return false;
        }

        /// <summary>Opened again before it was gone: it comes straight back.</summary>
        public void Stay(VisualElement element)
        {
            if (leaving.RemoveAll(one => one.element == element) > 0) element.RemoveFromClassList(LeaveClass);
        }

        private void HideLeft()
        {
            foreach (var (element, hide) in leaving) { hide(); element.RemoveFromClassList(LeaveClass); }
            leaving.Clear();
        }

        private void Scan()
        {
            scanQueued = false;
            (visible, visibleBefore) = (visibleBefore, visible);
            visible.Clear();
            opensByClass.RemoveWhere(element => element.panel == null); // gone from the screen for good
            int windows = 0;
            bool opened = false;
            for (int i = 0; i < stages.Count; i++)
                foreach (var child in stages[i].Children())
                {
                    if (child.pickingMode == PickingMode.Ignore || !IsOpen(child)) continue;
                    visible.Add(child);
                    if (stageHoldsWindows[i]) { windows++; opened |= !visibleBefore.Contains(child); }
                    if (Moving && !visibleBefore.Contains(child) && !TakesOver(child, visibleBefore)) Enter(child, EnterClass);
                }
            if (slideWanted) SlideLine();
            if (Moving && softenWanted != null && IsOpen(softenWanted)) Enter(softenWanted, EnterSoftClass);
            slideWanted = false;
            softenWanted = null;

            // One window making way for another is an opening.
            int change = opened ? 1 : windows - windowsOpen;
            windowsOpen = windows;
            var (kind, clicked) = (lastKind, lastClicked);
            lastKind = ClickKind.None;
            lastClicked = null;
            Settled?.Invoke(kind, clicked, change);
        }

        private void Enter(VisualElement element, string how)
        {
            if (entering.Contains(element)) return;
            element.AddToClassList(how);
            entering.Add(element);
            goTimer.ExecuteLater(0);
        }

        private void Go()
        {
            foreach (var element in entering)
            {
                element.AddToClassList(GoClass);
                element.RemoveFromClassList(EnterClass);
                element.RemoveFromClassList(EnterSoftClass);
            }
            doneTimer.ExecuteLater(EnterMs);
        }

        private void Done()
        {
            foreach (var element in entering)
            {
                element.RemoveFromClassList(GoClass);
                element.RemoveFromClassList(EnterClass);
                element.RemoveFromClassList(EnterSoftClass);
            }
            entering.Clear();
        }

        // ---- where the keyboard or controller is ---------------------------------------------------

        private void SetKeys(bool on)
        {
            if (keys == on) return;
            keys = on;
            root.EnableInClassList(KeysClass, on);
            if (on) { ShowRing(); return; }
            ringTimer.Pause();
            ring.style.display = DisplayStyle.None;
        }

        private void ShowRing()
        {
            ring.BringToFront();
            ringTimer.Resume();
            FollowFocus();
        }

        // What only comes later has no ring yet: the buttons of a chest that is still opening.
        private static bool IsSeen(VisualElement element)
        {
            for (var e = element; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.opacity < .05f) return false;
            return true;
        }

        // Runs ten times a second, and only while the keyboard or controller is in use: a list can scroll under the ring.
        private void FollowFocus()
        {
            var focused = root.focusController?.focusedElement as VisualElement;
            bool show = keys && focused != null && focused != root && focused.worldBound.width > 1f && IsSeen(focused);
            var display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (ring.style.display != display) ring.style.display = display;
            if (!show) return;
            var at = root.WorldToLocal(focused.worldBound);
            if (at == ringAt) return;
            ringAt = at;
            ring.style.left = at.xMin - 4f; ring.style.top = at.yMin - 4f;
            ring.style.width = at.width + 8f; ring.style.height = at.height + 8f;
        }
    }
}
