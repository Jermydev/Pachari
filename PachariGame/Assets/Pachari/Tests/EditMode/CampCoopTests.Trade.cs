using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>Trading between campmates: it works, every way it can go wrong, and nothing is ever lost or made.</summary>
    public partial class CampCoopTests
    {
        private sealed class Trader
        {
            public ulong Id;
            public FakeLobby Lobby;
            public TradeSync Sync;
            public GameSession Session;
            public readonly List<string> Notes = new();
            public int Completed;
            /// <summary>What the game last wrote to disk (when a trade asked for a save), so a crash can be replayed from it.</summary>
            public SaveData Saved;
            public string LastNote => Notes.Count == 0 ? "" : Notes[Notes.Count - 1];
        }

        private const string Bar = "copper_bar", Coal = "coal", Perch = "raw_perch", Quartz = "quartz";

        private static Trader JoinTrader(Net net, ulong id, long gold = 10_000)
        {
            var trader = new Trader { Id = id, Lobby = net.Join(id).lobby, Session = GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database()) };
            trader.Session.AddTestGold(gold);
            trader.Session.Inventory.AddSilently(Bar, 100);
            trader.Session.Inventory.AddSilently(Coal, 100);
            trader.Saved = trader.Session.ToSaveData(DateTime.UtcNow);
            Follow(trader);
            return trader;
        }

        /// <summary>Gives a player a game to trade with, which saves whenever the real one does.</summary>
        private static void Follow(Trader trader)
        {
            trader.Sync = new TradeSync(trader.Lobby);
            trader.Sync.Notice += text => trader.Notes.Add(text);
            trader.Sync.Completed += () => { trader.Completed++; trader.Saved = trader.Session.ToSaveData(DateTime.UtcNow); };
            trader.Sync.SaveRequested += () => trader.Saved = trader.Session.ToSaveData(DateTime.UtcNow);
            trader.Sync.SetSession(trader.Session, Database());
        }

        /// <summary>Everything the players own: bank, set-aside and waiting items, and gold, so a trade can be checked for loss or gain.</summary>
        private static (Dictionary<string, long> items, long gold) Totals(params Trader[] traders)
        {
            var items = new Dictionary<string, long>();
            long gold = 0;
            void Add(string id, long count) => items[id] = (items.TryGetValue(id, out long n) ? n : 0) + count;
            foreach (var trader in traders)
            {
                var s = trader.Session;
                foreach (var pair in s.Inventory.All) Add(pair.Key, pair.Value);
                foreach (var pair in s.Trade.OfferedItems) Add(pair.Key, pair.Value);
                foreach (var pair in s.Trade.Waiting) Add(pair.Key, pair.Value);
                foreach (var held in s.Trade.Aside) foreach (var item in held.items) Add(item.id, item.count);
                gold += s.Gold + s.Trade.OfferedGold + s.Trade.FeeGold + s.Trade.Aside.Sum(h => h.gold + h.fee);
            }
            return (items, gold);
        }

        private static void AssertSameItems(Dictionary<string, long> before, Dictionary<string, long> after, string why = "")
        {
            foreach (var id in before.Keys.Union(after.Keys))
                Assert.AreEqual(before.TryGetValue(id, out long b) ? b : 0, after.TryGetValue(id, out long a) ? a : 0, $"{id} {why}");
        }

        /// <summary>Starts a trade between two players and gets both into the offer window.</summary>
        private static void StartTrade(Net net, Trader asker, Trader partner)
        {
            Assert.IsTrue(asker.Sync.Ask(partner.Id));
            net.Deliver();
            Assert.AreEqual(TradeStage.Asked, partner.Sync.Stage);
            partner.Sync.Reply(true);
            net.Deliver();
            Assert.AreEqual(TradeStage.Open, asker.Sync.Stage);
            Assert.AreEqual(TradeStage.Open, partner.Sync.Stage);
        }

        private static void Both(Net net, Trader a, Trader b)
        {
            Assert.IsTrue(a.Sync.Accept(), a.LastNote);
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept(), b.LastNote);
            net.Deliver();
        }

        // The fee --------------------------------------------------------------------------------

        [Test]
        public void TheFeeFollowsRarityAndIsAtLeastOneGold()
        {
            var db = Database();
            var rare = db.AllItems.First(i => i.Rarity == "Rare" && i.GearRarity == Pachari.Items.GearRarity.None && i.BaseValue > 0);
            var common = db.FindItem("iron_bar");
            Assert.AreEqual(5, TradeRules.FeePercent(common));
            Assert.AreEqual(12, TradeRules.FeePercent(rare));
            Assert.AreEqual(0, TradeRules.Fee(new Dictionary<string, long>(), db), "nothing received");
            Assert.AreEqual(1, TradeRules.Fee(new Dictionary<string, long> { ["stone"] = 1 }, db), "at least 1 gold");
            long value = common.BaseValue;
            Assert.AreEqual((long)Math.Round(value * 1000 * 0.05), TradeRules.Fee(new Dictionary<string, long> { ["iron_bar"] = 1000 }, db));
            long both = TradeRules.Fee(new Dictionary<string, long> { ["iron_bar"] = 1000, [rare.Id] = 10 }, db);
            Assert.AreEqual((long)Math.Round(value * 1000 * 0.05 + rare.BaseValue * 10 * 0.12, MidpointRounding.AwayFromZero), both);
            Assert.AreEqual(0, TradeRules.Fee(new Dictionary<string, long> { ["iron_bar"] = 0 }, db));
            foreach (var item in db.AllItems) Assert.That(TradeRules.FeePercent(item), Is.InRange(5, 25));
        }

        [Test]
        public void OfferTextRoundTripsAndRejectsNonsense()
        {
            var offer = new TradeOffer { Gold = 250 };
            offer.Items["coal"] = 4;
            offer.Items["copper_bar"] = 10;
            Assert.AreEqual("250|coal*4,copper_bar*10", offer.ToString());
            Assert.IsTrue(TradeRules.TryParse(offer.ToString(), out var back));
            Assert.AreEqual(offer.ToString(), back.ToString());
            Assert.IsTrue(TradeRules.TryParse("0|", out var empty));
            Assert.IsTrue(empty.IsEmpty);
            foreach (string bad in new[] { null, "", "x|", "-1|", "5", "0|coal", "0|coal*0", "0|coal*-3", "0|coal*x", "0|*4", "0|co al*4", "0|coal*4,coal*5", "0|a*1,b*1,c*1,d*1,e*1,f*1,g*1,h*1,i*1",
                "99999999999999999|", "0|coal*9999999999", "0|coal*4,", "0|coal*4,,coal*5", "0|co|al*4" })
                Assert.IsFalse(TradeRules.TryParse(bad, out _), bad ?? "null");
        }

        // A good trade -----------------------------------------------------------------------------

        [Test]
        public void TwoPlayersTradeItemsAndGoldAndTheReceiverPaysTheFee()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            var db = Database();
            var before = Totals(host, guest);
            StartTrade(net, host, guest);

            Assert.IsTrue(host.Sync.SetItem(Bar, 40));
            Assert.IsTrue(host.Sync.SetGold(500));
            Assert.IsTrue(guest.Sync.SetItem(Coal, 30));
            net.Deliver();
            Assert.AreEqual(60, host.Session.Inventory.Count(Bar), "set aside at once");
            Assert.AreEqual(9_500, host.Session.Gold);
            Assert.AreEqual(host.Sync.Mine.ToString(), guest.Sync.Theirs.ToString(), "both see the same offer");
            Assert.AreEqual(guest.Sync.Mine.ToString(), host.Sync.Theirs.ToString());

            long hostFee = TradeRules.Fee(new Dictionary<string, long> { [Coal] = 30 }, db);
            long guestFee = TradeRules.Fee(new Dictionary<string, long> { [Bar] = 40 }, db);
            Both(net, host, guest);

            Assert.AreEqual(TradeStage.None, host.Sync.Stage);
            Assert.AreEqual(TradeStage.None, guest.Sync.Stage);
            Assert.AreEqual(1, host.Completed);
            Assert.AreEqual(1, guest.Completed);
            Assert.AreEqual(60, host.Session.Inventory.Count(Bar));
            Assert.AreEqual(130, host.Session.Inventory.Count(Coal));
            Assert.AreEqual(70, guest.Session.Inventory.Count(Coal));
            Assert.AreEqual(140, guest.Session.Inventory.Count(Bar));
            Assert.AreEqual(10_000 - 500 - hostFee, host.Session.Gold, "the receiver pays on what they get");
            Assert.AreEqual(10_000 + 500 - guestFee, guest.Session.Gold);
            Assert.AreEqual(0, host.Session.Trade.FeeGold + host.Session.Trade.OfferedGold);

            var after = Totals(host, guest);
            AssertSameItems(before.items, after.items);
            Assert.AreEqual(before.gold - hostFee - guestFee, after.gold, "the fee is all that leaves");
            StringAssert.Contains("fee", host.LastNote);
        }

        [Test]
        public void GoldAloneCostsNoFee()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            Assert.IsTrue(a.Sync.SetGold(1234));
            net.Deliver();
            Both(net, a, b);
            Assert.AreEqual(10_000 - 1234, a.Session.Gold);
            Assert.AreEqual(10_000 + 1234, b.Session.Gold);
        }

        [Test]
        public void TwoGuestsCanTradeWithAThirdPlayerAsHost()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3);
            var before = Totals(host, a, b);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            b.Sync.SetItem(Coal, 10);
            net.Deliver();
            Both(net, a, b);
            Assert.AreEqual(90, a.Session.Inventory.Count(Bar));
            Assert.AreEqual(110, a.Session.Inventory.Count(Coal));
            Assert.AreEqual(TradeStage.None, host.Sync.Stage, "the host only referees");
            AssertSameItems(before.items, Totals(host, a, b).items);
        }

        [Test]
        public void TradingIsOnlyForCampmates()
        {
            var net = new Net();
            var alone = JoinTrader(net, 1);
            Assert.IsFalse(alone.Sync.CanTrade);
            Assert.IsFalse(alone.Sync.Ask(2));
            var other = JoinTrader(net, 2);
            Assert.IsTrue(alone.Sync.CanTrade);
            Assert.IsFalse(alone.Sync.Ask(1), "not with yourself");
            Assert.IsFalse(alone.Sync.Ask(77), "not with someone who is not there");
            Assert.AreEqual(1, alone.Sync.Campmates().Count);
            net.Leave(other.Lobby);
            Assert.IsFalse(alone.Sync.CanTrade);
        }

        [Test]
        public void ADeclinedOrBusyRequestStartsNothing()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2), c = JoinTrader(net, 3);
            Assert.IsTrue(a.Sync.Ask(2));
            net.Deliver();
            b.Sync.Reply(false);
            net.Deliver();
            Assert.AreEqual(TradeStage.None, a.Sync.Stage);
            StringAssert.Contains("cannot trade just now", a.LastNote);

            // Asking the same player again at once is turned down by the host; they see nothing of it.
            Assert.IsTrue(a.Sync.Ask(2));
            net.Deliver();
            Assert.AreEqual((TradeStage.None, TradeStage.None), (a.Sync.Stage, b.Sync.Stage));
            StringAssert.Contains("Wait a little", a.LastNote);
            a.Sync.Tick(31);
            StartTrade(net, a, b);
            Assert.IsTrue(c.Sync.Ask(2));
            net.Deliver();
            Assert.AreEqual(TradeStage.None, c.Sync.Stage);
            StringAssert.Contains("busy", c.LastNote);
            Assert.AreEqual(TradeStage.Open, b.Sync.Stage, "the first trade is untouched");

            // A request nobody answers runs out.
            var net2 = new Net();
            Trader e = JoinTrader(net2, 1), f = JoinTrader(net2, 2);
            e.Sync.Ask(2);
            string asked = e.Sync.PartnerName;
            net2.Deliver();
            foreach (var trader in new[] { f, e }) { trader.Sync.Tick(TradeSync.AskSeconds + 1); net2.Deliver(); } // the clock of who was asked may run first
            Assert.AreEqual(TradeStage.None, e.Sync.Stage);
            Assert.AreEqual(TradeStage.None, f.Sync.Stage);
            Assert.AreEqual($"No answer from {asked}. They may be busy.", e.LastNote, "the window does not close without a word");
            StringAssert.DoesNotContain("No answer", f.LastNote, "that is for the player who asked");
        }

        // Things that go wrong ---------------------------------------------------------------------

        [Test] public void APlayerWhoLeavesGivesTheOtherTheirThingsBackAtEveryStep() => Cases.Run(this);
        [Case("asking")]
        [Case("offers")]
        [Case("one accepted")]
        private void APlayerWhoLeavesGivesTheOtherTheirThingsBackAtEveryStep(string step)
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            var before = Totals(host, guest);
            if (step == "asking")
            {
                host.Sync.Ask(2);
                net.Deliver();
            }
            else
            {
                StartTrade(net, host, guest);
                host.Sync.SetItem(Bar, 20);
                host.Sync.SetGold(100);
                guest.Sync.SetItem(Coal, 5);
                net.Deliver();
                if (step == "one accepted") { Assert.IsTrue(host.Sync.Accept()); net.Deliver(); }
            }
            net.Leave(guest.Lobby);

            Assert.AreEqual(TradeStage.None, host.Sync.Stage);
            Assert.AreEqual(TradeStage.None, guest.Sync.Stage);
            Assert.AreEqual(100, host.Session.Inventory.Count(Bar));
            Assert.AreEqual(10_000, host.Session.Gold);
            Assert.AreEqual(100, guest.Session.Inventory.Count(Coal));
            Assert.AreEqual(0, host.Session.Trade.FeeGold + host.Session.Trade.OfferedGold);
            var after = Totals(host, guest);
            AssertSameItems(before.items, after.items, step);
            Assert.AreEqual(before.gold, after.gold, step);
        }

        [Test]
        public void TheHostClosingTheCampCancelsEveryTrade()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3);
            var before = Totals(host, a, b);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            b.Sync.SetGold(77);
            net.Deliver();
            Assert.IsTrue(a.Sync.Accept());
            net.Deliver();
            net.Leave(a.Lobby);
            net.Leave(b.Lobby);
            net.Leave(host.Lobby);
            Assert.AreEqual(TradeStage.None, a.Sync.Stage);
            Assert.AreEqual(TradeStage.None, b.Sync.Stage);
            var after = Totals(host, a, b);
            AssertSameItems(before.items, after.items);
            Assert.AreEqual(before.gold, after.gold);
            // A accepted, so their bar stay held (the host might have decided it) until the host says what happened.
            Assert.AreEqual(90, a.Session.Inventory.Count(Bar));
            Assert.IsTrue(a.Session.Trade.HasPending);
            // The camp opens again with the same host, who never decided it: everything goes back.
            var again = new Net();
            host.Sync.Bind(again.Join(1).lobby);
            a.Sync.Bind(again.Join(2).lobby);
            b.Sync.Bind(again.Join(3).lobby);
            again.Deliver();
            Assert.IsFalse(a.Session.Trade.HasPending);
            Assert.AreEqual(100, a.Session.Inventory.Count(Bar));
            AssertSameItems(before.items, Totals(host, a, b).items);
            Assert.AreEqual(before.gold, Totals(host, a, b).gold);
        }

        [Test]
        public void AGuestLeavingInAThreeWayCampLeavesTheOtherTradeAlone()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3), c = JoinTrader(net, 4);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            net.Deliver();
            net.Leave(c.Lobby);
            Assert.AreEqual(TradeStage.Open, a.Sync.Stage);
            Assert.AreEqual(TradeStage.Open, b.Sync.Stage);
            Both(net, a, b);
            Assert.AreEqual(1, a.Completed);
        }

        [Test]
        public void ClosingTheProfileMidTradeGivesThingsBack()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            b.Sync.SetItem(Coal, 50);
            net.Deliver();
            Assert.AreEqual(50, b.Session.Inventory.Count(Coal));
            b.Sync.SetSession(null, null);
            Assert.AreEqual(100, b.Session.Inventory.Count(Coal));
        }

        [Test]
        public void ACrashMidTradeReturnsTheSetAsideThingsWhenTheProfileOpens()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 60);
            a.Sync.SetGold(900);
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept());
            net.Deliver();
            var saved = a.Session.ToSaveData(DateTime.UtcNow);
            var reopened = GameSession.FromSave(0, saved, Database());
            Assert.AreEqual(100, reopened.Inventory.Count(Bar), "what was set aside is back");
            Assert.AreEqual(10_000, reopened.Gold);
            Assert.AreEqual(0, reopened.Trade.OfferedGold + reopened.Trade.FeeGold);
            Assert.AreEqual(100, reopened.Inventory.Count(Coal));
        }

        [Test]
        public void AcceptingTwiceChangesNothingAndAFinishedTradeCannotBeFinishedAgain()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            var before = Totals(a, b);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            net.Deliver();
            string tid = a.Sync.Tid;
            Assert.IsTrue(a.Sync.Accept());
            Assert.IsFalse(a.Sync.Accept(), "already accepted");
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept());
            long fee = b.Session.Trade.FeeGold;
            net.Deliver();
            Assert.IsFalse(b.Sync.Accept(), "no trade now");
            Assert.AreEqual(1, a.Completed);
            Assert.Greater(fee, 0);

            // Replay every message of the finished trade, as late arrivals: nothing happens twice.
            foreach (string text in new[] { $"trade:commit|{tid}", $"trade:accepted|{tid}|2", $"trade:offered|{tid}|2|9|0|coal*5", $"trade:started|{tid}|2", $"trade:ended|{tid}|x" })
            {
                a.Lobby.Receive(1, text);
                b.Lobby.Receive(1, text);
            }
            net.Deliver();
            var after = Totals(a, b);
            AssertSameItems(before.items, after.items);
            Assert.AreEqual(1, a.Completed);
            Assert.AreEqual(1, b.Completed);
            Assert.AreEqual(before.gold - fee, after.gold);
        }

        [Test]
        public void AnyChangeCancelsTheAcceptanceAndTheFeeComesBack()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept());
            net.Deliver();
            Assert.IsTrue(a.Sync.TheirAccepted);
            Assert.Greater(b.Session.Trade.FeeGold, 0);
            long gold = b.Session.Gold;

            // The offer changes under B: B's acceptance is gone and the fee is not held any more.
            Assert.IsTrue(a.Sync.SetItem(Bar, 20));
            net.Deliver();
            Assert.IsFalse(b.Sync.MyAccepted);
            Assert.AreEqual(0, b.Session.Trade.FeeGold);
            Assert.Greater(b.Session.Gold, gold);
            Assert.AreEqual(TradeStage.Open, b.Sync.Stage);
            Assert.AreEqual(0, a.Completed);

            // B's old acceptance is not used for the new offer; A accepting alone finishes nothing.
            Assert.IsTrue(a.Sync.Accept());
            net.Deliver();
            Assert.AreEqual(0, a.Completed);
            Assert.IsTrue(b.Sync.Accept());
            net.Deliver();
            Assert.AreEqual(1, a.Completed);
            Assert.AreEqual(120, b.Session.Inventory.Count(Bar), "the new offer of 20");
        }

        [Test]
        public void ChangingYourOwnOfferAfterAcceptingNeedsTheHostToReopenIt()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            StartTrade(net, host, guest);
            guest.Sync.SetItem(Coal, 10);
            net.Deliver();
            Assert.IsTrue(guest.Sync.Accept());
            Assert.IsTrue(guest.Sync.Locked);
            Assert.IsFalse(guest.Sync.SetItem(Coal, 20), "locked until the host says so");
            StringAssert.Contains("acceptance", guest.LastNote);
            guest.Sync.Unaccept();
            Assert.IsTrue(guest.Sync.Locked, "still waiting for the host");
            net.Deliver();
            Assert.IsFalse(guest.Sync.Locked);
            Assert.IsTrue(guest.Sync.SetItem(Coal, 20));
            Assert.AreEqual(80, guest.Session.Inventory.Count(Coal));
        }

        [Test]
        public void AnOfferChangeCrossingAnAcceptanceInTheMailCannotFinishTheOldTrade()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            var before = Totals(host, guest);
            StartTrade(net, host, guest);
            guest.Sync.SetItem(Coal, 10);
            net.Deliver();
            // The guest accepts, and at the same moment the host changes the offer: the two messages cross.
            Assert.IsTrue(guest.Sync.Accept());
            Assert.IsTrue(host.Sync.SetItem(Bar, 5));
            net.Deliver();
            Assert.AreEqual(0, guest.Completed + host.Completed, "the guest accepted an offer that is gone");
            Assert.IsFalse(guest.Sync.MyAccepted);
            Assert.AreEqual(0, guest.Session.Trade.FeeGold);
            AssertSameItems(before.items, Totals(host, guest).items);
        }

        [Test]
        public void AFullBankGetsAPlainMessageAndNothingIsHeld()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            var db = Database();
            foreach (var item in db.AllItems.Where(i => !i.IsEquipment && i.Id != Bar && i.Id != Coal && i.Id != Perch && b.Session.Inventory.Count(i.Id) == 0).Take(b.Session.Inventory.Capacity - b.Session.Inventory.UsedSlots))
                b.Session.Inventory.AddSilently(item.Id, 1);
            Assert.IsTrue(b.Session.Inventory.IsFull);
            a.Session.Inventory.AddSilently(Perch, 20);
            StartTrade(net, a, b);
            a.Sync.SetItem(Perch, 20);
            net.Deliver();
            Assert.IsFalse(b.Sync.Accept());
            StringAssert.Contains("bank is full", b.LastNote);
            Assert.IsFalse(b.Sync.MyAccepted);
            Assert.AreEqual(0, b.Session.Trade.FeeGold, "nothing is held");

            // Something B already has fits in a full bank.
            a.Sync.SetItem(Perch, 0);
            a.Sync.SetItem(Bar, 5);
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept(), b.LastNote);
        }

        [Test]
        public void ABankThatFillsUpAfterAcceptingKeepsTheItemsWaitingUntilThereIsRoom()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            var db = Database();
            a.Session.Inventory.AddSilently(Perch, 20);
            StartTrade(net, a, b);
            a.Sync.SetItem(Perch, 20);
            net.Deliver();
            Assert.IsTrue(b.Sync.Accept());
            net.Deliver();
            // A loot drop takes the last free slots before the trade is finished.
            foreach (var item in db.AllItems.Where(i => !i.IsEquipment && i.Id != Perch))
            {
                if (b.Session.Inventory.IsFull) break;
                b.Session.Inventory.AddSilently(item.Id, 1);
            }
            Assert.IsTrue(b.Session.Inventory.IsFull);
            var before = Totals(a, b);
            Assert.IsTrue(a.Sync.Accept());
            net.Deliver();
            Assert.AreEqual(1, b.Completed);
            Assert.AreEqual(20, b.Session.Trade.WaitingCount(Perch), "kept for them, not lost");
            Assert.AreEqual(0, b.Session.Inventory.Count(Perch));
            AssertSameItems(before.items, Totals(a, b).items);

            // They make room, and it arrives.
            string spare = b.Session.Inventory.Slots.First(id => id != Bar && id != Coal);
            b.Session.Inventory.TryRemove(spare, b.Session.Inventory.Count(spare));
            b.Session.TickContent(.02f); // with the next frame
            Assert.AreEqual(20, b.Session.Inventory.Count(Perch));
            Assert.IsFalse(b.Session.Trade.HasWaiting);
        }

        [Test]
        public void WaitingItemsSurviveSavingAndLoading()
        {
            var session = GameSession.CreateNew(0, "W", DateTime.UtcNow, Database());
            foreach (var item in Database().AllItems.Where(i => !i.IsEquipment && i.Id != "raw_chicken")) { if (session.Inventory.IsFull) break; session.Inventory.AddSilently(item.Id, 1); }
            Assert.IsTrue(session.Inventory.IsFull);
            var gift = new TradeOffer();
            gift.Items["raw_chicken"] = 7;
            session.Trade.Complete(gift);
            Assert.AreEqual(7, session.Trade.WaitingCount("raw_chicken"));
            var data = session.ToSaveData(DateTime.UtcNow);
            Assert.AreEqual(7, data.tradeHeldItems.First(e => e.id == "raw_chicken").count);
            data.items.RemoveAll(e => e.id != "raw_chicken" && e.id != "copper_bar");
            var loaded = GameSession.FromSave(0, data, Database());
            Assert.AreEqual(7, loaded.Inventory.Count("raw_chicken") + loaded.Trade.WaitingCount("raw_chicken"));
        }

        [Test]
        public void NotEnoughGoldForTheFeeIsRefusedWithAPlainMessage()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2, gold: 0);
            var db = Database();
            a.Session.Inventory.AddSilently("iron_bar", 5000);
            StartTrade(net, a, b);
            a.Sync.SetItem("iron_bar", 5000);
            net.Deliver();
            long fee = TradeRules.Fee(new Dictionary<string, long> { ["iron_bar"] = 5000 }, db);
            Assert.Greater(fee, 0);
            Assert.IsFalse(b.Sync.Accept());
            StringAssert.Contains("trading fee", b.LastNote);
            StringAssert.Contains(fee.ToString("N0"), b.LastNote);
            Assert.IsFalse(b.Sync.MyAccepted);

            // With the gold, it is set aside at accepting, so spending it elsewhere cannot break the trade.
            b.Session.AddTestGold(fee);
            Assert.IsTrue(b.Sync.Accept());
            Assert.AreEqual(0, b.Session.Gold);
            Assert.IsTrue(a.Sync.Accept());
            net.Deliver();
            Assert.AreEqual(1, b.Completed);
            Assert.AreEqual(5000, b.Session.Inventory.Count("iron_bar"));
        }

        [Test]
        public void OfferingMoreThanYouHaveOrTooManyKindsIsRefused()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            Assert.IsFalse(a.Sync.SetItem(Bar, 101));
            Assert.IsFalse(a.Sync.SetGold(10_001));
            Assert.IsFalse(a.Sync.SetItem("not_an_item", 1));
            Assert.IsFalse(a.Sync.SetItem(Bar, -1));
            Assert.AreEqual(100, a.Session.Inventory.Count(Bar));
            Assert.AreEqual(10_000, a.Session.Gold);
            var ids = Database().AllItems.Where(i => !i.IsEquipment && i.Id != Bar && i.Id != Coal).Select(i => i.Id).Take(9).ToList();
            foreach (var id in ids) a.Session.Inventory.AddSilently(id, 1);
            int taken = 0;
            foreach (var id in ids) if (a.Sync.SetItem(id, 1)) taken++;
            Assert.AreEqual(TradeRules.MaxStacks, taken);
            StringAssert.Contains("different items", a.LastNote);
            Assert.IsTrue(a.Sync.SetGold(10_000));
            Assert.AreEqual(0, a.Session.Gold);
        }

        [Test]
        public void LockedItemsCannotBeOffered()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            a.Session.Inventory.Marks.SetLocked(Coal, true);
            try
            {
                Assert.IsFalse(a.Sync.SetItem(Coal, 1));
                StringAssert.Contains("locked", a.LastNote);
                Assert.IsTrue(a.Sync.SetItem(Bar, 1));
            }
            finally { a.Session.Inventory.Marks.SetLocked(Coal, false); }
            Assert.AreEqual(100, a.Session.Inventory.Count(Coal));
        }

        [Test]
        public void MadeUpTradeMessagesDoNothing()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3), cheat = JoinTrader(net, 4);
            var before = Totals(host, a, b, cheat);
            StartTrade(net, a, b);
            a.Sync.SetItem(Bar, 10);
            net.Deliver();
            void Send(Trader to, ulong from, string text) { to.Lobby.Receive(from, "trade:" + text); net.Deliver(); }

            // A guest only believes the host: another guest cannot commit, end or offer for someone.
            Send(a, 4, "commit|" + a.Sync.Tid);
            Send(a, 3, "ended|" + a.Sync.Tid + "|x");
            Send(b, 4, $"offered|{b.Sync.Tid}|2|9|99999|coal*50");
            Send(a, 4, "started|x|4");
            Assert.AreEqual(TradeStage.Open, a.Sync.Stage);
            Assert.AreEqual(0, a.Completed);
            Assert.IsTrue(b.Sync.Theirs.Items.ContainsKey(Bar), "their real offer is still shown");

            // The host ignores a stranger acting inside someone else's trade, and nonsense from the traders.
            string tid = a.Sync.Tid;
            foreach (string text in new[] { $"accept|{tid}|1|1", $"offer|{tid}|50|0|coal*5", $"cancel|{tid}", $"unaccept|{tid}", $"yes|{tid}" })
                host.Lobby.Receive(4, "trade:" + text);
            foreach (string text in new[] { $"offer|{tid}|50|-5|", $"offer|{tid}|50|0|coal*x", $"offer|{tid}|zz|0|", $"offer|{tid}|1|0|{Bar}*1", "offer", "accept", "accept|" + tid, "", "ask", "ask|x" })
                host.Lobby.Receive(2, "trade:" + text);
            net.Deliver();
            Assert.AreEqual(TradeStage.Open, a.Sync.Stage);
            Assert.AreEqual(TradeStage.Open, b.Sync.Stage);
            Assert.AreEqual(90, a.Session.Inventory.Count(Bar), "A's offer stays as it was");
            Assert.AreEqual(0, a.Completed + b.Completed + host.Completed);
            Assert.AreEqual(TradeStage.None, cheat.Sync.Stage);
            AssertSameItems(before.items, Totals(host, a, b, cheat).items);
            Assert.AreEqual(before.gold, Totals(host, a, b, cheat).gold);
        }

        [Test]
        public void AnOfferWithAnItemThatDoesNotExistCannotBeAccepted()
        {
            var net = new Net();
            Trader a = JoinTrader(net, 1), b = JoinTrader(net, 2);
            StartTrade(net, a, b);
            // A modified game sends an item this game does not have.
            b.Lobby.Receive(1, $"trade:offered|{b.Sync.Tid}|1|9|0|ghost_ore*5");
            Assert.IsTrue(b.Sync.TheirOfferBad);
            Assert.IsFalse(b.Sync.Accept());
            StringAssert.Contains("cannot be read", b.LastNote);
        }

        [Test]
        public void ChattyRandomTradesNeverLoseOrMakeAnything()
        {
            string[] ids = { Bar, Coal, Perch, Quartz };
            for (int seed = 0; seed < 60; seed++)
            {
                var random = new System.Random(seed);
                var net = new Net();
                var players = new List<Trader> { JoinTrader(net, 1), JoinTrader(net, 2), JoinTrader(net, 3) };
                foreach (var p in players) { p.Session.Inventory.AddSilently(Perch, 40); p.Session.Inventory.AddSilently(Quartz, 40); }
                var before = Totals(players.ToArray());
                for (int step = 0; step < 80; step++)
                {
                    var p = players[random.Next(players.Count)];
                    if (p.Lobby.State != LobbyState.InLobby) continue;
                    switch (random.Next(10))
                    {
                        case 0: p.Sync.Ask((ulong)(1 + random.Next(3))); break;
                        case 1: p.Sync.Reply(random.Next(4) != 0); break;
                        case 2: case 3: p.Sync.SetItem(ids[random.Next(ids.Length)], random.Next(60)); break;
                        case 4: p.Sync.SetGold(random.Next(3000)); break;
                        case 5: case 6: p.Sync.Accept(); break;
                        case 7: p.Sync.Unaccept(); break;
                        case 8: if (random.Next(3) == 0) p.Sync.Cancel(); break;
                        // Someone leaving with a message to them still in the mail is the one case a trade cannot cover (see TradeSync): leave only when the mail is empty.
                        case 9: if (random.Next(12) == 0) { net.Deliver(); net.Leave(p.Lobby); } break;
                    }
                    // Checked once the mail is in: while a commit is on its way to one side only, things are briefly counted twice.
                    if (random.Next(3) == 0) continue;
                    net.Deliver();
                    var now = Totals(players.ToArray());
                    AssertSameItems(before.items, now.items, $"seed {seed} step {step}");
                    Assert.LessOrEqual(now.gold, before.gold, $"seed {seed}: gold is never made");
                }
                net.Deliver();
                foreach (var p in players) p.Sync.Cancel();
                net.Deliver();
                var end = Totals(players.ToArray());
                AssertSameItems(before.items, end.items, $"seed {seed} end");
                Assert.LessOrEqual(end.gold, before.gold);
            }
        }
    }
}
