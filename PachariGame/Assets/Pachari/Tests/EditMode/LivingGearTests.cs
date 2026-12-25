using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Weapons whose light is alive: every effect has its picture, the paint stays where nothing glows, and off means off.</summary>
    public class LivingGearTests
    {
        private static string[] Pictures => GearEffects.Pictures.ToArray();
        private static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Icons/" + name + ".png");

        // Measured on the pictures, a little away from the painted fire and crystals: their light falls on what is beside them.
        private static Rect Leather(string name) => name switch
        {
            "item_moonfang_blade" => Rect.MinMaxRect(50, 190, 76, 216), "item_cinderhorn_greatsword" => Rect.MinMaxRect(36, 202, 54, 218),
            "item_winterbite" => Rect.MinMaxRect(70, 142, 96, 174),
            "item_phoenix_leather_body" => Rect.MinMaxRect(124, 184, 144, 194), "item_worldheart_chestplate" => Rect.MinMaxRect(84, 146, 106, 168), "item_silver_chestplate" => Rect.MinMaxRect(70, 183, 108, 193), "item_galeshriek_bow" => Rect.MinMaxRect(63, 114, 86, 138), _ => default
        };

        private bool motion, effects;
        private EditorWindow window;

        [SetUp]
        public void Remember() => (motion, effects) = (GameSettings.BackgroundMotion, GameSettings.ScreenEffects);

        [TearDown]
        public void PutBack()
        {
            GameSettings.BackgroundMotion = motion;
            GameSettings.ScreenEffects = effects;
            if (window != null) window.Close();
            window = null;
        }

        private static Color32[] Shown(RenderTexture image)
        {
            var before = RenderTexture.active;
            RenderTexture.active = image;
            var copy = new Texture2D(image.width, image.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            RenderTexture.active = before;
            var pixels = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return pixels;
        }

        // The picture as the graphics card has it, with the same free room around it.
        private static Color32[] Painted(Texture2D picture, RenderTexture like)
        {
            var plain = RenderTexture.GetTemporary(picture.width, picture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(picture, plain);
            var small = Shown(plain);
            RenderTexture.ReleaseTemporary(plain);
            int room = (like.width - picture.width) / 2;
            var all = new Color32[like.width * like.height];
            for (int y = 0; y < picture.height; y++) for (int x = 0; x < picture.width; x++) all[(y + room) * like.width + x + room] = small[y * picture.width + x];
            return all;
        }

        private static int Apart(Color32 a, Color32 b) => a.a < 8 && b.a < 8 ? 0 : Mathf.Max(Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g)), Mathf.Max(Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a)));

        [TestCaseSource(nameof(Pictures))]
        public void EveryEffectFindsItsPictureAndLiesOnIt(string name)
        {
            var picture = Picture(name);
            Assert.IsNotNull(picture, "no such picture");
            var effect = GearEffects.For(name);
            var place = new Rect(0, 0, LivingGear.Tall * picture.width / picture.height, LivingGear.Tall);
            foreach (var line in effect.Lines)
            {
                Assert.GreaterOrEqual(line.Length, 2);
                foreach (var point in line) Assert.IsTrue(place.Contains(point), $"{point} is outside of the picture");
            }
            Assert.LessOrEqual(effect.Lines.Sum(l => l.Length - 1), 24);
        }

        [TestCaseSource(nameof(Pictures))]
        public void ItLivesAndThePaintStaysWhereNothingGlows(string name)
        {
            using var gear = LivingGear.For(Picture(name), false);
            Assert.IsNotNull(gear);
            Assert.IsTrue(gear.Draw(.6f, LivingGear.NoHit, Vector2.up));
            var one = Shown(gear.Image);
            var painted = Painted(Picture(name), gear.Image);
            Assert.IsTrue(gear.Draw(1.1f, LivingGear.NoHit, Vector2.up));
            var two = Shown(gear.Image);
            Assert.Greater(one.Zip(two, Apart).Count(d => d > 12), 40, "nothing moves");
            // A part of it has no light of its own: every pixel of it stays as it was painted.
            int wide = gear.Image.width, room = (wide - Picture(name).width) / 2, grip = 0;
            float unit = Picture(name).height / LivingGear.Tall;
            var leather = Leather(name);
            for (int y = Mathf.CeilToInt(leather.yMin * unit); y < leather.yMax * unit; y++)
                for (int x = Mathf.CeilToInt(leather.xMin * unit); x < leather.xMax * unit; x++)
                {
                    int i = (wide - 1 - y - room) * wide + x + room;
                    if (painted[i].a < 250) continue;
                    grip++;
                    Assert.LessOrEqual(Apart(painted[i], one[i]), 2, $"another colour at {x / unit}, {y / unit}");
                }
            Assert.Greater(grip, 40);
            // Nothing is cut off: the outermost pixels are empty, also at the height of a hit and turned upside down.
            foreach (var down in new[] { Vector2.up, Vector2.down, Vector2.left, new Vector2(1f, 1f) })
                foreach (float hit in new[] { .1f, .4f })
                {
                    gear.Draw(20f + hit, hit, down);
                    var pixels = Shown(gear.Image);
                    for (int i = 0; i < wide; i++) Assert.IsTrue(pixels[i].a + pixels[^(i + 1)].a + pixels[i * wide].a + pixels[i * wide + wide - 1].a == 0, "cut off at the edge");
                }
        }

        [Test]
        public void TheFlareIsShortAndOnlyForTheLegendaryOnes()
        {
            Assert.AreEqual(0f, LivingGear.Flare(LivingGear.FlareSeconds));
            Assert.Greater(LivingGear.Flare(.1f), .9f);
            Assert.IsFalse(GearEffects.For("item_moonfang_blade").Flares);
            Assert.IsTrue(GearEffects.For("item_cinderhorn_greatsword").Flares);
        }

        [Test]
        public void BetweenTwoShinesNothingIsDrawn()
        {
            using var gear = LivingGear.For(Picture("item_moonfang_blade"), false);
            gear.Draw(2f, LivingGear.NoHit, Vector2.up);
            int before = LivingGear.Drawn;
            for (float t = 2f; t < 4.5f; t += .1f) Assert.IsFalse(gear.Draw(t, LivingGear.NoHit, Vector2.up));
            Assert.AreEqual(before, LivingGear.Drawn);
        }

        [Test]
        public void OnAPhoneOnlyTheLightLives()
        {
            // Nothing outside of the painted shape: no tongues, no lightning. (Up to 8: the dust around some pictures is left out.)
            foreach (string name in Pictures)
            {
                using var gear = LivingGear.For(Picture(name), true);
                gear.Draw(1f, .1f, Vector2.up);
                var painted = Painted(Picture(name), gear.Image);
                Assert.IsTrue(Shown(gear.Image).Zip(painted, (a, b) => Mathf.Abs(a.a - b.a) <= 8).All(same => same), name);
            }
        }

        [Test]
        public void SwitchedOffItIsTheStillPictureAndCostsNothing()
        {
            window = ScriptableObject.CreateInstance<EditorWindow>();
            window.ShowPopup();
            var view = new LivingGearView(Picture("item_cinderhorn_greatsword"));
            window.rootVisualElement.Add(view);
            var light = view.Q("living-gear-light");
            GameSettings.ScreenEffects = true;

            GameSettings.BackgroundMotion = true;
            view.Look();
            Assert.AreEqual(DisplayStyle.Flex, light.style.display.value, "it should live");

            GameSettings.BackgroundMotion = false;
            view.Look();
            int before = LivingGear.Drawn;
            view.Hit();
            view.Look();
            Assert.IsFalse(view.IsMoving);
            Assert.AreEqual(DisplayStyle.None, light.style.display.value);
            Assert.AreEqual(before, LivingGear.Drawn);
            Assert.AreEqual(Picture("item_cinderhorn_greatsword"), view.style.backgroundImage.value.texture, "the still picture is there");
        }

        // The sword as it is held: turned by so many degrees around its grip.
        private static Matrix4x4 Held(float degrees) => Matrix4x4.TRS(new Vector3(500, 500), Quaternion.Euler(0, 0, degrees), Vector3.one) * Matrix4x4.Translate(new Vector3(-60, -200));

        [TestCase("item_cinderhorn_greatsword")]
        [TestCase("item_winterbite")]
        public void WhatIsLooseStaysBehindWhenTheWeaponSwings(string name)
        {
            GearAir still = GearAir.For(GearEffects.For(name)), swung = GearAir.For(GearEffects.For(name));
            still.Move(10f, -100f, Held(0), Vector2.up);
            swung.Move(10f, -100f, Held(0), Vector2.up);
            // A twentieth of a second later the weapon is a quarter turn further; what was set free before is where it would be anyway.
            still.Move(10.05f, -100f, Held(0), Vector2.up);
            swung.Move(10.05f, -100f, Held(90), Vector2.up);
            Assert.Greater(still.Squares.Count, 3);
            int Same() => still.Squares.Count(s => swung.Squares.Any(o => (o.box.center - s.box.center).magnitude < 1.5f));
            Assert.GreaterOrEqual(Same(), still.Squares.Count * .7f, "they turned with the weapon");
            // And they go on rising or falling on the screen as if the weapon had never moved; only the new ones come from where it is now.
            still.Move(10.35f, -100f, Held(0), Vector2.up);
            swung.Move(10.35f, -100f, Held(90), Vector2.up);
            Assert.GreaterOrEqual(Same(), still.Squares.Count * .5f);
        }

        [Test]
        public void SmokeComesInSingleWispsAtDifferentTimes()
        {
            var air = GearAir.For(GearEffects.For("item_worldheart_chestplate"));
            var counts = new System.Collections.Generic.HashSet<int>();
            for (float t = 5f; t < 25f; t += .5f)
            {
                air.Move(t, 15f, Matrix4x4.identity, Vector2.up);
                counts.Add(air.Wisps.Count());
                Assert.That(air.Wisps.Count(), Is.InRange(5, 40));
            }
            Assert.Greater(counts.Count, 4, "always the same number");
            Assert.IsNull(GearAir.For(GearEffects.For("item_moonfang_blade")), "from a rare one nothing comes loose");
        }

        [Test]
        public void TheColdAirOfTheAxeIsAThinVeilAndABlowLeavesOneShortTrail()
        {
            var axe = GearEffects.For("item_winterbite");
            var air = GearAir.For(axe);
            float edge = axe.Rim.Max(p => p.y), top = axe.Rim.Min(p => p.y), blow = 0f;
            for (float t = 5f; t < 9f; t += .033f)
            {
                air.Move(t, -100f, Matrix4x4.identity, Vector2.up);
                Assert.IsTrue(air.Veil.Any() && air.TrailPoints == 0, "calm: a veil and no trail");
                Assert.That(air.Veil.Min(w => w.y), Is.GreaterThan((edge + top) / 2), "only at the lower edge");
                Assert.That(air.Veil.Max(w => w.y), Is.LessThan(edge + (edge - top) / 4), "a quarter of the blade at most");
                blow = t;
            }
            for (int i = 1; i <= 4; i++) air.Move(blow + i * .03f, blow + .12f, Held(22.5f * i), Vector2.up);
            Assert.Greater(air.TrailPoints, 2);
            Assert.IsEmpty(air.Veil, "nothing hangs in the air on the way of a blow");
            for (int i = 1; i <= 13; i++) air.Move(blow + .12f + i * .033f, blow + .12f, Held(90), Vector2.up);
            Assert.AreEqual(0, air.TrailPoints, "gone after 0.4 seconds");
        }

        [TestCaseSource(nameof(Pictures))]
        public void TheLargePictureIsTheSamePaintingAndNotInMemoryUnlessShownLarge(string name)
        {
            const string folder = "Assets/Pachari/Resources/" + LargeGear.Folder;
            Assert.IsTrue(System.IO.File.Exists(folder + name + ".png"), "copy the picture from Art/Icons to " + folder + " with the same import settings");
            CollectionAssert.AreEqual(System.IO.File.ReadAllBytes("Assets/Pachari/Art/Icons/" + name + ".png"), System.IO.File.ReadAllBytes(folder + name + ".png"), "the item picture was painted again: copy it there too");
            var small = Picture(name);
            int loaded = LargeGear.Loaded;
            var one = LargeGear.Take(small);
            Assert.AreEqual((256, 128), (one.height, small.height), "the ordinary one stays small");
            Assert.AreEqual(one, LargeGear.Take(small));
            Assert.AreEqual(loaded + 1, LargeGear.Loaded);
            LargeGear.GiveBack(one);
            Assert.AreEqual(loaded + 1, LargeGear.Loaded, "somebody still shows it");
            LargeGear.GiveBack(one);
            Assert.AreEqual(loaded, LargeGear.Loaded);
        }

        [Test]
        public void AnOrdinaryPictureHasNoEffect()
        {
            Assert.IsNull(GearEffects.For(null));
            Assert.IsNull(LivingGear.For(null));
            Assert.IsNull(LivingGear.For(Texture2D.whiteTexture));
        }
    }
}
