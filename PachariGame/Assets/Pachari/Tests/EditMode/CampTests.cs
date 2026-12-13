using System.Linq;
using NUnit.Framework;
using Pachari.Camp;
using UnityEditor;
using UnityEngine;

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
        public void ArtIsImportedAsCrispPixels()
        {
            foreach (var name in new[] { "camp_bg.png", "camp_light_center.png", "camp_light_left.png",
                         "camp_light_right.png", "camp_fire_front.png", "camp_fire_front_lit.png",
                         "camp_figure.png", "camp_figure_back.png" })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + name);
                Assert.IsNotNull(tex, name);
                Assert.AreEqual(FilterMode.Point, tex.filterMode, name);
                Assert.AreEqual(1, tex.mipmapCount, name);
            }
            var layout = LoadLayout();
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_bg.png");
            Assert.AreEqual(layout.Width, bg.width);
            Assert.AreEqual(layout.Height, bg.height);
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

        [Test]
        public void RebuildingTheCampLeavesOneScene()
        {
            var art = new CampArt
            {
                background = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_bg.png"),
                lightCenter = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_light_center.png"),
                lightLeft = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_light_left.png"),
                lightRight = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_light_right.png"),
                fireFront = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_fire_front.png"),
                fireFrontLit = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_fire_front_lit.png"),
                figureFront = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_figure.png"),
                figureBack = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "camp_figure_back.png"),
                layout = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtFolder + "camp_layout.json"),
            };
            Assert.IsTrue(art.IsComplete);
            var root = new UnityEngine.UIElements.VisualElement();
            root.Add(new UnityEngine.UIElements.Label { name = "camp-count" });
            root.Add(new UnityEngine.UIElements.Label { name = "camp-note" });
            var host = new UnityEngine.UIElements.VisualElement { name = "camp-stage-host" };
            root.Add(host);

            var first = new Pachari.UI.CampView(root, art);
            Assert.AreEqual(1, host.childCount);
            first.Dispose();
            Assert.AreEqual(0, host.childCount, "disposing takes the scene out of the panel");
            using var second = new Pachari.UI.CampView(root, art);
            Assert.AreEqual(1, host.childCount, "a rebuilt camp does not stack on the old one");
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
