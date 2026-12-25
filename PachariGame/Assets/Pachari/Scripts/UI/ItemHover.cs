using System;
using System.Runtime.CompilerServices;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Decides whose item card shows. Anything that stands for an item is marked once with Mark; from then on this one place
    /// follows the mouse (or the controller) and says when the card opens, changes or closes. Every screen shares it, so nothing
    /// can close the card while something else opens it again, which was the flicker:
    ///   the innermost marked thing under the mouse counts, never its card as well;
    ///   passing over a row on the way across a card changes nothing, only resting on it does;
    ///   the small gap between two items does not close the card;
    ///   a list drawn anew under a resting mouse keeps the card: the new row in the same place takes over.
    /// </summary>
    public sealed class ItemHover
    {
        /// <summary>How long the mouse rests on a row inside a card before the row's own item shows.</summary>
        public const long DwellMs = 120;
        /// <summary>How long the card waits in a gap for the next item.</summary>
        public const long GraceMs = 120;
        /// <summary>How far from the item a gap can be; farther away the card closes at once.</summary>
        public const float Near = 20f;
        private const long TickMs = 30;

        // Rows come and go all the time: a mark goes away with its element instead of keeping it in memory.
        private static readonly ConditionalWeakTable<VisualElement, Func<ItemDefinition>> Marks = new();

        private readonly VisualElement root;
        private readonly Action<ItemDefinition, VisualElement> show;
        private readonly Action hide, moved;
        private readonly Func<bool> byPad;
        private readonly IVisualElementScheduledItem tick;
        private VisualElement resting, padSpot;
        private long restingSince, gapSince = -1;
        private Vector2 restingAt;
        private const float StillPx = 3f;

        /// <summary>What the card belongs to now, and its item; null while no card shows.</summary>
        public VisualElement Anchor { get; private set; }
        public ItemDefinition Item { get; private set; }
        /// <summary>Where the mouse is, or the middle of what the controller stands on.</summary>
        public Vector2 Point { get; private set; }
        /// <summary>Where the item is, with the whole card it sits in: the item card is placed beside this.</summary>
        public Rect Place { get; private set; }

        /// <param name="show">Fills and opens the card, or changes the open one.</param>
        /// <param name="moved">The mouse moved over the same item, or the item itself is somewhere else now (its list scrolled).</param>
        /// <param name="byPad">True while the controller is in use.</param>
        public ItemHover(VisualElement root, Action<ItemDefinition, VisualElement> show, Action hide, Action moved = null, Func<bool> byPad = null)
        {
            this.root = root; this.show = show; this.hide = hide; this.moved = moved; this.byPad = byPad;
            tick = root.schedule.Execute(Tick).Every(TickMs);
            tick.Pause();
            root.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerEnterEvent>(OnEnter, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerLeaveEvent>(OnLeave, TrickleDown.TrickleDown);
        }

        /// <summary>This element stands for an item. Asked each time, so what it shows may change; null shows nothing of its own.</summary>
        public static void Mark(VisualElement element, Func<ItemDefinition> itemNow)
        {
            if (element == null || itemNow == null) return;
            if (element.pickingMode == PickingMode.Ignore) element.pickingMode = PickingMode.Position;
            Marks.AddOrUpdate(element, itemNow);
        }

        /// <summary>
        /// A row that names an item: its picture, its name and what else is given here show the card. The row itself shows none, but the
        /// card stands beside all of it and so never over its buttons.
        /// </summary>
        public static void MarkRow(VisualElement row, Func<ItemDefinition> itemNow, params VisualElement[] parts)
        {
            Mark(row, () => null);
            foreach (var part in parts) Mark(part, itemNow);
        }

        /// <summary>The innermost thing here that stands for an item now, and that item.</summary>
        public static VisualElement MarkedAt(VisualElement over, out ItemDefinition item)
        {
            for (var e = over; e != null; e = e.parent)
                if (Marks.TryGetValue(e, out var itemNow) && (item = itemNow()) != null) return e;
            item = null;
            return null;
        }

        /// <summary>The outermost marked thing around this one: the whole card a row sits in.</summary>
        public static VisualElement WholeOf(VisualElement marked)
        {
            var whole = marked;
            for (var e = marked?.parent; e != null; e = e.parent) if (Marks.TryGetValue(e, out _)) whole = e;
            return whole;
        }

        /// <summary>Takes the card away until the mouse moves again, such as when a window opens.</summary>
        public void Close()
        {
            tick.Pause();
            padSpot = null;
            Forget();
        }

        /// <summary>The mouse (or the controller) is over this now. Time is in milliseconds.</summary>
        public void Look(VisualElement over, Vector2 point, long now)
        {
            bool pointMoved = point != Point;
            Point = point;
            var found = MarkedAt(over, out var item);
            if (found == null) { InGap(point, now); return; }
            gapSince = -1;
            // Also when the list was drawn anew: the same item in the same place, so nothing is filled again.
            if (item == Item && (found == Anchor || Anchor.panel == null))
            {
                Anchor = found;
                resting = null;
                if (FindPlace() || pointMoved) moved?.Invoke();
                return;
            }
            if (Anchor != null && found != Anchor && WholeOf(found) == WholeOf(Anchor))
            {
                // A row counts only while the mouse stands still on it; back on the card itself, a moment is enough.
                bool still = resting == found && (found == WholeOf(found) || (point - restingAt).sqrMagnitude <= StillPx * StillPx);
                if (!still) { (resting, restingSince, restingAt) = (found, now, point); return; }
                if (now - restingSince < DwellMs) return;
            }
            resting = null;
            (Anchor, Item) = (found, item);
            Place = default;
            FindPlace();
            show(item, found);
        }

        private void InGap(Vector2 point, long now)
        {
            resting = null;
            if (Anchor == null) return;
            if (gapSince < 0) gapSince = now;
            bool near = point.x >= Place.xMin - Near && point.x <= Place.xMax + Near && point.y >= Place.yMin - Near && point.y <= Place.yMax + Near;
            if (Pad || !near || now - gapSince >= GraceMs) Forget(); // the controller knows no gaps
        }

        private void Forget()
        {
            resting = null;
            gapSince = -1;
            Anchor = null;
            Item = null;
            hide();
        }

        // A card pressed down shrinks by a hair: that is no move.
        private bool FindPlace()
        {
            Rect now = WholeOf(Anchor).worldBound, before = Place;
            if (float.IsNaN(now.width) || now.width < 1f) return false;
            if (Mathf.Abs(now.center.x - before.center.x) < 4f && Mathf.Abs(now.center.y - before.center.y) < 4f
                && Mathf.Abs(now.width - before.width) < 12f && Mathf.Abs(now.height - before.height) < 12f) return false;
            Place = now;
            return true;
        }

        /// <summary>The time in milliseconds. A test can have its own, so that a slow computer is not taken for a mouse that rests.</summary>
        internal Func<long> Clock = () => System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency;
        private bool Pad => byPad?.Invoke() == true;

        private void OnMove(PointerMoveEvent e)
        {
            if (Pad || e.pressedButtons != 0) return; // while something is dragged no card opens over it
            Follow(e.target as VisualElement, e.position);
        }

        // The controller tells what it stands on with this; so does a finger, which never moves without pressing.
        private void OnEnter(PointerEnterEvent e)
        {
            if (Pad) Follow(padSpot = e.target as VisualElement, e.position);
            else if (e.pointerType == UnityEngine.UIElements.PointerType.touch) Follow(root.panel?.Pick(e.position), e.position);
        }

        private void OnLeave(PointerLeaveEvent e)
        {
            if (Pad) { if (e.target == padSpot) padSpot = null; }
            else if (e.target == root) Close();
        }

        private void Follow(VisualElement over, Vector2 point)
        {
            Look(over, point, Clock());
            // Looked after only while the mouse is on something that can have an item: an empty slot may be filled under it.
            if (Anchor != null || IsOnMark(over)) tick.Resume(); else tick.Pause();
        }

        private static bool IsOnMark(VisualElement over)
        {
            for (var e = over; e != null; e = e.parent) if (Marks.TryGetValue(e, out _)) return true;
            return false;
        }

        // Lists are drawn anew, scrolled and covered without the mouse moving.
        private void Tick()
        {
            if (root.panel == null) { Close(); return; }
            if (!Pad) { Follow(root.panel.Pick(Point), Point); return; }
            bool stands = padSpot?.panel != null;
            Follow(stands ? padSpot : null, stands ? padSpot.worldBound.center : Point);
        }
    }
}
