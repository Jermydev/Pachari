using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    public class CampTests
    {
        private const string ArtFolder = "Assets/Pachari/Art/Camp/";

        private static CampLayout LoadLayout()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtFolder + "camp_layout.json");
            Assert.IsNotNull(json, "camp_layout.json missing: run Art/Camp/build_camp.py in Blender");
            return CampLayout.Parse(json.text);
        }

        [Test]
        public void FourSeatsSurroundTheFireTwoInFront()
        {
            {
                var layout = LoadLayout();
                Assert.AreEqual(4, layout.seats.Length);
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, layout.seats.Select(s => s.index));
                Assert.AreEqual(2, layout.seats.Count(s => s.front));
                // Front-row seats are lower on screen than the back row.
                float backY = layout.seats.Where(s => !s.front).Max(s => s.pos[1]);
                float frontY = layout.seats.Where(s => s.front).Min(s => s.pos[1]);
                Assert.Greater(frontY, backY);
            }
            {
                var layout = LoadLayout();
                Assert.That(layout.fire[0], Is.InRange(0.4f, 0.6f));
                Assert.AreEqual(2, layout.seats.Count(s => s.pos[0] < layout.fire[0]));
                Assert.AreEqual(2, layout.seats.Count(s => s.pos[0] > layout.fire[0]));
                foreach (var s in layout.seats)
                {
                    Assert.That(s.pos[0], Is.InRange(0f, 1f));
                    Assert.That(s.pos[1], Is.InRange(0f, 1f));
                }
            }
        }

        [Test]
        public void TheLogHidesTheBootsInFrontAndTheCapeHangsOverIt()
        {
            for (int character = 0; character < 12; character++)
            {
                var whole = Resources.Load<Texture2D>("Pachari/CampSeats/rear_" + character);
                Assert.IsNotNull(whole, "rear_" + character);
                Assert.Greater(Seen(whole, 70, 90, 86, 94), 100, "the boots are painted, figure " + character);
                foreach (bool rightLog in new[] { false, true })
                {
                    var seated = LogSeat.Seated(whole, character, rightLog);
                    Assert.AreEqual(0, Seen(seated, 70, 90, 86, 94), "no boots, figure " + character);
                    Assert.AreEqual(Seen(whole, 0, 48, 0, 98), Seen(seated, 0, 48, 0, 98), "the whole cape, figure " + character);
                    Assert.AreEqual(Seen(whole, 0, 100, 0, 56), Seen(seated, 0, 100, 0, 56), "everything above the log, figure " + character);
                    Assert.AreSame(seated, LogSeat.Seated(whole, character, rightLog), "made only once");
                }
            }

            // Visible pixels in a part of the picture, in percent from the left and from the top.
            static int Seen(Texture2D picture, float left, float right, float top, float bottom)
            {
                var pixels = FireLighting.ReadPixels(picture);
                int seen = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    float x = (i % picture.width + .5f) / picture.width * 100f, y = 100f - (i / picture.width + .5f) / picture.height * 100f;
                    if (x > left && x < right && y > top && y < bottom && pixels[i].a > 1) seen++;
                }
                return seen;
            }
        }

        [Test]
        public void ArtIsImportedAsCrispPixels()
        {
            foreach (var name in new[] { "camp_figure.png", "camp_figure_back.png" })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + name);
                Assert.IsNotNull(tex, name);
                Assert.AreEqual(FilterMode.Point, tex.filterMode, name);
                Assert.AreEqual(1, tex.mipmapCount, name);
            }
        }

        [Test]
        public void FireBurnsAtTheBaseAndFadesAtTheTop()
        {
            using var fire = new PixelFire(seed: 5);
            for (int i = 0; i < 10; i++) fire.Step();
            int bottom = fire.VisiblePixelsInRow(1);
            Assert.Greater(bottom, fire.Width / 4, "base of the flame");
            Assert.Less(fire.VisiblePixelsInRow(fire.FlameHeight - 2), bottom / 3, "flame tapers to tips");
        }

        [Test]
        public void FireUsesOnlyPaletteColours()
        {
            using var fire = new PixelFire(seed: 9);
            fire.Step();
            var allowed = new[] { PixelFire.Ember, PixelFire.Burnt, PixelFire.Orange, PixelFire.Pale };
            foreach (var p in fire.Texture.GetPixels32())
            {
                if (p.a == 0) continue;
                Assert.IsTrue(allowed.Any(c => c.r == p.r && c.g == p.g && c.b == p.b), $"unexpected colour {p}");
            }
        }


        [Test]
        public void FireIsTallerWhenBurningHard()
        {
            using var fire = new PixelFire(seed: 3);
            int strongest = 0;
            for (int i = 0; i < 40; i++)
            {
                fire.Step(1f, 0f);
                strongest = Mathf.Max(strongest, fire.FlameTop());
            }
            Assert.Greater(strongest, 40, "flames reach well up the texture");
        }

        [Test]
        public void FlamesLeanWithTheSwayAndStayCentredWithout()
        {
            {
                float MeanX(float sway)
                {
                    using var fire = new PixelFire(seed: 4);
                    for (int i = 0; i < 30; i++) fire.Step(0.8f, sway);
                    var px = fire.Texture.GetPixels32();
                    double sum = 0;
                    int n = 0;
                    for (int y = 20; y < fire.FlameHeight; y++) // upper part of the flame
                    for (int x = 0; x < fire.Width; x++)
                        if (px[y * fire.Width + x].a > 0) { sum += x; n++; }
                    return n == 0 ? fire.Width / 2f : (float)(sum / n);
                }
                Assert.Greater(MeanX(1f), MeanX(-1f) + 2f);
            }
            {
                using var fire = new PixelFire(seed: 6);
                double sum = 0;
                int n = 0;
                for (int i = 0; i < 60; i++)
                {
                    fire.Step(0.8f, 0f);
                    var px = fire.Texture.GetPixels32();
                    for (int y = 10; y < fire.FlameHeight; y++)
                    for (int x = 0; x < fire.Width; x++)
                        if (px[y * fire.Width + x].a > 0) { sum += x; n++; }
                }
                Assert.That(sum / n, Is.EqualTo((fire.Width - 1) / 2.0).Within(1.5), "no drift to one side");
            }
        }

        [Test]
        public void SparksRiseWellAboveTheFlames()
        {
            using var fire = new PixelFire(seed: 8);
            int highest = 0;
            for (int i = 0; i < 200; i++)
            {
                fire.Step(0.9f, 0f);
                var px = fire.Texture.GetPixels32();
                for (int y = fire.FlameHeight; y < fire.Height; y++)
                for (int x = 0; x < fire.Width; x++)
                    if (px[y * fire.Width + x].a > 0) highest = Mathf.Max(highest, y);
            }
            Assert.Greater(highest, fire.FlameHeight + 30, "embers drift up past the flame tips");
        }

        [Test]
        public void AdvanceStepsAtTheFireRateAndBlendsInBetween()
        {
            using var fire = new PixelFire(seed: 12);
            float dt = 1f / 30f;
            fire.Advance(fire.StepInterval, 0.8f, 0f); // lands exactly on a step
            var onStep = fire.Texture.GetPixels32();
            fire.Advance(fire.StepInterval * 0.5f, 0.8f, 0f); // half way to the next step
            var between = fire.Texture.GetPixels32();
            Assert.IsFalse(onStep.SequenceEqual(between), "in-between frames still move");

            // Small 30 fps frames inside one step only blend: the simulation itself has not moved on.
            using var a = new PixelFire(seed: 13);
            a.Advance(a.StepInterval, 0.8f, 0f);
            int top = a.FlameTop();
            var heatFrame = a.Texture.GetPixels32();
            a.Advance(dt, 0.8f, 0f);
            a.Advance(dt, 0.8f, 0f);
            Assert.AreEqual(top, a.FlameTop(), "no simulation step before StepInterval has passed");
            a.Advance(a.StepInterval, 0.8f, 0f);
            Assert.IsFalse(heatFrame.SequenceEqual(a.Texture.GetPixels32()), "and it steps once it has");
        }

        private static CampArt Art()
        {
            var art = new CampArt
            {
                lightCenter = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_large_light_center.png"),
                fireFront = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_large_fire_front.png"),
                fireFrontLit = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_large_fire_front_lit.png"),
                figureFront = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_figure.png"),
                figureBack = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_figure_back.png"),
                layout = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtFolder + "camp_layout.json"),
            };
            Assert.IsTrue(art.IsComplete);
            return art;
        }

        private static (VisualElement root, VisualElement host) Page()
        {
            var root = new VisualElement();
            root.Add(new Label { name = "camp-count" });
            root.Add(new Label { name = "camp-note" });
            var host = new VisualElement { name = "camp-stage-host" };
            root.Add(host);
            return (root, host);
        }

        [Test]
        public void RebuildingTheCampLeavesOneScene()
        {
            var art = Art();
            var (root, host) = Page();
            var first = new Pachari.UI.CampView(root, art);
            Assert.AreEqual(1, host.childCount);
            first.Dispose();
            Assert.AreEqual(0, host.childCount, "disposing takes the scene out of the panel");
            using var second = new Pachari.UI.CampView(root, art);
            Assert.AreEqual(1, host.childCount, "a rebuilt camp does not stack on the old one");
        }

        // A picture in linear light, made as small as the grid the ground is looked at in; the upper left corner comes first.
        private static Color[] Small(Texture2D texture)
        {
            var pixels = FireLighting.ReadPixels(texture);
            var small = new Color[GridX * GridY];
            for (int gy = 0; gy < GridY; gy++)
            for (int gx = 0; gx < GridX; gx++)
            {
                var sum = Color.clear;
                int n = 0;
                for (int y = gy * texture.height / GridY; y < Mathf.Max((gy + 1) * texture.height / GridY, gy * texture.height / GridY + 1); y++)
                for (int x = gx * texture.width / GridX; x < Mathf.Max((gx + 1) * texture.width / GridX, gx * texture.width / GridX + 1); x++, n++)
                    sum += ((Color)pixels[(texture.height - 1 - y) * texture.width + x]).linear;
                small[gy * GridX + gx] = sum / n;
            }
            return small;
        }

        private const int GridX = 80, GridY = 45;

        /// <summary>The ground of the camp as it is drawn: the picture, and over it every layer below the players with its opacity.</summary>
        private sealed class Ground
        {
            private readonly Color[] picture;
            private readonly System.Collections.Generic.List<(VisualElement element, Color[] pixels)> layers;

            public Ground(VisualElement stage)
            {
                picture = Small(stage.style.backgroundImage.value.texture);
                layers = stage.Children().TakeWhile(e => e is Image).Select(e => (e, Small((Texture2D)((Image)e).image))).ToList();
                Assert.IsNotEmpty(layers);
            }

            /// <summary>The mean red and blue on the screen of a part of the picture (0 to 1 from the upper left).</summary>
            public (float red, float blue) At(Rect part)
            {
                float red = 0f, blue = 0f;
                int n = 0;
                for (int y = Mathf.RoundToInt(part.yMin * GridY); y < Mathf.RoundToInt(part.yMax * GridY); y++)
                for (int x = Mathf.RoundToInt(part.xMin * GridX); x < Mathf.RoundToInt(part.xMax * GridX); x++, n++)
                {
                    int i = y * GridX + x;
                    var colour = picture[i];
                    foreach (var (element, pixels) in layers) colour = Color.Lerp(colour, pixels[i], pixels[i].a * element.style.opacity.value);
                    colour = colour.gamma;
                    red += colour.r;
                    blue += colour.b;
                }
                return (red / n, blue / n);
            }
        }

        // The edges of the forest, and what lies at the fire.
        private static readonly (string name, Rect part)[] Forest =
        {
            ("the trees at the top", Rect.MinMaxRect(.3f, 0f, 1f, .15f)), ("the right edge", Rect.MinMaxRect(.93f, 0f, 1f, 1f)),
            ("the left edge below", Rect.MinMaxRect(0f, .6f, .09f, 1f)), ("the lower edge", Rect.MinMaxRect(.1f, .95f, .9f, 1f)),
        };
        private static readonly Rect Ring = Rect.MinMaxRect(.4f, .48f, .6f, .66f), Around = Rect.MinMaxRect(.2f, .38f, .8f, .84f);

        /// <summary>The whole forest once lit up in blue whenever the flame was low, because the picture under the firelight was a moonlit one.</summary>
        [Test]
        public void OnlyTheWarmLightOfTheFireFlickersAndTheForestStandsStill()
        {
            bool before = Pachari.Game.GameSettings.BackgroundMotion;
            var (root, host) = Page();
            using var camp = new Pachari.UI.CampView(root, Art());
            try
            {
                Pachari.Game.GameSettings.BackgroundMotion = true;
                var ground = new Ground(host[0]);
                var parts = Forest.Select(f => f.part).Append(Ring).Append(Around).ToArray();
                var low = parts.Select(_ => (red: 9f, blue: 9f)).ToArray();
                var high = parts.Select(_ => (red: 0f, blue: 0f)).ToArray();
                float last = -1f, step = 0f;
                for (int frame = 0; frame < 60 * 30; frame++)
                {
                    camp.Tick(1f / 30f);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        var (red, blue) = ground.At(parts[i]);
                        low[i] = (Mathf.Min(low[i].red, red), Mathf.Min(low[i].blue, blue));
                        high[i] = (Mathf.Max(high[i].red, red), Mathf.Max(high[i].blue, blue));
                        if (i != Forest.Length) continue;
                        if (last >= 0f) step = Mathf.Max(step, Mathf.Abs(red - last));
                        last = red;
                    }
                }
                for (int i = 0; i < Forest.Length; i++)
                {
                    Assert.LessOrEqual(high[i].blue / low[i].blue, 1.01f, Forest[i].name + ": blue");
                    Assert.LessOrEqual(high[i].red / low[i].red, 1.01f, Forest[i].name + ": red");
                }
                int ring = Forest.Length, wide = ring + 1;
                Assert.Greater(high[ring].red / low[ring].red, 1.15f, "the light at the fire flickers");
                Assert.Greater(high[ring].red - low[ring].red, 3f * (high[ring].blue - low[ring].blue), "and it is warm");
                Assert.Greater(high[ring].red / low[ring].red, high[wide].red / low[wide].red, "weaker further out");
                Assert.Greater(high[wide].red - low[wide].red, 3f * (high[wide].blue - low[wide].blue), "and warm there, too");
                Assert.Less(step, .05f, "softly, not in steps");

                Pachari.Game.GameSettings.BackgroundMotion = false;
                camp.Tick(1f / 30f);
                var still = ground.At(Ring);
                for (int i = 0; i < 40; i++) camp.Tick(1f / 30f);
                Assert.AreEqual(still, ground.At(Ring), "nothing moves with Background motion off");
                Assert.That(still.red, Is.InRange(low[ring].red, high[ring].red), "in a warm middle light");
            }
            finally { Pachari.Game.GameSettings.BackgroundMotion = before; }
        }

        [Test]
        public void WhatStandsAtTheFireKeepsItsColourWhenTheFlameIsLow()
        {
            var props = new Pachari.UI.CampProps();
            props.SetTrophies("skill.mining||", AssetDatabase.LoadAssetAtPath<Pachari.Skills.SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"));
            Color Tint() => props.Behind.Query<Image>().First().tintColor;
            props.Light(0f);
            var dark = Tint();
            props.Light(1f);
            var bright = Tint();
            Assert.Less(dark.r, bright.r - .2f);
            Assert.AreEqual(bright.b / bright.r, dark.b / dark.r, .01f, "no bluer than in full light");
        }

        [Test]
        public void FlickerStaysInRangeAndVaries()
        {
            var flicker = new FireFlicker(seed: 2);
            float minI = 1, maxI = 0, minS = 1, maxS = -1;
            for (int i = 0; i < 2000; i++)
            {
                flicker.Update(0.05f);
                Assert.That(flicker.Intensity, Is.InRange(0f, 1f));
                Assert.That(flicker.Sway, Is.InRange(-1f, 1f));
                minI = Mathf.Min(minI, flicker.Intensity);
                maxI = Mathf.Max(maxI, flicker.Intensity);
                minS = Mathf.Min(minS, flicker.Sway);
                maxS = Mathf.Max(maxS, flicker.Sway);
            }
            Assert.Greater(maxI - minI, 0.3f, "brightness flickers");
            Assert.Less(minS, -0.3f, "leans left sometimes");
            Assert.Greater(maxS, 0.3f, "leans right sometimes");
        }

        /// <summary>A 16x16 grey disc, readable, for lighting tests.</summary>
        private static Texture2D Disc()
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float dx = x - 7.5f, dy = y - 7.5f;
                px[y * 16 + x] = dx * dx + dy * dy < 49 ? new Color32(150, 150, 150, 255) : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static int SumAlpha(Texture2D tex, int x0, int x1)
        {
            var px = tex.GetPixels32();
            int sum = 0;
            for (int y = 0; y < tex.height; y++)
            for (int x = x0; x < x1; x++)
                sum += px[y * tex.width + x].a;
            return sum;
        }

        [Test]
        public void FireLightsFacesAndRimsTurnedBacks()
        {
            {
                var sprite = Disc();
                using var lit = FireLighting.Build(sprite, new Vector2(1, 0), facesFire: true); // fire to the right
                Assert.Greater(SumAlpha(lit.Light, 10, 16), SumAlpha(lit.Light, 0, 6), "lit on the fire side");
                Assert.Greater(SumAlpha(lit.Shadow, 0, 6), SumAlpha(lit.Shadow, 10, 16), "shaded on the far side");
                var src = sprite.GetPixels32();
                var light = lit.Light.GetPixels32();
                var shadow = lit.Shadow.GetPixels32();
                for (int i = 0; i < src.Length; i++)
                {
                    if (src[i].a != 0) continue;
                    Assert.AreEqual(0, light[i].a, "no light outside the sprite");
                    Assert.AreEqual(0, shadow[i].a, "no shadow outside the sprite");
                }
                Assert.LessOrEqual(shadow.Max(p => p.a), Mathf.CeilToInt(FireLighting.ShadowStrength * 255),
                    "shadows never go fully dark");
                Object.DestroyImmediate(sprite);
            }
            {
                var sprite = Disc();
                using var lit = FireLighting.Build(sprite, new Vector2(1, 0), facesFire: false);
                var light = lit.Light.GetPixels32();
                var shadow = lit.Shadow.GetPixels32();
                int centre = 8 * 16 + 7;
                Assert.AreEqual(0, light[centre].a, "middle of the back stays unlit");
                Assert.Greater(shadow[centre].a, 0, "and is in shadow");
                Assert.Greater(SumAlpha(lit.Light, 12, 16), 0, "rim on the fire side");
                Assert.AreEqual(0, SumAlpha(lit.Light, 0, 4), "no light on the far edge");
                Object.DestroyImmediate(sprite);
            }
        }

    }
}
