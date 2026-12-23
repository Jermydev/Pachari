using System;
using System.Collections.Generic;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A boss changes in the middle of its fight (SecondForms): the light goes out, a crack of light runs down from the button, blades of black crystal
    /// shoot out of it where the wing and the claw will be, splinters fly, and then the other picture stands there. Made in code, over the pictures of the fight;
    /// it takes no clicks. With "Screen effects" off it only gets dark and light again, with "Fight effects" off the picture changes at once. The words are always there, a little longer than the pause.
    /// </summary>
    public sealed class FormChangeFx
    {
        /// <summary>The moment of the new picture, and how long the words stand, in seconds.</summary>
        public const float SwapAt = 1.05f, WordsSeconds = 3.8f;
        private const long FrameMs = 30;
        private const float Darkness = .9f, CrackFrom = .3f, CrackTill = .8f, LightAfter = .55f, JerkSeconds = .09f, BladesGone = SwapAt + .55f;
        /// <summary>The crystal grows in jerks: at these moments.</summary>
        private static readonly float[] Jerks = { .52f, .73f, .92f };

        private static readonly Color Dark = new(.025f, .01f, .05f), Glow = new(.62f, .25f, 1f), Bright = new(.93f, .82f, 1f),
            Shadow = new(.04f, .02f, .07f), Facet = new(.12f, .08f, .19f), Edge = new(.25f, .18f, .36f), Rim = new(.5f, .36f, .68f);

        private readonly VisualElement scene, line, front, veil, blades, crack;
        private readonly Image foe, shade;
        private readonly Label words, note;
        private readonly bool scalesFoe;
        private readonly IVisualElementScheduledItem timer;
        private readonly Vector2[][] cracks;
        private readonly Splinter[] splinters;
        // The mesh that is being put together. Only these two lists, for every frame anew.
        private readonly List<Vertex> corners = new();
        private readonly List<ushort> order = new();
        private static readonly int[] Two = { 0, 1, 2, 0, 2, 3 };
        private SecondForm form;
        private Texture2D picture;
        private Action swap;
        private float age;
        private double lastFrame;
        private bool isSwapped, moves;

        /// <summary>The change is shown, but the first picture still stands there.</summary>
        public bool IsBeforeSwap => form != null && !isSwapped;
        public bool IsPlaying => form != null;
        /// <summary>The size of the new picture as it comes out: 1 for the rest of the time. For a page that sets the size itself with every frame.</summary>
        public float Grown { get; private set; } = 1;

        /// <param name="scene">The picture area of the fight.</param>
        /// <param name="foe">The boss's picture in it.</param>
        /// <param name="scalesFoe">Set the size of the picture here: nobody else does.</param>
        /// <param name="line">A line of text in the scene that stays readable in the dark, or null.</param>
        public FormChangeFx(VisualElement scene, Image foe, bool scalesFoe, VisualElement line = null)
        {
            this.scene = scene; this.foe = foe; this.scalesFoe = scalesFoe; this.line = line;
            cracks = MakeCracks();
            splinters = MakeSplinters();
            front = Box("form-change");
            front.name = "form-change";
            front.Add(veil = Box("form-change__veil"));
            front.Add(blades = Box("form-change__part"));
            blades.generateVisualContent += DrawWing;
            // The boss once more, as dark as the veil makes everything: so the blades come out from behind her, but over the dark.
            front.Add(shade = new Image { pickingMode = PickingMode.Ignore, scaleMode = foe.scaleMode });
            shade.AddToClassList("form-change__part");
            front.Add(crack = Box("form-change__part"));
            crack.generateVisualContent += DrawFront;
            front.Add(words = Text("form-change__words"));
            front.Add(note = Text("form-change__note"));
            veil.style.backgroundColor = Dark;
            scene.Add(front);
            front.style.display = DisplayStyle.None;
            timer = front.schedule.Execute(Frame).Every(FrameMs);
            timer.Pause();
        }

        private static VisualElement Box(string style)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList(style);
            return box;
        }

        private static Label Text(string style)
        {
            var text = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            text.AddToClassList(style);
            return text;
        }

        /// <summary>Shows the change. False when the fight is not on the screen now: then there is nothing to wait for.</summary>
        /// <param name="onSwap">Called when the new picture and the new name should be there.</param>
        /// <param name="under">A smaller line under the words, for a page without a log.</param>
        public bool Play(SecondForm becomes, Action onSwap, string under = "")
        {
            if (becomes == null || !LivelyTouches.IsShown(scene)) return false;
            Stop();
            form = becomes;
            picture = form.Picture;
            swap = onSwap;
            age = 0;
            isSwapped = false;
            moves = GameSettings.FightEffects && GameSettings.ScreenEffects;
            lastFrame = Time.realtimeSinceStartupAsDouble;
            words.text = form.Cry.Replace(". “", ".\n“"); // what is said stands on a line of its own
            note.text = under;
            words.style.opacity = note.style.opacity = veil.style.opacity = 0;
            front.style.display = DisplayStyle.Flex;
            front.BringToFront();
            line?.BringToFront();
            Show(moves);
            if (!GameSettings.FightEffects) Swap();
            timer.Resume();
            return true;
        }

        /// <summary>The fight is over, or another one is on.</summary>
        public void Stop()
        {
            timer.Pause();
            if (form == null) return;
            form = null;
            front.style.display = DisplayStyle.None;
            shade.image = picture = null;
            SetGrown(1);
            if (moves) scene.style.translate = StyleKeyword.Null;
        }

        private void Show(bool parts) => blades.style.display = shade.style.display = crack.style.display = parts ? DisplayStyle.Flex : DisplayStyle.None;

        private void Swap()
        {
            isSwapped = true;
            SoundEffects.PlayCue(Cue.BossMove);
            swap?.Invoke();
        }

        private void Frame()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            age += Mathf.Min(.1f, (float)(now - lastFrame));
            lastFrame = now;
            if (form == null || age >= WordsSeconds) { Stop(); return; }
            if (!isSwapped && age >= SwapAt) Swap();
            Show();
        }

        // Everything hangs on the age alone, so a slow computer sees the same in fewer steps.
        private void Show()
        {
            words.style.opacity = note.style.opacity = Mathf.Clamp01((age - .15f) / .25f) * Mathf.Clamp01((WordsSeconds - age) / .5f);
            if (!GameSettings.FightEffects) return;
            float dark = Mathf.Clamp01(age / CrackFrom), light = Mathf.Clamp01((age - SwapAt) / LightAfter);
            float veiled = Darkness * dark * (1 - light * light);
            veil.style.opacity = veiled;
            if (!moves) return;
            if (age >= BladesGone + .3f) { Show(false); scene.style.translate = StyleKeyword.Null; return; } // only the words are left
            // It comes out a little small, stretches, and stands.
            float grown = Mathf.Clamp01((age - SwapAt) / .5f);
            SetGrown(!isSwapped || grown >= 1 ? 1 : .86f + .14f * grown + .09f * Mathf.Sin(grown * Mathf.PI));
            ShadeFoe(1 - .8f * veiled); // a little lighter than the rest, or nobody sees her in the dark
            PlaceOverFoe(blades);
            PlaceOverFoe(crack);
            blades.MarkDirtyRepaint();
            crack.MarkDirtyRepaint();
            // A little push with every jerk, and a bigger one when it stands there.
            float force = 9 * Push(SwapAt, .4f);
            foreach (float jerk in Jerks) force = Mathf.Max(force, 5 * Push(jerk, .16f));
            scene.style.translate = force <= 0 ? StyleKeyword.Null : new StyleTranslate(new Translate(Mathf.Sin(age * 66) * force, Mathf.Cos(age * 52) * force * .6f));
        }

        private float Push(float at, float seconds) => age < at ? 0 : Mathf.Clamp01(1 - (age - at) / seconds);

        private void ShadeFoe(float brightness)
        {
            var place = foe.layout;
            shade.image = isSwapped ? picture : foe.image; // the page changes its own a moment later
            shade.tintColor = new Color(foe.tintColor.r * brightness, foe.tintColor.g * brightness, foe.tintColor.b * brightness, foe.tintColor.a * Mathf.Clamp01(age / CrackFrom));
            (shade.style.left, shade.style.top, shade.style.width, shade.style.height) = (place.x, place.y, place.width, place.height);
            var origin = foe.resolvedStyle.transformOrigin;
            shade.style.transformOrigin = new TransformOrigin(origin.x, origin.y);
            shade.style.scale = foe.style.scale;
            shade.style.translate = foe.style.translate;
        }

        private void SetGrown(float size)
        {
            Grown = size;
            if (scalesFoe) foe.style.scale = Mathf.Approximately(size, 1) ? StyleKeyword.Null : new StyleScale(new Scale(new Vector2(size, size)));
        }

        // The picture is square and stands in the middle of its place.
        private void PlaceOverFoe(VisualElement part)
        {
            var place = foe.layout;
            float side = Mathf.Min(place.width, place.height);
            if (float.IsNaN(side) || side <= 0) return;
            part.style.left = place.x + (place.width - side) / 2;
            part.style.top = place.y + (place.height - side) / 2;
            part.style.width = part.style.height = side;
        }

        // ---- What is drawn. All places are parts of the picture's side. ----

        // A blade of crystal, from its root to its tip. Bend: how far its middle stands out to the side. First: the jerk with which it begins.
        private readonly struct Blade
        {
            public readonly Vector2 Root, Tip;
            public readonly float Width, Bend;
            public readonly int First;
            public Blade(float rootX, float rootY, float tipX, float tipY, float width, float bend, int first)
            { Root = new Vector2(rootX, rootY); Tip = new Vector2(tipX, tipY); Width = width; Bend = bend; First = first; }

            /// <summary>A point of the blade while this part of it is out: so far on its way to the tip, and so many widths to the side.</summary>
            public Vector2 At(float along, float aside, float part)
            {
                var way = (Tip - Root) * part;
                var across = new Vector2(-way.y, way.x);
                return Root + way * along + across * (Bend * 4 * along * (1 - along)) + across.normalized * (Width * Mathf.Sqrt(part) * aside);
            }
        }

        // They stand where the wing and the claw are on the painted monster, so that the one becomes the other. The hindmost come first.
        private static readonly Blade[] Wing =
        {
            new(.6f, .1f, 1.02f, .1f, .085f, -.1f, 0), new(.6f, .11f, 1.03f, .34f, .1f, -.12f, 0), new(.59f, .12f, .95f, .55f, .1f, -.12f, 1),
            new(.58f, .13f, .81f, .47f, .085f, -.1f, 1), new(.56f, .15f, .71f, .43f, .07f, -.08f, 2),
            new(.52f, .3f, .74f, .27f, .05f, -.04f, 1), new(.52f, .24f, .68f, .15f, .05f, -.05f, 0), new(.49f, .21f, .72f, .01f, .1f, -.12f, 0),
        };
        private static readonly Blade[] Claw =
        {
            new(.52f, .36f, .36f, .72f, .12f, .1f, 0), new(.39f, .64f, .02f, .95f, .08f, .16f, 0), new(.39f, .68f, .13f, 1f, .085f, .14f, 1),
            new(.41f, .69f, .31f, .99f, .075f, .1f, 2),
        };

        // How much of a blade is out: it grows by the same piece with every jerk from its first one on.
        private float Out(Blade blade)
        {
            float part = 0;
            for (int i = blade.First; i < Jerks.Length; i++)
            {
                float step = Mathf.Clamp01((age - Jerks[i]) / JerkSeconds);
                part += step * (2 - step) / (Jerks.Length - blade.First);
            }
            return part;
        }

        // Where the pieces of a blade begin, how far each side stands out there, where the ridge between the sides runs, how wide the light in it is, and how much of
        // the glow is around it. The rest are parts of the blade's width.
        private static readonly float[] Along = { 0, .2f, .47f, .76f, 1 }, LeftOf = { .3f, .5f, .35f, .23f, 0 }, RightOf = { .36f, .42f, .47f, .17f, 0 },
            Ridge = { .04f, .13f, -.05f, .07f, 0 }, LightOf = { .05f, .17f, .11f, .09f, 0 }, GlowOf = { 0, 1, 1, .6f, 0 };

        private void DrawWing(MeshGenerationContext context)
        {
            float side = blades.contentRect.width;
            if (form == null || side <= 0) return;
            DrawBlades(context, side, Wing, Mathf.Clamp01((BladesGone - age) / (BladesGone - SwapAt)));
        }

        // One mesh for all of them, so the many small facets cost next to nothing. First the glow behind all of them, then one blade after the other.
        private void DrawBlades(MeshGenerationContext context, float side, Blade[] all, float fade)
        {
            if (fade <= 0 || age < Jerks[0]) return;
            foreach (var blade in all) AddGlow(blade, Out(blade), side, fade);
            for (int i = 0; i < all.Length; i++) AddCrystal(all[i], Out(all[i]), i, side, fade);
            Flush(context);
        }

        private void AddGlow(Blade blade, float part, float side, float fade)
        {
            if (part <= 0) return;
            Color none = Faded(Glow, 0);
            for (int s = 0; s + 1 < Along.Length; s++)
            {
                Color from = Faded(Glow, .26f * GlowOf[s] * fade), to = Faded(Glow, .26f * GlowOf[s + 1] * fade);
                float wide = .3f + .6f * GlowOf[s], next = .3f + .6f * GlowOf[s + 1];
                Piece(blade, part, side, s, (-wide, -next), (0, 0), none, none, to, from);
                Piece(blade, part, side, s, (0, 0), (wide, next), from, to, none, none);
            }
        }

        private void AddCrystal(Blade blade, float part, int number, float side, float fade)
        {
            if (part <= 0) return;
            float pixel = 1.3f / (blade.Width * Mathf.Sqrt(part) * side);
            Color rim = Faded(Rim, .85f * fade), noRim = Faded(Rim, 0), noLight = Faded(Glow, 0);
            for (int s = 0; s + 1 < Along.Length; s++)
            {
                (float, float) left = (-LeftOf[s], -LeftOf[s + 1]), right = (RightOf[s], RightOf[s + 1]), ridge = (Ridge[s], Ridge[s + 1]);
                // Every facet takes the light a little differently.
                float light = .7f + .7f * Mathf.PerlinNoise(number * 3.7f + .3f, s * 2.3f + .6f);
                Color near = Lit(s % 2 == 0 ? Facet : Edge, light, fade), inner = Lit(Facet, light, fade), far = Lit(Shadow, light, fade);
                Piece(blade, part, side, s, left, ridge, near, near, inner, inner);
                Piece(blade, part, side, s, ridge, right, inner, inner, far, far);
                // The edges: bright, and soft for a pixel on the outside.
                Piece(blade, part, side, s, (left.Item1 - pixel, left.Item2 - pixel), left, noRim, noRim, rim, rim);
                Piece(blade, part, side, s, left, (left.Item1 + 2 * pixel, left.Item2 + 2 * pixel), rim, rim, noRim, noRim);
                Piece(blade, part, side, s, right, (right.Item1 + pixel, right.Item2 + pixel), far, far, Faded(Shadow, 0), Faded(Shadow, 0));
                // The light inside shows where the two sides meet.
                Color from = Faded(Color.Lerp(Bright, Glow, Along[s] * .8f), .8f * fade), to = Faded(Color.Lerp(Bright, Glow, Along[s + 1] * .8f), .8f * fade);
                Piece(blade, part, side, s, (Ridge[s] - LightOf[s], Ridge[s + 1] - LightOf[s + 1]), ridge, noLight, noLight, to, from);
                Piece(blade, part, side, s, ridge, (Ridge[s] + LightOf[s], Ridge[s + 1] + LightOf[s + 1]), from, to, noLight, noLight);
            }
        }

        private static Color Lit(Color colour, float light, float alpha) => new(colour.r * light, colour.g * light, colour.b * light, alpha);

        // The part of a blade between two lines along it, from one of the places in Along to the next. The colours go around it: the first line there, the second one back.
        private void Piece(Blade blade, float part, float side, int s, (float here, float there) one, (float here, float there) two, Color a, Color b, Color c, Color d) =>
            Quad(blade.At(Along[s], one.here, part) * side, blade.At(Along[s + 1], one.there, part) * side, blade.At(Along[s + 1], two.there, part) * side, blade.At(Along[s], two.here, part) * side, a, b, c, d);

        // Corners in the direction of the clock.
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ofA, Color ofB, Color ofC, Color ofD)
        {
            int start = corners.Count;
            void Corner(Vector2 at, Color colour) => corners.Add(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = colour });
            Corner(a, ofA);
            Corner(b, ofB);
            Corner(c, ofC);
            Corner(d, ofD);
            foreach (int corner in Two) order.Add((ushort)(start + corner));
        }

        private void Flush(MeshGenerationContext context)
        {
            if (corners.Count > 0)
            {
                var mesh = context.Allocate(corners.Count, order.Count);
                foreach (var corner in corners) mesh.SetNextVertex(corner);
                foreach (ushort index in order) mesh.SetNextIndex(index);
            }
            corners.Clear();
            order.Clear();
        }

        private struct Splinter
        {
            public Vector2 From, Speed;
            public float Born, Life, Size, Turn, Spin;
        }

        // A few with every jerk, more when it stands there. Always the same ones.
        private static Splinter[] MakeSplinters()
        {
            var dice = new System.Random(7);
            float Some(float least, float most) => least + (float)dice.NextDouble() * (most - least);
            var all = new Splinter[24];
            for (int i = 0; i < all.Length; i++)
            {
                int burst = Mathf.Min(i / 5, Jerks.Length);
                bool isOfClaw = i % 3 == 0;
                all[i] = new Splinter
                {
                    From = isOfClaw ? new Vector2(Some(.3f, .48f), Some(.45f, .7f)) : new Vector2(Some(.52f, .72f), Some(.08f, .3f)),
                    Speed = isOfClaw ? new Vector2(Some(-.75f, -.2f), Some(-.55f, -.05f)) : new Vector2(Some(.1f, .8f), Some(-.6f, .1f)),
                    Born = burst < Jerks.Length ? Jerks[burst] : SwapAt, Life = Some(.5f, .8f), Size = Some(.012f, .032f), Turn = Some(0, 6), Spin = Some(-9, 9),
                };
            }
            return all;
        }

        private void DrawSplinters(MeshGenerationContext context, float side)
        {
            foreach (var one in splinters)
            {
                float since = age - one.Born, left = 1 - since / one.Life;
                if (since <= 0 || left <= 0) continue;
                var at = one.From + one.Speed * since + new Vector2(0, .9f * since * since);
                float turn = one.Turn + one.Spin * since, alpha = Mathf.Clamp01(left * 2.5f);
                Vector2 along = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * one.Size, across = new Vector2(-along.y, along.x) * .4f;
                Quad((at - along) * side, (at - across) * side, (at + along) * side, (at + across) * side, Faded(Rim, alpha), Faded(Rim, alpha), Faded(Glow, alpha), Faded(Glow, alpha));
            }
            Flush(context);
        }

        private static Color Faded(Color colour, float alpha) => new(colour.r, colour.g, colour.b, alpha);

        // One long crack down the front, and thinner ones that split off it to both sides. Always the same.
        private static readonly int[] SplitsAt = { 1, 3, 4, 6, 8, 10 };

        private static Vector2[][] MakeCracks()
        {
            var dice = new System.Random(4);
            float Some(float least, float most) => least + (float)dice.NextDouble() * (most - least);
            var all = new Vector2[SplitsAt.Length + 1][];
            var down = all[0] = new Vector2[15];
            for (int i = 1; i < down.Length; i++) down[i] = down[i - 1] + new Vector2((i % 2 == 0 ? 1 : -1) * Some(.004f, .02f), Some(.022f, .046f));
            for (int s = 0; s < SplitsAt.Length; s++)
            {
                int way = s % 2 == 0 ? 1 : -1;
                var points = all[s + 1] = new Vector2[4 + s % 3];
                points[0] = down[SplitsAt[s]];
                for (int i = 1; i < points.Length; i++) points[i] = points[i - 1] + new Vector2(way * Some(.012f, .04f), Some(-.008f, .036f));
            }
            return all;
        }

        private void DrawFront(MeshGenerationContext context)
        {
            float side = crack.contentRect.width;
            if (form == null || side <= 0) return;
            DrawCrack(context.painter2D, side);
            DrawBlades(context, side, Claw, Mathf.Clamp01(1 - (age - SwapAt) / .22f)); // its place is taken by the painted claw at once
            DrawSplinters(context, side);
        }

        private void DrawCrack(Painter2D pen, float side)
        {
            float opened = Mathf.Clamp01((age - CrackFrom) / (CrackTill - CrackFrom)), fade = Mathf.Clamp01(1 - (age - SwapAt) / .3f);
            if (opened <= 0 || fade <= 0) return;
            float wide = 1 + 1.6f * Mathf.Clamp01((age - SwapAt + .15f) / .3f); // it bursts open at the end
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Miter;
            float tip = opened * (cracks[0].Length - 1);
            foreach (var (width, colour) in new[] { (.034f, Faded(Glow, .16f * fade)), (.013f, Faded(Glow, .7f * fade)), (.0045f, Faded(Bright, fade)) })
            {
                pen.strokeColor = colour;
                for (int c = 0; c < cracks.Length; c++)
                {
                    pen.lineWidth = Mathf.Max(1f, side * width * wide * (c == 0 ? 1 : .55f));
                    Line(pen, cracks[c], c == 0 ? tip : (tip - SplitsAt[c - 1]) * .9f, side);
                }
            }
        }

        // So many pieces of a crack are open already, the last one perhaps only in part.
        private void Line(Painter2D pen, Vector2[] points, float left, float side)
        {
            if (left <= 0) return;
            pen.BeginPath();
            pen.MoveTo((form.CrackAt + points[0]) * side);
            for (int i = 1; i < points.Length && left > 0; i++, left -= 1) pen.LineTo((form.CrackAt + Vector2.Lerp(points[i - 1], points[i], Mathf.Min(1, left))) * side);
            pen.Stroke();
        }
    }
}
