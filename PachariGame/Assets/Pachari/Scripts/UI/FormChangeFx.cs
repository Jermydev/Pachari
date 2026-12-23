using System;
using Pachari.Audio;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// A boss changes in the middle of its fight (SecondForms): the light goes out, a crack of light runs down from the collar, shadow wings open under a
    /// dark sun, and then the other picture stands there. Made in code, over and behind the pictures of the fight; it takes no clicks. With "Screen effects" off
    /// it only gets dark and light again, with "Fight effects" off the picture changes at once. The words are always there, a little longer than the pause.
    /// </summary>
    public sealed class FormChangeFx
    {
        /// <summary>The moment of the new picture, and how long the words stand, in seconds.</summary>
        public const float SwapAt = 1.05f, WordsSeconds = 3.8f;
        private const long FrameMs = 30;
        private const float CrackFrom = .3f, WingsFrom = .7f, LightAfter = .55f, WingsGone = 2.6f;

        private static readonly Color Dark = new(.025f, .01f, .05f), Glow = new(.62f, .25f, 1f), Bright = new(.93f, .82f, 1f);

        private readonly VisualElement scene, foe, behind, front, veil, crack;
        private readonly Label words, note;
        private readonly bool scalesFoe;
        private readonly IVisualElementScheduledItem timer;
        private readonly Vector2[][] cracks;
        private SecondForm form;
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
        public FormChangeFx(VisualElement scene, VisualElement foe, bool scalesFoe)
        {
            this.scene = scene; this.foe = foe; this.scalesFoe = scalesFoe;
            cracks = MakeCracks();
            behind = Box("form-change__behind");
            behind.generateVisualContent += DrawBehind;
            scene.Insert(scene.IndexOf(foe), behind);
            front = Box("form-change");
            front.name = "form-change";
            front.Add(veil = Box("form-change__veil"));
            front.Add(crack = Box("form-change__crack"));
            crack.generateVisualContent += DrawCrack;
            front.Add(words = Text("form-change__words"));
            front.Add(note = Text("form-change__note"));
            veil.style.backgroundColor = Dark;
            scene.Add(front);
            behind.style.display = front.style.display = DisplayStyle.None;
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
            behind.style.display = moves ? DisplayStyle.Flex : DisplayStyle.None;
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
            behind.style.display = front.style.display = DisplayStyle.None;
            SetGrown(1);
            if (moves) scene.style.translate = StyleKeyword.Null;
        }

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
            veil.style.opacity = .9f * dark * (1 - light * light);
            if (!moves) return;
            PlaceOverFoe(behind);
            PlaceOverFoe(crack);
            behind.MarkDirtyRepaint();
            crack.MarkDirtyRepaint();
            // It comes out small, stretches, and stands.
            float grown = Mathf.Clamp01((age - SwapAt) / .5f);
            SetGrown(!isSwapped || grown >= 1 ? 1 : .72f + .28f * grown + .16f * Mathf.Sin(grown * Mathf.PI));
            float force = age < WingsFrom ? 0 : 10 * Mathf.Clamp01(1 - Mathf.Abs(age - SwapAt) / .55f);
            scene.style.translate = force <= 0 ? StyleKeyword.Null : new StyleTranslate(new Translate(Mathf.Sin(age * 66) * force, Mathf.Cos(age * 52) * force * .6f));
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

        private void DrawBehind(MeshGenerationContext context)
        {
            float side = behind.contentRect.width, open = Mathf.Clamp01((age - WingsFrom) / .5f), fade = Mathf.Clamp01((WingsGone - age) / .7f);
            if (form == null || side <= 0 || open <= 0 || fade <= 0) return;
            open = 1 - (1 - open) * (1 - open);
            var pen = context.painter2D;
            var sun = new Vector2(.5f, .34f) * side;
            float radius = .27f * side * open;
            for (int i = 7; i >= 1; i--)
            {
                pen.fillColor = Faded(i <= 2 ? Bright : Glow, fade * (i <= 2 ? .3f : .1f));
                Disc(pen, sun, radius * (1 + i * .038f));
            }
            pen.fillColor = Faded(Dark, fade);
            Disc(pen, sun, radius);
            foreach (int way in new[] { -1, 1 }) Wing(pen, side, open, way, fade);
        }

        private static void Disc(Painter2D pen, Vector2 middle, float radius)
        {
            pen.BeginPath();
            pen.Arc(middle, radius, 0f, 360f);
            pen.ClosePath();
            pen.Fill();
        }

        // Five fingers and the skin between them, folded together at first.
        private static readonly Vector2[] Fingers = { new(.14f, -.41f), new(.41f, -.39f), new(.53f, -.12f), new(.49f, .2f), new(.3f, .42f) };

        private static void Wing(Painter2D pen, float side, float open, int way, float fade)
        {
            Vector2 At(Vector2 from) => new Vector2(.5f + way * (.05f + from.x * Mathf.Lerp(.12f, 1f, open)), .42f + from.y * Mathf.Lerp(.55f, 1f, open)) * side;
            pen.fillColor = Faded(new Color(.07f, .02f, .13f), .94f * fade);
            pen.strokeColor = Faded(Glow, .55f * fade);
            pen.lineWidth = Mathf.Max(1.5f, side * .005f);
            pen.lineJoin = LineJoin.Round;
            pen.BeginPath();
            pen.MoveTo(At(new Vector2(0, -.1f)));
            pen.LineTo(At(Fingers[0]));
            for (int i = 1; i < Fingers.Length; i++) pen.QuadraticCurveTo(At((Fingers[i - 1] + Fingers[i]) * .33f), At(Fingers[i]));
            pen.QuadraticCurveTo(At(new Vector2(.14f, .16f)), At(new Vector2(0, .22f)));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();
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

        private void DrawCrack(MeshGenerationContext context)
        {
            float side = crack.contentRect.width, opened = Mathf.Clamp01((age - CrackFrom) / (SwapAt - CrackFrom)), fade = Mathf.Clamp01(1 - (age - SwapAt) / .3f);
            if (form == null || side <= 0 || opened <= 0 || fade <= 0) return;
            float wide = 1 + 1.6f * Mathf.Clamp01((age - SwapAt + .15f) / .3f); // it bursts open at the end
            var pen = context.painter2D;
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
