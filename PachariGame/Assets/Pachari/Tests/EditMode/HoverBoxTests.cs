using NUnit.Framework;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The help box: it finds the right text and always stays on the screen.</summary>
    public class HoverBoxTests
    {
        private static readonly Vector2 Screen = new(1920f, 1080f);
        private static readonly Vector2 Size = new(300f, 60f);

        [Test]
        public void TheNearestTextWins()
        {
            var card = new VisualElement { tooltip = "card" };
            var row = new VisualElement { tooltip = "row" };
            var icon = new VisualElement();
            var plain = new VisualElement();
            card.Add(row); row.Add(icon); card.Add(plain);
            Assert.AreSame(row, HoverBox.OwnerOf(icon));
            Assert.AreSame(card, HoverBox.OwnerOf(plain));
            row.tooltip = " ";
            Assert.AreSame(card, HoverBox.OwnerOf(icon), "an empty text is no text");
            Assert.IsNull(HoverBox.OwnerOf(new VisualElement()));
            Assert.IsNull(HoverBox.OwnerOf(null));
        }

        [Test]
        public void ItSitsUnderASmallButtonWithoutCoveringIt()
        {
            var button = new Rect(400f, 200f, 120f, 36f);
            var at = HoverBox.PlaceFor(new Vector2(450f, 215f), button, Size, Screen);
            Assert.GreaterOrEqual(at.y, button.yMax);
            Assert.Less(at.y, button.yMax + 20f);
        }

        [Test]
        public void ItGoesAboveWhenThereIsNoRoomBelow()
        {
            var button = new Rect(400f, 1030f, 120f, 36f);
            var at = HoverBox.PlaceFor(new Vector2(450f, 1050f), button, Size, Screen);
            Assert.LessOrEqual(at.y + Size.y, button.yMin);
        }

        [Test]
        public void ItIsAlwaysWhollyOnTheScreen()
        {
            for (float x = 0f; x <= 1920f; x += 96f)
                for (float y = 0f; y <= 1080f; y += 54f)
                {
                    var at = HoverBox.PlaceFor(new Vector2(x, y), new Rect(x - 20f, y - 20f, 40f, 40f), Size, Screen);
                    Assert.GreaterOrEqual(at.x, 0f); Assert.GreaterOrEqual(at.y, 0f);
                    Assert.LessOrEqual(at.x + Size.x, 1920f); Assert.LessOrEqual(at.y + Size.y, 1080f);
                }
        }
    }
}
