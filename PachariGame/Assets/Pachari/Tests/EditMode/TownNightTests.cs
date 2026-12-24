using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Town;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The town level: with every single level the town is a little brighter, and the eyes in the forest are fewer.</summary>
    public class TownNightTests
    {
        private TownLayout layout;

        [SetUp]
        public void SetUp() => layout = TownLayout.Parse(AssetDatabase.LoadAssetAtPath<TextAsset>(TownPictures.LayoutPath).text);

        // The levels of the houses of a town that is rebuilt evenly.
        private static int LevelIn(int townLevel, string id)
        {
            int at = TownCatalog.Buildings.ToList().FindIndex(b => b.Id == id);
            return townLevel / 10 + (at < townLevel % 10 ? 1 : 0);
        }

        private List<TownLight> LightsAt(int townLevel) => TownNight.Lights(layout, TownArt.GroundFor(townLevel), id => LevelIn(townLevel, id));

        [Test]
        public void TheTownGoesFromDarkToBrightWithEveryLevel()
        {
            float Brightness(int level) => layout.grounds[TownArt.GroundFor(level)].brightness * (1f - TownNight.Darkness(layout, TownArt.GroundFor(level), level));
            for (int level = 1; level <= 50; level++) Assert.Greater(Brightness(level), Brightness(level - 1), "town level " + level);
            Assert.Greater(TownNight.Darkness(layout, 0, 0), .5f, "ruins lie in the dark");
            Assert.Less(TownNight.Darkness(layout, 4, 50), .001f, "no night is left over a finished town");
        }

        [Test]
        public void AHouseLightsUpMoreGroundWithEveryLevel()
        {
            foreach (var house in layout.buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    var before = TownNight.Lights(layout, 0, id => id == house.id ? level - 1 : 0)[^(layout.buildings.Length - layout.buildings.ToList().IndexOf(house))];
                    var after = TownNight.Lights(layout, 0, id => id == house.id ? level : 0)[^(layout.buildings.Length - layout.buildings.ToList().IndexOf(house))];
                    Assert.Greater(after.Reach, before.Reach, house.id);
                    Assert.Greater(after.Strength, before.Strength, house.id);
                    Assert.Greater(after.Warmth, before.Warmth, house.id);
                }
        }

        [Test]
        public void TheLanternsAreTheOnesInThePictures()
        {
            Assert.AreEqual(5, layout.grounds.Length);
            var count = layout.grounds.Select(g => g.lamps.Length / 2).ToArray();
            Assert.AreEqual(1, count[0], "muddy");
            Assert.AreEqual(3, count[1], "dry earth");
            for (int i = 1; i < count.Length; i++) Assert.Greater(count[i], count[i - 1], "more lanterns on " + layout.grounds[i].name);
            for (int i = 1; i < count.Length; i++) Assert.Greater(layout.grounds[i].brightness, layout.grounds[i - 1].brightness, layout.grounds[i].name + " is brighter");
        }

        [Test]
        public void FewerEyesWatchABrighterTown()
        {
            Assert.AreEqual(15, TownEyes.CountFor(0));
            for (int level = 1; level <= 50; level++) Assert.LessOrEqual(TownEyes.CountFor(level), TownEyes.CountFor(level - 1));
            Assert.AreEqual(1, TownEyes.CountFor(41));
            Assert.AreEqual(0, TownEyes.CountFor(42));
            Assert.AreEqual(0, TownEyes.CountFor(50));
        }

        [Test]
        public void EyesAreInDarkPlacesOfTheForest()
        {
            var bad = new List<string>();
            foreach (string ground in TownPictures.Grounds.Take(4)) // on the last one nobody looks out any more
            {
                var picture = new Texture2D(2, 2);
                picture.LoadImage(File.ReadAllBytes($"{TownPictures.GroundFolder}town_ground_{ground}.png"));
                var pixels = picture.GetPixels32();
                foreach (var place in TownEyes.Places)
                {
                    float sum = 0f;
                    int count = 0;
                    foreach (int side in new[] { -1, 1 })
                        for (int dy = -4; dy <= 4; dy++)
                            for (int dx = -(int)place.Size; dx <= (int)place.Size; dx++, count++)
                            {
                                var c = pixels[(picture.height - 1 - (int)place.At.y - dy) * picture.width + Mathf.Clamp((int)(place.At.x + side * place.Apart / 2f) + dx, 0, picture.width - 1)];
                                sum += c.r * .3f + c.g * .59f + c.b * .11f;
                            }
                    if (sum / count > 40f) bad.Add($"{place.At} is too bright on {ground}: {sum / count:0}");
                }
                Object.DestroyImmediate(picture);
            }
            foreach (var place in TownEyes.Places)
            {
                if (TownPlan.IsRoad(place.Box.xMin, place.Box.center.y) || TownPlan.IsRoad(place.Box.xMax, place.Box.center.y)) bad.Add(place.At + " is on a road");
                if (!new Rect(0, 0, TownPlan.Width, TownPlan.Height).Contains(place.Box.min) || place.Box.yMax > TownPlan.Height) bad.Add(place.At + " is cut off");
                if (TownEyes.Places.Any(other => other.At != place.At && other.Box.Overlaps(place.Box))) bad.Add(place.At + " touches another pair");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void PaintingTheNightIsQuick()
        {
            int w = Mathf.CeilToInt(layout.Width / (float)TownVeil.Cell), h = Mathf.CeilToInt(layout.Height / (float)TownVeil.Cell);
            var into = new Color32[w * h];
            var lights = LightsAt(43);
            TownVeil.Paint(into, w, h, lights, .5f);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) TownVeil.Paint(into, w, h, lights, .5f);
            TestContext.WriteLine($"{watch.Elapsed.TotalMilliseconds / 10:0.0} ms, {w}x{h}");
            Assert.Less(watch.Elapsed.TotalMilliseconds / 10, 60);
            Assert.Greater(into[w * (h - 1)].a, 100, "the corner of the forest is dark");
        }
    }
}
