using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Small life over a picture: leaves that fall, sparks, steam, ripples, lamps that flicker (see SceneLifeBook). Lies
    /// inside the element whose background is the picture, finds out by itself which picture that is, and draws little
    /// squares the size of the picture's own pixels.
    ///
    /// The big pictures move themselves as well (LivingPicture): this shows their living form and draws the small things over it.
    ///
    /// It costs next to nothing: one mesh of a few dozen squares and one drawn picture, twenty times a second, and only while it is on the
    /// screen, the window is in front, and "Screen effects" and "Background motion" are on. Nothing is kept about the
    /// single leaf: where it is follows from the time alone.
    /// </summary>
    public sealed class SceneLife : VisualElement
    {
        private const long StepMs = 50, LookMs = 250;
        /// <summary>Never more moving things than this in one picture.</summary>
        public const int Most = 64;
        private const int GlowSides = 20, GlowRings = 4, RippleDots = 14, PuffDots = 7;

        private readonly IVisualElementScheduledItem step, look;
        private IReadOnlyList<LifeSpot> spots = Array.Empty<LifeSpot>();
        private Texture2D picture;
        private LivingPicture living;
        private bool isLiving; // the living picture lies over the still one
        private float time, last;
        private readonly List<(Rect box, Color colour)> squares = new(256);

        /// <summary>Something moves now.</summary>
        public bool IsMoving { get; private set; }

        public SceneLife()
        {
            name = "scene-life";
            pickingMode = PickingMode.Ignore;
            AddToClassList("scene-life");
            generateVisualContent += Draw;
            step = schedule.Execute(Step).Every(StepMs);
            step.Pause();
            look = schedule.Execute(Look).Every(LookMs);
            RegisterCallback<DetachFromPanelEvent>(_ => Still());
        }

        public static bool IsWanted => GameSettings.ScreenEffects && GameSettings.BackgroundMotion;

        /// <summary>Looks at the picture again at once, for somebody who just changed it.</summary>
        public void Look()
        {
            var now = parent == null ? null : parent.resolvedStyle.backgroundImage.texture;
            if (now != picture)
            {
                Still();
                picture = now;
                spots = SceneLifeBook.For(now != null ? now.name : null);
                MarkDirtyRepaint();
            }
            bool shown = IsWanted && (spots.Count > 0 || picture != null && LivingScenes.For(picture.name) != null);
            // Switched off: gone at once. Window behind another one: it only stands still.
            if (visible != shown) visible = shown;
            bool seen = shown && LivelyTouches.IsShown(this);
            if (!seen) Still();
            else if (living == null || !living.IsWhole) Live();
            bool move = seen && !GameSettings.InBackground;
            if (move == IsMoving) return;
            IsMoving = move;
            if (move) { last = Time.unscaledTime; step.Resume(); }
            else step.Pause();
        }

        // The picture's living form takes memory, so it is there only while somebody can see it.
        private void Live()
        {
            if (living?.Image != null) Still(); // the graphics card lost it, and its mask with it
            living ??= LivingPicture.For(picture);
            isLiving = false;
            Show();
        }

        // Its mask is unpacked first; until then the still picture is seen.
        private void Show()
        {
            if (living?.Draw(time) != true || isLiving) return;
            isLiving = true;
            style.backgroundImage = Background.FromRenderTexture(living.Image);
            if (living.HasHoles && parent != null) parent.style.unityBackgroundImageTintColor = Color.clear; // the still lantern must not be seen under the one that swings
        }

        private void Still()
        {
            if (living == null) return;
            style.backgroundImage = StyleKeyword.Null;
            if (living.HasHoles && parent != null) parent.style.unityBackgroundImageTintColor = StyleKeyword.Null;
            living.Dispose();
            living = null;
            isLiving = false;
        }

        private void Step()
        {
            float now = Time.unscaledTime;
            time += Mathf.Min(now - last, .2f);
            last = now;
            Show();
            MarkDirtyRepaint();
        }

        /// <summary>Where a picture that fills the box and is cut off at the sides (scale and crop) really lies.</summary>
        public static Rect Cropped(Rect box, float width, float height)
        {
            if (width <= 0f || height <= 0f) return box;
            float scale = Mathf.Max(box.width / width, box.height / height);
            var size = new Vector2(width, height) * scale;
            return new Rect(box.center - size / 2f, size);
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (picture == null || spots.Count == 0 || box.width < 8f || box.height < 8f) return;
            var whole = Cropped(box, picture.width, picture.height);
            squares.Clear();
            for (int i = 0; i < spots.Count && living?.HasLights != true; i++) // a living picture has its light in itself
                if (spots[i].Kind == LifeKind.Glow) DrawGlow(context, spots[i], whole, i, time);
            Fill(spots, whole, time, squares);
            int kept = 0;
            for (int i = 0; i < squares.Count; i++) if (squares[i].box.Overlaps(box)) squares[kept++] = squares[i];
            squares.RemoveRange(kept, squares.Count - kept);
            DrawSquares(context, squares);
        }

        /// <summary>Draws all squares as one mesh.</summary>
        internal static void DrawSquares(MeshGenerationContext context, List<(Rect box, Color colour)> squares)
        {
            if (squares.Count == 0) return;
            var mesh = context.Allocate(squares.Count * 4, squares.Count * 6);
            foreach (var (square, colour) in squares)
            {
                Color32 tint = colour;
                mesh.SetNextVertex(At(square.xMin, square.yMax, tint));
                mesh.SetNextVertex(At(square.xMin, square.yMin, tint));
                mesh.SetNextVertex(At(square.xMax, square.yMin, tint));
                mesh.SetNextVertex(At(square.xMax, square.yMax, tint));
            }
            for (int i = 0; i < squares.Count; i++)
            {
                ushort first = (ushort)(i * 4);
                mesh.SetNextIndex(first); mesh.SetNextIndex((ushort)(first + 1)); mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex(first); mesh.SetNextIndex((ushort)(first + 2)); mesh.SetNextIndex((ushort)(first + 3));
            }
        }

        private static Vertex At(float x, float y, Color32 tint) => new() { position = new Vector3(x, y, Vertex.nearZ), tint = tint };

        // A lamp or a fire: a soft round light that breathes a little, never quite the same twice.
        private static void DrawGlow(MeshGenerationContext context, LifeSpot spot, Rect whole, int seed, float t)
        {
            float flicker = .8f + .12f * Mathf.Sin(t * 2.3f + seed) + .08f * Mathf.Sin(t * 7.1f + seed * 2.7f);
            var centre = new Vector2(whole.x + spot.Area.x * whole.width, whole.y + spot.Area.y * whole.height);
            float radius = spot.Area.width * whole.height * (.94f + .06f * flicker);
            var colour = spot.Colour;
            colour.a = .2f * flicker;
            var mesh = context.Allocate(GlowSides * GlowRings + 1, GlowSides * 3 + GlowSides * (GlowRings - 1) * 6);
            mesh.SetNextVertex(At(centre.x, centre.y, colour));
            for (int ring = 1; ring <= GlowRings; ring++)
            {
                // Fades quickly at first and very slowly at the end: no edge can be seen, also on a black wall.
                float far = ring / (float)GlowRings;
                colour.a = .2f * flicker * (1f - far) * (1f - far) * (1f - far);
                for (int i = 0; i < GlowSides; i++)
                {
                    float angle = i * 2f * Mathf.PI / GlowSides;
                    mesh.SetNextVertex(At(centre.x + Mathf.Cos(angle) * radius * far, centre.y + Mathf.Sin(angle) * radius * far, colour));
                }
            }
            for (int i = 0; i < GlowSides; i++)
            {
                int next = (i + 1) % GlowSides;
                mesh.SetNextIndex(0); mesh.SetNextIndex((ushort)(i + 1)); mesh.SetNextIndex((ushort)(next + 1));
                for (int ring = 0; ring < GlowRings - 1; ring++)
                {
                    int inner = 1 + ring * GlowSides, outer = inner + GlowSides;
                    mesh.SetNextIndex((ushort)(inner + i)); mesh.SetNextIndex((ushort)(outer + i)); mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + i)); mesh.SetNextIndex((ushort)(outer + next)); mesh.SetNextIndex((ushort)(inner + next));
                }
            }
        }

        /// <summary>A number from 0 to 1 that only depends on these three.</summary>
        internal static float Chance(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + c * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Every square of everything that moves at this moment.</summary>
        internal static void Fill(IReadOnlyList<LifeSpot> spots, Rect whole, float t, List<(Rect box, Color colour)> into)
        {
            float cell = Mathf.Max(1.4f, whole.height / 300f); // about one painted pixel
            int made = 0;
            for (int s = 0; s < spots.Count; s++)
            {
                var spot = spots[s];
                if (spot.Kind == LifeKind.Glow) continue;
                var area = new Rect(whole.x + spot.Area.x * whole.width, whole.y + spot.Area.y * whole.height, spot.Area.width * whole.width, spot.Area.height * whole.height);
                for (int i = 0; i < spot.Count && made < Most; i++, made++)
                {
                    int seed = s * 97 + i * 13 + 5;
                    float life = LifeOf(spot.Kind) * (.75f + .5f * Chance(seed, 1, 0));
                    float turn = t / life + Chance(seed, 2, 0);
                    int round = Mathf.FloorToInt(turn);
                    One(spot, area, cell, whole.height / 300f, seed, round, turn - round, t, into);
                }
            }
        }

        // Seconds from the start of one leaf, spark or ripple to its end.
        private static float LifeOf(LifeKind kind) => kind switch
        {
            LifeKind.Leaf => 11f, LifeKind.Dust => 13f, LifeKind.Firefly => 9f, LifeKind.Spark => 2.6f, LifeKind.Steam => 5f,
            LifeKind.Ripple => 5.5f, LifeKind.Glint => 2.4f, LifeKind.Sparkle => 2.6f, LifeKind.Bubble => 6f, _ => 5f
        };

        // u runs from 0 to 1 over a life. Everything comes and goes softly, nothing blinks.
        // A square is never smaller than a cell, so it can be seen on a small card; how far a ring or a dash reaches goes by the picture's own pixel, so it stays on its water.
        private static void One(LifeSpot spot, Rect area, float cell, float pixel, int seed, int round, float u, float t, List<(Rect, Color)> into)
        {
            float a = Chance(seed, 3, round), b = Chance(seed, 4, round), c = Chance(seed, 5, round);
            float x = area.x + a * area.width, y = area.y + b * area.height;
            float soft = Mathf.Sin(Mathf.PI * u);
            var colour = spot.Colour;

            void Square(float cx, float cy, float w, float h, float alpha)
            {
                colour.a = Mathf.Clamp01(alpha);
                into.Add((new Rect(cx - w / 2f, cy - h / 2f, w, h), colour));
            }

            switch (spot.Kind)
            {
                case LifeKind.Leaf:
                {
                    // Falls over the whole height, rocking; it is thin when it shows its edge.
                    float rock = Mathf.Sin(t * (1.1f + c * .5f) + seed);
                    float fall = area.y + (u + .012f * Mathf.Sin(t * 2.2f + seed)) * area.height;
                    float turned = .35f + .65f * Mathf.Abs(Mathf.Cos(t * (1.4f + c) + seed));
                    float alpha = .7f * Mathf.Min(1f, Mathf.Min(u, 1f - u) * 7f);
                    colour = Color.Lerp(spot.Colour, Color.white, (c - .5f) * .25f);
                    Square(x + rock * cell * 7f + u * cell * 10f, fall, cell * 2.2f, cell * 2.2f * turned, alpha);
                    Square(x + rock * cell * 7f + u * cell * 10f + cell * 1.6f, fall + cell * turned, cell * 1.2f, cell * 1.2f * turned, alpha);
                    break;
                }
                case LifeKind.Dust:
                    Square(x + Mathf.Sin(t * .4f + seed) * cell * 6f + u * cell * 8f, y - u * cell * 9f, cell, cell, .34f * soft);
                    break;
                case LifeKind.Firefly:
                {
                    float fx = x + Mathf.Sin(t * .7f + seed) * cell * 9f + Mathf.Sin(t * 1.3f + c * 6f) * cell * 4f;
                    float fy = y + Mathf.Sin(t * .9f + c * 6f) * cell * 7f;
                    float pulse = soft * (.35f + .65f * Mathf.Pow(.5f + .5f * Mathf.Sin(t * 1.7f + c * 6f), 2f));
                    Square(fx, fy, cell * 4.2f, cell * 1.4f, .16f * pulse); // a small cross of light
                    Square(fx, fy, cell * 1.4f, cell * 4.2f, .16f * pulse);
                    Square(fx, fy, cell * 1.4f, cell * 1.4f, .9f * pulse);
                    break;
                }
                case LifeKind.Spark:
                {
                    // Starts low in its area, is quick at first and cools to red.
                    float rise = 1f - (1f - u) * (1f - u);
                    colour = Color.Lerp(new Color(1f, .86f, .5f), new Color(.8f, .2f, .08f), u);
                    Square(x + Mathf.Sin(t * 3f + seed) * cell * 2.5f * u + (c - .5f) * cell * 16f * u, area.yMax - rise * area.height * (.45f + .55f * b), cell * (1.5f - .6f * u), cell * (1.5f - .6f * u), .9f * Mathf.Min(1f, u * 10f) * (1f - u));
                    break;
                }
                case LifeKind.Steam:
                {
                    // A puff of loose pixels that spreads while it rises and drifts to the right.
                    float wide = cell * (1.5f + 6f * u);
                    float sx = x + Mathf.Sin(t * .8f + seed) * cell * 2f * u + u * u * cell * 9f, sy = area.yMax - u * area.height;
                    for (int k = 0; k < PuffDots; k++)
                    {
                        float angle = (k + Chance(seed, 6, k)) * 2f * Mathf.PI / PuffDots + u, far = wide * (.25f + .75f * Chance(seed, 7, k));
                        float size = cell * (1.1f + 1.2f * Chance(seed, 8, k));
                        Square(sx + Mathf.Cos(angle) * far, sy + Mathf.Sin(angle) * far * .7f, size, size, .13f * soft);
                    }
                    break;
                }
                case LifeKind.Ripple:
                {
                    // A flat ring that widens; seen from the side, so it is much wider than high.
                    float wide = pixel * (2f + 13f * u), alpha = .32f * (1f - u) * Mathf.Min(1f, u * 8f), step = wide * 2f * Mathf.PI / RippleDots;
                    for (int k = 0; k < RippleDots; k++)
                    {
                        float angle = (k + .5f) * 2f * Mathf.PI / RippleDots;
                        Square(x + Mathf.Cos(angle) * wide, y + Mathf.Sin(angle) * wide * .3f, Mathf.Max(cell, step * Mathf.Abs(Mathf.Sin(angle))), cell * .8f, alpha);
                    }
                    break;
                }
                case LifeKind.Glint:
                    Square(x, y, Mathf.Max(cell, pixel * (1f + 3f * b * soft)), cell * .9f, .62f * soft * soft);
                    break;
                case LifeKind.Sparkle:
                    // A point of light with four short arms: it shines up and is gone.
                    Square(x, y, cell * (1f + 3f * soft), cell * .8f, .3f * soft * soft);
                    Square(x, y, cell * .8f, cell * (1f + 3f * soft), .3f * soft * soft);
                    Square(x, y, cell * 1.1f, cell * 1.1f, .8f * soft * soft);
                    break;
                case LifeKind.Bubble:
                {
                    float size = cell * (1f + 1.4f * c), by = area.yMax - u * area.height, bx = x + Mathf.Sin(t * 2f + seed) * cell * 1.5f;
                    float alpha = .4f * Mathf.Min(1f, Mathf.Min(u, 1f - u) * 6f);
                    Square(bx, by, size, size, alpha * .5f);
                    Square(bx - size * .25f, by - size * .25f, cell * .7f, cell * .7f, alpha * 1.4f);
                    break;
                }
            }
        }
    }
}
