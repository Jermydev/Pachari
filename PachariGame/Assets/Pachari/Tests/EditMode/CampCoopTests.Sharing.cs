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
            Assert.AreEqual(gold + RaidCatalog.GiantGold(30), fighter.Gold);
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

        // N7, N8, rewards, old saves -----------------------------------------------------------------

        [Test]
        public void RequestsPauseAfterOneThatCameToNothingAndMutedPlayersAreTurnedDown()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), a = JoinTrader(net, 2), b = JoinTrader(net, 3);
            int Asked() => b.Notes.Count(n => n.Contains("wants to trade"));
            Assert.IsTrue(a.Sync.Ask(3));
            net.Deliver();
            a.Sync.Cancel(); // asking and taking it back is no way round it
            net.Deliver();
            for (int i = 0; i < 5; i++) { a.Sync.Ask(3); net.Deliver(); host.Sync.Tick(5); }
            Assert.AreEqual(1, Asked());
            Assert.AreEqual(TradeStage.None, b.Sync.Stage);
            Assert.IsTrue(b.Sync.Ask(2), "the other way round is fine");
            net.Deliver();
            Assert.AreEqual(TradeStage.Asked, a.Sync.Stage);
            a.Sync.Reply(false);
            net.Deliver();
            host.Sync.Tick(31);
            a.Sync.Ask(3);
            net.Deliver();
            Assert.AreEqual(2, Asked());
            b.Sync.Reply(false);
            net.Deliver();
            host.Sync.Tick(31);
            b.Sync.IsMuted = id => id == 2;
            a.Sync.Ask(3);
            net.Deliver();
            Assert.AreEqual(2, Asked(), "muted: not a word");
            Assert.AreEqual((TradeStage.None, TradeStage.None), (a.Sync.Stage, b.Sync.Stage));
        }

        [Test]
        public void ARequestDuringARaidIsOnlyALine()
        {
            var (net, host, guest) = StartedRaid();
            Assert.IsTrue(guest.Raids.IsFighting);
            var late = JoinRaid(net, 3); // came to the camp after the fight began
            Trader fighter = new() { Id = 1, Lobby = host.Lobby, Session = host.Session }, asked = new() { Id = 2, Lobby = guest.Lobby, Session = guest.Session };
            Trader asker = new() { Id = 3, Lobby = late.Lobby, Session = late.Session };
            Follow(fighter);
            Follow(asker);
            Follow(asked);
            net.Deliver();
            Assert.IsFalse(fighter.Sync.Ask(3), "not from inside a fight");
            Assert.IsTrue(asker.Sync.Ask(2));
            net.Deliver();
            Assert.AreEqual((TradeStage.None, TradeStage.None), (asker.Sync.Stage, asked.Sync.Stage));
            StringAssert.Contains("after the fight", asked.LastNote);
            StringAssert.Contains("is in a fight", asker.LastNote);
        }

        [Test]
        public void AHostWhoClosesTheCampFreesTheGoodsOfOpenTradesFirst()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            Assert.IsTrue(guest.Sync.Accept());
            net.Deliver();
            host.Sync.BeforeLeaving();
            net.Deliver();
            net.Leave(host.Lobby);
            foreach (var t in new[] { host, guest }) Assert.IsFalse(t.Session.Trade.HasPending);
            Assert.AreEqual("", guest.Sync.HeldText);
            Assert.AreEqual(100, guest.Session.Inventory.Count(Coal));
            AssertNothingMadeOrLost(before, host, guest);
        }

        [Test]
        public void ALostAnswerCanBeAskedForAgainFromTheTradeWindow()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            Assert.IsTrue(guest.Sync.Accept());
            net.Deliver();
            Assert.IsTrue(host.Sync.Accept());
            net.Mail.Clear(); // the "commit" never arrives
            Assert.AreEqual(1, host.Completed);
            Assert.IsTrue(guest.Sync.Locked);
            guest.Sync.Cancel();
            net.Deliver();
            Assert.AreEqual(1, guest.Completed, "too late to cancel: it had finished");
            AssertNothingMadeOrLost(before, host, guest);
        }

        [Test]
        public void ATradeTooOldToRememberIsNotDenied()
        {
            var vault = Fresh().Trade;
            var ids = Enumerable.Range(0, 400).Select(_ => vault.NewTradeId()).ToList();
            string open = vault.NewTradeId();
            foreach (string id in ids) vault.MarkFinished(id);
            Assert.AreEqual(TradeOutcome.Unknown, vault.OutcomeOf(ids[0]));
            Assert.AreEqual(TradeOutcome.Finished, vault.OutcomeOf(ids[399]));
            Assert.AreEqual(TradeOutcome.DidNotFinish, vault.OutcomeOf(open));
            Assert.AreEqual(TradeOutcome.Unknown, Fresh().Trade.OutcomeOf(open), "another profile");
            var data = new SaveData();
            vault.Save(data);
            var again = Fresh().Trade;
            again.Restore(data);
            Assert.AreEqual(401, long.Parse(again.NewTradeId().Split('-')[1]) - 1, "numbers go on");
        }

        [Test]
        public void RewardsNobodyCollectsAreDroppedAfterEightGiantsAndEachPlayerGetsOnlyTheirOwn()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, With(30, d => d.raidOwed.AddRange(new[] { "2", "3" }.Select(p => new RaidOwedLine { player = p, giant = 5, level = 30 }))));
            var guest = JoinRaid(net, 2);
            Pass(net, 6, host, guest);
            CollectionAssert.AreEqual(new[] { "2" }, guest.Raids.Board.owed.Select(o => o.player));
            Assert.AreEqual(2, host.Raids.Board.owed.Count);
            // Nine new giants, the last of them only because the clock was a year ahead for a moment.
            for (int week = 1; week <= 8; week++)
            {
                Assert.AreEqual(2, host.Raids.Board.owed.Count, $"week {week}");
                host.Clock.LocalNow = week == 8 ? Saturday.AddYears(1) : Saturday.AddDays(7 * week);
                Pass(net, 2, host, guest);
            }
            Assert.IsEmpty(host.Raids.Board.owed);
        }

        [Test]
        public void HeldGiftsWaitForTheirOwnCampAndComeBackAfterDaysOfPlay()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 10);
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Raids.Give(boss, item, 10));
            net.Mail.Clear(); // it never reaches the host, who then opens another profile's camp
            net.Leave(host.Lobby);
            net.Leave(guest.Lobby);
            StringAssert.Contains("Player 1", guest.Raids.HeldText);
            StringAssert.Contains("held until you meet again", guest.Told.Last());
            net = new Net();
            var other = JoinRaid(net, 1);
            guest = JoinRaid(net, 2, Reload(guest.Session));
            Pass(net, 8, other, guest);
            Assert.AreEqual(0, other.Raids.Stocked(boss, item));
            Assert.AreEqual(0, guest.Has(item));
            guest.Session.Inventory.Add(item, 4);
            Assert.IsTrue(guest.Raids.Give(boss, item, 4), "and this camp can still be given something");
            Pass(net, 2, other, guest);
            Assert.AreEqual((4, 0L), (other.Raids.Stocked(boss, item), guest.Has(item)));

            var gone = Reload(guest.Session); // the first host never comes back
            var clock = new TestClock { LocalNow = Saturday };
            gone.Raids.Clock = clock;
            gone.Raids.Mark = new ClockMark(); // this clock is earlier than the real one
            for (int day = 0; day <= HeldWait.Days; day++)
            {
                Assert.AreEqual(0, gone.Inventory.Count(item), $"day {day}");
                clock.LocalNow = Saturday.AddDays(day);
                for (int minute = 0; minute < 61; minute++) gone.Raids.Tick(60);
            }
            Assert.AreEqual(10, gone.Inventory.Count(item));
            Assert.AreEqual("", gone.Raids.HeldText);
        }

        // The third review -------------------------------------------------------------------------

        [Test]
        public void NothingIsAcceptedOrGivenThatCouldNotBeSaved()
        {
            var (net, host, guest) = OffersOnTheTable();
            var before = Totals(host, guest);
            guest.Sync.SaveNow = () => false;
            Assert.IsFalse(guest.Sync.Accept());
            StringAssert.Contains("could not be saved", guest.LastNote);
            Assert.IsFalse(guest.Sync.MyAccepted || guest.Session.Trade.HasPending);
            Assert.IsEmpty(net.Mail, "the host hears nothing");
            Assert.AreEqual(0, guest.Session.Trade.FeeGold);
            guest.Sync.SaveNow = null;
            Assert.IsTrue(guest.Sync.Accept());
            net.Deliver();
            // The host can save its own acceptance, but not the decision.
            int saves = 0;
            host.Sync.SaveNow = () => ++saves == 1;
            Assert.IsTrue(host.Sync.Accept());
            net.Deliver();
            Assert.AreEqual((2, 0, 0), (saves, host.Completed, guest.Completed));
            Assert.AreEqual((TradeStage.None, TradeStage.None), (host.Sync.Stage, guest.Sync.Stage));
            Assert.IsFalse(host.Session.Trade.HasPending || guest.Session.Trade.HasPending);
            Assert.AreEqual(100, guest.Session.Inventory.Count(Coal));
            AssertNothingMadeOrLost(before, host, guest);

            net = new Net();
            var camp = JoinRaid(net, 1);
            var giver = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            giver.Session.Inventory.Add(item, 10);
            Pass(net, 2, camp, giver);
            giver.Raids.SaveNow = () => false;
            Assert.IsFalse(giver.Raids.Give(boss, item, 10));
            StringAssert.Contains("could not be saved", giver.Told.Last());
            Assert.AreEqual(10, giver.Has(item));
            giver.Raids.SaveNow = null;
            // The host cannot save: no answer until it can, and then one that counts once.
            camp.Raids.SaveNow = () => false;
            Assert.IsTrue(giver.Raids.Give(boss, item, 10));
            Pass(net, 8, camp, giver);
            Assert.IsTrue(giver.Raids.IsGiving);
            camp.Raids.SaveNow = null;
            Pass(net, 8, camp, giver);
            Assert.IsFalse(giver.Raids.IsGiving);
            Assert.AreEqual((10, 0L), (camp.Raids.Stocked(boss, item), giver.Has(item)));
        }

        [Test]
        public void ADifferentVersionClosesTradingAndRaidsAndSaysWho()
        {
            var net = new Net();
            Trader host = JoinTrader(net, 1), guest = JoinTrader(net, 2);
            VersionSync hosts = new(host.Lobby), guests = new(guest.Lobby, VersionSync.Current + 1);
            host.Sync.WhyClosed = () => hosts.Problem;
            guest.Sync.WhyClosed = () => guests.Problem;
            StringAssert.StartsWith("Checking", hosts.Problem);
            Assert.IsFalse(host.Sync.CanTrade, "not before they have heard from each other");
            net.Deliver();
            StringAssert.StartsWith("You have an older version of Pachari than Player 2", hosts.Problem);
            StringAssert.StartsWith("Player 1 has an older version", guests.Problem);
            Assert.IsFalse(host.Sync.CanTrade || guest.Sync.CanTrade || host.Sync.Ask(2));
            // A game that does not check for itself is turned down by the host.
            guest.Sync.WhyClosed = null;
            Assert.IsTrue(guest.Sync.Ask(1));
            net.Deliver();
            Assert.AreEqual((TradeStage.None, TradeStage.None), (host.Sync.Stage, guest.Sync.Stage));
            StringAssert.Contains("older version", guest.LastNote);

            // They leave, update and come back.
            net.Leave(guest.Lobby);
            Assert.AreEqual("", hosts.Problem);
            guest = JoinTrader(net, 2);
            guests = new VersionSync(guest.Lobby);
            net.Deliver();
            Assert.AreEqual(("", ""), (hosts.Problem, guests.Problem));
            Assert.IsTrue(host.Sync.CanTrade);
            StartTrade(net, host, guest);
        }

        [Test]
        public void AGameThatNeverSaysItsVersionClosesTradingButIsNotCalledOlderAndALostWordIsSaidAgain()
        {
            var net = new Net();
            var host = new VersionSync(net.Join(1).lobby);
            var silent = net.Join(2).lobby;
            StringAssert.StartsWith("Checking", host.Problem);
            host.Tick(VersionSync.SilentSeconds + 1);
            // A really old game sounds the same as a line that does not work: nobody can know which it is.
            StringAssert.StartsWith("Player 2's game does not answer.", host.Problem);
            StringAssert.Contains("are closed", host.Problem);
            net.Leave(silent);
            var late = new VersionSync(net.Join(3).lobby);
            net.Mail.Clear(); // the first words are lost
            host.Tick(5);
            late.Tick(5);
            net.Deliver();
            Assert.AreEqual(("", ""), (host.Problem, late.Problem));
        }

        [Test]
        public void RaidsAreClosedForADifferentVersionAndAGiftStaysInTheBank()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 2, host, guest);
            const string why = "Player 2 has an older version of Pachari.";
            host.Raids.WhyClosed = guest.Raids.WhyClosed = () => why;
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 10);
            Assert.AreEqual(why, guest.Raids.WhyNotReady(boss));
            Assert.AreEqual(why, host.Raids.WhyNotStart());
            Assert.AreEqual(why, guest.Raids.WhyNotGiant());
            Assert.IsFalse(guest.Raids.SetReady(true));
            Assert.IsFalse(guest.Raids.Give(boss, item, 10));
            Assert.AreEqual((why, 10L), (guest.Told.Last(), guest.Has(item)));
            host.Raids.WhyClosed = guest.Raids.WhyClosed = null;
            Assert.IsTrue(guest.Raids.Give(boss, item, 10));
            Pass(net, 2, host, guest);
            Assert.AreEqual(10, host.Raids.Stocked(boss, item));
        }

        [Test]
        public void SavesFromBeforeTheseFieldsStillOpenWithTheirHeldTrade()
        {
            var (_, _, guest, _) = DecidedButNotHeard();
            string json = UnityEngine.JsonUtility.ToJson(guest.Saved);
            foreach (string field in new[] { "profileId", "tradePendingHostName", "tradePendingPartner", "tradeNumber", "tradeForgotten" })
                json = System.Text.RegularExpressions.Regex.Replace(json, $"\"{field}\":(\"[^\"]*\"|[0-9]+),", "");
            json = System.Text.RegularExpressions.Regex.Replace(json, "\"tradePendingWait\":\\{[^}]*\\},", "");
            foreach (string field in new[] { "raidHeldGifts", "raidAnsweredGifts", "farmingYieldLeftover" })
                json = json.Replace($"\"{field}\":[],", "");
            Assert.IsFalse(json.Contains("profileId") || json.Contains("tradePendingWait") || json.Contains("raidHeldGifts"));
            var data = UnityEngine.JsonUtility.FromJson<SaveData>(json);
            data.tradePendingId = "2-1a2b3c-1"; // as the first version of trading named them
            var old = GameSession.FromSave(0, data, Database());
            Assert.IsTrue(old.Trade.HasPending);
            Assert.AreEqual(30, old.Trade.OfferedCount(Coal));
            Assert.IsNotEmpty(old.ProfileId);
            Assert.AreEqual(old.ProfileId, Reopen(old).ProfileId, "kept from then on");
            data.tradePendingWait = null; data.raidHeldGifts = null; data.raidAnsweredGifts = null; data.farmingYieldLeftover = null; data.tradeFinishedIds = null;
            Assert.IsTrue(GameSession.FromSave(0, data, Database()).Trade.HasPending);
        }
    }
}
