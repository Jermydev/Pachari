using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The weapons and armor whose light is alive. Each rule goes through all of them and names every piece that breaks it.</summary>
    public class LivingGearTests
    {
        private const string Icons = "Assets/Pachari/Art/Icons/", Large = "Assets/Pachari/Resources/" + LargeGear.Folder;
        private static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Icons + name + ".png");
        private static ItemDefinition Item(string id) => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset").FindItem(id);

        // Goes through all pieces and collects what is wrong with them.
        private static void Everywhere(System.Func<GearEffect, IEnumerable<string>> faults)
        {
            var found = GearEffects.Everyone.SelectMany(e => faults(e).Select(f => $"{e.Item}: {f}")).ToList();
            Assert.IsEmpty(found, string.Join("\n", found));
        }

        private static int Textures() => Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name.EndsWith("(living)") || t.name is "gear flow" or "small gear");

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

        [Test]
        public void EveryPieceIsAnItemWithItsLargePictureAndNoRuleOfTheGameKnowsIt()
        {
            var first = GearEffects.Everyone.Where(e => !SecondWeaponsTests.Has(e.Item) && !e.Item.EndsWith("_maul")).ToList(); // the second ones and the mauls have their own lists
            Assert.AreEqual((39, 39), (first.Count(e => e.IsBig), first.Count(e => !e.IsBig)));
            Everywhere(Faults);
            static IEnumerable<string> Faults(GearEffect e)
            {
                if (Item(e.Item) is not { } item) { yield return "no such item"; yield break; }
                if (GearEffects.For(item) != e) yield return "its picture has another name";
                if (item.GearRarity != GearRarity.None) yield return "it has a rarity now: finds, prices and falls go by that";
                string name = "item_" + e.Item + ".png";
                if (!File.Exists(Large + name)) { yield return "copy its picture from Art/Icons to " + Large + ", 256 large"; yield break; }
                if (!File.ReadAllBytes(Icons + name).SequenceEqual(File.ReadAllBytes(Large + name))) yield return "painted anew: copy it to " + Large + " and measure its line again";
                var frame = new Rect(0, 0, LivingGear.Tall, LivingGear.Tall);
                if (e.Lines.Any(l => l.Length < 2) || !e.Lines.SelectMany(l => l).Concat(e.Rim).Concat(e.Wells).Concat(e.Glints).All(frame.Contains)) yield return "a place outside of the picture";
                if (e.IsStarless ? e.Kind != GearGlow.Shadow : !frame.Contains(e.From) || !frame.Contains(e.To)) yield return e.IsStarless ? "only shadow has big stars" : "its light runs outside of the picture";
                if (e.Lines.Sum(l => l.Length - 1) > 24 || e.Wells.Length > 8) yield return "more places than the shader takes";
            }
        }

        [Test]
        public void EveryPieceLivesTheRareOnesLessAndThePaintStays()
        {
            Everywhere(Faults);
            static IEnumerable<string> Faults(GearEffect e)
            {
                const int Moments = 16;
                var picture = Resources.Load<Texture2D>(LargeGear.Folder + "item_" + e.Item);
                using var gear = LivingGear.For(picture, false);
                if (gear == null) { yield return "it does not live"; yield break; }
                int wide = gear.Image.width;
                var painted = Painted(picture, gear.Image);
                double[] sum = new double[painted.Length], squares = new double[painted.Length];
                for (int m = 0; m < Moments; m++)
                {
                    gear.Draw(.6f + m * .41f, LivingGear.NoHit, Vector2.up);
                    var now = Shown(gear.Image);
                    int solid = 0, kept = 0;
                    for (int i = 0; i < now.Length; i++)
                    {
                        double light = (now[i].r + now[i].g + now[i].b) / 3.0 * now[i].a / 255.0;
                        sum[i] += light;
                        squares[i] += light * light;
                        if (painted[i].a < 250) continue;
                        solid++;
                        if (Apart(painted[i], now[i]) <= 3) kept++;
                    }
                    if (kept < .12f * solid) { yield return $"only {100 * kept / solid} % of the paint is left at moment {m}"; break; }
                }
                double moves = sum.Select((s, i) => System.Math.Sqrt(System.Math.Max(0.0, squares[i] / Moments - s / Moments * (s / Moments)))).Sum() / 1000.0;
                if (moves < 5) yield return $"nothing to see ({moves:0.0})";
                if (!e.IsBig && moves > 55) yield return $"too much for a rare one ({moves:0.0})";
                // Only from the big ones something comes loose, or roots grow; and only they flare up when they hit.
                var air = GearAir.For(e);
                bool loose = false;
                for (float t = 5f; air != null && t < 9f; t += .2f) { air.Move(t, -100f, Matrix4x4.identity, Vector2.up); loose |= air.Squares.Count > 0; }
                if (loose != e.IsBig && e.Kind != GearGlow.Storm) yield return e.IsBig ? "nothing comes loose" : "too much for a rare one";
                foreach (var down in new[] { Vector2.up, new Vector2(-1f, -1f) })
                {
                    gear.Draw(20.1f, .1f, down);
                    var pixels = Shown(gear.Image);
                    if (Enumerable.Range(0, wide).Any(i => pixels[i].a + pixels[^(i + 1)].a + pixels[i * wide].a + pixels[i * wide + wide - 1].a > 0)) yield return "cut off at the edge";
                }
            }
        }

        [Test]
        public void ArmorOfTheLastSetsLivesInTheSlotsOnlyWhenAllFourAreWorn()
        {
            var sets = GearEffects.Everyone.Where(e => e.Set != null).GroupBy(e => e.Set).ToList();
            CollectionAssert.AreEquivalent(new[] { "nightfall", "thunderbird", "worldweave" }, sets.Select(s => s.Key));
            foreach (var set in sets)
            {
                var four = set.Select(e => Item(e.Item)).ToList();
                CollectionAssert.AreEquivalent(new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots }, four.Select(i => i.EquipmentSlot), set.Key);
                Assert.IsTrue(four.All(i => GearEffects.LivesWorn(i, four)), set.Key);
                var three = four.Skip(1).Append(null).Append(four[1]).ToList(); // an empty slot, and one piece twice, are no fourth piece
                Assert.IsFalse(four.Any(i => GearEffects.LivesWorn(i, three)), set.Key + " with three pieces");
                Assert.IsFalse(four.Any(i => GearEffects.LivesWorn(i, three.Append(Item(sets.First(s => s != set).First().Item)))), set.Key + " with one of another set");
            }
            var alone = Item("cinderhorn_greatsword");
            Assert.IsTrue(GearEffects.LivesWorn(alone, new[] { alone }));
            Assert.IsFalse(GearEffects.LivesWorn(null, new ItemDefinition[] { null }));
        }

        [Test]
        public void InAPictureOfTheGameItLivesRestsAndLeavesNothingInMemory()
        {
            window = ScriptableObject.CreateInstance<EditorWindow>();
            window.ShowPopup();
            int textures = Textures(), loaded = LargeGear.Loaded;
            var image = new Image();
            window.rootVisualElement.Add(image);
            GameSettings.ScreenEffects = GameSettings.BackgroundMotion = true;
            string Light() => image.Q("living-gear-light")?.style.display.value.ToString();

            GearPicture.Show(image, Texture2D.whiteTexture);
            Assert.AreEqual((0, Color.white), (image.childCount, image.tintColor), "an ordinary one is only a picture");
            var robe = Picture("item_worldweave_cloth_robe");
            GearPicture.Show(image, robe);
            var view = image.Q<LivingGearView>();
            int flow = LivingGear.FlowDrawn;
            view.Look();
            int steps = 1;
            for (; Light() != "Flex" && steps < 30; steps++)
            {
                Assert.LessOrEqual(LivingGear.FlowDrawn - flow, steps * LivingGearView.FlowAtOnce, "the way of the light comes bit by bit, never in one long moment");
                Assert.AreEqual(robe, view.style.backgroundImage.value.texture, "the still picture is there meanwhile");
                view.Step();
            }
            Assert.That(steps, Is.InRange(4, 15));
            Assert.AreEqual(("Flex", Color.clear, (Texture)robe), (Light(), image.tintColor, image.image), "it lives, and the still one under it is not seen");
            Assert.AreEqual(textures + 2, Textures(), "the piece itself and the way of its light");

            GameSettings.BackgroundMotion = false;
            view.Look();
            int drawn = LivingGear.Drawn;
            view.Hit();
            view.Look();
            Assert.AreEqual((false, "None", drawn, textures), (view.IsMoving, Light(), LivingGear.Drawn, Textures()), "switched off");
            Assert.AreEqual(robe, view.style.backgroundImage.value.texture, "the still picture is there");

            GameSettings.BackgroundMotion = true;
            view.Look();
            GearPicture.Show(image, robe, false);
            Assert.AreEqual((Color.white, textures), (image.tintColor, Textures()), "one of a set that is not complete");
            GearPicture.Show(image, robe);
            view.Look(); // closed before it was ready
            image.RemoveFromHierarchy();
            Assert.AreEqual((textures, loaded), (Textures(), LargeGear.Loaded), "closed");
        }

        // Squares like those of the bank, eight in a row, in a list that is so high.
        private ScrollView Squares(IEnumerable<Texture2D> pictures, float high, bool close = false)
        {
            window = ScriptableObject.CreateInstance<EditorWindow>();
            window.ShowPopup();
            window.position = new Rect(0, 0, 900, 900);
            GameSettings.ScreenEffects = GameSettings.BackgroundMotion = true;
            var list = new ScrollView { style = { width = 800, height = high, flexGrow = 0 } };
            list.contentContainer.style.flexDirection = FlexDirection.Row;
            list.contentContainer.style.flexWrap = Wrap.Wrap;
            foreach (var picture in pictures)
            {
                var image = new Image { scaleMode = ScaleMode.ScaleToFit, style = { width = 64, height = 64, marginRight = close ? 6 : 26, marginBottom = close ? 6 : 16, flexShrink = 0 } };
                GearPicture.ShowSmall(image, picture);
                list.Add(image);
            }
            window.rootVisualElement.Add(list);
            LayOut();
            return list;
        }

        private void LayOut()
        {
            var panel = window.rootVisualElement.panel;
            for (int i = 0; i < 4; i++) panel.GetType().GetMethod("ValidateLayout").Invoke(panel, null);
        }

        private float clock;
        private SmallGear Run(int frames)
        {
            var home = SmallGear.On(window.rootVisualElement.panel);
            for (int i = 0; i < frames; i++) home.Tick(clock += 1f / 60f);
            return home;
        }

        [Test]
        public void InAListOnlyWhatIsSeenLivesAndAllShareOneTexture()
        {
            int textures = Textures(), large = LargeGear.Loaded;
            var kinds = GearEffects.Everyone.Select(e => Picture("item_" + e.Item)).ToList();
            // The first kind twice, and an ordinary one. Two rows of eight are seen, and the upper edge of the third.
            var list = Squares(kinds.Take(1).Concat(kinds).Append(Texture2D.whiteTexture), 210f);
            var images = list.contentContainer.Children().Cast<Image>().ToList();
            Assert.AreEqual(0, images[^1].childCount, "an ordinary one is only a picture");
            var views = images.Take(images.Count - 1).Select(i => i.Q<SmallGearView>()).ToList();
            bool[] seen = views.Select((_, i) => i < 24).ToArray();

            var home = Run(120);
            CollectionAssert.AreEqual(seen, views.Select(v => v.IsLiving));
            Assert.AreEqual((23, large), (home.Places, LargeGear.Loaded), "one place for each kind, without the large pictures");
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<RenderTexture>().Count(t => t.name == "small gear"));
            Assert.AreSame(views[0].Place, views[1].Place);
            Assert.IsTrue(images.Take(24).All(i => i.tintColor == Color.clear) && images.Skip(24).All(i => i.tintColor == Color.white), "never both pictures, never none");

            // In a second each is drawn at most fifteen times, and no frame has all of them.
            int before = SmallGear.Drawn, most = 0;
            for (int i = 0; i < 60; i++) { int was = SmallGear.Drawn; Run(1); most = Mathf.Max(most, SmallGear.Drawn - was); }
            Assert.That(SmallGear.Drawn - before, Is.InRange(23, 23 * (int)SmallGear.Rate + 23));
            Assert.LessOrEqual(most, 8);

            // Scrolled to the end: the others live, and what is long out of sight is let go.
            list.scrollOffset = new Vector2(0f, 100000f);
            LayOut();
            Run(120);
            Assert.IsTrue(views[^1].IsLiving);
            Run((int)(60 * (SmallGear.KeptFor + 1f)));
            Assert.IsFalse(views[0].IsLiving);
            Assert.LessOrEqual(home.Places, 24);

            GameSettings.BackgroundMotion = false;
            before = SmallGear.Drawn;
            Run(30);
            Assert.AreEqual((before, textures), (SmallGear.Drawn, Textures()), "switched off");
            Assert.IsTrue(images.All(i => i.tintColor == Color.white), "the still pictures are there");
            GameSettings.BackgroundMotion = true;
            Run(60);
            Assert.IsTrue(views[^1].IsLiving);
            list.RemoveFromHierarchy();
            Assert.AreEqual(textures, Textures(), "closed");
        }

        [Test]
        public void ASmallOneMovesAndNothingOfItLeavesItsPlace()
        {
            var pieces = GearEffects.Everyone.ToList();
            var list = Squares(pieces.Select(e => Picture("item_" + e.Item)), 1100f, true); // close together, so that all fit into the window
            var views = list.Query<SmallGearView>().ToList();
            var home = Run(240);
            Assert.IsEmpty(pieces.Where((_, i) => !views[i].IsLiving).Select(e => e.Item), "not alive");
            var sheet = home.Sheet;
            var moments = new List<Color32[]>();
            for (int m = 0; m < 40; m++) { Run(12); moments.Add(Shown(sheet)); }
            var faults = new List<string>();
            for (int k = 0; k < pieces.Count; k++)
            {
                var uv = views[k].Place.Uv;
                int x0 = Mathf.RoundToInt(uv.x * sheet.width), y0 = Mathf.RoundToInt(uv.y * sheet.height), wide = Mathf.RoundToInt(uv.width * sheet.width), high = Mathf.RoundToInt(uv.height * sheet.height);
                int moving = 0, rim = 0;
                for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++)
                {
                    int at = (y0 + y) * sheet.width + x0 + x;
                    if (moments.Any(m => Apart(m[at], moments[0][at]) > 24)) moving++;
                    if (x == 0 || y == 0 || x == wide - 1 || y == high - 1) rim = Mathf.Max(rim, moments.Max(m => m[at].a));
                }
                if (moving < (pieces[k].IsBig ? 250 : 100)) faults.Add($"{pieces[k].Item}: nothing to see ({moving})");
                // And not only now and then: whoever looks for a second sees that it lives.
                for (int m = 5; m < moments.Count; m++)
                {
                    int second = 0;
                    for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) if (Apart(moments[m][(y0 + y) * sheet.width + x0 + x], moments[m - 5][(y0 + y) * sheet.width + x0 + x]) > 16) second++;
                    if (second < 40) { faults.Add($"{pieces[k].Item}: a second without anything to see ({second})"); break; }
                }
                if (rim > 12) faults.Add($"{pieces[k].Item}: cut off at the edge ({rim})");
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        [Test]
        public void TheTitleScreenGetsEveryKindOfLightReadyAndKeepsNothing()
        {
            int textures = Textures(), drawn = LivingGear.Drawn;
            for (var ready = LivingGear.ReadyAhead(); ready.MoveNext();) { }
            Assert.AreEqual((GearEffects.Everyone.Select(e => (e.Kind, e.HasRoots)).Distinct().Count(), textures), (LivingGear.Drawn - drawn, Textures()));
        }

        [Test]
        public void ALargePictureIsInMemoryOnlyAsLongAsSomebodyShowsIt()
        {
            var small = Picture("item_worldheart_chestplate");
            int loaded = LargeGear.Loaded;
            var one = LargeGear.Take(small);
            Assert.AreEqual((256, 128), (one.height, small.height), "the ordinary one stays small");
            Assert.AreEqual(one, LargeGear.Take(small));
            LargeGear.GiveBack(one);
            Assert.AreEqual(loaded + 1, LargeGear.Loaded, "somebody still shows it");
            LargeGear.GiveBack(one);
            Assert.AreEqual(loaded, LargeGear.Loaded);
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
    }
}
