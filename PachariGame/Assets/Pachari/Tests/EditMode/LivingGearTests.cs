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
            // Nothing outside of the painted shape: no embers, no tongues, no mist.
            foreach (string name in Pictures)
            {
                using var gear = LivingGear.For(Picture(name), true);
                gear.Draw(1f, .1f, Vector2.up);
                var painted = Painted(Picture(name), gear.Image);
                Assert.IsTrue(Shown(gear.Image).Zip(painted, (a, b) => Mathf.Abs(a.a - b.a) <= 2).All(same => same), name);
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

        [Test]
        public void AnOrdinaryPictureHasNoEffect()
        {
            Assert.IsNull(GearEffects.For(null));
            Assert.IsNull(LivingGear.For(null));
            Assert.IsNull(LivingGear.For(Texture2D.whiteTexture));
        }
    }
}
