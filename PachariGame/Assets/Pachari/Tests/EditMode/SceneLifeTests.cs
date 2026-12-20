using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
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
                    Assert.Less(squares.Count, 160, picture);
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

        [Test]
        public void ThePictureIsFoundWhereItIsCutOff()
        {
            // A picture twice as wide as the box keeps its height; half of it hangs over the sides.
            Assert.AreEqual(new Rect(-50, 0, 200, 100), SceneLife.Cropped(new Rect(0, 0, 100, 100), 400, 200));
            Assert.AreEqual(new Rect(0, -50, 100, 200), SceneLife.Cropped(new Rect(0, 0, 100, 100), 200, 400));
        }
    }
}
