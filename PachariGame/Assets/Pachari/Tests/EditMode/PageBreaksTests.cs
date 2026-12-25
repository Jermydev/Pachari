using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.UI;

namespace Pachari.Tests
{
    /// <summary>Turning a page of the story never leaves a line cut through at the upper edge.</summary>
    public class PageBreaksTests
    {
        // Paragraphs of so many lines, each 20 high, with 10 between them.
        private static List<(float top, float height, int lines)> Text(params int[] lines)
        {
            var text = new List<(float, float, int)>();
            float top = 0f;
            foreach (int count in lines) { text.Add((top, count * 20f, count)); top += count * 20f + 10f; }
            return text;
        }

        [Test]
        public void APageBeginsAtTheLastParagraphThatIsFarEnoughDown()
        {
            var text = Text(3, 1, 4, 2); // they begin at 0, 70, 100 and 190
            Assert.AreEqual(100f, PageBreaks.Before(text, 60f, 165f));
            Assert.AreEqual(190f, PageBreaks.Before(text, 60f, 190.3f), "the layout rounds");
        }

        [Test]
        public void InALongParagraphItBeginsAtALine()
        {
            var text = Text(20);
            Assert.AreEqual(160f, PageBreaks.Before(text, 110f, 170f));
            Assert.AreEqual(170f, PageBreaks.Before(text, 162f, 170f), "nothing begins there: as far as it was meant to go");
        }

        [Test]
        public void TheLastPageBeginsAtTheNextLine()
        {
            var text = Text(3, 1, 4, 2);
            Assert.AreEqual(120f, PageBreaks.After(text, 101f));
            Assert.AreEqual(100f, PageBreaks.After(text, 100.3f), .5f);
            Assert.AreEqual(400f, PageBreaks.After(text, 400f), "below the text there is none");
            Assert.AreEqual(5f, PageBreaks.After(new List<(float, float, int)>(), 5f));
        }

        [Test] public void EveryPageLeadsOnAndNoLineIsPassedOver() => Cases.Run(this);
        private void EveryPageLeadsOnAndNoLineIsPassedOver([Values(180f, 333f, 700f)] float window)
        {
            var text = Text(Enumerable.Range(0, 60).Select(i => 1 + i * 7 % 5).ToArray());
            float end = text[^1].top + text[^1].height, at = 0f;
            for (int page = 0; at + window < end; page++)
            {
                Assert.Less(page, 100);
                float next = PageBreaks.Before(text, at + window * .55f, at + window * .85f);
                Assert.Greater(next, at);
                Assert.LessOrEqual(next, at + window * .85f + .5f, "what stands below was seen already");
                Assert.IsTrue(text.Any(p => Enumerable.Range(0, p.lines).Any(i => System.Math.Abs(p.top + i * 20f - next) < .5f)), $"{next} is the beginning of a line");
                at = next;
            }
        }
    }
}
