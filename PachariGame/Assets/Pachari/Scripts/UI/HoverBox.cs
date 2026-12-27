using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The small box with a line of help that appears when the mouse rests on something with a `tooltip`.
    /// Unity only shows those texts inside its own editor windows, so the game needs this to show them at all.
    /// One box serves every screen: it listens at the root, so anything that sets `tooltip` gets it for free.
    /// Moving to something with the keyboard or a controller shows its text too.
    /// </summary>
    public sealed class HoverBox
    {
        public const long DelayMs = 400;
        private const long WatchMs = 250;
        private const float Gap = 6f, Edge = 8f;

        private readonly VisualElement root;
        private readonly VisualElement box;
        private readonly Label label;
        private readonly Func<bool> biggerBoxOpen;
        private readonly IVisualElementScheduledItem showTimer, placeTimer, watchTimer;
        private VisualElement lastTarget, anchor;
        private Vector2 pointer;
        private bool shown, byFocus, lastInputWasKeys;

        /// <param name="biggerBoxOpen">True while a larger hover box (an item's or a skill's) is up: it already says more.</param>
        public HoverBox(VisualElement root, Func<bool> biggerBoxOpen = null)
        {
            this.root = root;
            this.biggerBoxOpen = biggerBoxOpen;
            box = new VisualElement { name = "hover-box", pickingMode = PickingMode.Ignore };
            box.AddToClassList("hover-box");
            // Names of other players can be in these texts: never read them as formatting.
            label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("hover-box__text");
            box.Add(label);
            box.style.display = DisplayStyle.None;
            root.Add(box);
            box.RegisterCallback<GeometryChangedEvent>(_ => Place()); // another text, another size: right away, not a frame later

            showTimer = box.schedule.Execute(Show);
            placeTimer = box.schedule.Execute(Place);
            watchTimer = box.schedule.Execute(Watch).Every(WatchMs);
            showTimer.Pause(); placeTimer.Pause(); watchTimer.Pause();

            root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(_ => { lastInputWasKeys = false; Hide(); }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerLeaveEvent>(_ => { lastTarget = null; if (!byFocus) Hide(); });
            root.RegisterCallback<WheelEvent>(_ => { lastTarget = null; Hide(); }, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(_ => lastInputWasKeys = true, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationMoveEvent>(_ => lastInputWasKeys = true, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusOutEvent>(_ => { if (byFocus) Hide(); }, TrickleDown.TrickleDown);
        }

        public bool IsShown => shown;
        public string Text => label.text;
        /// <summary>The player went on with the arrow keys or Tab, and not with the mouse.</summary>
        public bool ByKeys => lastInputWasKeys;

        /// <summary>The nearest thing with a help text: itself or something it sits in.</summary>
        public static VisualElement OwnerOf(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (!string.IsNullOrWhiteSpace(e.tooltip)) return e;
            return null;
        }

        /// <summary>
        /// The box's top left corner: under what it explains, or above when there is no room,
        /// and always wholly on the screen.
        /// </summary>
        public static Vector2 PlaceFor(Vector2 point, Rect target, Vector2 size, Vector2 screen)
        {
            // A small button is never covered; on something tall the box stays near the mouse.
            bool small = target.height < 90f;
            float top = small ? target.yMax + Gap : point.y + 24f;
            if (top + size.y > screen.y - Edge) top = (small ? target.yMin - Gap : point.y - 14f) - size.y;
            return new Vector2(
                Mathf.Round(Mathf.Clamp(point.x - 12f, Edge, Mathf.Max(Edge, screen.x - size.x - Edge))),
                Mathf.Round(Mathf.Clamp(top, Edge, Mathf.Max(Edge, screen.y - size.y - Edge))));
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerType == UnityEngine.UIElements.PointerType.touch) return; // a finger can't rest on something
            pointer = evt.position;
            var target = evt.target as VisualElement;
            if (target == lastTarget) return;
            lastTarget = target;
            lastInputWasKeys = false;
            WaitFor(OwnerOf(target), false);
        }

        /// <summary>A finger was held still here (the phone layout): shows the text at once. False when there is none.</summary>
        public bool ShowAt(Vector2 position)
        {
            Hide();
            pointer = position;
            anchor = OwnerOf(root.panel?.Pick(position));
            if (anchor != null) Show();
            return shown;
        }

        private void OnFocusIn(FocusInEvent evt)
        {
            if (lastInputWasKeys) WaitFor(OwnerOf(evt.target as VisualElement), true);
        }

        private void WaitFor(VisualElement owner, bool focus)
        {
            if (owner != null && owner == anchor) return;
            Hide();
            if (owner == null) return;
            anchor = owner;
            byFocus = focus;
            showTimer.ExecuteLater(DelayMs);
        }

        public void Hide()
        {
            anchor = null;
            byFocus = false;
            showTimer.Pause(); placeTimer.Pause(); watchTimer.Pause();
            if (!shown) return;
            shown = false;
            box.RemoveFromClassList("hover-box--in");
            box.style.display = DisplayStyle.None;
        }

        private void Show()
        {
            if (!StillThere() || biggerBoxOpen?.Invoke() == true) { Hide(); return; }
            label.text = anchor.tooltip;
            shown = true;
            box.style.display = DisplayStyle.Flex; // still see-through: its size is only known after a layout
            box.BringToFront();
            placeTimer.ExecuteLater(0);
            watchTimer.Resume();
        }

        private void Place()
        {
            if (!shown || anchor == null || !(box.layout.width > 0f)) return;
            var target = root.WorldToLocal(anchor.worldBound);
            var point = byFocus ? new Vector2(target.xMin + 12f, target.yMax) : root.WorldToLocal(pointer);
            var at = PlaceFor(point, target, box.layout.size, root.layout.size);
            // Moved with translate, which never causes a new layout (so it can't loop either).
            box.style.translate = new Translate(at.x, at.y);
            box.AddToClassList("hover-box--in");
        }

        // Runs only while the box is up: closes it when its owner goes away, and keeps changing numbers right.
        private void Watch()
        {
            if (!shown) return;
            if (!StillThere() || biggerBoxOpen?.Invoke() == true) { Hide(); return; }
            if (label.text == anchor.tooltip) return;
            label.text = anchor.tooltip;
            placeTimer.ExecuteLater(0);
        }

        // Lists are often rebuilt under a resting mouse: the new row in the same place takes over.
        private bool StillThere()
        {
            if (anchor == null || root.panel == null) return false;
            if (byFocus) return anchor.panel != null && !string.IsNullOrWhiteSpace(anchor.tooltip);
            var now = OwnerOf(root.panel.Pick(pointer));
            if (now == null) return false;
            if (now != anchor && anchor.panel != null) return false;
            anchor = now;
            return true;
        }
    }
}
