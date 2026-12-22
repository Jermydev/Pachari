using System.Collections.Generic;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Where a tip's box goes: beside its thing, on the screen, never over a title or a button.</summary>
    public class GuidePlacementTests
    {
        private static readonly Vector2 Screen = new(1920, 1080), Size = new(300, 112);
        private static readonly GuideSide[] Beside = { GuideSide.Right, GuideSide.Left, GuideSide.Below };
        private static readonly List<Rect> Nothing = new();

        [Test]
        public void ItStandsBesideItsThingWithAnArrowToTheMiddle()
        {
            var row = new Rect(20, 700, 250, 40);
            var spot = GuidePlacement.Place(row, Size, Screen, Beside, Nothing);
            Assert.AreEqual(GuideSide.Right, spot.Side);
            Assert.AreEqual(row.xMax + GuidePlacement.Gap, spot.Box.x);
            Assert.AreEqual(row.center.y, spot.Box.y + spot.Arrow.Value, .01f);
        }

        [Test]
        public void ALineAtTheTopGoesUnderWhatStandsThere()
        {
            var line = new Rect(710, 84, 500, 34);
            Assert.AreEqual(84, GuidePlacement.LineTop(line, Nothing));
            Assert.AreEqual(84, GuidePlacement.LineTop(line, new[] { new Rect(100, 8, 300, 112) }), "that is beside it");
            var tip = new Rect(850, 6, 270, 102);
            Assert.AreEqual(tip.yMax + GuidePlacement.LineGap, GuidePlacement.LineTop(line, new[] { tip }));
            // The first one pushes it onto the second, whichever comes first in the list.
            var under = new Rect(700, 120, 300, 60);
            foreach (var boxes in new[] { new[] { tip, under }, new[] { under, tip } })
                Assert.AreEqual(under.yMax + GuidePlacement.LineGap, GuidePlacement.LineTop(line, boxes));
        }

        [Test]
        public void AtTheEdgeOfTheScreenItTakesTheOtherSide() =>
            Assert.AreEqual(GuideSide.Left, GuidePlacement.Place(new Rect(1800, 500, 100, 40), Size, Screen, Beside, Nothing).Side);

        [Test]
        public void FarBelowItsThingItHasNoArrow()
        {
            var button = new Rect(350, 14, 76, 84);
            var head = new Rect(290, 100, 1300, 160); // the head of the page lies between them
            var spot = GuidePlacement.Place(button, new Vector2(300, 110), new Vector2(1600, 900), new[] { GuideSide.Below }, new[] { head });
            Assert.GreaterOrEqual(spot.Box.y, head.yMax);
            Assert.IsNull(spot.Arrow, "it would point at the search field of the bank");
        }

        [Test]
        public void ItMovesDownFromATitleAndLosesItsArrowWhenThatIsTooFar()
        {
            var row = new Rect(20, 140, 250, 40);
            var title = new Rect(320, 130, 600, 60);
            var spot = GuidePlacement.Place(row, Size, Screen, new[] { GuideSide.Right }, new[] { title });
            Assert.IsFalse(spot.Box.Overlaps(title));
            Assert.Less(spot.Box.y - title.yMax, 10, "no further than it has to");
            Assert.IsNull(spot.Arrow);
        }

        [Test]
        public void ItIsAlwaysOnTheScreenAndNeverOnItsThing()
        {
            for (int x = 0; x < 1900; x += 60)
                for (int y = 0; y < 1060; y += 40)
                {
                    var thing = new Rect(x, y, 90, 36);
                    var box = GuidePlacement.Place(thing, Size, Screen, Beside, Nothing).Box;
                    Assert.IsTrue(box.x >= 0 && box.y >= 0 && box.xMax <= Screen.x && box.yMax <= Screen.y, thing.ToString());
                    Assert.IsFalse(box.Overlaps(thing), thing.ToString());
                }
        }
    }
}
