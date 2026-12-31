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
        /// <summary>Where the slot is too low for a word the number stands alone, and may be this part of it.</summary>
        private const float NumberPart = .45f;
        private static readonly Color Dark = new(.047f, .02f, .012f);

        private readonly VisualElement slot, shade;
        private readonly Label word, count;
        private (string text, FontDefinition font, float wide) wordWide, countWide; // for a text one line high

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
            picture.RegisterCallback<GeometryChangedEvent>(_ => Fit()); // it gets the room of the word when the slots become too low for one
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
            if (!(wide > 0f) || !(high > 0f) || !(full > 0f)) return;
            bool alone = word.resolvedStyle.display == DisplayStyle.None; // no word: the slot is too low for one, or this is a phone
            float size = Mathf.Min(full, high * (alone ? NumberPart : WordPart));
            float room = wide - 8f, wanted = alone ? 0f : Wide(word, ref wordWide) * size, number = count.text.Length > 0 ? Wide(count, ref countWide) * size : 0f;
            // They share a line only when both are whole there. Else the number stands above the word, and each has the whole width.
            bool above = !alone && number > 0f && wanted + 6f + number > room;
            slot.EnableInClassList("gear-slot--two-lines", above);
            count.style.bottom = above ? size * 1.2f + word.resolvedStyle.paddingBottom : StyleKeyword.Null;
            if (!alone) Size(word, wanted > room ? size * room / wanted : size, full);
            Size(count, number > room ? size * room / number : size, full);
            shade.style.height = size * (above ? 2.9f : 1.75f);
        }

        // Each text is measured once. Measured again at each size it came out a little different, and a word and a number that just did not fit beside each other changed places
        // for good: the whole page was laid out ten times for every picture.
        private static float Wide(Label label, ref (string text, FontDefinition font, float wide) known)
        {
            float now = label.resolvedStyle.fontSize;
            var font = label.resolvedStyle.unityFontDefinition;
            if (known.text == label.text && known.font.Equals(font)) return known.wide;
            if (!(now > 0f)) return 0f;
            float wide = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x / now;
            known = (label.text, font, wide);
            return wide;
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
