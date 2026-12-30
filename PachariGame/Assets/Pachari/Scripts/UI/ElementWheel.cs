using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The stone wheel on which a mage chooses the element. It pops up at the button that opens it, in a fight over the board with the gear and never over a fighter. A click on a sign
    /// takes that element and closes it; a click beside it, Escape or the back button of a controller closes it without a change. What beats the enemy of now has a green
    /// ring and what it resists a red one, and every arrow points to what an element beats.
    /// The owner chose the stone from three looks on December 30, 2026. Its pictures lie in Resources/Pachari/ElementChart.
    /// </summary>
    internal sealed class ElementWheel : VisualElement
    {
        /// <summary>How wide it is where there is room, how small it may get, and how far it stays away from what is around it.</summary>
        public const float Size = 304f, Smallest = 236f, Gap = 6f;
        private static readonly Color Green = new(.59f, .87f, .36f), Red = new(.94f, .36f, .25f), Dark = new(.16f, .15f, .15f);

        private readonly VisualElement body = new() { name = "element-wheel-body", pickingMode = PickingMode.Ignore }, stone = new() { name = "element-wheel-stone" }, marks = new() { pickingMode = PickingMode.Ignore };
        private readonly List<Button> signs = new();
        private readonly Label middle = Words("element-wheel__middle"), why = Words("element-wheel__why");
        private readonly VisualElement opener;
        private readonly Action chosen;
        private CombatManager combat;
        private WeakSpot spot;
        private CombatDamageType? pointedAt;
        private (WeakSpot, CombatDamageType) shownMarks;
        private (Rect at, Rect board, Vector2 page, float words) shownAt;

        /// <param name="opener">The button it stands at, and which has the focus again afterwards.</param>
        /// <param name="chosen">After another element was taken.</param>
        public ElementWheel(VisualElement opener, Action chosen)
        {
            (this.opener, this.chosen) = (opener, chosen);
            name = "element-wheel";
            AddToClassList("element-wheel");
            Add(body);
            body.AddToClassList("element-wheel__body");
            body.Add(stone);
            stone.AddToClassList("element-wheel__stone");
            var rim = new VisualElement { pickingMode = PickingMode.Ignore }; // dark around the stone, so that it stands out from the board
            rim.AddToClassList("element-wheel__rim");
            body.Insert(0, rim);
            stone.Add(marks);
            marks.AddToClassList("element-wheel__layer");
            for (int i = 0; i < DamageTypes.Circle.Count; i++) stone.Add(MakeSign(DamageTypes.Circle[i], i * Mathf.PI / 3f));
            stone.Add(middle);
            body.Add(why);
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this) { Close(); e.StopPropagation(); } });
            RegisterCallback<GeometryChangedEvent>(_ => Place());
            schedule.Execute(Place).Every(200); // the page has another size, or is gone
        }

        private static Label Words(string style)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        private Button MakeSign(CombatDamageType type, float turn)
        {
            var button = new Button(() => Choose(type)) { name = "wheel-" + DamageWords.Of(type), userData = type };
            button.AddToClassList("element-wheel__place");
            (button.style.left, button.style.top) = (Length.Percent(50f + 31.9f * Mathf.Sin(turn)), Length.Percent(50f - 31.9f * Mathf.Cos(turn)));
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("element-wheel__mark");
            button.Add(mark);
            button.Add(Signs.Picture(Signs.Of(type), "element-wheel__sign"));
            button.Add(Words("element-wheel__count"));
            void Point(bool at) { pointedAt = at ? type : pointedAt == type ? null : pointedAt; ShowMiddle(); }
            button.RegisterCallback<PointerEnterEvent>(_ => Point(true));
            button.RegisterCallback<PointerLeaveEvent>(_ => Point(false));
            button.RegisterCallback<FocusInEvent>(_ => Point(true));
            button.RegisterCallback<FocusOutEvent>(_ => Point(false));
            signs.Add(button);
            return button;
        }

        public bool IsOpen => parent != null;

        public void Open(CombatManager combat, WeakSpot spot)
        {
            var page = PageOf(opener);
            if (page == null) return;
            pointedAt = null;
            shownAt = default;
            page.Add(this);
            Show(combat, spot);
            Say("");
            Place();
            signs.Find(s => combat.Element.Equals(s.userData))?.Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            RemoveFromHierarchy();
            if (opener.panel != null) opener.Focus();
        }

        // The whole screen of the computer: a click anywhere beside the wheel closes it.
        private static VisualElement PageOf(VisualElement part)
        {
            VisualElement page = null;
            for (var e = part; e != null; e = e.parent) if (e.ClassListContains("computer")) page = e;
            return page;
        }

        private void Choose(CombatDamageType type)
        {
            if (!combat.ChooseType(type)) { Say(combat.LastMessage); return; }
            Close();
            chosen?.Invoke();
        }

        private void Say(string text)
        {
            why.text = text;
            SetDisplay(why, text.Length > 0);
            shownAt = default;
        }

        /// <summary>The runes, the element of now and the enemy. Called again while it is open: the fight goes on.</summary>
        /// <param name="spot">Of the enemy, or null without one.</param>
        public void Show(CombatManager combat, WeakSpot spot)
        {
            (this.combat, this.spot) = (combat, spot);
            foreach (var sign in signs)
            {
                var type = (CombatDamageType)sign.userData;
                bool isOpen = combat.IsOpen(type);
                long held = combat.RunesHeld(type);
                bool waits = combat.NextType("magic") == type;
                sign.Q<Label>().text = waits ? DamageWords.Next : !isOpen ? $"Level {combat.OpensAt(type)}" : held > 0 ? BankView.ShortCount(held) : "none";
                sign.Q<Image>().tintColor = isOpen ? Color.white : Dark;
                sign.EnableInClassList("element-wheel__place--closed", !isOpen);
                sign.EnableInClassList("element-wheel__place--none", isOpen && held == 0 && !waits);
                sign.EnableInClassList("element-wheel__place--next", waits); // chosen in a fight: it counts from the next enemy on
                sign.EnableInClassList("element-wheel__place--chosen", type == combat.Element);
            }
            ShowMiddle();
            if (shownMarks == (spot, combat.Element) && marks.childCount > 0) return;
            shownMarks = (spot, combat.Element);
            marks.Clear();
            for (int i = 0; i < DamageTypes.Circle.Count && spot != null; i++)
            {
                var type = DamageTypes.Circle[i];
                if (spot.MatchOf(type) == TypeMatch.Plain) continue;
                var colour = spot.MatchOf(type) == TypeMatch.Right ? Green : Red;
                if (spot.Element is { } own && (type == own || DamageTypes.WhatItBeats(type) == own)) Mark("arrow", i, colour);
                Mark("ring", i, colour);
            }
        }

        // The pictures of the ring and of the arrow are as big as the stone and stand at its first element: turned, they fit every other one.
        private void Mark(string picture, int place, Color colour)
        {
            var layer = new Image { name = $"wheel-{picture}-{DamageWords.Of(DamageTypes.Circle[place])}", image = Resources.Load<Texture2D>("Pachari/ElementChart/" + picture), scaleMode = ScaleMode.ScaleToFit, tintColor = colour, pickingMode = PickingMode.Ignore };
            layer.AddToClassList("element-wheel__layer");
            layer.style.rotate = new Rotate(60f * place);
            marks.Add(layer);
        }

        // The name of the element one points at, else of the one that is chosen.
        private void ShowMiddle()
        {
            if (combat == null) return;
            var type = pointedAt ?? combat.Element;
            middle.text = DamageWords.Name(type);
            middle.style.color = DamageColours.ForWords(type);
        }

        /// <summary>For the arrow keys and a controller: the sign beside this one on the circle that lies more in that direction.</summary>
        public VisualElement Beside(VisualElement sign, Vector2 way)
        {
            int at = signs.IndexOf(sign as Button);
            if (at < 0) return signs.Find(s => s.ClassListContains("element-wheel__place--chosen"));
            Button next = signs[(at + 1) % signs.Count], before = signs[(at + signs.Count - 1) % signs.Count];
            float Towards(VisualElement other) => Vector2.Dot((other.worldBound.center - sign.worldBound.center).normalized, way);
            var best = Towards(before) > Towards(next) + .01f ? before : next;
            return Towards(best) > .2f ? best : sign;
        }

        // On the board with the gear above the button that opens it. Where there is no board, as in the tower and where a group gets ready, below the button or else beside it.
        private void Place()
        {
            if (!IsOpen || float.IsNaN(layout.width) || layout.width <= 0) return;
            if (opener.panel == null || !LivelyTouches.IsShown(opener) || opener.worldBound.width <= 0) { Close(); return; }
            VisualElement gear = opener;
            while (gear != null && !gear.ClassListContains("combat-loadout-panel")) gear = gear.parent;
            Rect at = this.WorldToLocal(opener.worldBound), board = gear == null ? default : this.WorldToLocal(gear.worldBound);
            float words = why.style.display == DisplayStyle.None || float.IsNaN(why.layout.height) ? 0 : why.layout.height, bottom = layout.height - Gap - words, size = Size, x, y;
            var now = (at, board, layout.size, words);
            if (now == shownAt) return;
            shownAt = now;
            if (gear != null)
            {
                float top = board.yMin + Gap;
                size = Mathf.Min(size, board.width - 2 * Gap, Mathf.Max(at.yMin - Gap - words - top, Smallest));
                (x, y) = (board.center.x - size / 2, Mathf.Max(top, at.yMin - Gap - words - size));
            }
            else
            {
                bool isBelow = bottom - at.yMax - Gap >= Smallest;
                size = Mathf.Clamp(bottom - (isBelow ? at.yMax + Gap : at.yMin), Smallest, size);
                (x, y) = isBelow ? (at.center.x - size / 2, at.yMax + Gap) : (at.xMax + 2 * Gap, bottom - size);
            }
            (body.style.left, body.style.top) = (Mathf.Clamp(x, Gap, layout.width - size - Gap), Mathf.Clamp(y, Gap, Mathf.Max(Gap, bottom - size)));
            body.style.width = stone.style.height = size;
            body[0].style.height = size + 16;
        }
    }
}
