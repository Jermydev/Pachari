using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The eye beside the question mark of a skill's page: a click takes the page's panels away, so its picture can be looked at. The
    /// work goes on, and windows and messages still show. Another click, Escape, B on the controller or another page brings them back.
    /// </summary>
    public partial class MainScreenController
    {
        private Button eyeMark;
        private EyeGlyph eyeGlyph;
        private bool IsSceneBare => skillDetailHost != null && skillDetailHost.ClassListContains("skill-detail-host--bare");

        private void SetupEye(VisualElement root)
        {
            root.Q("eye-mark")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            if (skillDetailHost == null || pageHelp == null) return;
            eyeMark = new Button(() => SetSceneBare(!IsSceneBare)) { name = "eye-mark" };
            eyeMark.AddToClassList("button");
            eyeMark.AddToClassList("eye-mark");
            eyeGlyph = new EyeGlyph();
            eyeMark.Add(eyeGlyph);
            pageHelp.parent.Insert(0, eyeMark); // before the question mark, for Tab and the controller too; MoveHelpAlong moves both
            SetSceneBare(false);
        }

        private void SetSceneBare(bool bare)
        {
            if (eyeMark == null) return;
            if (bare)
            {
                hoverBox?.Hide();
                HideEquipmentTooltip();
                CloseFishingMenu();
            }
            skillDetailHost.EnableInClassList("skill-detail-host--bare", bare);
            pageHelp.EnableInClassList("help-mark--bare", bare);
            eyeMark.EnableInClassList("eye-mark--bare", bare);
            eyeGlyph.Closed = bare;
            eyeMark.tooltip = bare ? "Bring the page back" : "Hide the page and look at the picture";
            MoveHelpAlong();
        }
    }

    /// <summary>An open eye in the gold of the question marks, or a dark one that is crossed out.</summary>
    public sealed class EyeGlyph : VisualElement
    {
        private static readonly Color Gold = new Color32(255, 214, 122, 255), Dark = new Color32(30, 9, 2, 255), Shine = new Color32(238, 178, 78, 255);
        private bool closed;

        public bool Closed { get => closed; set { closed = value; MarkDirtyRepaint(); } }

        public EyeGlyph()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("eye-glyph");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            float w = box.width, h = box.height;
            if (w < 4f || h < 4f) return;
            var pen = context.painter2D;
            Vector2 At(float x, float y) => box.position + new Vector2(x * w, y * h);
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            pen.strokeColor = closed ? Dark : Gold; // closed it lies on a golden button
            pen.fillColor = pen.strokeColor;
            pen.lineWidth = w * .1f;
            pen.BeginPath();
            pen.MoveTo(At(.05f, .5f));
            pen.BezierCurveTo(At(.27f, .02f), At(.73f, .02f), At(.95f, .5f));
            pen.BezierCurveTo(At(.73f, .98f), At(.27f, .98f), At(.05f, .5f));
            pen.ClosePath();
            pen.Stroke();
            pen.BeginPath();
            pen.Arc(At(.5f, .5f), w * .16f, 0f, 360f);
            pen.Fill();
            if (!closed) return;
            foreach (var (colour, width) in new[] { (Shine, .3f), (Dark, .1f) })
            {
                pen.strokeColor = colour;
                pen.lineWidth = w * width;
                pen.BeginPath();
                pen.MoveTo(At(.16f, .98f));
                pen.LineTo(At(.84f, .02f));
                pen.Stroke();
            }
        }
    }
}
