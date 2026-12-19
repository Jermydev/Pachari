using System.Linq;
using NUnit.Framework;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>Numbers that count up end on exactly the right value, and touches off the screen do nothing.</summary>
    public class LivelyTouchesTests
    {
        [Test]
        public void ANumberRunsOneWayAndEndsExactly()
        {
            foreach (var (from, to) in new[] { (0L, 7L), (100L, 100_000_000_000L), (5_000L, 12L), (3L, 3L), (0L, long.MaxValue) })
            {
                long last = from;
                for (int i = 0; i <= 20; i++)
                {
                    long now = CountUp.Between(from, to, i / 20f);
                    Assert.IsTrue(to >= from ? now >= last && now <= to : now <= last && now >= to, $"{from} to {to}: {last} then {now}");
                    last = now;
                }
                Assert.AreEqual(to, last);
                Assert.AreEqual(to, CountUp.Between(from, to, 9f));
            }
        }

        [Test]
        public void OffTheScreenTheNewNumberIsSimplyShown()
        {
            long shown = -1;
            var counter = new CountUp(new VisualElement(), value => shown = value);
            counter.Set(50, true);
            Assert.AreEqual(50, shown);
            counter.Set(80, true);
            Assert.AreEqual(80, shown);
        }

        [Test]
        public void TouchesOffTheScreenLeaveNothingBehind()
        {
            var root = new VisualElement();
            var item = new VisualElement();
            root.Add(item);
            var lively = new LivelyTouches(root);
            lively.Pop(item);
            lively.Glow(item);
            lively.LevelUp(item, 12);
            Assert.AreEqual(0, item.GetClasses().Count());
            Assert.AreEqual(DisplayStyle.None, root.Q("level-burst").style.display.value);
            Assert.AreEqual(PickingMode.Ignore, root.Q("level-burst").pickingMode);
        }
    }
}
