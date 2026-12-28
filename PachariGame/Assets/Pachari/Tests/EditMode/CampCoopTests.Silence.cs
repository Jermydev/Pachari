using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>The host's game stands still while the camp still looks whole, and the connection to Steam is gone. NastyNetTests.Frozen.cs does the same on bad evenings.</summary>
    public partial class CampCoopTests
    {
        [Test]
        public void AShortGapInTheConnectionIsForgivenAndALongOneIsNot()
        {
            var watch = new LineWatch();
            int looks = 0;
            bool there = true;
            bool Lost(float seconds, float frame = .1f)
            {
                for (float t = 0; t < seconds; t += frame) if (watch.IsLost(frame, () => { looks++; return there; })) return true;
                return false;
            }
            Assert.IsFalse(Lost(60));
            Assert.That(looks, Is.InRange(18, 21), "every few seconds, not every frame");
            for (int gap = 0; gap < 5; gap++)
            {
                there = false;
                Assert.IsFalse(Lost(15), "Wi-Fi off and on");
                there = true;
                Assert.IsFalse(Lost(10));
            }
            there = false;
            Assert.IsFalse(Lost(10, 600f), "a computer that slept has not looked meanwhile");
            Assert.IsTrue(Lost(40));
            watch.Reset();
            Assert.IsFalse(Lost(20), "a new camp begins anew");
        }

        // Time passes, but not for the first player: what is sent to them waits.
        private static List<(ulong from, string text)> PassWithout(Net net, FakeLobby frozen, double seconds, System.Action<float> tick)
        {
            const float step = .5f;
            var unread = new List<(ulong, string)>();
            for (double t = 0; t < seconds; t += step)
            {
                tick(step);
                while (net.Mail.Count > 0)
                {
                    var (from, to, text) = net.Mail.Dequeue();
                    if (to == frozen.Id) unread.Add((from, text)); else net.Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
                }
            }
            return unread;
        }

        [Test] public void AGuestIsFreeAgainWhenTheHostsGameIsSilentForTooLong() => Cases.Run(this);
        private void AGuestIsFreeAgainWhenTheHostsGameIsSilentForTooLong([Values] bool dungeon, [Values] bool hasFallen)
        {
            var (net, host, guest) = dungeon ? StartedDungeon() : StartedRaid();
            Pass(net, 10, host, guest);
            if (hasFallen) { guest.Raids.LeaveFight(); net.Deliver(); }
            void Guest(float step)
            {
                guest.Clock.LocalNow = guest.Clock.LocalNow.AddSeconds(step);
                guest.Raids.Tick(step);
                guest.Sync.Tick(step);
            }
            PassWithout(net, host.Lobby, Raids.HostSilentSeconds - 2, Guest);
            Assert.IsTrue(guest.Raids.IsFighting, "it may come back");
            Assert.IsEmpty(guest.Results);
            var unread = PassWithout(net, host.Lobby, 5, Guest);
            Assert.IsFalse(guest.Raids.IsFighting);
            Assert.AreEqual((true, "Player 1's game does not answer, so the fight is over. You lost nothing."), (guest.Results.Single().CutShort, guest.Results.Single().Reason));
            Assert.IsFalse(guest.Raids.IsFightOn, "nothing shows a fight that nobody knows about");

            // The host is back after 50 seconds in one frame: cut short as well, and the supplies are there again.
            foreach (var (from, text) in unread) host.Lobby.Receive(from, text);
            host.Raids.Tick(50);
            host.Sync.Tick(50);
            Pass(net, 5, host, guest);
            Assert.IsFalse(host.Raids.IsFighting || guest.Raids.IsFighting);
            Assert.IsTrue(host.Results.Single().CutShort);
            Assert.AreEqual(1, guest.Results.Count);
            if (!dungeon) AssertSupplies(host.Raids, 2, "nobody was paid");
        }

        [Test]
        public void AnAcceptedTradeCanBeLeftWhenTheHostIsSilentAndIsSettledWhenItSpeaksAgain()
        {
            foreach (bool bothAccepted in new[] { false, true })
            {
                var net = new Net();
                Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3);
                var before = Totals(host, a, b);
                StartTrade(net, a, b);
                a.Sync.SetItem(Bar, 30);
                b.Sync.SetItem(Coal, 20);
                net.Deliver();
                Assert.IsTrue(a.Sync.Accept());
                if (bothAccepted) Assert.IsTrue(b.Sync.Accept());
                void Guests(float step) { a.Sync.Tick(step); b.Sync.Tick(step); }
                var unread = PassWithout(net, host.Lobby, 5, Guests);
                a.Sync.Cancel();
                Assert.AreEqual(TradeStage.Open, a.Sync.Stage, "the answer may only be slow");
                unread.AddRange(PassWithout(net, host.Lobby, 8, Guests));
                Assert.AreEqual(TradeStage.Open, a.Sync.Stage);
                unread.AddRange(PassWithout(net, host.Lobby, 3, Guests));
                Assert.AreEqual(TradeStage.None, a.Sync.Stage);
                Assert.AreEqual("No answer from Player 1. What you offered is held until the host says whether the trade finished.", a.LastNote);
                Assert.IsTrue(a.Session.Trade.HasPending);
                Assert.AreEqual(70, a.Session.Inventory.Count(Bar), "held, not back");
                Assert.IsNotEmpty(a.Sync.HeldText);

                foreach (var (from, text) in unread) host.Lobby.Receive(from, text);
                for (int i = 0; i < 40; i++) { net.Deliver(); foreach (var t in new[] { host, a, b }) t.Sync.Tick(.5f); }
                foreach (var t in new[] { a, b }) Assert.AreEqual((TradeStage.None, false), (t.Sync.Stage, t.Session.Trade.HasPending));
                Assert.AreEqual(bothAccepted ? (70L, 120L, 130L, 80L) : (100L, 100L, 100L, 100L),
                    (a.Session.Inventory.Count(Bar), a.Session.Inventory.Count(Coal), b.Session.Inventory.Count(Bar), b.Session.Inventory.Count(Coal)), "for both or for nobody");
                AssertSameItems(before.items, Totals(host, a, b).items);
            }
        }
    }
}
