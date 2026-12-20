using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The signs on the music buttons, drawn as shapes so they are sharp at every size.</summary>
    public sealed class MusicGlyph : VisualElement
    {
        public enum Sign { Back, Play, Pause, Next, Shuffle, Note }

        private Sign sign;
        private Color colour = new(0.96f, 0.82f, 0.51f);

        public Sign Shown { get => sign; set { if (sign == value) return; sign = value; MarkDirtyRepaint(); } }
        public Color Colour { get => colour; set { if (colour == value) return; colour = value; MarkDirtyRepaint(); } }

        public MusicGlyph(Sign shown)
        {
            sign = shown;
            pickingMode = PickingMode.Ignore;
            AddToClassList("music-glyph");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            float s = Mathf.Min(box.width, box.height);
            if (s < 2f) return;
            var o = box.center - new Vector2(s, s) / 2f;
            var p = context.painter2D;
            p.fillColor = p.strokeColor = colour;
            p.lineWidth = s * .1f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Vector2 At(float x, float y) => o + new Vector2(x, y) * s;
            void Shape(params Vector2[] points)
            {
                p.BeginPath();
                p.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
                p.ClosePath();
                p.Fill();
            }
            void Line(params Vector2[] points)
            {
                p.BeginPath();
                p.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) p.LineTo(points[i]);
                p.Stroke();
            }
            switch (sign)
            {
                case Sign.Play: Shape(At(.24f, .12f), At(.88f, .5f), At(.24f, .88f)); break;
                case Sign.Pause:
                    Shape(At(.2f, .14f), At(.42f, .14f), At(.42f, .86f), At(.2f, .86f));
                    Shape(At(.58f, .14f), At(.8f, .14f), At(.8f, .86f), At(.58f, .86f));
                    break;
                case Sign.Next:
                    Shape(At(.14f, .16f), At(.7f, .5f), At(.14f, .84f));
                    Shape(At(.72f, .16f), At(.86f, .16f), At(.86f, .84f), At(.72f, .84f));
                    break;
                case Sign.Back:
                    Shape(At(.86f, .16f), At(.3f, .5f), At(.86f, .84f));
                    Shape(At(.14f, .16f), At(.28f, .16f), At(.28f, .84f), At(.14f, .84f));
                    break;
                case Sign.Shuffle:
                    Line(At(.08f, .28f), At(.28f, .28f), At(.6f, .72f), At(.78f, .72f));
                    Line(At(.08f, .72f), At(.28f, .72f), At(.6f, .28f), At(.78f, .28f));
                    Shape(At(.74f, .12f), At(.96f, .28f), At(.74f, .44f));
                    Shape(At(.74f, .56f), At(.96f, .72f), At(.74f, .88f));
                    break;
                case Sign.Note:
                    Line(At(.36f, .76f), At(.36f, .2f), At(.8f, .12f), At(.8f, .66f));
                    foreach (var head in new[] { At(.25f, .78f), At(.69f, .68f) })
                    {
                        p.BeginPath();
                        p.Arc(head, s * .14f, 0, 360);
                        p.Fill();
                    }
                    break;
            }
        }
    }
}
