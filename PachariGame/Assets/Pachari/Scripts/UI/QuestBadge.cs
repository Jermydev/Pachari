using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The small mark that says that somebody has a quest here: a little scroll on dark wood. When something can be handed in or claimed, it is gold with a
    /// tick. It stands still, and it is drawn here, so that it is sharp at every size.
    /// </summary>
    public sealed class QuestBadge : VisualElement
    {
        private static readonly Color Ink = new Color32(70, 38, 14, 255), Paper = new Color32(246, 226, 178, 255), Edge = new Color32(206, 150, 66, 255);
        private QuestMark mark;

        public QuestBadge()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("quest-badge");
            generateVisualContent += Draw;
            style.display = DisplayStyle.None;
        }

        public QuestMark Mark
        {
            get => mark;
            set
            {
                if (mark == value) return;
                mark = value;
                style.display = mark == QuestMark.None ? DisplayStyle.None : DisplayStyle.Flex;
                EnableInClassList("quest-badge--ready", mark == QuestMark.Ready);
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (mark == QuestMark.None || box.width <= 0) return;
            var pen = context.painter2D;
            Vector2 At(float x, float y) => new(box.x + x * box.width, box.y + y * box.height);
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            if (mark == QuestMark.Ready)
            {
                pen.strokeColor = Ink;
                pen.lineWidth = Mathf.Max(2f, box.width * .16f);
                pen.BeginPath();
                pen.MoveTo(At(.22f, .54f));
                pen.LineTo(At(.42f, .74f));
                pen.LineTo(At(.78f, .28f));
                pen.Stroke();
                return;
            }
            // A sheet with a rolled edge above and below, and two lines of writing.
            pen.fillColor = Paper;
            pen.BeginPath();
            pen.MoveTo(At(.27f, .2f));
            pen.LineTo(At(.73f, .2f));
            pen.LineTo(At(.73f, .8f));
            pen.LineTo(At(.27f, .8f));
            pen.ClosePath();
            pen.Fill();
            pen.strokeColor = Edge;
            pen.lineWidth = Mathf.Max(1.5f, box.width * .13f);
            foreach (float y in new[] { .2f, .8f })
            {
                pen.BeginPath();
                pen.MoveTo(At(.2f, y));
                pen.LineTo(At(.8f, y));
                pen.Stroke();
            }
            pen.strokeColor = Ink;
            pen.lineWidth = Mathf.Max(1f, box.width * .07f);
            foreach (float y in new[] { .43f, .58f })
            {
                pen.BeginPath();
                pen.MoveTo(At(.37f, y));
                pen.LineTo(At(.63f, y));
                pen.Stroke();
            }
        }
    }
}
