using NUnit.Framework;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    public class CallPlacementTests
    {
        private static readonly Rect Button = new(580f, 20f, 72f, 76f);

        [Test]
        public void ACallHangsUnderThePartyButton()
        {
            var call = CallPlacement.Place(Button, default);
            Assert.AreEqual(new Vector2(580f, 104f), call.position);
            Assert.AreEqual(CallPlacement.Width, call.width);
        }

        // The column of rewards at 1366 x 768 with large letters, and at 1920 x 1080.
        [TestCase(1007f, 327f)]
        [TestCase(1400f, 490f)]
        public void OnThePartyPageItStaysInsideTheRewards(float left, float width)
        {
            var rewards = new Rect(left, 226f, width, 280f);
            var call = CallPlacement.Place(Button, rewards);
            Assert.GreaterOrEqual(call.xMin, rewards.xMin, "the supplies beside it can be given");
            Assert.AreEqual(rewards.xMax, call.xMax, .01f);
            Assert.AreEqual(rewards.yMin, call.yMin, "the bosses and the tabs above it can be chosen");
        }
    }
}
