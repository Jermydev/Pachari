using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A house was rebuilt: a little dust at its walls, the old picture fades away over the new one, and its outline shines once and goes out. The new picture
    /// itself stands there from the first moment; this only lies over it, takes no clicks, and rests when it is done. Needs "Screen effects".
    /// </summary>
    public sealed class TownRepairFx : VisualElement
    {
        public const float Seconds = 1.3f;
        private const float OldGone = .45f, ShineFrom = .15f, ShineSeconds = .9f;
        private const int Puffs = 44, Sparks = 12;
        private const long FrameMs = 33;
        private static readonly Color Dust = new(.86f, .76f, .60f), Gold = new(1f, .85f, .48f);

        private readonly VisualElement old = Part(), shine = Part();
        private readonly VisualElement dust = Part();
        private readonly List<(Rect box, Color colour)> squares = new(Puffs + Sparks);
        private readonly IVisualElementScheduledItem timer;
        private float started;
        private Rect body; // in parts of this element
        private int show;

        public bool IsRunning { get; private set; }

        public TownRepairFx()
        {
            name = "town-repair";
            pickingMode = PickingMode.Ignore;
            AddToClassList("town-outlines");
            foreach (var part in new[] { old, shine }) { part.AddToClassList("town-outline"); Add(part); }
            dust.AddToClassList("town-outlines");
            dust.generateVisualContent += Draw;
            Add(dust);
            style.display = DisplayStyle.None;
            timer = schedule.Execute(Step).Every(FrameMs);
            timer.Pause();
        }

        private static VisualElement Part() => new() { pickingMode = PickingMode.Ignore };

        /// <param name="before">The picture that stood there, at its place in parts of the ground.</param>
        /// <param name="outline">The outline of the new picture, at its place.</param>
        /// <param name="house">The new house itself without its shadow.</param>
        public void Begin(Texture2D before, Rect beforeAt, Texture2D outline, Rect outlineAt, Rect house)
        {
            Show(old, before, beforeAt);
            Show(shine, outline, outlineAt);
            shine.style.unityBackgroundImageTintColor = Gold;
            body = house;
            show++;
            started = Time.unscaledTime;
            IsRunning = true;
            style.display = DisplayStyle.Flex;
            Look(0f);
            timer.Resume();
        }

        public void End()
        {
            if (!IsRunning) return;
            IsRunning = false;
            timer.Pause();
            style.display = DisplayStyle.None;
            old.style.backgroundImage = shine.style.backgroundImage = StyleKeyword.Null;
        }

        private static void Show(VisualElement part, Texture2D picture, Rect at)
        {
            part.style.backgroundImage = picture;
            part.style.left = Length.Percent(at.x * 100f);
            part.style.top = Length.Percent(at.y * 100f);
            part.style.width = Length.Percent(at.width * 100f);
            part.style.height = Length.Percent(at.height * 100f);
        }

        private void Step()
        {
            float age = Time.unscaledTime - started;
            if (age >= Seconds) End();
            else Look(age);
        }

        private void Look(float age)
        {
            old.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, age / OldGone);
            shine.style.opacity = Mathf.Sin(Mathf.PI * Mathf.Sqrt(Mathf.Clamp01((age - ShineFrom) / ShineSeconds))); // up quickly, out slowly
            dust.MarkDirtyRepaint();
        }

        /// <summary>The dust and the sparks at a moment, for a house in this box.</summary>
        internal static void Fill(Rect house, float age, int seed, List<(Rect box, Color colour)> into)
        {
            float cell = Mathf.Max(2f, house.width / 60f);
            for (int i = 0; i < Puffs; i++)
            {
                float late = .22f * SceneLife.Chance(seed, 1, i), u = (age - late) / (Seconds - .25f);
                if (u <= 0f || u >= 1f) continue;
                float along = SceneLife.Chance(seed, 2, i), aside = along * 2f - 1f, out_ = 1f - (1f - u) * (1f - u);
                float x = house.x + along * house.width + aside * house.width * .12f * out_;
                float y = house.yMax - house.height * (.02f + .10f * SceneLife.Chance(seed, 3, i)) - house.height * .16f * out_ * (.4f + .6f * SceneLife.Chance(seed, 4, i));
                float size = cell * (1.3f + 2f * out_) * (.7f + .6f * SceneLife.Chance(seed, 5, i));
                Add(into, x, y, size, Dust, .5f * Mathf.Min(1f, u * 6f) * (1f - u));
            }
            for (int i = 0; i < Sparks; i++)
            {
                float u = (age - .2f - .25f * SceneLife.Chance(seed, 6, i)) / .8f;
                if (u <= 0f || u >= 1f) continue;
                float x = house.x + house.width * SceneLife.Chance(seed, 7, i), y = house.y + house.height * (.75f * SceneLife.Chance(seed, 8, i) + .2f - .2f * u);
                Add(into, x, y, cell * 1.1f, Gold, .8f * Mathf.Sin(Mathf.PI * u));
            }
        }

        private static void Add(List<(Rect, Color)> into, float x, float y, float size, Color colour, float alpha)
        {
            colour.a = Mathf.Clamp01(alpha);
            into.Add((new Rect(x - size / 2f, y - size / 2f, size, size), colour));
        }

        private void Draw(MeshGenerationContext context)
        {
            if (!IsRunning) return;
            var whole = dust.contentRect;
            squares.Clear();
            Fill(new Rect(body.x * whole.width, body.y * whole.height, body.width * whole.width, body.height * whole.height), Time.unscaledTime - started, show, squares);
            SceneLife.DrawSquares(context, squares);
        }
    }
}
