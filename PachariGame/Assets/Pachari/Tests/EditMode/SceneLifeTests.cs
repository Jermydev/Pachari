using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The small life in the pictures: there for every skill, in its place, and never much to draw.</summary>
    public class SceneLifeTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void EverySkillPictureAndEveryWaterMoves()
        {
            foreach (var skill in Database.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                if (skill.Backdrop != null) Assert.IsNotEmpty(SceneLifeBook.For(skill.Backdrop.name), skill.Id);
                foreach (var action in skill.Actions.Where(a => !string.IsNullOrEmpty(a.AreaScene)))
                    Assert.IsNotEmpty(SceneLifeBook.For(action.AreaScene), action.Id);
            }
            Assert.IsEmpty(SceneLifeBook.For("a_picture_nobody_knows"));
            Assert.IsEmpty(SceneLifeBook.For(null));
        }

        [Test]
        public void ItIsNeverMuchToDrawAndStaysNearItsPicture()
        {
            var whole = new Rect(0, 0, 1800, 1200);
            var near = new Rect(-260, -260, 2320, 1720);
            var squares = new List<(Rect box, Color colour)>();
            foreach (string picture in SceneLifeBook.Pictures)
            {
                var spots = SceneLifeBook.For(picture);
                Assert.LessOrEqual(spots.Where(s => s.Kind != LifeKind.Glow).Sum(s => s.Count), SceneLife.Most, picture);
                foreach (var spot in spots) Assert.IsTrue(spot.Area.x >= 0 && spot.Area.y >= 0 && spot.Area.x <= 1 && spot.Area.y <= 1, picture);
                for (float t = 0; t < 40; t += 1.7f)
                {
                    squares.Clear();
                    SceneLife.Fill(spots, whole, t, squares);
                    Assert.Less(squares.Count, 200, picture);
                    foreach (var (box, colour) in squares)
                    {
                        Assert.IsTrue(near.Overlaps(box), $"{picture}: {box}");
                        Assert.That(colour.a, Is.InRange(0f, .95f));
                        Assert.Less(box.width, 60f, "small things only");
                    }
                }
            }
        }

        [Test]
        public void NothingJumpsFromOneMomentToTheNext()
        {
            // Two moments a frame apart: whatever is clearly visible has only moved a little.
            var whole = new Rect(0, 0, 1800, 1200);
            List<(Rect box, Color colour)> a = new(), b = new();
            foreach (string picture in SceneLifeBook.Pictures)
                for (float t = 3; t < 30; t += 2.3f)
                {
                    a.Clear(); b.Clear();
                    SceneLife.Fill(SceneLifeBook.For(picture), whole, t, a);
                    SceneLife.Fill(SceneLifeBook.For(picture), whole, t + .02f, b);
                    Assert.AreEqual(a.Count, b.Count);
                    for (int i = 0; i < a.Count; i++)
                        if (a[i].colour.a > .12f && b[i].colour.a > .12f) Assert.Less((a[i].box.center - b[i].box.center).magnitude, 30f, $"{picture} {t}");
                }
        }

        // Pictures without a mask: the open water in them, read off the picture, and the size of the picture.
        private static readonly Dictionary<string, (Vector2 size, Rect[] water)> ByHand = new()
        {
            ["fishing"] = (new Vector2(1536, 1024), new[] { Rect.MinMaxRect(.21f, .33f, .65f, .8f), Rect.MinMaxRect(.31f, .33f, .65f, .93f), Rect.MinMaxRect(.58f, .7f, .662f, .95f), Rect.MinMaxRect(.76f, .3f, .88f, .47f) }),
            ["lake"] = (new Vector2(616, 240), new[] { Rect.MinMaxRect(.24f, .5f, .9f, .6f), Rect.MinMaxRect(.38f, .5f, .7f, .82f) }),
            ["marsh"] = (new Vector2(616, 240), new[] { Rect.MinMaxRect(.42f, .64f, .7f, .92f) }),
        };
        // These two are to be painted again.
        private static readonly string[] NotYet = { "water_kelp", "water_reef" };

        [Test]
        public void ADashOrARingLiesOnLevelWater()
        {
            var faults = new List<string>();
            var squares = new List<(Rect box, Color colour)>();
            foreach (string picture in SceneLifeBook.Pictures.Except(NotYet))
            {
                var flat = SceneLifeBook.For(picture).Where(s => s.Kind is LifeKind.Ripple or LifeKind.Glint).ToArray();
                if (flat.Length == 0) continue;
                var (size, isWater) = WaterOf(picture);
                var small = size * 300f / size.x; // on a card
                foreach (var spot in flat)
                {
                    squares.Clear();
                    for (float t = 0; t < 400; t += .7f) SceneLife.Fill(new[] { spot }, new Rect(Vector2.zero, size), t, squares);
                    int large = squares.Count;
                    for (float t = 0; t < 400; t += .7f) SceneLife.Fill(new[] { spot }, new Rect(Vector2.zero, small), t, squares);
                    int seen = 0, wrong = 0;
                    Vector2 where = default;
                    for (int i = 0; i < squares.Count; i++)
                    {
                        var (box, colour) = squares[i];
                        var whole = i < large ? size : small;
                        if (colour.a < .03f) continue;
                        seen++;
                        if (new[] { box.min, box.max, new Vector2(box.xMin, box.yMax), new Vector2(box.xMax, box.yMin) }.All(corner => isWater(corner / whole))) continue;
                        wrong++;
                        where = box.center / whole;
                    }
                    Assert.Greater(seen, 100, $"{picture}: the {spot.Kind} is never seen");
                    if (wrong > 0) faults.Add($"{picture}: {spot.Kind} {spot.Area} is {100 * wrong / seen} % beside the water, for example at {where.x:0.000}, {where.y:0.000}");
                }
            }
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        // Shares of the picture from its upper left corner. Where a mask is, water is what moves as Water or as Swell; a fall is not level.
        private static (Vector2 size, System.Func<Vector2, bool> isWater) WaterOf(string picture)
        {
            if (LivingScenes.For(picture) is not { } scene) return ByHand.TryGetValue(picture, out var known) ? (known.size, at => known.water.Any(w => w.Contains(at))) : (new Vector2(1536, 1024), _ => false);
            using var file = SceneMaskFile.Unpack(File.ReadAllBytes(SceneMaskPainter.Packed(picture)));
            var size = file.MaskSize;
            byte[] mask = file.Mask.ToArray();
            var level = scene.Zones.Select(z => (SceneMove)Mathf.RoundToInt(z.A.x) is SceneMove.Water or SceneMove.Swell).ToArray();
            return (size, at =>
            {
                int x = Mathf.Clamp((int)(at.x * size.x), 0, size.x - 1), y = Mathf.Clamp((int)(at.y * size.y), 0, size.y - 1);
                int pixel = ((size.y - 1 - y) * size.x + x) * 4, zone = mask[pixel] / 17; // the rows of a mask start at the bottom
                return zone > 0 && mask[pixel + 1] > 0 && level[zone - 1];
            });
        }

        [Test]
        public void ThePictureIsFoundWhereItIsCutOff()
        {
            // A picture twice as wide as the box keeps its height; half of it hangs over the sides.
            Assert.AreEqual(new Rect(-50, 0, 200, 100), SceneLife.Cropped(new Rect(0, 0, 100, 100), 400, 200));
            Assert.AreEqual(new Rect(0, -50, 100, 200), SceneLife.Cropped(new Rect(0, 0, 100, 100), 200, 400));
        }
    }
}
