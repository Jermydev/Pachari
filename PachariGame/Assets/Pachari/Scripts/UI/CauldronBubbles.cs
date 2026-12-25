using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A cauldron that brews: bubbles grow on its brew and burst, some let go and climb into the steam. Lies over the painted cauldron.
    /// Where each bubble is follows from the time alone. It costs nothing while the cauldron stands idle, the page is closed, the window
    /// is in the background, or "Screen effects" or "Background motion" is off.
    /// </summary>
    public sealed class CauldronBubbles : VisualElement
    {
        /// <summary>A bubble in parts of the picture's side. "Burst" runs from 0 to 1 while it is gone and only its ring is left.</summary>
        public readonly struct Bubble
        {
            public readonly Vector2 At; public readonly float Radius, Burst; public readonly bool Flies;
            public Bubble(Vector2 at, float radius, float burst, bool flies) { At = at; Radius = radius; Burst = burst; Flies = flies; }
        }

        // The brew inside the rim of the painted cauldron, seen from the side.
        public static readonly Vector2 Middle = new(.5f, .272f), Reach = new(.235f, .026f);
        public const int Slots = 8;
        private const long StepMs = 50, LookMs = 300;
        private static readonly Color Rim = new(.84f, 1f, .45f), Skin = new(.5f, .85f, .12f), Shine = new(1f, 1f, .92f), Deep = new(.12f, .3f, .02f);

        private readonly IVisualElementScheduledItem step;
        private readonly List<Bubble> bubbles = new(Slots);
        private readonly int seed;
        private bool brews;
        private float time;

        /// <summary>Something moves now.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>The cauldron is on the fire.</summary>
        public bool Brews { get => brews; set { if (brews == value) return; brews = value; Look(); } }

        public CauldronBubbles(int seed)
        {
            this.seed = seed;
            name = "cauldron-bubbles";
            pickingMode = PickingMode.Ignore;
            AddToClassList("cauldron__bubbles");
            generateVisualContent += Draw;
            step = schedule.Execute(() => { time = Time.unscaledTime; MarkDirtyRepaint(); }).Every(StepMs);
            step.Pause();
            schedule.Execute(Look).Every(LookMs);
        }

        private void Look()
        {
            bool shown = brews && SceneLife.IsWanted, move = shown && !GameInBackground && LivelyTouches.IsShown(this);
            if (visible != shown) visible = shown;
            if (move == IsMoving) return;
            IsMoving = move;
            if (move) step.Resume(); else step.Pause();
            MarkDirtyRepaint();
        }

        private static bool GameInBackground => Pachari.Game.GameSettings.InBackground;

        /// <summary>All bubbles of a cauldron at this moment.</summary>
        public static void Fill(float seconds, int seed, List<Bubble> into)
        {
            into.Clear();
            for (int i = 0; i < Slots; i++)
            {
                int own = seed * 31 + i;
                float life = 1.3f + 1.2f * SceneLife.Chance(own, 1, 131), turn = seconds / life + SceneLife.Chance(own, 2, 131);
                int round = Mathf.FloorToInt(turn);
                float u = turn - round, angle = SceneLife.Chance(own, 3, round) * 2f * Mathf.PI, far = Mathf.Sqrt(SceneLife.Chance(own, 4, round));
                var at = Middle + new Vector2(Mathf.Cos(angle) * Reach.x, Mathf.Sin(angle) * Reach.y) * far;
                bool flies = SceneLife.Chance(own, 5, round) > .62f;
                float size = (flies ? .017f : .024f) + .016f * SceneLife.Chance(own, 6, round), grown = Mathf.SmoothStep(.15f, 1f, Mathf.Clamp01(u / .45f)), burst = Mathf.Clamp01((u - .84f) / .16f);
                if (flies)
                {
                    float up = Mathf.Clamp01((u - .4f) / .6f);
                    at += new Vector2(Mathf.Sin(seconds * 2.6f + own) * .014f * up, -up * (.12f + .07f * SceneLife.Chance(own, 7, round)));
                }
                into.Add(new Bubble(at, size * grown, burst, flies && u > .4f));
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            if (!IsMoving) return;
            var box = contentRect;
            float side = Mathf.Min(box.width, box.height); // the picture is square and fits inside
            if (side < 16f) return;
            Vector2 corner = box.center - new Vector2(side, side) / 2f;
            Fill(time, seed, bubbles);
            var pen = context.painter2D;
            foreach (var bubble in bubbles)
            {
                Vector2 at = corner + bubble.At * side;
                float r = bubble.Radius * side;
                if (r < .5f) continue;
                if (bubble.Burst > 0f)
                {
                    // It is gone: a ring that widens, and four drops.
                    float wide = r * (1f + 1.1f * bubble.Burst), left = 1f - bubble.Burst;
                    pen.strokeColor = new Color(Rim.r, Rim.g, Rim.b, .8f * left);
                    pen.lineWidth = Mathf.Max(.8f, r * .28f * left);
                    pen.BeginPath();
                    for (int k = 0; k <= 16; k++)
                    {
                        float angle = k * Mathf.PI / 8f;
                        var spot = at + new Vector2(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * wide * (bubble.Flies ? 1f : .4f));
                        if (k == 0) pen.MoveTo(spot); else pen.LineTo(spot);
                    }
                    pen.Stroke();
                    continue;
                }
                Disc(pen, at + new Vector2(0f, r * .12f), r * 1.12f, new Color(Deep.r, Deep.g, Deep.b, .55f));
                Disc(pen, at, r, new Color(Rim.r, Rim.g, Rim.b, .95f));
                Disc(pen, at + new Vector2(r * .08f, r * .1f), r * .76f, new Color(Skin.r, Skin.g, Skin.b, 1f));
                Disc(pen, at - new Vector2(r * .3f, r * .34f), Mathf.Max(.5f, r * .26f), new Color(Shine.r, Shine.g, Shine.b, .95f));
            }
        }

        private static void Disc(Painter2D pen, Vector2 at, float radius, Color colour)
        {
            pen.fillColor = colour;
            pen.BeginPath();
            pen.Arc(at, radius, 0f, 360f);
            pen.Fill();
        }
    }
}
