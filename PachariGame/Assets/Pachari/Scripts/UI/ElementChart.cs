using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.CombatPanel;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The chart of the six elements for one enemy. It opens beside the panel of the enemy and closes with a click anywhere, with Escape or with the button of a controller.
    /// What it looks like is all in <see cref="ElementCircle"/>.
    /// </summary>
    internal sealed class ElementChart : VisualElement
    {
        private const float Edge = 10f; // from the panel, and from the ends of the page
        private readonly Button sheet;
        private readonly ElementCircle circle = new();
        private VisualElement beside;

        public ElementChart()
        {
            name = "element-chart";
            AddToClassList("element-chart");
            Add(sheet = new Button(Close) { name = "element-chart-sheet", tooltip = "" });
            sheet.AddToClassList("element-chart__sheet");
            sheet.Add(circle);
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this) { Close(); e.StopPropagation(); } });
            RegisterCallback<GeometryChangedEvent>(_ => Place());
        }

        public bool IsOpen => parent != null;

        /// <param name="page">What it lies on.</param>
        /// <param name="beside">The panel it belongs to.</param>
        public void Open(VisualElement page, VisualElement beside, string enemy, CombatDamageType element)
        {
            this.beside = beside;
            circle.Show(enemy, element);
            if (parent != page) page.Add(this);
            BringToFront();
            Place();
            sheet.Focus();
        }

        /// <summary>Another enemy came while it is open.</summary>
        public void Turn(string enemy, CombatDamageType? element)
        {
            if (!IsOpen) return;
            if (element is { } one) circle.Show(enemy, one); else Close();
        }

        public void Close()
        {
            beside = null;
            RemoveFromHierarchy();
        }

        // Left of the panel, where the player stands. It stays on the page of the fight where that is high enough, and always on the screen.
        private void Place()
        {
            if (beside == null || float.IsNaN(layout.width) || layout.width <= 0) return;
            if (beside.panel == null || beside.worldBound.width <= 0) { Close(); return; } // another page
            var panel = this.WorldToLocal(beside.worldBound);
            float size = Mathf.Min(ElementCircle.Size, layout.height * .46f, layout.width - 2 * Edge);
            sheet.style.width = sheet.style.height = size;
            float left = panel.xMin - Edge - size;
            sheet.style.left = Mathf.Clamp(left, Edge, Mathf.Max(Edge, layout.width - Edge - size));
            var page = beside;
            while (page != null && page.name is not ("combat-view" or "combat-stage")) page = page.parent;
            float end = Mathf.Min(layout.height, page == null ? float.MaxValue : this.WorldToLocal(page.worldBound).yMax);
            sheet.style.top = Mathf.Clamp(Mathf.Min(panel.yMin - Edge, end - Edge - size), Edge, Mathf.Max(Edge, layout.height - Edge - size));
        }
    }

    /// <summary>
    /// The picture part of the chart: a stone with the six elements cut into it. What beats the enemy shines green and what the enemy resists red.
    /// TEMP: the owner is choosing between three looks (docs/temp_pictures.md). Another look changes only this class, its styles (.element-circle) and its pictures.
    /// </summary>
    internal sealed class ElementCircle : VisualElement
    {
        /// <summary>How wide and high it is where there is room.</summary>
        public const float Size = 500f;

        private static readonly Color Green = new(.59f, .87f, .36f), Red = new(.94f, .36f, .25f);
        private readonly Label enemyName, weak, resists;
        private readonly VisualElement lit = new() { pickingMode = PickingMode.Ignore }, names = new() { pickingMode = PickingMode.Ignore };

        public ElementCircle()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("element-circle");
            lit.AddToClassList("element-circle__layer");
            names.AddToClassList("element-circle__layer");
            var middle = Box("element-circle__middle");
            middle.Add(enemyName = Text("", "element-circle__enemy"));
            middle.Add(weak = Text("", "element-circle__weak"));
            middle.Add(resists = Text("", "element-circle__resists"));
            Add(lit);
            Add(names);
            Add(middle);
            foreach (var part in this.Query<VisualElement>().ToList()) part.pickingMode = PickingMode.Ignore;
        }

        public void Show(string enemy, CombatDamageType element)
        {
            var (beatenBy, beats) = (DamageTypes.WhatBeats(element), DamageTypes.WhatItBeats(element));
            enemyName.text = enemy;
            weak.text = $"Weak to {DamageWords.Name(beatenBy)}";
            resists.text = $"Resists {DamageWords.Name(element)}, {DamageWords.Name(beats)}";
            lit.Clear();
            names.Clear();
            for (int i = 0; i < DamageTypes.Circle.Count; i++)
            {
                var type = DamageTypes.Circle[i];
                bool isLit = type == element || type == beatenBy || type == beats;
                // Every arrow points to what this element beats.
                if (type == beatenBy || type == element) Layer("arrow", i, type == beatenBy ? Green : Red);
                float turn = i * Mathf.PI / 3f, x = 50f + 31.9f * Mathf.Sin(turn), y = 50f - 31.9f * Mathf.Cos(turn); // in hundredths: the middle of its hollow
                if (isLit)
                {
                    Layer("ring", i, type == beatenBy ? Green : Red);
                    var sign = Signs.Picture(Signs.Of(type), "element-circle__sign");
                    (sign.style.left, sign.style.top) = (Length.Percent(x), Length.Percent(y - 1.5f));
                    lit.Add(sign);
                }
                var name = Text(DamageWords.Name(type), "element-circle__name");
                (name.style.left, name.style.top) = (Length.Percent(x), Length.Percent(y));
                if (isLit) name.style.color = DamageColours.ForWords(type);
                names.Add(name);
            }
        }

        // The pictures of the ring and of the arrow are as big as the stone and stand at its first element: turned, they fit every other one.
        private void Layer(string picture, int place, Color colour)
        {
            var layer = new Image { image = Resources.Load<Texture2D>("Pachari/ElementChart/" + picture), scaleMode = ScaleMode.ScaleToFit, tintColor = colour, pickingMode = PickingMode.Ignore };
            layer.AddToClassList("element-circle__layer");
            layer.style.rotate = new Rotate(60f * place);
            lit.Add(layer);
        }
    }
}
