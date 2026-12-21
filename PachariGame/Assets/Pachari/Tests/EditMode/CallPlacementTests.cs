using NUnit.Framework;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    public class CallPlacementTests
    {
        private static readonly Rect Button = new(580f, 20f, 72f, 76f), Page = new(292f, 112f, 1300f, 700f);

        [Test]
        public void ACallHangsUnderThePartyButton() =>
            Assert.AreEqual(new Vector2(580f, 104f), CallPlacement.Place(Button, default, Page));

        // 1366 x 768 with large letters, and 1920 x 1080.
        [TestCase(1300f, 700f)]
        [TestCase(1614f, 880f)]
        public void OnThePartyPageItLeavesTheTabsFree(float width, float height)
        {
            var page = new Rect(292f, 112f, width, height);
            var tabs = new Rect(700f, 124f, 500f, 54f);
            var call = new Rect(CallPlacement.Place(Button, tabs, page), new Vector2(CallPlacement.Width, 190f));
            Assert.IsFalse(call.Overlaps(tabs), "the tabs can be pressed");
            Assert.LessOrEqual(call.xMax, page.xMax);
            Assert.LessOrEqual(call.yMax, page.yMax);
        }
    }
}
