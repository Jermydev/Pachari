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

        [Test] public void TheSecondRequestComesWhenTheFirstIsTurnedDown() => Cases.Run(this);
        private void TheSecondRequestComesWhenTheFirstIsTurnedDown([Values(1, 2, 3, 9)] int host)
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

        [Test] public void TheSecondRequestIsTurnedDownWhenTheFirstBecomesATrade() => Cases.Run(this);
        private void TheSecondRequestIsTurnedDownWhenTheFirstBecomesATrade([Values(1, 2, 3, 9)] int host)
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

        [Test] public void TheLineMovesWhenSomebodyLeavesOrChangesTheirMind() => Cases.Run(this);
        private void TheLineMovesWhenSomebodyLeavesOrChangesTheirMind([Values(1, 9)] int host, [Values("first leaves", "first cancels", "second leaves", "second cancels", "asked leaves")] string what)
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

        [Test] public void TwoWhoAskEachOtherInTheSameMomentGetTheirTrade() => Cases.Run(this);
        private void TwoWhoAskEachOtherInTheSameMomentGetTheirTrade([Values(1, 2, 9)] int host)
        {
            var net = new Net();
            if (host == 9) JoinTrader(net, 9);
            Trader a = JoinTrader(net, host == 2 ? 2ul : 1ul), b = JoinTrader(net, host == 2 ? 1ul : 2ul);
            net.Slow = true;
            Assert.IsTrue(a.Sync.Ask(b.Id) && b.Sync.Ask(a.Id));
            net.Deliver();
            Assert.AreEqual((TradeStage.Open, TradeStage.Open, b.Id, a.Id), (a.Sync.Stage, b.Sync.Stage, a.Sync.PartnerId, b.Sync.PartnerId));
        }

        /// <summary>While both stay in the camp, any one message of a trade may be swallowed by the line: the trade still finishes, once.</summary>
        [Test] public void AnyOneLostMessageIsMadeUpFor() => Cases.Run(this);
        private void AnyOneLostMessageIsMadeUpFor([Values(1, 9)] int host, [Range(0, 16)] int lost)
        {
            var net = new Net();
            Trader third = host == 9 ? JoinTrader(net, 9) : null, a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            var all = new[] { third, a, b }.Where(t => t != null).ToArray();
            net.Slow = true;
            int sent = 0;
            void Pass(float seconds)
            {
                for (float t = 0; t < seconds; t += 1)
                {
                    foreach (var p in all) p.Sync.Tick(1);
                    while (net.Mail.Count > 0)
                    {
                        var (from, to, text) = net.Mail.Dequeue();
                        if (!text.StartsWith("trade:") || sent++ != lost) net.Order.First(o => o.Id == to).Receive(from, text);
                    }
                }
            }
            a.Sync.Ask(2);
            Pass(20);
            Assert.AreEqual(TradeStage.Asked, b.Sync.Stage);
            b.Sync.Reply(true);
            Pass(20);
            Assert.AreEqual((TradeStage.Open, TradeStage.Open), (a.Sync.Stage, b.Sync.Stage));
            Assert.IsTrue(a.Sync.SetItem(Bar, 10) && b.Sync.SetItem(Coal, 30));
            Pass(20);
            Assert.AreEqual((30L, 10L), (a.Sync.Theirs.Items[Coal], b.Sync.Theirs.Items[Bar]));
            Assert.IsTrue(a.Sync.Accept(), a.LastNote);
            Pass(20);
            Assert.IsTrue(b.Sync.TheirAccepted);
            Assert.IsTrue(b.Sync.Accept(), b.LastNote);
            Pass(20);
            foreach (var p in all) Assert.AreEqual((TradeStage.None, false), (p.Sync.Stage, p.Session.Trade.HasPending));
            Assert.AreEqual((90L, 130L, 110L, 70L), (a.Session.Inventory.Count(Bar), a.Session.Inventory.Count(Coal), b.Session.Inventory.Count(Bar), b.Session.Inventory.Count(Coal)));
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

        [Test]
        public void WhoStaysIsNotToldThatTheyLeftThemselves([Values(2, 3)] int leaves)
        {
            var net = new Net();
            var host = JoinTrader(net, 1);
            var a = JoinTrader(net, 2);
            var b = JoinTrader(net, 3);
            StartTrade(net, a, b);
            var (gone, stays) = leaves == 2 ? (a, b) : (b, a);
            // The host hears first who left, and the host's word is faster than Steam's.
            net.Order.Remove(gone.Lobby);
            host.Lobby.List.RemoveAll(m => m.Id == gone.Id);
            host.Lobby.RaiseChanged();
            net.Deliver();
            Assert.AreEqual(TradeStage.None, stays.Sync.Stage);
            StringAssert.DoesNotContain("Player " + stays.Id, stays.LastNote);
            StringAssert.Contains("left the camp", stays.LastNote);
        }
    }
}
