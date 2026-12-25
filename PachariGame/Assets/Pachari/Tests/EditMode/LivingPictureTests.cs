using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The pictures that move: only what the mask names moves, everything else stays exactly as it was painted.</summary>
    public class LivingPictureTests
    {
        private static string[] Pictures => LivingScenes.Pictures.ToArray();

        private static Texture2D Picture(string name) =>
            new[] { "Assets/Pachari/Art/SkillBackdrops/", "Assets/Pachari/Resources/Pachari/Frontier/", "Assets/Pachari/Resources/Pachari/Dungeons/", "Assets/Pachari/Resources/Pachari/Town/", "Assets/Pachari/TownArt/Houses/" }
                .Select(folder => AssetDatabase.LoadAssetAtPath<Texture2D>(folder + name + ".png")).First(t => t != null);

        private static SceneMaskPainter.Recipe Recipe(string name) => SceneMaskPainter.Read(File.ReadAllLines(SceneMaskPainter.Recipes)).Single(r => r.Name == name);

        // The saved mask or what is behind the pieces (null when there is none), rows from the top.
        private static Color32[] Saved(string name, bool behind, out int width)
        {
            using var file = SceneMaskFile.Unpack(File.ReadAllBytes(SceneMaskPainter.Packed(name)));
            width = behind ? file.BehindSize.x : file.MaskSize.x;
            return width == 0 ? null : Turned((behind ? file.Behind : file.Mask).Reinterpret<Color32>(1).ToArray(), width);
        }

        // Rows from the top, as the masks and the scenes count them.
        private static Color32[] Pixels(byte[] png, out int width)
        {
            var copy = new Texture2D(2, 2);
            copy.LoadImage(png);
            width = copy.width;
            var pixels = Turned(copy.GetPixels32(), width);
            Object.DestroyImmediate(copy);
            return pixels;
        }

        private static Color32[] Turned(Color32[] pixels, int width) => pixels.Select((_, i) => pixels[(pixels.Length / width - 1 - i / width) * width + i % width]).ToArray();

        private static Color32[] Shown(RenderTexture image)
        {
            var before = RenderTexture.active;
            RenderTexture.active = image;
            var copy = new Texture2D(image.width, image.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            RenderTexture.active = before;
            var pixels = Turned(copy.GetPixels32(), image.width);
            Object.DestroyImmediate(copy);
            return pixels;
        }

        private static int Apart(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

        [TestCaseSource(nameof(Pictures))]
        public void ItsPartsFitItsMask(string name)
        {
            var scene = LivingScenes.For(name);
            var picture = Picture(name);
            var recipe = Recipe(name);
            Assert.AreEqual((picture.width, picture.height), (recipe.Width, recipe.Height), "the mask was drawn for another size");
            Assert.That(scene.Zones.Length, Is.LessThanOrEqualTo(LivingScene.MostZones));
            Assert.Greater(scene.Zones.Length + scene.Pieces.Length + scene.Lights.Length, 0);
            Assert.LessOrEqual(scene.Pieces.Length, LivingScene.MostPieces);
            Assert.LessOrEqual(scene.Lights.Length, LivingScene.MostLights);
            Assert.LessOrEqual(scene.Veils.Length, 2);
            foreach (var light in scene.Lights) Assert.IsTrue(new Rect(0, 0, picture.width, picture.height).Contains(light.At), "a light outside of the picture");
            var painted = SceneMaskPainter.Backed(Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)), out _));
            var mask = SceneMaskPainter.Paint(recipe, painted, scene.HasHoles && scene.Pieces.Length > 0 ? SceneMaskPainter.PaintBehind(recipe, painted) : null);
            CollectionAssert.AreEqual(Enumerable.Range(1, scene.Zones.Length), mask.Select(m => m.r / 17).Where(z => z > 0).Distinct().OrderBy(z => z), "every part has a place in the mask");
            bool bends = scene.Zones.Any(z => (SceneMove)(int)z.A.x == SceneMove.Bend); // then blue says which plant it is, and in a house where nothing is behind a lantern
            if (!bends && !scene.HasHoles) Assert.AreEqual(scene.Veils.Length > 0, mask.Any(m => m.b % 128 > 0), "mist or rays need a place too");
            var saved = Saved(name, false, out _);
            Assert.IsTrue(mask.Zip(saved, Apart).All(d => d == 0), "SceneMasks.txt was changed: Tools > Pachari > Paint scene masks");
        }

        [TestCaseSource(nameof(Pictures))]
        public void OnlyItsPartsMove(string name)
        {
            var picture = Picture(name);
            var boxes = Boxes(name, out _).Values.ToList();
            using var living = LivingPicture.For(picture);
            if (living == null && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics card");
            Assert.IsNotNull(living);
            living.WaitUntilReady();
            var scene = LivingScenes.For(name);
            var plain = new RenderTexture(picture.width, picture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(picture, plain);
            var painted = Shown(plain);
            living.Draw(3f);
            var early = Shown(living.Image);
            living.Draw(4.3f);
            var late = Shown(living.Image);
            // What hangs on a house is small: over a few seconds each of its pixels has had the time to move.
            var swings = new[] { early, late }.Concat(boxes.Count == 0 ? Enumerable.Empty<Color32[]>() : new[] { 5.5f, 6.4f, 7.7f }.Select(t => { living.Draw(t); return Shown(living.Image); })).ToArray();
            var mask = Saved(name, false, out int across);
            int swung = 0, fine = living.Image.width / picture.width; // small pictures with pieces are drawn finer
            Assert.LessOrEqual(living.Image.width, Mathf.Max(picture.width, 1672));
            int step = picture.width / across, still = 0, moved = 0, parts = 0;
            for (int i = 0; i < painted.Length; i++)
            {
                int x = i % picture.width, y = i / picture.width;
                                int at = y * fine * living.Image.width + x * fine;
                if (boxes.Any(b => b.Contains(new Vector2(x, y)))) { if (swings.Any(s => Apart(early[at], s[at]) > 6)) swung++; continue; } // there things swing
                var m = mask[y / step * across + x / step];
                if (m.r == 0 && m.b % 128 == 0)
                {
                    if (scene.Lights.Any(l => (l.At - new Vector2(x, y)).magnitude <= l.Radius)) continue; // there the light plays
                    still++;
                    Assert.LessOrEqual(Apart(painted[i], late[at]), 2, $"{name} at {x}, {y} should stand still");
                }
                else if (m.g > 128 && scene.Zones[m.r / 17 - 1].A is { x: 1f, y: 0f, z: 0f }) { } // only light runs over it
                else if (m.g > 128) { parts++; if (Apart(early[at], late[at]) > 3) moved++; }
            }
            Object.DestroyImmediate(plain);
            Assert.Greater(still, 1000);
            if (parts > 0) Assert.Greater(moved, parts / 12, "the moving parts hardly move");
            if (boxes.Count > 0) Assert.Greater(swung, (scene.HasHoles ? 20 : 40) * boxes.Count, "what hangs hardly swings");
        }

        private static string[] Fires => Pictures.Where(p => LivingScenes.For(p).Zones.Any(z => (SceneMove)(int)z.A.x == SceneMove.Flame)).ToArray();

        [TestCaseSource(nameof(Fires))]
        public void NoLogAndNoWallComesUpInAFlame(string name)
        {
            var picture = Picture(name);
            using var living = LivingPicture.For(picture);
            if (living == null && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics card");
            living.WaitUntilReady();
            var scene = LivingScenes.For(name);
            var painted = Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)), out int width);
            var mask = Saved(name, false, out int across);
            int step = width / across;
            float Light(Color32 c) => (.3f * c.r + .59f * c.g + .11f * c.b) / 255f;
            // Deep in the painted flame: bright all around, so that a basket that swings a little changes nothing.
            int near = scene.HasHoles ? 2 : 6; // the fire of a house is small
            var deep = Enumerable.Range(0, painted.Length).Where(i =>
            {
                int x = i % width, y = i / width, zone = mask[y / step * across + x / step].r / 17;
                if (zone == 0 || (SceneMove)(int)scene.Zones[zone - 1].A.x != SceneMove.Flame || x < near || y < near || x >= width - near || y >= painted.Length / width - near) return false;
                for (int dy = -near; dy <= near; dy += 2) for (int dx = -near; dx <= near; dx += 2) if (Light(painted[i + dy * width + dx]) < .45f) return false;
                return true;
            }).ToArray();
            Assert.Greater(deep.Length, scene.HasHoles ? 20 : 50);
            for (int k = 0; k < 12; k++)
            {
                float t = 2.07f + k * 4.12f;
                living.Draw(t);
                var now = Shown(living.Image);
                int dark = deep.Count(i => Light(now[i]) < .27f);
                Assert.LessOrEqual(dark, 4, $"{name} after {t} seconds: something dark in the middle of the fire");
            }
        }

        // Around each piece the place it can reach, in the picture's pixels, and the picture of what is behind them.
        private static System.Collections.Generic.Dictionary<int, Rect> Boxes(string name, out Color32[] behind)
        {
            var boxes = new System.Collections.Generic.Dictionary<int, Rect>();
            var scene = LivingScenes.For(name);
            behind = null;
            if (scene.Pieces.Length == 0) return boxes;
            behind = Saved(name, true, out int width);
            for (int i = 0; i < behind.Length; i++)
            {
                int number = behind[i].a / 8;
                if (number is 0 or 31) continue;
                var here = new Rect(i % width, i / width, 1, 1);
                if (boxes.TryGetValue(number, out var box)) here = Rect.MinMaxRect(Mathf.Min(box.xMin, here.xMin), Mathf.Min(box.yMin, here.yMin), Mathf.Max(box.xMax, here.xMax), Mathf.Max(box.yMax, here.yMax));
                boxes[number] = here;
            }
            foreach (int number in boxes.Keys.ToArray())
            {
                var piece = scene.Pieces[number - 1];
                float far = (piece.Turns ? piece.Length * piece.By * Mathf.Deg2Rad + Mathf.Max(piece.Aside.x, piece.Aside.y) : piece.By) + scene.Cell * 1.5f + 2f;
                var box = boxes[number];
                boxes[number] = Rect.MinMaxRect(box.xMin - far, box.yMin - far, box.xMax + far, box.yMax + far);
            }
            return boxes;
        }

        [TestCaseSource(nameof(Pictures))]
        public void WhatSwingsIsWholeAndHasSomethingBehindIt(string name)
        {
            var scene = LivingScenes.For(name);
            Assert.AreEqual(scene.Pieces.Length > 0, Saved(name, true, out _) != null, "only a picture with pieces has something behind them");
            var boxes = Boxes(name, out var behind);
            CollectionAssert.AreEqual(Enumerable.Range(1, scene.Pieces.Length), boxes.Keys.OrderBy(n => n), "every piece has a place in SceneMasks.txt");
            if (behind == null) return;
            var faults = SceneGapCheck.Look(scene, SceneMaskPainter.Backed(Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(Picture(name))), out int wide)), behind, wide, Recipe(name).IsSoft);
            Assert.IsEmpty(faults, name + ": what stays behind when it swings away: " + string.Join("; ", faults));
            using (var file = SceneMaskFile.Unpack(File.ReadAllBytes(SceneMaskPainter.Packed(name)))) Assert.AreEqual(SceneMaskPainter.Stamp(Recipe(name)), file.Stamp, "SceneMasks.txt or LivingScenes was changed: Tools > Pachari > Paint scene masks");
            int width = Picture(name).width;
            for (int i = 0; i < behind.Length; i++)
            {
                int number = behind[i].a / 8;
                if (number is 0 or 31) continue;
                // The shader looks no farther than the piece's own measures: what lies beyond would be cut off.
                var piece = scene.Pieces[number - 1];
                Vector2 far = new Vector2(i % width, i / width) - piece.Root;
                if (piece.Turns) Assert.Less(far.magnitude, piece.Length, $"{name}, piece {number} is longer than it says");
                else
                {
                    float along = Vector2.Dot(far, piece.Axis), across = Mathf.Abs(far.y * piece.Axis.x - far.x * piece.Axis.y);
                    Assert.That(along, Is.InRange(-4f, piece.Length), $"{name}, piece {number} is longer than it says");
                    Assert.Less(across + Mathf.Abs(piece.By), piece.Half, $"{name}, piece {number} is wider than it says");
                }
            }
        }

        [Test]
        public void AThinLineLeftBehindInTheSkyIsFound()
        {
            const string name = "hunting";
            var scene = LivingScenes.For(name);
            var picture = SceneMaskPainter.Backed(Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(Picture(name))), out int width));
            var behind = Saved(name, true, out _);
            Assert.IsEmpty(SceneGapCheck.Threads(scene, picture, behind, width, new[] { 2 }));
            // A bit of dark outline in the sky behind the tip of the big branch, one pixel wide.
            int drawn = 0;
            for (int x = 1330; x < 1362; x++)
                for (int y = 90; y < 180; y++)
                    if (behind[y * width + x].a == 2 * 8) { behind[y * width + x] = new Color32(6, 10, 26, 2 * 8); drawn++; break; }
            Assert.Greater(drawn, 20);
            var found = SceneGapCheck.Threads(scene, picture, behind, width, new[] { 2 });
            Assert.IsNotEmpty(found);
            Assert.IsTrue(found.All(t => t.Piece == 2 && t.IsDark));
        }

        [Test]
        public void WhatFloatsStaysInItsWaterAndItsMirrorImageGoesAlong()
        {
            var sea = LivingScenes.For("water_sea");
            var ship = sea.Pieces.Single(p => p.Water > 0f);
            Assert.Less(ship.Keel, ship.Water, "the hull goes on under the water line, so no gap can open there");
            Assert.LessOrEqual(ship.Aside.y, .5f, "it rises and sinks by one pixel in all");
            var behind = Saved("water_sea", true, out int width);
            int hull = System.Array.FindLastIndex(behind, p => p.a / 8 == 1) / width;
            Assert.Greater(hull, ship.Keel, "the dark line under the hull is cut out with it");
            var pond = LivingScenes.For("water_pond");
            int mirror = System.Array.FindIndex(pond.Pieces, p => p.MirrorOf > 0);
            for (float t = 0f; t < 30f; t += .37f)
            {
                Assert.Less(Mathf.Abs(ship.Now(t, 0).by), 3.01f);
                Vector4 one = pond.PieceNow(pond.Pieces[mirror].MirrorOf - 1, t), other = pond.PieceNow(mirror, t);
                Assert.AreEqual((one.x, one.z, one.w), (-other.x, other.z, -other.w));
            }
        }

        [Test]
        public void LanternsSwingSlowlyAndTheirLightGoesWithThem()
        {
            int lanterns = 0;
            foreach (string name in Pictures)
            {
                var scene = LivingScenes.For(name);
                for (int i = 0; i < scene.Lights.Length; i++)
                {
                    var light = scene.Lights[i];
                    if (light.Piece == 0) continue;
                    lanterns++;
                    var piece = scene.Pieces[light.Piece - 1];
                    Assert.IsTrue(piece.Turns, name);
                    Assert.That(piece.By, Is.InRange(2f, 4f), name);
                    Assert.That(piece.Seconds, Is.InRange(2.5f, 4f), name);
                    float left = float.MaxValue, right = float.MinValue;
                    for (float t = 0f; t < 60f; t += .1f)
                    {
                        Vector2 at = scene.LightNow(i, t);
                        Assert.AreEqual((light.At - piece.Root).magnitude, (at - piece.Root).magnitude, .01f, "stiff: always as far from the hook");
                        (left, right) = (Mathf.Min(left, at.x), Mathf.Max(right, at.x));
                    }
                    Assert.Greater(right - left, scene.HasHoles ? .7f : 1f, name);
                }
            }
            Assert.Greater(lanterns, 1);
        }

        [Test]
        public void NoTwoLightsFlickerInStep()
        {
            foreach (var kind in new[] { LightKind.Fire, LightKind.Candle, LightKind.Lamp })
                for (int one = 0; one < LivingScene.MostLights; one++)
                    for (int two = one + 1; two < LivingScene.MostLights; two++)
                    {
                        var light = new SceneLight(kind, 0f, 0f, 100f, 1f, Color.white);
                        float ab = 0f, aa = 0f, bb = 0f;
                        for (float t = 0f; t < 120f; t += .1f) { float a = light.Now(t, one), b = light.Now(t, two); ab += a * b; aa += a * a; bb += b * b; }
                        Assert.Less(ab / Mathf.Sqrt(aa * bb), .6f, $"{kind} {one} and {two}");
                    }
        }

        [Test]
        public void EveryPageOfASkillEveryWaterAndEveryDungeonPictureLives()
        {
            var database = AssetDatabase.LoadAssetAtPath<Pachari.Skills.SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            // The page of fishing always shows one of its waters.
            var shown = database.Skills.Where(s => s.Backdrop != null && s.Id != "fishing").Select(s => s.Backdrop.name)
                .Concat(database.Skills.SelectMany(s => s.Actions).Select(a => a.AreaScene).Where(a => !string.IsNullOrEmpty(a)))
                .Concat(Resources.LoadAll<Texture2D>("Pachari/Dungeons").Select(t => t.name)).Distinct().ToList();
            Assert.Greater(shown.Count, 25);
            foreach (string name in shown)
            {
                Assert.IsNotNull(LivingScenes.For(name), name);
                Assert.IsNotEmpty(SceneLifeBook.For(name), name);
            }
        }

        [Test]
        public void InTheTownOnlyPlantsMove()
        {
            var layout = Pachari.Town.TownLayout.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(TownPictures.LayoutPath).text);
            foreach (var ground in layout.grounds)
            {
                string name = "town_ground_" + ground.name;
                Assert.IsNotNull(LivingScenes.For(name), name);
                var mask = Saved(name, false, out int across);
                void Firm(string what, float x, float y, int around)
                {
                    for (int b = -around; b <= around; b += 2)
                        for (int a = -around; a <= around; a += 2) Assert.AreEqual(0, mask[((int)y + b) / 2 * across + ((int)x + a) / 2].g, $"{name}: {what} at {x + a}, {y + b}");
                }
                for (int i = 0; i + 1 < ground.lamps.Length; i += 2) Firm("a lamp", ground.lamps[i], ground.lamps[i + 1], 14);
                foreach (var house in layout.buildings) Firm("the door of " + house.id, house.door[0], house.door[1], 20);
                foreach (var (x, y) in new[] { (1190, 622), (1268, 622), (1227, 640) }) Firm("the logs and stones of the camp fire", x, y, 6);
                foreach (var (x, y) in new[] { (140, 350), (600, 590), (1650, 604), (2200, 370), (2450, 850), (1920, 1145), (560, 1153), (45, 800), (1220, 850), (1255, 1250) }) Firm("the road", x, y, 14);
                for (int y = 0; y < mask.Length / across; y++) Assert.AreEqual(0, mask[y * across].g + mask[y * across + across - 1].g, name + ": nothing comes in from outside");
            }
        }

        [Test]
        public void OneNumberMakesAPictureCalmerOrLivelier()
        {
            var sway = MoveZone.Sway(6f, 2f, 1f, 300f, 300f, .1f);
            Assert.AreEqual(3f, sway.Stronger(.5f).A.y, 1e-4f);
            Assert.AreEqual(sway.A.w, sway.Stronger(.5f).A.w, 1e-4f, "plants keep their rhythm");
            Assert.AreEqual(12f, MoveZone.Drift(40f, 0f, 8f).Stronger(1.5f).A.w, 1e-4f, "clouds pass faster");
            foreach (string name in Pictures)
                foreach (var zone in LivingScenes.For(name).Zones) Assert.AreEqual(zone.A, zone.Stronger(1f).A, name);
        }

        [Test]
        public void ALightStaysNearWhatWasPainted()
        {
            foreach (string name in Pictures)
                foreach (var (light, seed) in LivingScenes.For(name).Lights.Select((l, i) => (l, i)))
                    for (float t = 0f; t < 60f; t += .05f)
                    {
                        float now = light.Now(t, seed);
                        Assert.That(now, Is.InRange(-.75f * light.Strength, .75f * light.Strength));
                        Assert.Less(Mathf.Abs(light.Now(t + .05f, seed) - now), .45f * light.Strength, "it breathes and flickers, it never flashes");
                    }
        }

        [Test]
        public void MasksLieInTheGameOnlyPacked()
        {
            // As textures they were 127 MB of the game. (The shader lies beside them.)
            var others = Directory.GetFiles(SceneMaskPainter.Folder).Select(Path.GetExtension).Where(e => e is not (".meta" or ".shader" or SceneMaskFile.Ending));
            Assert.IsEmpty(others);
            CollectionAssert.AreEquivalent(Pictures, Directory.GetFiles(SceneMaskPainter.Folder, "*" + SceneMaskFile.Ending).Select(Path.GetFileNameWithoutExtension));
            Assert.Less(Directory.GetFiles(SceneMaskPainter.Folder).Sum(f => new FileInfo(f).Length), 8 * 1024 * 1024);
        }

        [Test]
        public void WhatIsPackedComesOutAgain()
        {
            var chance = new System.Random(3);
            var mask = Enumerable.Range(0, 7 * 5).Select(_ => new Color32((byte)chance.Next(256), (byte)chance.Next(256), (byte)chance.Next(3), 255)).ToArray();
            var behind = Enumerable.Range(0, 9 * 4).Select(i => new Color32((byte)(i * 7), 0, (byte)(i / 9), (byte)(chance.Next(32) * 8))).ToArray();
            using (var both = SceneMaskFile.Unpack(SceneMaskFile.Pack("mark", mask, 7, behind, 9)))
            {
                Assert.AreEqual(("mark", new Vector2Int(7, 5), new Vector2Int(9, 4)), (both.Stamp, both.MaskSize, both.BehindSize));
                CollectionAssert.AreEqual(mask, both.Mask.Reinterpret<Color32>(1).ToArray());
                CollectionAssert.AreEqual(behind, both.Behind.Reinterpret<Color32>(1).ToArray());
            }
            var packed = SceneMaskFile.Pack("", mask, 7, null, 0);
            using (var alone = SceneMaskFile.Unpack(packed)) Assert.AreEqual(Vector2Int.zero, alone.BehindSize);
            Assert.Catch(() => SceneMaskFile.Unpack(packed.Take(packed.Length - 9).ToArray()), "a broken file");
            Assert.Catch(() => SceneMaskFile.Unpack(new byte[] { 137, 80, 78, 71, 13, 10 }), "a PNG");
        }

        [Test]
        public void ClosedBeforeItIsUnpackedNothingHappens()
        {
            for (int i = 0; i < 5; i++) foreach (string name in new[] { "woodworking", "water_reef" })
            {
                var living = LivingPicture.For(Picture(name));
                if (living == null) Assert.Ignore("no graphics card");
                if (i > 2) { System.Threading.Thread.Sleep(120); living.Draw(1f); } // half of it is with the graphics card
                living.Dispose();
                Assert.IsFalse(living.Draw(1f));
                Assert.IsNull(living.Image);
            }
        }

        [Test]
        public void APictureWithoutAMaskStaysAPicture()
        {
            Assert.IsNull(LivingPicture.For(null));
            var unknown = new Texture2D(4, 4) { name = "a_picture_nobody_knows" };
            Assert.IsNull(LivingPicture.For(unknown));
            Object.DestroyImmediate(unknown);
        }
    }
}
