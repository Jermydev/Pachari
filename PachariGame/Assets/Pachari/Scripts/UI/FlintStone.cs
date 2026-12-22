using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A flint above a few sticks, inside a page of the story. Each press strikes it: sparks fly down to the wood, and only the last time they stay and a
    /// small flame grows. All of it is drawn here. With the effects switched off nothing moves, but it burns all the same.
    /// </summary>
    public sealed class FlintStone : Button
    {
        private const float SparkSeconds = .5f, FlameSeconds = 1.1f;
        private const long Frame = 33;
        private static readonly Color Stone = new Color32(92, 96, 108, 255), Light = new Color32(146, 152, 164, 255), Dark = new Color32(54, 56, 66, 255),
            Wood = new Color32(158, 104, 58, 255), Bark = new Color32(112, 70, 40, 255), Hot = new Color32(255, 232, 160, 255), Glow = new Color32(240, 140, 50, 255), Ember = new Color32(176, 66, 26, 255);

        private readonly VisualElement drawing = new() { pickingMode = PickingMode.Ignore };
        private readonly List<(Vector2 way, float size)> sparks = new();
        private readonly System.Random dice = new();
        private IVisualElementScheduledItem ticker;
        private float sparkAge = 9f, flameAge = -1f;

        public int Struck { get; private set; }
        public bool Burns => Struck >= StoryFlints.Strikes;
        /// <summary>It was struck and does not burn yet.</summary>
        public event Action Sparked;
        /// <summary>The last spark has caught.</summary>
        public event Action Caught;
        /// <summary>The flame is as large as it gets.</summary>
        public event Action Burning;

        public FlintStone()
        {
            name = "flint";
            AddToClassList("flint");
            drawing.AddToClassList("flint__drawing");
            drawing.generateVisualContent += Draw;
            Add(drawing);
            clicked += Press;
        }

        /// <summary>A press by hand. One key can come in as two events, and nobody strikes that fast.</summary>
        public void Press()
        {
            if (Time.unscaledTime - pressedAt < .12f) return;
            pressedAt = Time.unscaledTime;
            Strike();
        }
        private float pressedAt = float.MinValue;

        public void Strike()
        {
            if (Burns) return;
            Struck++;
            sparks.Clear();
            for (int i = 0; i < 9; i++) sparks.Add((new Vector2(-.34f + .6f * (float)dice.NextDouble(), .4f + .6f * (float)dice.NextDouble()), .6f + .6f * (float)dice.NextDouble()));
            sparkAge = 0f;
            (Burns ? Caught : Sparked)?.Invoke();
            if (Burns) flameAge = 0f;
            if (!GameSettings.ScreenEffects)
            {
                (sparkAge, flameAge) = (9f, Burns ? FlameSeconds : -1f);
                drawing.MarkDirtyRepaint();
                if (Burns) schedule.Execute(() => Burning?.Invoke()).StartingIn(300);
                return;
            }
            ticker ??= schedule.Execute(Tick).Every(Frame);
            ticker.Resume();
        }

        private void Tick(TimerState time)
        {
            float seconds = Mathf.Min(.1f, time.deltaTime / 1000f);
            sparkAge += seconds;
            drawing.MarkDirtyRepaint();
            if (flameAge < 0f) { if (sparkAge > SparkSeconds) ticker.Pause(); return; }
            bool grew = flameAge >= FlameSeconds;
            flameAge += seconds;
            if (!grew && flameAge >= FlameSeconds) Burning?.Invoke();
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = drawing.contentRect;
            if (!(box.width > 0f)) return;
            var pen = context.painter2D;
            float unit = Mathf.Min(box.width / 1.5f, box.height);
            var middle = new Vector2(box.center.x, box.yMin);
            Vector2 At(float x, float y) => middle + new Vector2(x * unit, y * unit);
            void Shape(Color color, params Vector2[] points)
            {
                pen.fillColor = color;
                pen.BeginPath();
                pen.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) pen.LineTo(points[i]);
                pen.ClosePath();
                pen.Fill();
            }
            void Stick(Color color, float x0, float y0, float x1, float y1)
            {
                pen.lineCap = LineCap.Round;
                pen.strokeColor = color;
                pen.lineWidth = unit * .07f;
                pen.BeginPath();
                pen.MoveTo(At(x0, y0));
                pen.LineTo(At(x1, y1));
                pen.Stroke();
            }

            Stick(Bark, -.34f, .93f, .22f, .8f);
            Stick(Bark, .34f, .93f, -.2f, .8f);
            if (flameAge > 0f) Flame(pen, At, unit);
            Stick(Wood, -.26f, .95f, .3f, .9f);
            // The stone lifts a little when it is struck, and stays away from the flame.
            float kick = sparkAge < .12f ? Mathf.Sin(sparkAge / .12f * Mathf.PI) * .05f : 0f, up = flameAge > 0f ? Mathf.Clamp01(flameAge / .4f) : 0f;
            if (up < 1f)
            {
                float x = .1f + kick + up * .2f, y = .06f - kick - up * .05f, seen = 1f - up;
                Color Seen(Color color) { color.a *= seen; return color; }
                Shape(Seen(Stone), At(x - .2f, y + .1f), At(x - .02f, y), At(x + .2f, y + .05f), At(x + .24f, y + .2f), At(x + .06f, y + .32f), At(x - .16f, y + .26f));
                Shape(Seen(Light), At(x - .2f, y + .1f), At(x - .02f, y), At(x + .03f, y + .13f));
                Shape(Seen(Dark), At(x + .03f, y + .13f), At(x + .24f, y + .2f), At(x + .06f, y + .32f), At(x - .16f, y + .26f));
            }
            if (sparkAge >= SparkSeconds) return;
            float part = sparkAge / SparkSeconds;
            foreach (var (way, size) in sparks)
            {
                var color = Color.Lerp(Hot, Ember, part);
                color.a = 1f - part * part;
                pen.fillColor = color;
                pen.BeginPath();
                pen.Arc(At(.02f + way.x * part, .34f + way.y * part * (.4f + .6f * part)), unit * .02f * size * (1.4f - part), 0f, 360f);
                pen.Fill();
            }
        }

        private void Flame(Painter2D pen, Func<float, float, Vector2> at, float unit)
        {
            float grown = Mathf.SmoothStep(0f, 1f, flameAge / FlameSeconds);
            void Tongue(Color color, float width, float height, float speed)
            {
                float lean = Mathf.Sin(flameAge * speed) * .03f, high = height * grown * (1f + .06f * Mathf.Sin(flameAge * speed * 1.7f)), wide = width * (.4f + .6f * grown);
                pen.fillColor = color;
                pen.BeginPath();
                pen.MoveTo(at(-wide, .84f));
                pen.BezierCurveTo(at(-wide * 1.1f, .84f - high * .45f), at(lean - wide * .2f, .84f - high * .6f), at(lean, .84f - high));
                pen.BezierCurveTo(at(lean + wide * .3f, .84f - high * .6f), at(wide * 1.1f, .84f - high * .45f), at(wide, .84f));
                pen.BezierCurveTo(at(wide * .6f, .93f), at(-wide * .6f, .93f), at(-wide, .84f));
                pen.Fill();
            }
            Tongue(Ember, .2f, .72f, 7f);
            Tongue(Glow, .145f, .54f, 9f);
            Tongue(Hot, .08f, .32f, 11f);
        }
    }
}
