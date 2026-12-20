using System.Linq;
using NUnit.Framework;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>Two friends who ask the same player at once wait in line; the trade itself goes as it always did.</summary>
    public partial class CampCoopTests
    {
        // Who hosts does not matter: the one who is asked, one who asks, or neither.
        private static (Net net, Trader asked, Trader first, Trader second) TwoAsk(int host)
        {
            var net = new Net();
            if (host == 9) JoinTrader(net, 9);
            var all = new Trader[4];
            foreach (int id in new[] { 1, 2, 3 }.OrderBy(i => i != host)) all[id] = JoinTrader(net, (ulong)id);
            Assert.IsTrue(all[2].Sync.Ask(1));
            net.Deliver();
            Assert.IsTrue(all[3].Sync.Ask(1));
            net.Deliver();
            Assert.AreEqual((TradeStage.Asked, 2ul), (all[1].Sync.Stage, all[1].Sync.PartnerId));
            Assert.AreEqual(TradeStage.Asking, all[3].Sync.Stage, "waits");
            return (net, all[1], all[2], all[3]);
        }

        [Test]
        public void TheSecondRequestComesWhenTheFirstIsTurnedDown([Values(1, 2, 3, 9)] int host)
        {
            var (net, asked, first, second) = TwoAsk(host);
            asked.Sync.Reply(false);
            net.Deliver();
            Assert.AreEqual(TradeStage.None, first.Sync.Stage);
            StringAssert.Contains("cannot trade just now", first.LastNote);
            Assert.AreEqual((TradeStage.Asked, 3ul), (asked.Sync.Stage, asked.Sync.PartnerId));
            asked.Sync.Reply(true);
            net.Deliver();
            Assert.AreEqual((TradeStage.Open, TradeStage.Open), (asked.Sync.Stage, second.Sync.Stage));
            var before = Totals(asked, first, second);
            Assert.IsTrue(second.Sync.SetItem(Bar, 7));
            net.Deliver();
            Both(net, asked, second);
            Assert.AreEqual(107, asked.Session.Inventory.Count(Bar));
            AssertSameItems(before.items, Totals(asked, first, second).items);
        }

        [Test]
        public void TheSecondRequestIsTurnedDownWhenTheFirstBecomesATrade([Values(1, 2, 3, 9)] int host)
        {
            var (net, asked, first, second) = TwoAsk(host);
            asked.Sync.Reply(true);
            net.Deliver();
            Assert.AreEqual((TradeStage.Open, TradeStage.Open, TradeStage.None), (asked.Sync.Stage, first.Sync.Stage, second.Sync.Stage));
            StringAssert.Contains("busy", second.LastNote);
            asked.Sync.Cancel();
            net.Deliver();
            Assert.IsTrue(second.Sync.Ask(1));
            net.Deliver();
            Assert.AreEqual(TradeStage.Asked, asked.Sync.Stage, "and may ask again at once");
        }

        [Test]
        public void TheLineMovesWhenSomebodyLeavesOrChangesTheirMind([Values(1, 9)] int host, [Values("first leaves", "first cancels", "second leaves", "second cancels", "asked leaves")] string what)
        {
            var (net, asked, first, second) = TwoAsk(host);
            if (what == "first leaves") net.Leave(first.Lobby);
            if (what == "first cancels") first.Sync.Cancel();
            if (what == "second leaves") net.Leave(second.Lobby);
            if (what == "second cancels") second.Sync.Cancel();
            if (what == "asked leaves") net.Leave(asked.Lobby);
            net.Deliver();
            if (what == "asked leaves")
            {
                Assert.AreEqual((TradeStage.None, TradeStage.None, TradeStage.None), (asked.Sync.Stage, first.Sync.Stage, second.Sync.Stage));
                return;
            }
            bool secondIsNext = what.StartsWith("first");
            Assert.AreEqual((TradeStage.Asked, secondIsNext ? 3ul : 2ul), (asked.Sync.Stage, asked.Sync.PartnerId));
            asked.Sync.Reply(false);
            net.Deliver();
            Assert.AreEqual((TradeStage.None, TradeStage.None, TradeStage.None), (asked.Sync.Stage, first.Sync.Stage, second.Sync.Stage));
        }

        [Test]
        public void ARequestNobodyAnswersMakesWayForTheNext()
        {
            var (net, asked, first, second) = TwoAsk(9);
            second.Sync.Tick(1);
            first.Sync.Tick(TradeSync.AskSeconds + 1);
            net.Deliver();
            Assert.AreEqual((TradeStage.Asked, 3ul), (asked.Sync.Stage, asked.Sync.PartnerId));
            second.Sync.Tick(TradeSync.AskSeconds);
            net.Deliver();
            Assert.AreEqual((TradeStage.None, TradeStage.None), (asked.Sync.Stage, second.Sync.Stage));
        }
    }
}
