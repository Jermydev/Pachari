using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;

namespace Pachari.Tests
{
    /// <summary>The second review's examples of goods doubled or lost between two games, replayed one message at a time.</summary>
    public partial class CampCoopTests
    {
        /// <summary>The oldest message on its way to this player arrives (messages from one sender keep their order).</summary>
        private static bool Arrive(Net net, ulong to, Func<string, bool> which = null)
        {
            var mail = net.Mail.ToList();
            int i = mail.FindIndex(m => m.to == to && (which == null || which(m.text)));
            if (i < 0) return false;
            var (from, _, text) = mail[i];
            mail.RemoveAt(i);
            net.Mail.Clear();
            foreach (var m in mail) net.Mail.Enqueue(m);
            net.Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
            return true;
        }

        private static void ArriveAll(Net net, ulong to) { while (Arrive(net, to)) { } }

        private static (Net net, Trader host, Trader guest) OffersOnTheTable()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            StartTrade(net, host, guest);
            host.Sync.SetItem(Bar, 50);
            guest.Sync.SetItem(Coal, 30);
            net.Deliver();
            return (net, host, guest);
        }

        private static void AssertNothingMadeOrLost((Dictionary<string, long> items, long gold) before, params Trader[] traders)
        {
            var after = Totals(traders);
            AssertSameItems(before.items, after.items);
            Assert.LessOrEqual(after.gold, before.gold);
        }

        // N1 --------------------------------------------------------------------------------------

        [Test]
        public void TakingBackTwiceQuicklyCannotFinishATradeForOneSideOnly()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            Assert.IsTrue(guest.Sync.Accept());
            net.Deliver();
            // Three quick clicks on the same button, with a delay to the host: take back, take back, accept.
            guest.Sync.Unaccept();
            guest.Sync.Unaccept();
            ArriveAll(net, 1);
            Assert.IsTrue(Arrive(net, 2));
            Assert.IsTrue(guest.Sync.Accept(), guest.LastNote);
            net.Deliver();
            host.Sync.Accept();
            net.Deliver();
            AssertNothingMadeOrLost(before, host, guest);
            Assert.AreEqual(host.Completed, guest.Completed, "for both or for neither");
            Assert.AreEqual(1, guest.Completed);
        }

        [Test]
        public void AnAnswerToAnOldAcceptanceDoesNotCancelTheNewOne()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            // The guest accepts while a change of the host's offer is on its way to them, and then accepts that one too.
            Assert.IsTrue(guest.Sync.Accept());
            host.Sync.SetItem(Bar, 60);
            Assert.IsTrue(Arrive(net, 2, t => t.StartsWith("trade:offered")));
            Assert.IsFalse(guest.Sync.MyAccepted);
            Assert.IsTrue(guest.Sync.Accept(), guest.LastNote);
            net.Deliver();
            Assert.IsTrue(guest.Sync.MyAccepted, "the host refused the first, not this one");
            host.Sync.Accept();
            net.Deliver();
            AssertNothingMadeOrLost(before, host, guest);
            Assert.AreEqual((1, 1), (host.Completed, guest.Completed));
        }

        // N2 --------------------------------------------------------------------------------------

        /// <summary>Both have accepted and the host has decided, but the guest's game died before hearing it.</summary>
        private static (Net net, Trader host, Trader guest, (Dictionary<string, long> items, long gold) before) DecidedButNotHeard()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            Assert.IsTrue(host.Sync.Accept());
            net.Deliver();
            Assert.IsTrue(guest.Sync.Accept());
            ArriveAll(net, 1);
            Assert.AreEqual(1, host.Completed);
            net.Leave(guest.Lobby);
            net.Mail.Clear();
            return (net, host, guest, before);
        }

        private static Trader Reopened(Net net, Trader old)
        {
            var trader = new Trader { Id = old.Id, Session = GameSession.FromSave(0, old.Saved, Database()), Saved = old.Saved, Lobby = net.Join(old.Id).lobby };
            Follow(trader);
            net.Deliver();
            return trader;
        }

        [Test]
        public void AHostOnAnotherProfileDoesNotSayAFinishedTradeNeverHappened()
        {
            var (net, host, guest, before) = DecidedButNotHeard();
            var other = GameSession.CreateNew(1, "Second", DateTime.UtcNow, Database());
            host.Sync.SetSession(other, Database());
            guest = Reopened(net, guest);
            guest.Sync.Tick(11);
            net.Deliver();
            Assert.IsTrue(guest.Session.Trade.HasPending, "this profile cannot know, so the guest keeps waiting");
            AssertSameItems(new Dictionary<string, long> { [Coal] = 70, [Bar] = 100 },
                new Dictionary<string, long> { [Coal] = guest.Session.Inventory.Count(Coal), [Bar] = guest.Session.Inventory.Count(Bar) });

            host.Sync.SetSession(host.Session, Database());
            guest.Sync.Tick(11);
            net.Deliver();
            Assert.IsFalse(guest.Session.Trade.HasPending);
            Assert.AreEqual(150, guest.Session.Inventory.Count(Bar));
            AssertNothingMadeOrLost(before, host, guest);
        }

        // N3 --------------------------------------------------------------------------------------

        [Test]
        public void ARewardForAnotherProfileDoesNotBlockTheNextOne()
        {
            var host = With(30, d => d.raidOwed.AddRange(new[] { 111, 222, 333 }.Select(g => new RaidOwedLine { player = "2", giant = g, level = 30 })));
            // Giant 111 was fought on another profile, 222 hardly touched, 333 properly fought.
            var fighter = With(30, d => d.raidFoughtGiants.AddRange(new[]
            {
                new RaidFoughtGiant { giant = 222, damage = 5 }, new RaidFoughtGiant { giant = 333, damage = RaidCatalog.GiantPool(30) }
            }));
            var net = new Net();
            var first = JoinRaid(net, 1, host);
            var guest = JoinRaid(net, 2, fighter);
            long gold = fighter.Gold;
            Pass(net, 8, first, guest);
            Assert.AreEqual(gold + 30L * RaidCatalog.Giant.Gold, fighter.Gold);
            CollectionAssert.AreEquivalent(new[] { 111, 222 }, first.Raids.Board.owed.Select(o => o.giant));
        }

        // N4 --------------------------------------------------------------------------------------

        [Test]
        public void AGiftIsNotDoubledWhenTheGiversGameDiesRightAfter()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 80);
            var saved = guest.Session.ToSaveData(DateTime.UtcNow);
            guest.Raids.Settled += () => saved = guest.Session.ToSaveData(DateTime.UtcNow);
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Raids.Give(boss, item, 80));
            ArriveAll(net, 1); // the host takes them
            int stocked = host.Raids.Stocked(boss, item);
            Assert.Greater(stocked, 0);
            net.Leave(guest.Lobby);
            net.Mail.Clear();

            guest = JoinRaid(net, 2, GameSession.FromSave(0, saved, Database()));
            Assert.AreEqual(0, guest.Has(item), "the camp has them, or may have them");
            Pass(net, 8, host, guest);
            Assert.AreEqual(stocked, host.Raids.Stocked(boss, item), "counted once");
            Assert.AreEqual(80 - stocked, guest.Has(item));
            Assert.IsFalse(guest.Raids.IsGiving);
        }

        [Test]
        public void AGiftIsNotDoubledWhenTheGiverLeavesBeforeTheAnswer()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 10);
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Raids.Give(boss, item, 10));
            ArriveAll(net, 1);
            net.Leave(guest.Lobby);
            net.Mail.Clear();
            Assert.AreEqual(10, host.Raids.Stocked(boss, item));
            Assert.AreEqual(0, guest.Has(item));
            guest = JoinRaid(net, 2, guest.Session);
            Pass(net, 8, host, guest);
            Assert.AreEqual((10, 0L), (host.Raids.Stocked(boss, item), guest.Has(item)));
        }

        // N5 --------------------------------------------------------------------------------------

        [Test]
        public void AClockSetAheadDoesNotGiveAHeldTradeBack()
        {
            var (_, host, guest, _) = DecidedButNotHeard();
            var data = guest.Saved;
            data.tradePendingUtcTicks = DateTime.UtcNow.AddDays(-8).Ticks; // what the save looks like with the clock eight days on
            data.lastSavedUtcTicks = data.tradePendingUtcTicks;
            var alone = GameSession.FromSave(0, data, Database());
            var now = DateTime.Now;
            var sync = new TradeSync(new FakeLobby { Net = new Net() }) { Now = () => now };
            sync.SetSession(alone, Database());
            for (int i = 0; i < 100; i++) { sync.Tick(1); now = now.AddDays(1); } // and someone playing with the clock
            Assert.IsTrue(alone.Trade.HasPending, "the host has the goods: they must not come back as well");
            Assert.AreEqual(70, alone.Inventory.Count(Coal));
            Assert.AreEqual(130, host.Session.Inventory.Count(Coal));
        }

        [Test]
        public void AHostCutOffRightAfterDecidingSettlesItsOwnTradeAlone()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            Assert.IsTrue(guest.Sync.Accept());
            net.Deliver();
            // The save made at the moment of deciding, before either side has been given anything.
            SaveData atDeciding = null;
            host.Sync.SaveRequested += () => { var d = host.Session.ToSaveData(DateTime.UtcNow); if (d.tradeFinishedIds.Count > 0) atDeciding ??= d; };
            Assert.IsTrue(host.Sync.Accept());
            net.Deliver();
            Assert.IsNotNull(atDeciding);
            Assert.AreEqual(1, guest.Completed);
            var again = new Trader { Id = 1, Session = GameSession.FromSave(0, atDeciding, Database()), Lobby = new FakeLobby { Net = new Net() } };
            Follow(again);
            again.Sync.Tick(1);
            Assert.IsFalse(again.Session.Trade.HasPending, "its own list says how it ended, nobody else is needed");
            Assert.AreEqual(50, again.Session.Inventory.Count(Bar));
            Assert.AreEqual(130, again.Session.Inventory.Count(Coal));
            AssertNothingMadeOrLost(before, again, guest);
        }
    }
}
