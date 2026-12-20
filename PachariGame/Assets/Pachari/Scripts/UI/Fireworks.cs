using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// About six seconds of fireworks in one colour, drawn as small squares over the whole screen, beside the middle
    /// where the card is. Nothing flashes over the whole screen. Draws only while it runs, then rests.
    /// </summary>
    public sealed class Fireworks : VisualElement
    {
        public const float Seconds = 6.2f;
        private const int Rockets = 13, Stars = 34, Inner = 14;
        private const float RiseSeconds = .55f, BurstSeconds = 1.5f;
        private const long StepMs = 33;

        private readonly IVisualElementScheduledItem timer;
        private readonly List<(Rect box, Color colour)> squares = new(512);
        private float started;
        private Color colour = Color.white;
        private int show;

        public bool IsRunning { get; private set; }

        public Fireworks()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("fireworks");
            generateVisualContent += Draw;
            timer = schedule.Execute(Step).Every(StepMs);
            timer.Pause();
        }

        public void Begin(Color main, int seed)
        {
            colour = main;
            show = seed;
            started = Time.unscaledTime;
            IsRunning = true;
            timer.Resume();
            MarkDirtyRepaint();
        }

        public void End()
        {
            IsRunning = false;
            timer.Pause();
            MarkDirtyRepaint(); // clears the last squares
        }

        private void Step()
        {
            if (Time.unscaledTime - started >= Seconds) End();
            else MarkDirtyRepaint();
        }

        /// <summary>When a rocket starts: the first at once, the last early enough to burn out in time.</summary>
        internal static float StartOf(int rocket) => rocket * (Seconds - RiseSeconds - BurstSeconds) / (Rockets - 1);

        internal static void Fill(Rect box, float t, Color main, int seed, List<(Rect box, Color colour)> into)
        {
            float cell = Mathf.Max(3f, box.height / 230f);
            for (int r = 0; r < Rockets; r++)
            {
                float age = t - StartOf(r);
                if (age < 0f || age > RiseSeconds + BurstSeconds) continue;
                int id = seed * 31 + r;
                // Left and right in turn, clear of the card in the middle.
                float side = .05f + .23f * SceneLife.Chance(id, 1, 0);
                float x = box.x + box.width * (r % 2 == 0 ? side : 1f - side);
                float top = box.y + box.height * (.14f + .3f * SceneLife.Chance(id, 2, 0));
                var hue = Color.Lerp(main, r % 3 == 1 ? new Color(1f, .86f, .5f) : Color.white, r % 3 == 0 ? 0f : r % 3 == 1 ? .55f : .25f);
                if (age < RiseSeconds)
                {
                    float up = 1f - Mathf.Pow(1f - age / RiseSeconds, 2f);
                    float y = Mathf.Lerp(box.yMax, top, up);
                    for (int k = 0; k < 4; k++) Add(into, x + Mathf.Sin(age * 30f + k) * cell * .4f, y + k * cell * 2.2f, cell * (1f - k * .15f), hue, .8f - k * .2f);
                    continue;
                }
                float u = (age - RiseSeconds) / BurstSeconds, spread = 1f - Mathf.Pow(1f - u, 3f);
                float size = box.height * (.15f + .07f * SceneLife.Chance(id, 3, 0));
                for (int s = 0; s < Stars + Inner; s++)
                {
                    // An outer ring that trails behind itself, and a small golden heart.
                    bool inner = s >= Stars;
                    int of = inner ? Inner : Stars;
                    float angle = (s + SceneLife.Chance(id, 4, s)) * 2f * Mathf.PI / of, far = size * (inner ? .4f : .7f + .3f * SceneLife.Chance(id, 5, s)) * spread;
                    float sx = x + Mathf.Cos(angle) * far, sy = top + Mathf.Sin(angle) * far + size * .5f * u * u;
                    float alpha = Mathf.Clamp01((1f - u) * 1.6f) * (u > .5f ? .6f + .4f * Mathf.Sin(age * 22f + s * 2.1f) : 1f);
                    var tone = Color.Lerp(Color.white, inner ? new Color(1f, .84f, .46f) : hue, Mathf.Clamp01(u * 8f));
                    Add(into, sx, sy, cell * (1.6f - .8f * u), tone, alpha);
                    if (!inner) Add(into, x + Mathf.Cos(angle) * far * .88f, top + Mathf.Sin(angle) * far * .88f + size * .45f * u * u, cell * (1.1f - .6f * u), tone, alpha * .45f);
                }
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
            squares.Clear();
            Fill(contentRect, Time.unscaledTime - started, colour, show, squares);
            SceneLife.DrawSquares(context, squares);
        }
    }
}
