using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A place where gear is worn, on the fight page, for a skill and on a friend's card: the picture fills it, and one word lies over its lower edge
    /// on a soft dark fade. How many are left stands at the right of it. How it looks is under "big-slots" in Clear.uss, which a phone does not get.
    /// </summary>
    internal sealed class GearSlot
    {
        /// <summary>In a low slot the word is not taller than this part of it, so the piece can still be seen.</summary>
        private const float WordPart = .27f;
        private static readonly Color Dark = new(.047f, .02f, .012f);

        private readonly VisualElement slot, shade;
        private readonly Label word, count;

        /// <summary>The picture is in the slot already; the rest is laid over it.</summary>
        public GearSlot(VisualElement slot, VisualElement picture)
        {
            this.slot = slot;
            slot.AddToClassList("gear-slot");
            picture.AddToClassList("gear-slot__picture");
            shade = Over(new VisualElement(), "gear-slot__shade");
            shade.generateVisualContent += DrawShade;
            word = Over(new Label(), "gear-slot__word");
            count = Over(new Label(), "gear-slot__count");
            slot.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            count.RegisterCallback<GeometryChangedEvent>(_ => Fit()); // also without a number it is as high as a line: the player chose another size of text
        }

        private T Over<T>(T element, string style) where T : VisualElement
        {
            element.pickingMode = PickingMode.Ignore;
            element.AddToClassList(style);
            slot.Add(element);
            return element;
        }

        /// <summary>The word of the piece in it, or of what belongs there while it is empty, and how many of it are left where that matters.</summary>
        public void Say(string text, bool empty = false, bool taken = false, long? left = null)
        {
            slot.EnableInClassList("gear-slot--empty", empty);
            slot.EnableInClassList("gear-slot--taken", taken);
            slot.EnableInClassList("gear-slot--counted", left != null);
            string number = left is { } n ? $"{n:N0}" : "";
            if (word.text == text && count.text == number) return;
            word.text = text;
            count.text = number;
            Fit();
        }

        public void Count(long left) => Say(word.text, left: left);

        // As large as the text everywhere, but a long word gets smaller until it is whole, and in a low slot it leaves the picture its room.
        private void Fit()
        {
            float wide = slot.contentRect.width, high = slot.contentRect.height, full = slot.resolvedStyle.fontSize;
            if (!(wide > 0f) || !(high > 0f) || !(full > 0f) || word.resolvedStyle.display == DisplayStyle.None) return;
            float size = Mathf.Min(full, high * WordPart);
            float room = wide - 6f, wanted = Wide(word, size), number = count.text.Length > 0 ? Wide(count, size) + 4f : 0f;
            // A long word and a large number: the number stands above the word, so both can be read.
            bool above = number > 0f && room - number < wanted * .8f;
            if (!above) room -= number;
            count.style.bottom = above ? size * 1.2f : StyleKeyword.Null;
            Size(word, wanted > room ? size * room / wanted : size, full);
            Size(count, size, full);
            shade.style.height = size * (above ? 2.9f : 1.75f);
        }

        private static float Wide(Label label, float size)
        {
            float now = label.resolvedStyle.fontSize;
            return now > 0f ? label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * size / now : 0f;
        }

        // The size of the text everywhere is left to the styles.
        private static void Size(Label label, float size, float full)
        {
            if (Mathf.Abs(label.resolvedStyle.fontSize - size) > .2f) label.style.fontSize = size < full ? size : StyleKeyword.Null;
        }

        private static void DrawShade(MeshGenerationContext context)
        {
            var room = context.visualElement.contentRect;
            if (!(room.width > 0f) || !(room.height > 0f)) return;
            var mesh = context.Allocate(6, 12);
            for (int i = 0; i < 3; i++)
            {
                var tint = new Color(Dark.r, Dark.g, Dark.b, i == 0 ? 0f : i == 1 ? .66f : .8f);
                float y = room.yMin + room.height * (i == 0 ? 0f : i == 1 ? .55f : 1f);
                mesh.SetNextVertex(new Vertex { position = new Vector3(room.xMin, y, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(room.xMax, y, Vertex.nearZ), tint = tint });
            }
            foreach (int corner in new[] { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4 }) mesh.SetNextIndex((ushort)corner);
        }
    }
}
