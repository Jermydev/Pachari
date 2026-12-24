using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The town lives: the light of its fire, lanterns and windows breathes, smoke rises from the chimneys, sparks from the forge, leaves fall, fireflies come out of the
    /// grass, and a few small lights wander about. Everything follows from the houses, so a town in ruins has its fire, a lantern and little else, and a grand one is
    /// full of light.
    ///
    /// Made like SceneLife: one mesh, twenty times a second, only while the town is on the screen and the window in front. Without "Screen effects" or "Background
    /// motion" it is not there at all. The night itself (TownVeil) is not painted again for it.
    /// </summary>
    public sealed class TownLife : VisualElement
    {
        /// <summary>One light that breathes. All in pixels of the ground.</summary>
        internal readonly struct Glow
        {
            public readonly Vector2 At;
            public readonly float Reach, Strength;
            public readonly Color Colour;
            public readonly bool IsFire;
            public readonly string House;
            public Glow(Vector2 at, float reach, float strength, Color colour, bool isFire = false, string house = null) { At = at; Reach = reach; Strength = strength; Colour = colour; IsFire = isFire; House = house; }
        }

        private const long StepMs = 50, LookMs = 500;
        private const int Sides = 14, Puffs = 6;
        private const float PuffSeconds = 7f;
        /// <summary>A house that is just being rebuilt lights up when the dust has settled.</summary>
        private const float LightsUpAfter = 1.1f, LightsUpSeconds = 1.4f;
        internal const int FewFireflies = 8, MostFireflies = 22, FewWanderers = 2, MostWanderers = 6;

        private static readonly Color Lantern = new(1f, .72f, .32f), Window = new(1f, .80f, .42f), Fire = new(1f, .50f, .16f), Violet = new(.70f, .46f, 1f), Green = new(.45f, 1f, .62f),
            Gold = new(1f, .88f, .48f), Pale = new(.62f, .86f, 1f), Smoke = new(.80f, .80f, .86f), Leaf = new(.50f, .60f, .26f), Amber = new(.82f, .5f, .2f), Petal = new(1f, .70f, .82f);

        /// <summary>The grass where fireflies are, away from the doors: at the edge of the forest and between the houses. In pixels of the ground.</summary>
        private static readonly Rect[] Grass =
        {
            Rect.MinMaxRect(60, 380, 420, 560), Rect.MinMaxRect(640, 180, 1000, 420), Rect.MinMaxRect(1880, 200, 2440, 400), Rect.MinMaxRect(180, 1100, 1100, 1300), Rect.MinMaxRect(1450, 1100, 2350, 1300),
        };

        private readonly IVisualElementScheduledItem step, look;
        private readonly List<Glow> glows = new();
        private readonly List<LifeSpot> moving = new();
        private readonly List<Vector2> chimneys = new();
        private readonly List<(Rect box, Color colour)> squares = new(512);
        private Vector2 ground = new(2508, 1408);
        private string newHouse;
        private float time, last, newSince;
        private int wanderers;

        internal IReadOnlyList<Glow> Glows => glows;
        internal IReadOnlyList<LifeSpot> Moving => moving;
        internal int Wanderers => wanderers;
        internal int Chimneys => chimneys.Count;
        internal int Drawn { get; private set; }
        public bool IsMoving { get; private set; }

        public TownLife()
        {
            name = "town-life";
            pickingMode = PickingMode.Ignore;
            AddToClassList("town-ground");
            generateVisualContent += Draw;
            step = schedule.Execute(Step).Every(StepMs);
            step.Pause();
            look = schedule.Execute(Look).Every(LookMs);
        }

        /// <summary>The town as it is now.</summary>
        /// <param name="rebuilt">The house that was just rebuilt while the player looks on, or null.</param>
        public void Show(TownLayout plan, int groundState, Func<string, int> levelOf, int townLevel, string rebuilt)
        {
            ground = new Vector2(plan.Width, plan.Height);
            (newHouse, newSince) = (rebuilt, time);
            glows.Clear();
            moving.Clear();
            chimneys.Clear();
            float grand = Mathf.Clamp01(townLevel / (float)TownNight.MaxLevel);

            // The camp fire on the square, wide and close.
            glows.Add(new Glow(new Vector2(1227, 596), 250f, .20f, Fire, true));
            glows.Add(new Glow(new Vector2(1227, 578), 80f, .30f, Gold, true));
            Moves(LifeKind.Spark, Rect.MinMaxRect(1205, 440, 1250, 580), 9, Fire);

            if (plan.grounds is { Length: > 0 })
            {
                var lamps = plan.grounds[Mathf.Clamp(groundState, 0, plan.grounds.Length - 1)].lamps;
                for (int i = 0; i + 1 < lamps.Length; i += 2) glows.Add(new Glow(new Vector2(lamps[i], lamps[i + 1]), 88f, .34f, Lantern));
            }
            foreach (var house in plan.buildings)
            {
                int level = levelOf(house.id);
                if (house.Get(level) is not { } drawn) continue;
                foreach (var lamp in TownLamps.In(house.id, level))
                {
                    var at = new Vector2(drawn.X + lamp.X / 1000f * drawn.Width, drawn.Y + lamp.Y / 1000f * drawn.Height);
                    switch (lamp.Kind)
                    {
                        case TownLampKind.Lantern: glows.Add(new Glow(at, 54f, .32f, Lantern, house: house.id)); break;
                        case TownLampKind.Window: glows.Add(new Glow(at, 40f, .24f, Window, house: house.id)); break;
                        case TownLampKind.Violet: glows.Add(new Glow(at, 86f, .26f, Violet, house: house.id)); break;
                        case TownLampKind.Green: glows.Add(new Glow(at, 58f, .24f, Green, house: house.id)); break;
                        case TownLampKind.Fire:
                            glows.Add(new Glow(at, 74f, .36f, Fire, true, house.id));
                            Moves(LifeKind.Spark, new Rect(at.x - 10f, at.y - 46f, 20f, 46f), 2, Fire);
                            break;
                        case TownLampKind.Chimney: chimneys.Add(at); break;
                    }
                }
            }
            // Leaves from the forest, and petals once the flower beds are there.
            Moves(LifeKind.Leaf, Rect.MinMaxRect(60, 120, 900, 1250), 3, Leaf);
            Moves(LifeKind.Leaf, Rect.MinMaxRect(1500, 120, 2400, 1250), 3, groundState >= 3 ? Petal : Amber);

            int flies = Mathf.RoundToInt(Mathf.Lerp(FewFireflies, MostFireflies, grand));
            for (int i = 0; i < Grass.Length; i++) Moves(LifeKind.Firefly, Grass[i], flies / Grass.Length + (i < flies % Grass.Length ? 1 : 0), Gold);
            wanderers = Mathf.RoundToInt(Mathf.Lerp(FewWanderers, MostWanderers, grand));
            Look();
            MarkDirtyRepaint();
        }

        private void Moves(LifeKind kind, Rect area, int count, Color colour) =>
            moving.Add(new LifeSpot(kind, new Rect(area.x / ground.x, area.y / ground.y, area.width / ground.x, area.height / ground.y), count, colour));

        /// <summary>Starts and stops by itself: the page, the window and the two settings.</summary>
        public void Look()
        {
            bool shown = SceneLife.IsWanted && glows.Count > 0;
            if (visible != shown) visible = shown;
            bool move = shown && !GameSettings.InBackground && LivelyTouches.IsShown(this);
            if (move == IsMoving) return;
            IsMoving = move;
            if (move) { last = Time.unscaledTime; step.Resume(); }
            else step.Pause();
        }

        private void Step()
        {
            float now = Time.unscaledTime;
            time += Mathf.Min(now - last, .2f);
            last = now;
            MarkDirtyRepaint();
        }

        /// <summary>How bright a light is at this moment, about 0.45 to 1. A lantern breathes slowly, a fire is restless; no two do it together.</summary>
        internal static float Breath(bool isFire, int seed, float t)
        {
            float own = SceneLife.Chance(seed, 3, 7) * 2f * Mathf.PI;
            return isFire
                ? .74f + .12f * Mathf.Sin(t * 2.1f + own) + .08f * Mathf.Sin(t * 5.3f + own * 2f) + .06f * Mathf.Sin(t * 11.7f + own * 3f)
                : .72f + .24f * Mathf.Sin(t * (1.15f + .5f * SceneLife.Chance(seed, 5, 7)) + own) + .04f * Mathf.Sin(t * 6.1f + own * 2f);
        }

        /// <summary>Where a small wandering light is: it strolls around its own part of the town and never stands still.</summary>
        internal static Vector2 Wanderer(int index, float t, Vector2 ground)
        {
            float own = index * 2.4f, slow = t * (.05f + .012f * (index % 3));
            float x = .5f + .40f * Mathf.Sin(slow + own) + .04f * Mathf.Sin(t * .37f + own * 3f), y = .56f + .27f * Mathf.Sin(slow * 1.6f + own * 1.7f) + .03f * Mathf.Sin(t * .61f + own);
            return new Vector2(x * ground.x, y * ground.y);
        }

        private void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (glows.Count == 0 || box.width < 8f) return;
            Drawn++;
            float scale = box.width / ground.x;
            for (int i = 0; i < glows.Count; i++)
            {
                var glow = glows[i];
                float bright = Breath(glow.IsFire, i, time);
                float there = glow.House != null && glow.House == newHouse ? Mathf.Clamp01((time - newSince - LightsUpAfter) / LightsUpSeconds) : 1f;
                if (there > 0f) DrawGlow(context, box.position + glow.At * scale, glow.Reach * scale * (.9f + .1f * bright), glow.Strength * bright * there, glow.Colour);
            }
            for (int i = 0; i < wanderers; i++)
            {
                var at = box.position + Wanderer(i, time, ground) * scale;
                float bright = .55f + .45f * Mathf.Sin(time * (.9f + .2f * (i % 4)) + i * 1.9f);
                var colour = i % 3 == 1 ? Pale : Gold;
                DrawGlow(context, at, 34f * scale, .30f * bright, colour);
                DrawGlow(context, at, 9f * scale, .95f * bright, Color.Lerp(colour, Color.white, .5f));
            }
            for (int c = 0; c < chimneys.Count; c++)
                for (int i = 0; i < Puffs; i++)
                {
                    // It rises out of the chimney, spreads, and drifts away with the wind.
                    float u = Mathf.Repeat(time / PuffSeconds + i / (float)Puffs + c * .37f, 1f), sway = Mathf.Sin(time * .6f + c * 2f + u * 4f);
                    var at = chimneys[c] + new Vector2(u * (26f + 44f * u) + sway * 5f * u, -120f * u * (1.15f - .3f * u));
                    DrawGlow(context, box.position + at * scale, (11f + 30f * u) * scale, .42f * Mathf.Min(1f, u * 7f) * (1f - u), Smoke);
                }
            squares.Clear();
            SceneLife.Fill(moving, new Rect(box.position, ground * scale), time, squares);
            DrawSquares(context, squares);
        }

        // A round light that is strongest in the middle and has no edge.
        private static void DrawGlow(MeshGenerationContext context, Vector2 at, float reach, float strength, Color colour)
        {
            Vertex Point(float x, float y, float alpha) { colour.a = Mathf.Clamp01(alpha); return new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = (Color32)colour }; }
            const int rings = 3;
            var mesh = context.Allocate(1 + rings * Sides, Sides * 3 + (rings - 1) * Sides * 6);
            mesh.SetNextVertex(Point(at.x, at.y, strength));
            for (int ring = 1; ring <= rings; ring++)
            {
                float far = ring == 1 ? .28f : ring == 2 ? .6f : 1f, left = 1f - far;
                for (int i = 0; i < Sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / Sides;
                    mesh.SetNextVertex(Point(at.x + Mathf.Cos(angle) * reach * far, at.y + Mathf.Sin(angle) * reach * far, strength * left * left));
                }
            }
            for (int i = 0; i < Sides; i++)
            {
                int next = (i + 1) % Sides;
                mesh.SetNextIndex(0); mesh.SetNextIndex((ushort)(i + 1)); mesh.SetNextIndex((ushort)(next + 1));
                for (int ring = 0; ring < rings - 1; ring++)
                {
                    int inner = 1 + ring * Sides, outer = inner + Sides;
                    mesh.SetNextIndex((ushort)(inner + i)); mesh.SetNextIndex((ushort)(outer + i)); mesh.SetNextIndex((ushort)(outer + next));
                    mesh.SetNextIndex((ushort)(inner + i)); mesh.SetNextIndex((ushort)(outer + next)); mesh.SetNextIndex((ushort)(inner + next));
                }
            }
        }

        private static void DrawSquares(MeshGenerationContext context, List<(Rect box, Color colour)> squares)
        {
            if (squares.Count == 0) return;
            var mesh = context.Allocate(squares.Count * 4, squares.Count * 6);
            foreach (var (box, colour) in squares)
            {
                Color32 tint = colour;
                mesh.SetNextVertex(new Vertex { position = new Vector3(box.xMin, box.yMax, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(box.xMin, box.yMin, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(box.xMax, box.yMin, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(box.xMax, box.yMax, Vertex.nearZ), tint = tint });
            }
            for (int i = 0; i < squares.Count; i++)
            {
                ushort first = (ushort)(i * 4);
                mesh.SetNextIndex(first); mesh.SetNextIndex((ushort)(first + 1)); mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex(first); mesh.SetNextIndex((ushort)(first + 2)); mesh.SetNextIndex((ushort)(first + 3));
            }
        }
    }
}
