using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Save;

namespace Pachari.Tests
{
    /// <summary>The camp request board: asking, giving, and every way a game can stop in the middle. Nothing is lost or doubled.</summary>
    public partial class CampCoopTests
    {
        private const string Oak = "oak_logs", Pearl = "pearl";

        /// <summary>One game with the board; Saved is what is on its disk.</summary>
        private sealed class Giver
        {
            public ulong Id;
            public FakeLobby Lobby;
            public RequestSync Sync;
            public GameSession Session;
            public SaveData Saved;
            public bool DiskFull;
            public DateTime Today = new(2027, 1, 4);
            public readonly List<string> Told = new(), Thanks = new(), Got = new(), Asked = new();
            public CampRequests Board => Session.Requests;
            public long Has(string id) => Session.Inventory.Count(id) + Session.Trade.WaitingCount(id) + Board.Held.Where(g => g.item == id).Sum(g => (long)g.count);
        }

        private static Giver JoinGiver(Net net, ulong id, long oak = 100, long gold = 1000)
        {
            var session = GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database());
            session.AddTestGold(gold);
            if (oak > 0) session.Inventory.AddSilently(Oak, oak);
            var player = new Giver { Id = id, Session = session };
            Enter(net, player);
            player.Saved = session.ToSaveData(DateTime.UtcNow);
            return player;
        }

        private static void Enter(Net net, Giver player)
        {
            player.Lobby = net.Join(player.Id).lobby;
            player.Sync = new RequestSync(player.Lobby);
            player.Sync.Thanked += (who, text) => player.Thanks.Add(who + ": " + text);
            player.Sync.Got += (name, item, count) => player.Got.Add($"{name} {count} {item}");
            player.Sync.Asked += (name, list) => player.Asked.Add(name + " " + string.Join(",", list.Select(r => r.item)));
            Open(player);
        }

        private static void Open(Giver player)
        {
            player.Board.SaveNow = () =>
            {
                if (player.DiskFull) return false;
                player.Saved = player.Session.ToSaveData(DateTime.UtcNow);
                return true;
            };
            player.Board.Now = () => player.Today;
            player.Board.Told += player.Told.Add;
            player.Sync.SetSession(player.Session, Database());
        }

        /// <summary>The game died: what was only in memory is gone, and it opens again from its disk.</summary>
        private static void Crash(Net net, Giver player)
        {
            net.Leave(player.Lobby);
            player.Sync.Dispose();
            player.Session = GameSession.FromSave(0, player.Saved, Database());
        }

        private static void Pass(Net net, float seconds, params Giver[] players)
        {
            for (float t = 0; t < seconds; t += .5f)
            {
                foreach (var p in players) p.Sync.Tick(.5f);
                net.Deliver();
            }
        }

        private static CampRequest Wish(Giver who) => who.Sync.Open().First().request;

        [Test]
        public void AFriendGivesAPartAndThenTheRest()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2), third = JoinGiver(net, 3);
            Assert.IsTrue(mira.Board.Ask(Oak, 80));
            Pass(net, 1, mira, robin, third);
            Assert.AreEqual(("Player 1", Oak, 80), (robin.Sync.Open().Single().name, Wish(robin).item, Wish(robin).Missing));
            CollectionAssert.AreEqual(new[] { "Player 1 " + Oak }, robin.Asked, "told once");

            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 30));
            Assert.AreEqual(70, robin.Session.Inventory.Count(Oak), "it leaves the bank at once");
            Pass(net, 3, mira, robin, third);
            Assert.AreEqual((30L, 70L, 50), (mira.Session.Inventory.Count(Oak), robin.Session.Inventory.Count(Oak), Wish(robin).Missing));
            Assert.AreEqual(0, robin.Board.Held.Count);
            Assert.AreEqual(1000, mira.Session.Gold, "common materials have no fee");
            CollectionAssert.AreEqual(new[] { $"Player 2 30 {Oak}" }, mira.Got);
            foreach (var p in new[] { mira, robin, third }) CollectionAssert.AreEqual(new[] { "1: Thank you Player 2 for 30 Oak Logs!" }, p.Thanks);

            // More than is missing: only what is missing leaves the bank, and the request is done.
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 1000));
            Pass(net, 1, mira, robin, third);
            Assert.AreEqual((80L, 20L), (mira.Session.Inventory.Count(Oak), robin.Session.Inventory.Count(Oak)));
            CollectionAssert.IsEmpty(mira.Board.Own);
            CollectionAssert.IsEmpty(third.Sync.Open());
        }

        [Test]
        public void SeveralSmallGiftsGetOneThankYou()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 80);
            Pass(net, 1, mira, robin);
            for (int i = 0; i < 4; i++) { Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 10)); Pass(net, .5f, mira, robin); }
            Pass(net, 5, mira, robin);
            CollectionAssert.AreEqual(new[] { "1: Thank you Player 2 for 40 Oak Logs!" }, robin.Thanks);
        }

        [Test]
        public void TwoFriendsWhoGiveAtTheSameMomentNeverGiveTooMuch()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2), wren = JoinGiver(net, 3);
            mira.Board.Ask(Oak, 120);
            Pass(net, 1, mira, robin, wren);
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 100));
            Assert.IsTrue(wren.Sync.Give(1, Wish(wren).id, 100));
            Pass(net, 3, mira, robin, wren);
            Assert.AreEqual(120, mira.Session.Inventory.Count(Oak));
            Assert.AreEqual(80, robin.Session.Inventory.Count(Oak) + wren.Session.Inventory.Count(Oak));
            Assert.AreEqual(0, robin.Board.Held.Count + wren.Board.Held.Count);
            Assert.IsTrue(robin.Told.Concat(wren.Told).Any(t => t.Contains("80 came back")));
        }

        [Test]
        public void ARefusedGiftIsNotTakenWhenItComesLateAfterAll()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2), wren = JoinGiver(net, 3);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin, wren);
            string wish = mira.Board.Own.Single().id, asker = mira.Session.ProfileId;
            // Wren's gift is just on its way when Robin's game wakes up, asks once more and hands over, all in one moment.
            mira.Lobby.Receive(3, $"req:give|w1|{asker}|{wish}|{Oak}|60");
            mira.Lobby.Receive(2, $"req:give|r1|{asker}|{wish}|{Oak}|60");
            CollectionAssert.AreEqual(new[] { $"req:ok|w1|{asker}|60", $"req:took|r1|{asker}|0|gone" }, net.Mail.Select(m => m.text).ToArray());
            net.Mail.Clear();
            mira.Lobby.Receive(2, $"req:yours|r1|{asker}|{wish}|{Oak}|60");
            CollectionAssert.AreEqual(new[] { $"req:took|r1|{asker}|0|gone" }, net.Mail.Select(m => m.text).ToArray(), "the same answer");
            Assert.AreEqual((0L, 60), (mira.Session.Inventory.Count(Oak), mira.Board.Own.Single().Missing), "Robin has those back in the bank");
            net.Mail.Clear();
            mira.Lobby.Receive(3, $"req:yours|w1|{asker}|{wish}|{Oak}|60");
            Assert.AreEqual(60, mira.Session.Inventory.Count(Oak), "the one she said yes to");
        }

        [Test]
        public void ValuableThingsCostTheAskerTheUsualFeeAndOnlyWhatTheyCanPayIsTaken()
        {
            var db = Database();
            var pearl = db.FindItem(Pearl);
            long one = TradeRules.Fee(new Dictionary<string, long> { [Pearl] = 1 }, db);
            Assert.Greater(one, 0);
            Assert.AreEqual(0, CampRequests.FeeFor(db.FindItem(Oak), 500, db));
            Assert.AreEqual(TradeRules.Fee(new Dictionary<string, long> { [Pearl] = 4 }, db), CampRequests.FeeFor(pearl, 4, db));
            Assert.Greater(CampRequests.FeeFor(db.FindItem("goblin_token"), 100, db), 0, "only materials are free");

            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0, gold: CampRequests.FeeFor(pearl, 2, db)), robin = JoinGiver(net, 2);
            robin.Session.Inventory.AddSilently(Pearl, 10);
            mira.Board.Ask(Pearl, 5);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 5);
            Pass(net, 2, mira, robin);
            Assert.AreEqual((2L, 8L, 0L), (mira.Session.Inventory.Count(Pearl), robin.Session.Inventory.Count(Pearl), mira.Session.Gold));
            robin.Sync.Give(1, Wish(robin).id, 3);
            Pass(net, 2, mira, robin);
            Assert.AreEqual((2L, 8L), (mira.Session.Inventory.Count(Pearl), robin.Session.Inventory.Count(Pearl)));
            StringAssert.Contains("too little gold", robin.Told.Last());
        }

        [Test]
        public void GearChestsAndNonsenseCannotBeAskedFor()
        {
            var board = GameSession.CreateNew(0, "A", DateTime.UtcNow, Database()).Requests;
            foreach (string id in new[] { "iron_sword", "acorn_hood", "waterlogged_crate", "dusty_geode", "no_such_thing", null })
                Assert.IsFalse(board.Ask(id, 5), id);
            Assert.IsFalse(board.Ask(Oak, 0));
            Assert.IsFalse(board.Ask(Oak, CampRequests.MostPieces + 1));
            Assert.IsTrue(board.Ask(Oak, 5) && board.Ask(Coal, 5) && board.Ask(Bar, 5));
            Assert.IsFalse(board.Ask(Quartz, 5), "three at most");
            Assert.IsTrue(board.Ask(Oak, 50), "the same item again changes the number");
            Assert.AreEqual((3, 50), (board.Own.Count, board.Own.Single(r => r.item == Oak).want));
            board.Remove(board.Own[0].id);
            Assert.AreEqual(2, board.Own.Count);

            // What a friend sends is read with the same limits.
            var good = RequestSync.Parse("a1*oak_logs*50*10", Database());
            Assert.AreEqual(40, good.Single().Missing);
            foreach (string bad in new[] { "a1*iron_sword*5*0", "a1*oak_logs*-5*0", "a1*oak_logs*999999999*0", "a1*oak_logs*5*5", "*oak_logs*5*0", "a<b>*oak_logs*5*0", "a1*oak_logs*5", "x", new string('a', 5000) })
                CollectionAssert.IsEmpty(RequestSync.Parse(bad, Database()), bad);
            Assert.AreEqual(3, RequestSync.Parse("a*oak_logs*5*0,b*coal*5*0,c*quartz*5*0,d*copper_bar*5*0", Database()).Count);
        }

        [Test]
        public void AFullBankKeepsTheGiftWaitingForRoom()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            foreach (var item in Database().AllItems.Where(i => i != null && i.Id != Oak)) if (!mira.Session.Inventory.AddSilently(item.Id, 1)) break;
            Assert.IsTrue(mira.Session.Inventory.IsFull);
            mira.Board.Ask(Oak, 10);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 10);
            Pass(net, 1, mira, robin);
            Assert.AreEqual((0L, 10L), (mira.Session.Inventory.Count(Oak), mira.Session.Trade.WaitingCount(Oak)));
            var opened = GameSession.FromSave(0, mira.Saved, Database());
            Assert.AreEqual(10, opened.Trade.WaitingCount(Oak) + opened.Inventory.Count(Oak));
            mira.Session.Inventory.Set(mira.Session.Inventory.Slots[0], 0);
            mira.Session.Trade.Deliver();
            Assert.AreEqual(10, mira.Session.Inventory.Count(Oak));
        }

        [Test]
        public void ALockedItemIsNotGiven()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            robin.Session.Inventory.Marks.SetLocked(Oak, true);
            mira.Board.Ask(Oak, 10);
            Pass(net, 1, mira, robin);
            Assert.AreEqual(0, robin.Board.CanGive(Wish(robin)));
            Assert.IsFalse(robin.Sync.Give(1, Wish(robin).id, 10));
            StringAssert.Contains("locked", robin.Told.Single());
            Assert.AreEqual(100, robin.Session.Inventory.Count(Oak));
        }

        /// <summary>Stops one of the games right before or after each message of a gift.</summary>
        [Test] public void AGameThatStopsAtAnyMomentLosesAndDoublesNothing() => Cases.Run(this);
        private void AGameThatStopsAtAnyMomentLosesAndDoublesNothing([Values(0, 1, 2, 3, 4, 5)] int messagesHeard, [Values("asker", "giver", "host")] string who, [Values] bool dies)
        {
            var net = new Net();
            var host = JoinGiver(net, 9, oak: 0);
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            mira.Saved = mira.Session.ToSaveData(DateTime.UtcNow);
            Pass(net, 1, host, mira, robin);
            net.Mail.Clear();
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 60));
            robin.Sync.Tick(.1f);
            for (int i = 0; i < messagesHeard; i++)
                if (!Arrive(net, 1, t => t.StartsWith("req:give") || t.StartsWith("req:yours") || t.StartsWith("req:done"))) Arrive(net, 2, t => t.StartsWith("req:ok") || t.StartsWith("req:took"));
            net.Mail.Clear(); // what was still on the way is lost with the line
            net.Slow = true;
            if (who == "host") { net.Leave(host.Lobby); net.Leave(mira.Lobby); net.Leave(robin.Lobby); }
            else
            {
                var stopped = who == "asker" ? mira : robin;
                if (dies) Crash(net, stopped); else net.Leave(stopped.Lobby);
            }
            net.Slow = false;
            Assert.IsTrue(mira.Has(Oak) + robin.Has(Oak) is 100 or 160, "while it is open both may have them written down, but only one can use them");
            Assert.AreEqual(100, mira.Session.Inventory.Count(Oak) + robin.Session.Inventory.Count(Oak) + (mira.Session.Inventory.Count(Oak) == 0 ? robin.Board.Held.Sum(g => g.count) : 0));

            // Everybody meets again, in another camp if the host is gone.
            var later = new Net();
            foreach (var p in new[] { mira, robin }) { p.Sync.Dispose(); Enter(later, p); }
            Pass(later, 12, mira, robin);
            Assert.AreEqual((60L, 40L), (mira.Session.Inventory.Count(Oak), robin.Session.Inventory.Count(Oak)));
            Assert.AreEqual(0, robin.Board.Held.Count);
            CollectionAssert.IsEmpty(mira.Board.Own);
        }

        /// <summary>The line breaks at any moment of a gift and the two never meet again: the goods may be with one of them or still wait, never with both.</summary>
        [Test] public void TwoWhoNeverMeetAgainHaveNoDoubleGift() => Cases.Run(this);
        private void TwoWhoNeverMeetAgainHaveNoDoubleGift([Values(0, 1, 2, 3, 4, 5)] int messagesHeard)
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin);
            net.Mail.Clear();
            net.Slow = true;
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 80));
            robin.Sync.Tick(.1f);
            for (int i = 0; i < messagesHeard; i++)
                if (!Arrive(net, 1, t => t.StartsWith("req:give") || t.StartsWith("req:yours") || t.StartsWith("req:done"))) Arrive(net, 2, t => t.StartsWith("req:ok") || t.StartsWith("req:took"));
            net.Mail.Clear();
            net.Leave(mira.Lobby);
            robin.Session = GameSession.FromSave(0, robin.Saved, Database()); // also from the disk
            Open(robin);
            for (int day = 0; day <= HeldWait.Days + 1; day++)
            {
                robin.Today = robin.Today.AddDays(1);
                for (int i = 0; i < 70; i++) robin.Sync.Tick(60);
            }
            long hers = mira.Session.Inventory.Count(Oak), his = robin.Session.Inventory.Count(Oak), waits = robin.Board.Held.Sum(g => g.count);
            Assert.AreEqual(messagesHeard >= 3 ? 60 : 0, hers);
            Assert.AreEqual(messagesHeard < 2 ? 100 : 40, his, "not agreed yet: it all comes back; agreed: it is hers");
            Assert.AreEqual(messagesHeard is 2 or 3 ? 60 : 0, waits, "until she is back");
        }

        /// <summary>The question before a gift costs one more way there and back, which nobody can see.</summary>
        [Test]
        public void AGiftIsThereAfterThreeMessages()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin);
            net.Slow = true;
            robin.Sync.Give(1, Wish(robin).id, 60);
            robin.Sync.Tick(.01f);
            Assert.IsTrue(Arrive(net, 1, t => t.StartsWith("req:give")) && Arrive(net, 2, t => t.StartsWith("req:ok")) && Arrive(net, 1, t => t.StartsWith("req:yours")));
            Assert.AreEqual(60, mira.Session.Inventory.Count(Oak), "without waiting for a clock");
        }

        [Test]
        public void NobodyIsToldAboutAGiftThatIsNotOnTheDisk()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            mira.Saved = mira.Session.ToSaveData(DateTime.UtcNow);
            Pass(net, 1, mira, robin);

            robin.DiskFull = true;
            Assert.IsFalse(robin.Sync.Give(1, Wish(robin).id, 60));
            Assert.AreEqual(100, robin.Session.Inventory.Count(Oak));
            robin.DiskFull = false;

            mira.DiskFull = true;
            Assert.IsTrue(robin.Sync.Give(1, Wish(robin).id, 60));
            Pass(net, 8, mira, robin);
            Assert.AreEqual(1, robin.Board.Held.Count, "no answer yet");
            Assert.AreEqual(60, mira.Session.Inventory.Count(Oak), "once, however often it was sent");
            // Her game dies with the disk still full: the gift was never written down, so it comes again.
            Crash(net, mira);
            Assert.AreEqual(0, mira.Session.Inventory.Count(Oak));
            mira.DiskFull = false;
            Enter(net, mira);
            Pass(net, 8, mira, robin);
            Assert.AreEqual((60L, 40L, 0), (mira.Session.Inventory.Count(Oak), robin.Session.Inventory.Count(Oak), robin.Board.Held.Count));
        }

        [Test]
        public void AnotherProfileOfTheSamePlayerNeitherTakesNorAnswersTheGift()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 60);
            var first = mira.Session;
            mira.Session = GameSession.CreateNew(1, "Second", DateTime.UtcNow, Database());
            Open(mira);
            Pass(net, 12, mira, robin);
            Assert.AreEqual((0L, 1), (mira.Session.Inventory.Count(Oak), robin.Board.Held.Count));
            CollectionAssert.IsEmpty(robin.Sync.Open(), "the other profile asks for nothing");
            mira.Session = first;
            Open(mira);
            Pass(net, 12, mira, robin);
            Assert.AreEqual((60L, 0), (mira.Session.Inventory.Count(Oak), robin.Board.Held.Count));
        }

        [Test]
        public void AFriendWhoNeverComesBackDoesNotKeepTheGoodsForever()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 60);
            net.Leave(mira.Lobby);
            net.Mail.Clear();
            for (int day = 0; day <= HeldWait.Days + 1; day++)
            {
                Assert.AreEqual(day <= HeldWait.Days ? 1 : 0, robin.Board.Held.Count, "day " + day);
                robin.Today = robin.Today.AddDays(1);
                for (int i = 0; i < 70; i++) robin.Sync.Tick(60);
            }
            Assert.AreEqual(100, robin.Session.Inventory.Count(Oak));
            StringAssert.Contains("back in your bank", robin.Told.Last());
        }

        [Test]
        public void RemovedWhileTheGiftIsOnItsWay()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 60);
            mira.Board.Remove(mira.Board.Own[0].id);
            Pass(net, 2, mira, robin);
            Assert.AreEqual((0L, 100L, 0), (mira.Session.Inventory.Count(Oak), robin.Session.Inventory.Count(Oak), robin.Board.Held.Count));
            StringAssert.Contains("doesn't need", robin.Told.Last());
            CollectionAssert.IsEmpty(robin.Sync.Open());
        }

        [Test]
        public void StrangersMutedPlayersAndForgedAnswersGetNowhere()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2), bad = JoinGiver(net, 3);
            mira.Board.Ask(Oak, 60);
            Pass(net, 1, mira, robin, bad);
            robin.Sync.Give(1, Wish(robin).id, 60);
            var gift = robin.Board.Held.Single();
            // A third player says "nothing was taken" in her name, and somebody from outside gives.
            robin.Lobby.Receive(3, $"req:took|{gift.id}|{gift.asker}|0|gone");
            Assert.AreEqual(1, robin.Board.Held.Count);
            mira.Lobby.Receive(77, $"req:yours|x1|{mira.Session.ProfileId}|{mira.Board.Own[0].id}|{Oak}|50");
            mira.Lobby.Receive(3, $"req:yours|x2|{mira.Session.ProfileId}|{mira.Board.Own[0].id}|{Oak}|-50");
            mira.Lobby.Receive(3, $"req:yours|x3|{mira.Session.ProfileId}|{mira.Board.Own[0].id}|iron_sword|1");
            foreach (string text in new[] { "req:", "req:list", "req:list|9|abc|", "req:took|a|b|c|d", "req:later|1", "req:thanks|1|x|9999999999" }) mira.Lobby.Receive(3, text);
            Assert.AreEqual(0, mira.Session.Inventory.Count(Oak) + mira.Session.Inventory.Count("iron_sword"));
            Pass(net, 2, mira, robin, bad);
            Assert.AreEqual(60, mira.Session.Inventory.Count(Oak));

            robin.Sync.IsMuted = id => id == 1;
            mira.Board.Ask(Coal, 5);
            Pass(net, 1, mira, robin, bad);
            CollectionAssert.IsEmpty(robin.Sync.Open());
            Assert.AreEqual(1, robin.Asked.Count);
            Assert.AreEqual(2, bad.Asked.Count);
        }

        [Test]
        public void TheBoardIsSavedAndSavingTwiceChangesNothing()
        {
            var net = new Net();
            Giver mira = JoinGiver(net, 1, oak: 0), robin = JoinGiver(net, 2);
            mira.Board.Ask(Oak, 60);
            mira.Board.Ask(Coal, 7);
            Pass(net, 1, mira, robin);
            robin.Sync.Give(1, Wish(robin).id, 20);
            Pass(net, 1, mira, robin);
            net.Leave(mira.Lobby);
            robin.Board.Give(mira.Session.ProfileId, "P1", mira.Board.Own[0], 10);
            foreach (var player in new[] { mira, robin })
            {
                var first = player.Session.ToSaveData(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                string Text(SaveData d) => string.Join("\n", new object[] { new Wrap { r = d.campRequests, h = d.campHeldGifts, t = d.campTakenGifts } }.Select(UnityEngine.JsonUtility.ToJson));
                var read = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(first));
                var second = GameSession.FromSave(0, read, Database()).ToSaveData(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                Assert.AreEqual(Text(first), Text(second));
            }
            Assert.AreEqual(20, mira.Session.ToSaveData(DateTime.UtcNow).campRequests[0].got);

            // A save from before the board.
            var old = mira.Session.ToSaveData(DateTime.UtcNow);
            old.campRequests = null; old.campHeldGifts = null; old.campTakenGifts = null;
            CollectionAssert.IsEmpty(GameSession.FromSave(0, old, Database()).Requests.Own);
        }

        [Serializable] private sealed class Wrap { public List<CampRequest> r; public List<CampHeldGift> h; public List<CampTakenGift> t; }

        [Test]
        public void WhatIsMissingAndWhatCanBeFoundGivesNoSecretsAway()
        {
            var session = GameSession.CreateNew(0, "New", DateTime.UtcNow, Database());
            var missing = session.Requests.Short(24);
            Assert.That(missing.Count, Is.InRange(1, 24));
            foreach (var (item, need) in missing)
            {
                Assert.IsTrue(CampRequests.CanAskFor(item), item.Id);
                Assert.Greater(need, 0);
            }
            CollectionAssert.IsEmpty(session.Requests.Find("worldheart", 20), "far above level 1");
            CollectionAssert.IsEmpty(session.Requests.Find("", 20));
            session.Inventory.Add(Pearl, 1);
            Assert.AreEqual(Pearl, session.Requests.Find("pearl", 20).Single().Id);
        }

        /// <summary>Three players give, ask, leave, crash and lose messages at random. Every log is where it belongs in the end.</summary>
        [Test] public void AnHourOfAccidentsLosesAndDoublesNothing() => Cases.Run(this);
        private void AnHourOfAccidentsLosesAndDoublesNothing([Range(1, 12)] int seed)
        {
            var dice = new Random(seed);
            var net = new Net();
            var players = new[] { JoinGiver(net, 1), JoinGiver(net, 2), JoinGiver(net, 3) };
            var here = new HashSet<Giver>(players);
            net.Slow = true;
            for (int step = 0; step < 600; step++)
            {
                var p = players[dice.Next(3)];
                bool playing = here.Contains(p);
                switch (dice.Next(9))
                {
                    case 0: if (playing && p.Board.Own.Count < 2) { p.Board.Ask(dice.Next(2) == 0 ? Oak : Coal, dice.Next(1, 90)); p.Board.SaveNow(); } break;
                    case 1: case 2:
                        var open = p.Sync.Open().ToList();
                        if (open.Count > 0) { var (id, _, request) = open[dice.Next(open.Count)]; p.Sync.Give(id, request.id, dice.Next(1, 60)); }
                        break;
                    case 3:
                        if (dice.Next(4) > 0) break;
                        if (here.Remove(p)) { if (dice.Next(2) == 0) Crash(net, p); else { net.Leave(p.Lobby); p.Sync.Dispose(); } }
                        else { Enter(net, p); here.Add(p); }
                        break;
                    case 4: if (net.Mail.Count > 0 && dice.Next(3) == 0) net.Mail.Dequeue(); break; // lost with a line that broke
                    default:
                        foreach (var q in here) q.Sync.Tick((float)dice.NextDouble() * 4);
                        for (int n = dice.Next(6); n > 0 && net.Mail.Count > 0; n--) Arrive(net, net.Mail.Peek().to);
                        break;
                }
                foreach (var q in players) foreach (var pair in q.Session.Inventory.All) Assert.Greater(pair.Value, 0);
            }
            net.Slow = false;
            foreach (var p in players) if (!here.Contains(p)) Enter(net, p);
            Pass(net, 30, players);
            Assert.AreEqual(0, players.Sum(p => p.Board.Held.Count));
            Assert.AreEqual(300, players.Sum(p => p.Has(Oak)));
        }
    }
}
