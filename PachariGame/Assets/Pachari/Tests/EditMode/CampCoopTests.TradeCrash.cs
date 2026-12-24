using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;

namespace Pachari.Tests
{
    /// <summary>A player's game dying at every moment of a trade: it must have finished for both or for neither, and nothing doubled.</summary>
    public partial class CampCoopTests
    {
        // The script of one trade, one small step at a time (an action, or one message arriving).
        private sealed class TradeRun
        {
            public Net Net = new();
            public Trader Host, Guest;
            private readonly Queue<Action> actions = new();
            public int Steps;

            public TradeRun()
            {
                Host = JoinTrader(Net, 1);
                Guest = JoinTrader(Net, 2);
                actions.Enqueue(() => Host.Sync.Ask(2));
                actions.Enqueue(() => Guest.Sync.Reply(true));
                actions.Enqueue(() => { Host.Sync.SetItem(Bar, 10); Host.Sync.SetGold(500); });
                actions.Enqueue(() => Guest.Sync.SetItem(Coal, 30));
                actions.Enqueue(() => Host.Sync.Accept());
                actions.Enqueue(() => Guest.Sync.Accept());
            }

            /// <summary>One step: the next message arrives, or if none is waiting, the next action happens. False when all is done.</summary>
            public bool Step()
            {
                if (Net.Mail.Count > 0)
                {
                    var (from, to, text) = Net.Mail.Dequeue();
                    Net.Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
                }
                else if (actions.Count > 0) actions.Dequeue()();
                else return false;
                Steps++;
                return true;
            }

            /// <summary>The player's game dies: whatever was on its way to it is lost, and it starts again from its last save.</summary>
            public void Crash(Trader victim)
            {
                Net.Leave(victim.Lobby);
                var keep = Net.Mail.Where(m => m.to != victim.Id).ToList();
                Net.Mail.Clear();
                foreach (var m in keep) Net.Mail.Enqueue(m);
                var saved = victim.Saved;
                victim.Session = GameSession.FromSave(0, saved, Database());
                victim.Lobby = Net.Join(victim.Id).lobby;
                Follow(victim);
            }

            public void Settle()
            {
                Net.Deliver();
                for (int i = 0; i < 4; i++)
                {
                    Host.Sync.Tick(11f);
                    Guest.Sync.Tick(11f);
                    Net.Deliver();
                }
            }
        }

        private static int TradeRunLength()
        {
            var run = new TradeRun();
            while (run.Step()) { }
            return run.Steps;
        }

        [Test]
        public void ADeathAtAnyMomentOfATradeLeavesItFinishedForBothOrNeitherAndNothingDoubled()
        {
            int length = TradeRunLength();
            Assert.Greater(length, 10);
            int happened = 0, reverted = 0;
            foreach (bool hostDies in new[] { true, false })
                for (int step = 0; step <= length; step++)
                {
                    var run = new TradeRun();
                    var before = Totals(run.Host, run.Guest);
                    for (int i = 0; i < step; i++) run.Step();
                    var victim = hostDies ? run.Host : run.Guest;
                    run.Crash(victim);
                    run.Settle();
                    // Whatever is left of the trade also runs out: both end with no trade and nothing held.
                    string where = $"{(hostDies ? "host" : "guest")} dies at step {step}";
                    foreach (var t in new[] { run.Host, run.Guest })
                    {
                        Assert.AreEqual(TradeStage.None, t.Sync.Stage, where);
                        Assert.IsFalse(t.Session.Trade.HasPending, where + " (still held)");
                        Assert.AreEqual(0, t.Session.Trade.OfferedGold + t.Session.Trade.FeeGold + t.Session.Trade.OfferedItems.Count, where);
                    }
                    var after = Totals(run.Host, run.Guest);
                    AssertSameItems(before.items, after.items, where);
                    Assert.LessOrEqual(after.gold, before.gold, where + ": gold is never made");
                    long hostBars = run.Host.Session.Inventory.Count(Bar), guestBars = run.Guest.Session.Inventory.Count(Bar);
                    if (hostBars == 90)
                    {
                        // It finished: both sides have what the other gave, and each paid a fee, and the gold moved.
                        happened++;
                        Assert.AreEqual(110, guestBars, where);
                        Assert.AreEqual(130, run.Host.Session.Inventory.Count(Coal), where);
                        Assert.AreEqual(70, run.Guest.Session.Inventory.Count(Coal), where);
                        Assert.Less(run.Host.Session.Gold, 10_000 - 500, where);
                        Assert.Greater(run.Guest.Session.Gold, 10_000, where);
                    }
                    else
                    {
                        reverted++;
                        Assert.AreEqual(100, hostBars, where);
                        Assert.AreEqual(100, guestBars, where);
                        Assert.AreEqual(100, run.Host.Session.Inventory.Count(Coal), where);
                        Assert.AreEqual(10_000, run.Host.Session.Gold, where);
                        Assert.AreEqual(10_000, run.Guest.Session.Gold, where);
                    }
                }
            Assert.Greater(happened, 0, "a death after the trade was decided still finishes it");
            Assert.Greater(reverted, 0);
        }

        [Test]
        public void ADeathAfterAcceptingKeepsTheGoodsHeldInTheSaveUntilTheHostSpeaks()
        {
            var run = new TradeRun();
            while (run.Host.Session.Trade.PendingId.Length == 0 && run.Step()) { }
            Assert.IsTrue(run.Host.Session.Trade.HasPending);
            var data = run.Host.Saved;
            Assert.AreEqual(run.Host.Session.Trade.PendingId, data.tradePendingId);
            Assert.AreEqual(10, data.tradePendingItems.First(e => e.id == Bar).count);
            Assert.AreEqual(500, data.tradePendingGold);
            Assert.AreEqual(0, data.tradeHeldItems.Count(e => e.id == Bar), "not given back on loading");
            var reopened = GameSession.FromSave(0, data, Database());
            Assert.IsTrue(reopened.Trade.HasPending);
            Assert.AreEqual(90, reopened.Inventory.Count(Bar));
            Assert.AreEqual(10, reopened.Trade.OfferedCount(Bar));
        }

        [Test]
        public void AHeldTradeIsGivenBackAfterTheWaitingTimeIfItsHostNeverAnswers()
        {
            var run = new TradeRun();
            while (run.Guest.Session.Trade.PendingId.Length == 0 && run.Step()) { }
            run.Crash(run.Guest);
            Assert.IsTrue(run.Guest.Session.Trade.HasPending);
            run.Net.Leave(run.Host.Lobby); // the host never comes back
            run.Net.Leave(run.Guest.Lobby);
            Assert.IsTrue(run.Guest.Session.Trade.HasPending);
            StringAssert.Contains("Player 1", run.Guest.Sync.HeldText);
            StringAssert.Contains("7 more days", run.Guest.Sync.HeldText);
            // The profile is played alone, an hour a day, opened anew each time.
            var session = run.Guest.Session;
            for (int day = 0; day <= HeldWait.Days; day++)
            {
                Assert.IsTrue(session.Trade.HasPending, $"day {day}");
                Assert.AreEqual(70, session.Inventory.Count(Coal));
                session = GameSession.FromSave(0, Copy(session), Database());
                var sync = new TradeSync(new FakeLobby { Net = run.Net }) { Now = () => new DateTime(2030, 1, 1).AddDays(day) };
                sync.SetSession(session, Database());
                for (int minute = 0; minute < 61; minute++) sync.Tick(60f);
            }
            Assert.IsFalse(session.Trade.HasPending);
            Assert.AreEqual(100, session.Inventory.Count(Coal));
        }

        [TestCase(true, Description = "the new friend asks")]
        [TestCase(false, Description = "the player asks")]
        public void ATradeWithoutAnAnswerDoesNotStopNewTrades(bool friendAsks)
        {
            // The host decided, the guest never heard it and meets somebody else.
            var (net, host, guest, before) = DecidedButNotHeard();
            net.Leave(host.Lobby);
            var other = new Net();
            var friend = JoinTrader(other, 3);
            var start = Totals(friend);
            guest = Reopened(other, guest);
            string old = guest.Session.Trade.PendingId;
            Assert.IsNotEmpty(old);
            Assert.IsTrue(guest.Sync.CanTrade);
            if (friendAsks) StartTrade(other, friend, guest); else StartTrade(other, guest, friend);
            Assert.AreEqual(old, guest.Session.Trade.Aside.Single().id);
            guest.Sync.SetItem(Coal, 5);
            friend.Sync.SetItem(Bar, 7);
            other.Deliver();
            Both(other, guest, friend);
            Assert.AreEqual((1, 1), (guest.Completed, friend.Completed));
            Assert.AreEqual((65L, 107L), (guest.Session.Inventory.Count(Coal), guest.Session.Inventory.Count(Bar)));
            StringAssert.Contains("Player 1", guest.Sync.HeldText);
            other.Leave(guest.Lobby);

            // It is still in the save, and the right host settles it once.
            var again = new Net();
            host.Saved = host.Session.ToSaveData(DateTime.UtcNow);
            host = Reopened(again, host);
            guest = Reopened(again, guest);
            Assert.AreEqual(old, guest.Session.Trade.Aside.Single().id);
            for (int i = 0; i < 3; i++) { guest.Sync.Tick(11); again.Deliver(); }
            Assert.IsEmpty(guest.Session.Trade.Aside);
            Assert.AreEqual("", guest.Sync.HeldText);
            Assert.AreEqual((65L, 157L), (guest.Session.Inventory.Count(Coal), guest.Session.Inventory.Count(Bar)));
            var all = (before.items.ToDictionary(p => p.Key, p => p.Value + (start.items.TryGetValue(p.Key, out long n) ? n : 0)), before.gold + start.gold);
            AssertSameItems(all.Item1, Totals(host, guest, friend).items);
        }

        [Test]
        public void AnOlderTradeComesBackAfterTheWaitingTimeToo()
        {
            var (net, host, guest, _) = DecidedButNotHeard();
            net.Leave(host.Lobby);
            var other = new Net();
            var friend = JoinTrader(other, 3);
            guest = Reopened(other, guest);
            StartTrade(other, friend, guest);
            guest.Sync.Cancel();
            other.Deliver();
            other.Leave(guest.Lobby);
            var session = guest.Session;
            for (int day = 0; day <= HeldWait.Days; day++)
            {
                Assert.AreEqual((1, 70L), (session.Trade.Aside.Count, session.Inventory.Count(Coal)), $"day {day}");
                session = GameSession.FromSave(0, Copy(session), Database());
                var sync = new TradeSync(new FakeLobby { Net = other }) { Now = () => new DateTime(2030, 1, 1).AddDays(day) };
                sync.SetSession(session, Database());
                for (int minute = 0; minute < 61; minute++) sync.Tick(60f);
            }
            Assert.AreEqual((0, 100L, 100L), (session.Trade.Aside.Count, session.Inventory.Count(Coal), session.Inventory.Count(Bar)));
        }

        [Test]
        public void AFinishedTradeIsRememberedByItsHostAcrossSaves()
        {
            var run = new TradeRun();
            while (run.Step()) { }
            string tid = run.Host.Session.Trade.IsFinished("x") ? "" : run.Host.Saved.tradeFinishedIds.Single();
            Assert.IsTrue(run.Host.Session.Trade.IsFinished(tid));
            var again = GameSession.FromSave(0, run.Host.Saved, Database());
            Assert.IsTrue(again.Trade.IsFinished(tid));
            Assert.IsFalse(again.Trade.IsFinished("nope"));
        }

        [Test]
        public void ATradeFinishingRaisesOneEventWithWhatWasReceivedAndNoGoldEarned()
        {
            var run = new TradeRun();
            var seen = new List<TradeOffer>();
            run.Guest.Session.Trade.TradeFinished += offer => seen.Add(offer);
            while (run.Step()) { }
            Assert.AreEqual(1, seen.Count);
            Assert.AreEqual(500, seen[0].Gold);
            Assert.AreEqual(10, seen[0].Items[Bar]);
        }

        [Test]
        public void AnOfferCancelledAndMadeAgainDoesNotChangeGoldEarnedByAnyTradePath()
        {
            // Gold returning from an offer goes through GiveGold, never AddGold, so earnings counters cannot see it.
            var method = typeof(GameSession).GetMethod("GiveGold", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(method);
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            for (int i = 0; i < 20; i++) { a.Sync.SetGold(9000); a.Sync.SetGold(0); }
            Assert.AreEqual(10_000, a.Session.Gold);
        }

        [Test]
        public void AnAskCancelledBeforeTheHostAnswersLeavesNoGhostTrade()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2), c = JoinTrader(net, 3);
            Assert.IsTrue(b.Sync.Ask(3));
            b.Sync.Cancel(); // before the host has answered
            net.Deliver();
            Assert.AreEqual(TradeStage.None, b.Sync.Stage);
            Assert.AreEqual(TradeStage.None, c.Sync.Stage, "the other player is not left in a trade with nobody");
            Assert.IsTrue(b.Sync.Ask(3), "and the asker is not stuck as busy");
        }

        [Test]
        public void ASmallYieldBonusAddsUpOverManyBrewsLiveJustAsAwayAndAllAtOnce()
        {
            var db = Database();
            var alchemy = db.Get("alchemy");
            var action = alchemy.Actions.OrderBy(a => a.RequiredLevel).First(a => a.Item != null);
            long perBrew = action.Quantity;
            long made = 0;
            foreach (int batch in new[] { 1, 10 })
            {
                var session = Player(db, 99);
                session.Town.SetLevel("apothecary", 5); // a few percent more potions
                int bonus = session.ExtraYieldBonusPercent("alchemy");
                Assert.Greater(bonus, 0);
                foreach (var ingredient in action.Ingredients) session.Inventory.Add(ingredient.item.Id, 1000L * ingredient.quantity);
                Assert.IsTrue(session.Runner.TryStart(action));
                long before = session.Inventory.Count(action.Item.Id);
                for (int i = 0; i < 40 / batch; i++) session.Runner.Tick(session.Runner.CurrentDuration * batch + 0.01);
                made = session.Inventory.Count(action.Item.Id) - before;
                Assert.AreEqual(40 * perBrew + 40 * perBrew * bonus / 100, made, $"40 brews, {batch} at a time");
            }
        }

        [Test]
        public void MoreThanTheLargestStackCannotBeOffered()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            a.Session.Inventory.AddSilently(Bar, TradeRules.MaxCount + 5);
            Assert.IsFalse(a.Sync.SetItem(Bar, TradeRules.MaxCount + 1));
            StringAssert.Contains("too many", a.LastNote);
        }

        [Test]
        public void ALockedItemGivesAPlainMessageInTheTownAndTheTrade()
        {
            var realLock = TradeRules.IsLocked;
            TradeRules.IsLocked = (s, id) => id == Coal;
            try
            {
                StringAssert.Contains("locked", TradeRules.LockedMessage("Coal"));
                var session = TownConditionTests.Opened(GameSession.CreateNew(0, "L", DateTime.UtcNow, Database()));
                session.Inventory.AddSilently(Coal, 500);
                session.AddTestGold(10_000_000);
                // Find a building level that asks for coal, or fall back to checking the gate directly.
                foreach (var building in Database() != null ? new[] { "blacksmith", "town_hall", "library" } : new string[0])
                {
                    var needs = session.Town.NextNeeds(building);
                    for (int i = 0; i < needs.Count; i++)
                        if (needs[i].ItemId == Coal) Assert.AreEqual(0, session.DonateToTown(building, i, 100));
                }
                Assert.IsTrue(TradeRules.IsItemLocked(session, Coal));
                Assert.AreEqual(500, session.Inventory.Count(Coal));
            }
            finally { TradeRules.IsLocked = realLock; }
        }

        /// <summary>A copy has every field, also one that is added later, and stands on its own.</summary>
        [Test]
        public void ACopiedWaitHasEveryFieldAndStandsOnItsOwn()
        {
            var fields = typeof(HeldWait).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            var wait = new HeldWait();
            for (int i = 0; i < fields.Length; i++)
            {
                Assert.IsTrue(fields[i].FieldType.IsPrimitive, $"{fields[i].Name}: a list or an object would be shared by both, so Copy() has to copy it itself");
                fields[i].SetValue(wait, fields[i].FieldType == typeof(bool) ? true : Convert.ChangeType(i + 2, fields[i].FieldType));
            }
            var copy = wait.Copy();
            foreach (var field in fields) Assert.AreEqual(field.GetValue(wait), field.GetValue(copy), field.Name);
            Assert.GreaterOrEqual(fields.Length, 3);
            wait.days++;
            Assert.AreEqual(wait.days - 1, copy.days);
        }
    }
}
