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
            new[] { "Assets/Pachari/Resources/Pachari/Backdrops/", "Assets/Pachari/Art/SkillBackdrops/", "Assets/Pachari/Resources/Pachari/Frontier/", "Assets/Pachari/Resources/Pachari/Dungeons/", "Assets/Pachari/Resources/Pachari/Town/", "Assets/Pachari/TownArt/Houses/" }
                .Select(folder => AssetDatabase.LoadAssetAtPath<Texture2D>(folder + name + ".png")).First(t => t != null);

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

        private static Color32[] Turned(Color32[] pixels, int width)
        {
            var turned = new Color32[pixels.Length];
            for (int row = 0, rows = pixels.Length / width; row < rows; row++) System.Array.Copy(pixels, (rows - 1 - row) * width, turned, row * width, width);
            return turned;
        }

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

        // ---- Four rules that every picture keeps. Each picture is read, unpacked and drawn once, and all four look at it. ----

        private enum Rule { PartsFit, OnlyPartsMove, NothingDarkInAFlame, WhatSwingsIsWhole }

        private static System.Collections.Generic.Dictionary<Rule, System.Collections.Generic.List<string>> faults;
        private static int looked;

        [OneTimeSetUp, OneTimeTearDown]
        public void Forget() => faults = null;

        [Test, Timeout(600000)] public void ThePartsOfEveryPictureFitItsMask() => Keeps(Rule.PartsFit);
        [Test, Timeout(600000)] public void OnlyThePartsOfAPictureMove() => Keeps(Rule.OnlyPartsMove);
        [Test, Timeout(600000)] public void NoLogAndNoWallComesUpInAFlame() => Keeps(Rule.NothingDarkInAFlame);
        [Test, Timeout(600000)] public void WhatSwingsIsWholeAndHasSomethingBehindIt() => Keeps(Rule.WhatSwingsIsWhole);

        private static void Keeps(Rule rule)
        {
            if (faults == null) LookAtAll();
            Assert.Greater(looked, 60);
            if (rule is Rule.OnlyPartsMove or Rule.NothingDarkInAFlame && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics card");
            Assert.IsEmpty(faults[rule], $"{faults[rule].Count} faults:\n" + string.Join("\n", faults[rule]));
        }

        private static void LookAtAll()
        {
            faults = System.Enum.GetValues(typeof(Rule)).Cast<Rule>().ToDictionary(r => r, _ => new System.Collections.Generic.List<string>());
            looked = 0;
            var recipes = SceneMaskPainter.Read(File.ReadAllLines(SceneMaskPainter.Recipes)).ToDictionary(r => r.Name);
            foreach (string name in Pictures)
            {
                // A fault never ends the round: the next rule and the next picture still get their turn.
                void Try(Rule rule, System.Action<System.Action<string>> look)
                {
                    void Fault(string what) => faults[rule].Add(name + ": " + what);
                    try { look(Fault); }
                    catch (System.Exception problem) { Fault(problem.GetType().Name + ", " + problem.Message); }
                }
                Seen seen = null;
                Try(Rule.PartsFit, _ => seen = new Seen(name, recipes[name]));
                if (seen == null) continue;
                Try(Rule.PartsFit, seen.PartsFit);
                Try(Rule.WhatSwingsIsWhole, seen.WhatSwingsIsWhole);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Try(Rule.OnlyPartsMove, seen.OnlyPartsMove);
                    if (seen.Scene.Zones.Any(z => (SceneMove)(int)z.A.x == SceneMove.Flame)) Try(Rule.NothingDarkInAFlame, seen.NothingDarkInAFlame);
                }
                seen.Close();
                looked++;
            }
        }

        /// <summary>One picture with its mask and what is behind its pieces.</summary>
        private sealed class Seen
        {
            public readonly LivingScene Scene;
            private readonly SceneMaskPainter.Recipe recipe;
            private readonly Texture2D picture;
            private readonly Color32[] painted, mask, behind;
            private readonly int width, across;
            private readonly string stamp;
            private LivingPicture living;

            public Seen(string name, SceneMaskPainter.Recipe recipe)
            {
                Scene = LivingScenes.For(name);
                this.recipe = recipe;
                picture = Picture(name);
                painted = Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)), out width);
                using var file = SceneMaskFile.Unpack(File.ReadAllBytes(SceneMaskPainter.Packed(name)));
                across = file.MaskSize.x;
                stamp = file.Stamp;
                mask = Turned(file.Mask.Reinterpret<Color32>(1).ToArray(), across);
                behind = file.BehindSize.x == 0 ? null : Turned(file.Behind.Reinterpret<Color32>(1).ToArray(), file.BehindSize.x);
            }

            public void Close() => living?.Dispose();

            private Color32[] After(float seconds)
            {
                if (living == null) { living = LivingPicture.For(picture); living.WaitUntilReady(); }
                living.Draw(seconds);
                return Shown(living.Image);
            }

            private static float Light(Color32 c) => (.3f * c.r + .59f * c.g + .11f * c.b) / 255f;

            public void PartsFit(System.Action<string> fault)
            {
                if ((picture.width, picture.height) != (recipe.Width, recipe.Height)) { fault("the mask was drawn for another size"); return; }
                if (Scene.Zones.Length + Scene.Pieces.Length + Scene.Lights.Length == 0 && Scene.Stars == null) fault("nothing in it moves");
                if (Scene.Zones.Length > LivingScene.MostZones || Scene.Pieces.Length > LivingScene.MostPieces || Scene.Lights.Length > LivingScene.MostLights || Scene.Veils.Length > 2) fault("more parts than the shader can hold");
                foreach (var light in Scene.Lights) if (!new Rect(0, 0, picture.width, picture.height).Contains(light.At)) fault($"a light outside of the picture at {light.At}");
                var backed = SceneMaskPainter.Backed(painted);
                var fresh = SceneMaskPainter.Paint(recipe, backed, Scene.HasHoles && Scene.Pieces.Length > 0 ? SceneMaskPainter.PaintBehind(recipe, backed) : null);
                var there = fresh.Select(m => m.r / 17).Where(z => z > 0).Distinct().OrderBy(z => z).ToArray();
                if (!there.SequenceEqual(Enumerable.Range(1, Scene.Zones.Length))) fault($"{Scene.Zones.Length} parts, but the mask has {string.Join(", ", there)}");
                bool bends = Scene.Zones.Any(z => (SceneMove)(int)z.A.x == SceneMove.Bend); // then blue says which plant it is, and in a house where nothing is behind a lantern
                if (!bends && !Scene.HasHoles && Scene.Veils.Length > 0 != fresh.Any(m => m.b % 128 > 0)) fault("mist or rays need a place too");
                if ((Scene.Rain != null || Scene.Stars != null) != fresh.Any(m => m.a == 0)) fault("rain and shooting stars need an open sky, and only they");
                if (fresh.Length != mask.Length || fresh.Zip(mask, Apart).Any(d => d != 0) || fresh.Zip(mask, (a, b) => a.a != b.a).Any(other => other)) fault("SceneMasks.txt was changed: Tools > Pachari > Paint scene masks");
                // The shader looks in each band only at what can reach it: whatever swings, it must stay in the bands that know it.
                var (lights, pieces) = Scene.Reaches(picture.height);
                for (int band = 0; band < LivingScene.Bands; band++)
                {
                    float top = band * picture.height / (float)LivingScene.Bands, bottom = top + picture.height / (float)LivingScene.Bands;
                    for (float t = 0f; t < 20f; t += 1.7f)
                    {
                        for (int i = 0; i < Scene.Lights.Length; i++)
                        {
                            float y = Scene.PlaceNow(i, t).y, far = Scene.Lights[i].Radius;
                            if (y + far > top && y - far < bottom && (i < lights[band].x || i >= lights[band].y)) { fault($"light {i} is cut off in band {band}"); return; }
                        }
                        for (int i = 0; i < Scene.Pieces.Length; i++)
                        {
                            float y = Scene.Pieces[i].Root.y + (Scene.Pieces[i].Turns ? Scene.PieceNow(i, t).w : 0f), far = Scene.Pieces[i].Length;
                            if (y + far > top && y - far < bottom && (i < pieces[band].x || i >= pieces[band].y)) { fault($"piece {i + 1} is cut off in band {band}"); return; }
                        }
                    }
                }
            }

            public void OnlyPartsMove(System.Action<string> fault)
            {
                var boxes = Boxes().Values.ToList();
                var plain = new RenderTexture(picture.width, picture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(picture, plain);
                var shown = Shown(plain);
                Object.DestroyImmediate(plain);
                Color32[] early = After(3f), late = After(4.3f);
                // What hangs on a house is small: over a few seconds each of its pixels has had the time to move.
                var swings = new[] { early, late }.Concat(boxes.Count == 0 ? Enumerable.Empty<Color32[]>() : new[] { 5.5f, 6.4f, 7.7f }.Select(After)).ToArray();
                int swung = 0, fine = living.Image.width / width; // small pictures with pieces are drawn finer
                if (living.Image.width > Mathf.Max(width, 1672)) fault("drawn larger than needed");
                // Where things swing, and where the light plays.
                bool[] hangs = new bool[shown.Length], lit = new bool[shown.Length];
                void Mark(bool[] map, Rect box, System.Func<Vector2, bool> inside)
                {
                    for (int y = Mathf.Max(0, (int)box.yMin); y < Mathf.Min(picture.height, box.yMax + 1f); y++)
                        for (int x = Mathf.Max(0, (int)box.xMin); x < Mathf.Min(width, box.xMax + 1f); x++) if (inside(new Vector2(x, y))) map[y * width + x] = true;
                }
                foreach (var box in boxes) Mark(hangs, box, box.Contains);
                foreach (var light in Scene.Lights) Mark(lit, new Rect(light.At - Vector2.one * light.Radius, Vector2.one * light.Radius * 2f), p => (light.At - p).sqrMagnitude <= light.Radius * light.Radius);
                int step = width / across, still = 0, moved = 0, parts = 0, wrong = 0, first = 0;
                for (int i = 0; i < shown.Length; i++)
                {
                    int x = i % width, y = i / width, at = y * fine * living.Image.width + x * fine;
                    if (hangs[i])
                    {
                        foreach (var s in swings) if (Apart(early[at], s[at]) > 6) { swung++; break; }
                        continue;
                    }
                    var m = mask[y / step * across + x / step];
                    if (m.r == 0 && m.b % 128 == 0)
                    {
                        if (lit[i] || m.a == 0) continue; // in the open sky it rains, or a star flies
                        still++;
                        if (Apart(shown[i], late[at]) > 2 && wrong++ == 0) first = i;
                    }
                    else if (m.g > 128 && Scene.Zones[m.r / 17 - 1].A is { x: 1f, y: 0f, z: 0f }) { } // only light runs over it
                    else if (m.g > 128) { parts++; if (Apart(early[at], late[at]) > 3) moved++; }
                }
                if (wrong > 0) fault($"{wrong} pixels should stand still, the first at {first % width}, {first / width}");
                if (still <= 1000) fault($"only {still} pixels stand still");
                if (parts > 0 && moved <= parts / 12) fault($"the moving parts hardly move: {moved} of {parts} pixels");
                if (boxes.Count > 0 && swung <= (Scene.HasHoles ? 20 : 40) * boxes.Count) fault($"what hangs hardly swings: {swung} pixels");
            }

            public void NothingDarkInAFlame(System.Action<string> fault)
            {
                int step = width / across;
                // Deep in the painted flame: bright all around, so that a basket that swings a little changes nothing.
                int[] Deep(int near) => Enumerable.Range(0, painted.Length).Where(i =>
                {
                    int x = i % width, y = i / width, zone = mask[y / step * across + x / step].r / 17;
                    if (zone == 0 || (SceneMove)(int)Scene.Zones[zone - 1].A.x != SceneMove.Flame || x < near || y < near || x >= width - near || y >= painted.Length / width - near) return false;
                    for (int dy = -near; dy <= near; dy += 2) for (int dx = -near; dx <= near; dx += 2) if (Light(painted[i + dy * width + dx]) < .45f) return false;
                    return true;
                }).ToArray();
                var deep = Deep(6);
                if (deep.Length <= 50) deep = Deep(2); // the fire of a house and the flame of a lamp are small
                if (deep.Length <= 10) { fault("no flame is painted where the mask has one"); return; }
                int fine = After(0f).Length == painted.Length ? 1 : living.Image.width / width;
                for (int k = 0; k < 6; k++)
                {
                    float t = 2.07f + k * 8.24f;
                    var now = After(t);
                    int dark = deep.Count(i => Light(now[i / width * fine * living.Image.width + i % width * fine]) < .27f);
                    if (dark > 4) { fault($"after {t} seconds {dark} dark pixels in the middle of the fire"); return; }
                }
            }

            public void WhatSwingsIsWhole(System.Action<string> fault)
            {
                if (Scene.Pieces.Length > 0 != (behind != null)) { fault("only a picture with pieces has something behind them"); return; }
                if (behind == null) return;
                var missing = Enumerable.Range(1, Scene.Pieces.Length).Except(Boxes().Keys).ToArray();
                if (missing.Length > 0) fault("no place in SceneMasks.txt for piece " + string.Join(", ", missing));
                foreach (var gap in SceneGapCheck.Look(Scene, SceneMaskPainter.Backed(painted), behind, width, recipe.IsSoft)) fault("what stays behind when it swings away: " + gap);
                if (SceneMaskPainter.Stamp(recipe) != stamp) fault("SceneMasks.txt or LivingScenes was changed: Tools > Pachari > Paint scene masks");
                // The shader looks no farther than the piece's own measures: what lies beyond would be cut off.
                var beyond = new System.Collections.Generic.SortedSet<int>();
                for (int i = 0; i < behind.Length; i++)
                {
                    int number = behind[i].a / 8;
                    if (number is 0 or 31 || number > Scene.Pieces.Length) continue;
                    var piece = Scene.Pieces[number - 1];
                    Vector2 far = new Vector2(i % width, i / width) - piece.Root;
                    float along = Vector2.Dot(far, piece.Axis), aside = Mathf.Abs(far.y * piece.Axis.x - far.x * piece.Axis.y);
                    if (piece.Turns ? far.magnitude >= piece.Length : along < -4f || along > piece.Length || aside + Mathf.Abs(piece.By) >= piece.Half) beyond.Add(number);
                }
                if (beyond.Count > 0) fault("longer or wider than it says: piece " + string.Join(", ", beyond));
            }

            // Around each piece the place it can reach, in the picture's pixels.
            private System.Collections.Generic.Dictionary<int, Rect> Boxes()
            {
                var boxes = new System.Collections.Generic.Dictionary<int, Rect>();
                for (int i = 0; behind != null && i < behind.Length; i++)
                {
                    int number = behind[i].a / 8;
                    if (number is 0 or 31 || number > Scene.Pieces.Length) continue;
                    var here = new Rect(i % width, i / width, 1, 1);
                    if (boxes.TryGetValue(number, out var box)) here = Rect.MinMaxRect(Mathf.Min(box.xMin, here.xMin), Mathf.Min(box.yMin, here.yMin), Mathf.Max(box.xMax, here.xMax), Mathf.Max(box.yMax, here.yMax));
                    boxes[number] = here;
                }
                foreach (int number in boxes.Keys.ToArray())
                {
                    var piece = Scene.Pieces[number - 1];
                    float far = (piece.Turns ? piece.Length * piece.By * Mathf.Deg2Rad + Mathf.Max(piece.Aside.x, piece.Aside.y) : piece.By) + Scene.Cell * 1.5f + 2f;
                    var box = boxes[number];
                    boxes[number] = Rect.MinMaxRect(box.xMin - far, box.yMin - far, box.xMax + far, box.yMax + far);
                }
                return boxes;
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
        public void RainFallsOnlyOutOfItsCloud()
        {
            var rain = LivingScenes.For("water_sea").Rain.Value;
            using var file = SceneMaskFile.Unpack(File.ReadAllBytes(SceneMaskPainter.Packed("water_sea")));
            int width = file.MaskSize.x, top = (int)rain.A.z;
            var mask = Turned(file.Mask.Reinterpret<Color32>(1).ToArray(), width);
            bool Open(int x, int y) => mask[y * width + x].a == 0;
            Assert.AreEqual((float)SceneMove.Clouds, LivingScenes.For("water_sea").Zones[(int)rain.B.w - 1].A.x, "it drifts with a cloud");
            int left = (int)rain.A.x;
            for (int x = left; x < Mathf.Min(width, rain.A.y); x++) Assert.IsFalse(Open(x, top), $"at {x}, {top} the rain would begin in the open sky");
            while (left > 0 && !Open(left - 1, top)) left--;
            // Leaning, it must not come out beside the cloud: three quarters down it is all but gone.
            Assert.GreaterOrEqual(rain.A.x - rain.B.x * .75f * (rain.A.w - rain.A.z), left, "beside the cloud");
            Assert.IsTrue(Enumerable.Range((int)rain.A.x + 30, 60).All(x => Open(x, 190)), "it falls through the open sky");
        }

        [Test]
        public void TheCometCrossesTheSkyEveryFewSeconds()
        {
            var stars = LivingScenes.For("water_lagoon").Stars.Value;
            Vector4[] a = new Vector4[SceneStars.Most], b = new Vector4[SceneStars.Most];
            float last = 0f, seen = 0f, from = 0f;
            int comets = 0, small = 0;
            var heights = new System.Collections.Generic.HashSet<int>();
            for (float t = 14.02f; t < 614f; t += .02f)
            {
                bool now = false;
                for (int i = stars.Now(t, a, b) - 1; i >= 0; i--)
                {
                    Assert.Less(a[i].z, -.75f, "all fly to the left");
                    Assert.Greater(a[i].w, .4f, "and down");
                    if (b[i].w == 0f) { small++; Assert.Less(b[i].z, 1.1f, "the others are small"); continue; }
                    now = true;
                    if (t - seen > .1f)
                    {
                        if (last > 0f) Assert.That(t - last, Is.InRange(4.9f, 9.1f), $"between two comets, at {t}");
                        last = t;
                        from = a[i].x;
                        comets++;
                        heights.Add(Mathf.FloorToInt(a[i].y / 12f));
                    }
                    seen = t;
                    Assert.Less(t - last, 2.1f, "gone after two seconds");
                }
                if (!now && last > 0f && t - seen < .03f)
                {
                    Assert.Greater(seen - last, 1.4f, "long enough to enjoy it");
                    Assert.Greater(from, 380f, "it begins on the right");
                }
            }
            Assert.That(comets, Is.InRange(78, 92));
            Assert.Greater(small, 0, "small ones in between");
            Assert.Greater(heights.Count, 3, "at changing heights");
        }

        [Test]
        public void SmallShootingStarsFlyWhereThereIsNoComet()
        {
            var stars = new SceneStars(new Rect(100f, 0f, 200f, 40f), 300f, size: .5f);
            Vector4[] a = new Vector4[SceneStars.Most], b = new Vector4[SceneStars.Most];
            float last = 0f, seen = 0f;
            int twice = 0;
            for (float t = 10f; t < 610f; t += .02f)
            {
                int now = stars.Now(t, a, b);
                if (now > 1) twice++;
                for (int i = 0; i < now; i++) Assert.AreEqual(0f, b[i].w, "no comet");
                if (now == 0) continue;
                if (t - seen > 1.2f)
                {
                    if (last > 0f) Assert.That(t - last, Is.InRange(3.9f, 9.1f), $"between two stars, at {t}");
                    last = t;
                }
                seen = t;
            }
            Assert.Greater(twice, 0, "now and then two");
        }

        // With an error in it every living picture of the game would be pink.
        [Test]
        public void TheShaderHasNoErrorInAnyOfItsParts()
        {
            foreach (string file in new[] { LivingPicture.ShaderFile, "Pachari/Scenes/LivingGear" })
            {
                var shader = Resources.Load<Shader>(file);
                Assert.IsNotNull(shader, file);
                foreach (bool sky in new[] { false, true })
                {
                    var material = new Material(shader);
                    if (sky) material.EnableKeyword(LivingPicture.OpenSky);
                    for (int pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material, pass, true);
                    Object.DestroyImmediate(material);
                }
                var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(m => $"{m.file} {m.line}: {m.message}").ToArray();
                Assert.IsEmpty(errors, file);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader), file);
            }
        }

        [TestCase("water_kelp"), TestCase("water_sea"), TestCase("water_lagoon")]
        public void ALivingPictureLooksLikeItsPainting(string name)
        {
            var picture = Picture(name);
            var painted = Pixels(File.ReadAllBytes(AssetDatabase.GetAssetPath(picture)), out int width);
            using var living = LivingPicture.For(picture);
            living.WaitUntilReady();
            Assert.IsTrue(living.Draw(5f));
            var shown = Shown(living.Image);
            int fine = living.Image.width / width, pink = 0;
            double apart = 0;
            for (int i = 0; i < painted.Length; i++)
            {
                var now = shown[i / width * fine * living.Image.width + i % width * fine];
                if (now.r > 240 && now.g < 15 && now.b > 240) pink++;
                apart += Apart(painted[i], now);
            }
            Assert.Less(pink, 5, "pink: the shader is broken");
            Assert.Less(apart / painted.Length, 12.0, "far from what was painted");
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
            // The page of fishing always shows one of its waters. The picture of Runecarving is still TEMP (docs/temp_pictures.md): take it out of this line once it is painted.
            var shown = database.Skills.Where(s => s.Backdrop != null && s.Id != "fishing" && s.Id != "runecarving").Select(s => s.Backdrop.name)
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
