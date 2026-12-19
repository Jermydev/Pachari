using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Save;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The camp scoreboard: what counts, who may say what, a host who leaves, a new week, and saves.</summary>
    public partial class CampCoopTests
    {
        private sealed class Scorer
        {
            public FakeLobby Lobby;
            public CampScoreSync Sync;
            public GameSession Session;
            public CampScores Scores => Session.Scores;
            public int[] Done(ulong id) => Scores.Lines().Single(l => l.Id == id).Done;
            public string Show() => string.Join(" ", Scores.Lines().Select(l => $"{l.Id}:{string.Join(",", l.Done)}{(l.IsHere ? "" : "-")}"));
        }

        private static Scorer JoinScores(Net net, ulong id, GameSession session = null)
        {
            var player = new Scorer { Lobby = net.Join(id).lobby, Session = session ?? GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database()) };
            player.Sync = new CampScoreSync(player.Lobby);
            player.Sync.SetScores(player.Scores);
            return player;
        }

        private static void TalkScores(Net net, params Scorer[] players)
        {
            for (int i = 0; i < 3; i++)
            {
                foreach (var player in players) player.Sync.Tick(CampScoreSync.RepeatSeconds);
                net.Deliver();
            }
        }

        private static GameSession Reopen(GameSession session, Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            return GameSession.FromSave(0, data, Database());
        }

        [Test]
        public void EveryoneSeesTheSameScoreboard()
        {
            var net = new Net();
            var host = JoinScores(net, 1);
            host.Scores.Record(CampScores.Gathering, 50);
            Assert.AreEqual(0, host.Scores.Lines().Single().Sum, "alone, nothing counts");
            var guest = JoinScores(net, 2);
            guest.Scores.Record(CampScores.Crafting, 7); // before the host has said a word
            TalkScores(net, host, guest);
            host.Scores.Record(CampScores.Gathering, 20);
            guest.Scores.Record(CampScores.Gathering, 30);
            guest.Scores.Record(CampScores.Farming, 2);
            host.Scores.Record(CampScores.Fighting, 4);
            TalkScores(net, host, guest);
            Assert.AreEqual("2:30,7,2,0 1:20,0,0,4", host.Show());
            Assert.AreEqual(host.Show(), guest.Show());
            var lines = guest.Scores.Lines();
            Assert.IsTrue(CampScores.IsFirst(lines, lines[0], CampScores.Gathering));
            Assert.IsFalse(CampScores.IsFirst(lines, lines[1], CampScores.Gathering));
            Assert.IsTrue(CampScores.IsFirst(lines, lines[1], CampScores.Fighting));
            Assert.AreEqual("Player 1", lines[1].Name);
        }

        [Test]
        public void ActionsHarvestsAndFightsCountInTheirGroup()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), guest = JoinScores(net, 2);
            var db = Database();
            Assert.AreEqual(CampScores.Gathering, CampScores.GroupOf(db.Get("mining")));
            Assert.AreEqual(CampScores.Crafting, CampScores.GroupOf(db.Get("cooking")));
            Assert.AreEqual(CampScores.Farming, CampScores.GroupOf(db.Get("farming")));
            Assert.AreEqual(CampScores.Fighting, CampScores.GroupOf(db.Get("ranged")));
            Assert.IsTrue(guest.Session.Runner.TryStart(db.FindAction("mining.stone")));
            for (int i = 0; i < 40; i++) guest.Session.Runner.Tick(1);
            Assert.Greater(guest.Done(2)[CampScores.Gathering], 10);
            Assert.AreEqual(0, guest.Done(2)[CampScores.Crafting]);
            Assert.IsTrue(guest.Session.Farming.TryPlant(0, "wheat", DateTime.UtcNow.AddDays(-2)));
            guest.Session.Farming.Tick(DateTime.UtcNow);
            Assert.Greater(guest.Done(2)[CampScores.Farming], 0);
            // The harvest itself may earn a bonus (records, collections), so only the score is added between the two looks.
            int bonus = guest.Session.ExtraXpBonusPercent("farming");
            guest.Scores.Record(CampScores.Farming, 5000);
            Assert.AreEqual(bonus, guest.Session.ExtraXpBonusPercent("farming"), "a score gives nothing");
        }

        [Test]
        public void WhoeverCarriesTheCampOnKeepsTheBoard()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), second = JoinScores(net, 2), third = JoinScores(net, 3);
            TalkScores(net, host, second, third);
            host.Scores.Record(CampScores.Gathering, 100);
            second.Scores.Record(CampScores.Crafting, 40);
            third.Scores.Record(CampScores.Fighting, 9);
            TalkScores(net, host, second, third);

            net.Leave(host.Lobby);
            Assert.IsTrue(second.Scores.IsHost);
            second.Scores.Record(CampScores.Crafting, 5);
            TalkScores(net, second, third);
            Assert.AreEqual("1:100,0,0,0- 2:0,45,0,0 3:0,0,0,9", second.Show(), "the old host stays on the board");
            Assert.AreEqual(second.Show(), third.Show());

            // Down to one player and up again: still the same camp.
            net.Leave(third.Lobby);
            var late = JoinScores(net, 4);
            TalkScores(net, second, late);
            Assert.AreEqual("1:100,0,0,0- 2:0,45,0,0 3:0,0,0,9- 4:0,0,0,0", late.Show());

            // The old host comes back as a guest and goes on from where they were.
            var back = JoinScores(net, 1, host.Session);
            TalkScores(net, second, late, back);
            back.Scores.Record(CampScores.Gathering, 1);
            TalkScores(net, second, late, back);
            CollectionAssert.AreEqual(new[] { 101, 0, 0, 0 }, late.Done(1));
        }

        [Test]
        public void WhatWasDoneInAnotherCampStaysThere()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), guest = JoinScores(net, 2);
            TalkScores(net, host, guest);
            guest.Scores.Record(CampScores.Gathering, 60);
            TalkScores(net, host, guest);
            net.Leave(guest.Lobby);

            var other = new Net();
            Scorer friend = JoinScores(other, 8), visitor = JoinScores(other, 2, guest.Session);
            TalkScores(other, friend, visitor);
            visitor.Scores.Record(CampScores.Gathering, 3);
            TalkScores(other, friend, visitor);
            Assert.AreEqual("2:3,0,0,0 8:0,0,0,0", friend.Show());
            other.Leave(visitor.Lobby);

            // Their own camp starts with nothing from either.
            var home = new Net();
            Scorer own = JoinScores(home, 2, guest.Session), caller = JoinScores(home, 9);
            TalkScores(home, own, caller);
            Assert.AreEqual("2:0,0,0,0 9:0,0,0,0", caller.Show());
            home.Leave(own.Lobby);

            var again = JoinScores(net, 2, guest.Session);
            TalkScores(net, host, again);
            CollectionAssert.AreEqual(new[] { 60, 0, 0, 0 }, again.Done(2), "back in the first camp");
        }

        [Test]
        public void AScoreboardSurvivesClosingTheGame()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), guest = JoinScores(net, 2);
            TalkScores(net, host, guest);
            host.Scores.Record(CampScores.Gathering, 11);
            guest.Scores.Record(CampScores.Crafting, 22);
            TalkScores(net, host, guest);
            string before = host.Show();

            GameSession hostSave = Reopen(host.Session), guestSave = Reopen(guest.Session);
            var later = new Net();
            Scorer host2 = JoinScores(later, 1, hostSave), caller = JoinScores(later, 5);
            TalkScores(later, host2, caller);
            CollectionAssert.AreEqual(new[] { 0, 22, 0, 0 }, caller.Done(2), "the guest who is not back yet is still on it");
            var guest2 = JoinScores(later, 2, guestSave);
            TalkScores(later, host2, caller, guest2);
            guest2.Scores.Record(CampScores.Crafting, 1);
            TalkScores(later, host2, caller, guest2);
            Assert.AreEqual(before.Replace("0,22", "0,23") + " 5:0,0,0,0", caller.Show());

            var old = Reopen(host.Session, data => { data.campScoreWeek = 0; data.campScoreOwn = null; data.campScoreHelpers = null; });
            Assert.AreEqual(0, old.Scores.Lines().Single().Sum, "an older save has an empty board");
            var lastWeek = Reopen(host.Session, data => data.campScoreWeek -= 7);
            Assert.AreEqual(0, lastWeek.Scores.Lines().Single().Sum, "last week's board is gone");
            Assert.AreEqual(2, Reopen(host.Session).Scores.Lines().Count, "this week's is not");
        }

        [Test]
        public void EveryMondayANewBoardStartsForEverybody()
        {
            var sunday = new DateTime(2026, 12, 20, 23, 59, 0, DateTimeKind.Utc);
            Assert.AreEqual(CampScores.WeekOf(sunday) + 7, CampScores.WeekOf(sunday.AddMinutes(2)));
            Assert.AreEqual(1, CampScores.UntilNext(sunday).TotalMinutes, 0.01);

            var net = new Net();
            Scorer host = JoinScores(net, 1), guest = JoinScores(net, 2);
            TalkScores(net, host, guest);
            host.Scores.Record(CampScores.Gathering, 10);
            guest.Scores.Record(CampScores.Gathering, 20);
            TalkScores(net, host, guest);
            var now = DateTime.UtcNow;
            host.Scores.Tick(now.AddDays(-3));
            Assert.AreEqual(30, host.Scores.Lines().Sum(l => l.Sum), "a clock that is a little behind changes nothing");

            // Midnight comes a moment earlier for the host: the guest's old numbers must not land on the new board.
            host.Scores.Tick(now.AddDays(7));
            TalkScores(net, host, guest);
            Assert.AreEqual(0, host.Scores.Lines().Sum(l => l.Sum));
            guest.Scores.Tick(now.AddDays(7));
            guest.Scores.Record(CampScores.Farming, 3);
            TalkScores(net, host, guest);
            Assert.AreEqual("2:0,0,3,0 1:0,0,0,0", host.Show());
            Assert.AreEqual(host.Show(), guest.Show());
        }

        [Test]
        public void BadScoreMessagesChangeNothing()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), guest = JoinScores(net, 2), third = JoinScores(net, 3);
            TalkScores(net, host, guest, third);
            guest.Scores.Record(CampScores.Gathering, 50);
            TalkScores(net, host, guest, third);
            string before = host.Show();
            int week = host.Scores.Week;
            string camp = host.Session.ProfileId;
            foreach (string bad in new[]
                     {
                         "", "score:", "score:x", $"score:{week}|{camp}|1,2,3", $"score:{week}|{camp}|1,2,3,4,5", $"score:{week}|{camp}|-1,60,0,0",
                         $"score:{week}|{camp}|1000001,0,0,0", $"score:{week}|{camp}|99999999999,0,0,0", $"score:{week - 7}|{camp}|60,0,0,0",
                         $"score:{week}|other|60,0,0,0", $"score:{week}|{camp}|60,0,0,0|x", $"score:{week}|{camp}|10,0,0,0", // the last one is less than before
                         $"scores:{week}|{camp}\n2|999,0,0,0|Me", // only the host sends the board
                     })
            {
                host.Lobby.Receive(2, bad);
                third.Lobby.Receive(2, bad);
            }
            host.Lobby.Receive(77, $"score:{week}|{camp}|60,0,0,0"); // not in this camp
            Assert.AreEqual(before, host.Show());
            Assert.AreEqual(before, third.Show());

            string many = string.Concat(Enumerable.Range(10, 20).Select(i => $"\n{i}|1,1,1,1|P"));
            foreach (string bad in new[]
                     {
                         "scores:", $"scores:{week}", $"scores:{week}|", $"scores:{week}|bad name!\n2|1,0,0,0|A", $"scores:{week}|{new string('a', 41)}", $"scores:{week}|{camp}{many}",
                         $"scores:{week}|{camp}\n2|1,0,0,0|A\n2|2,0,0,0|A", $"scores:{week}|{camp}\nx|1,0,0,0|A", $"scores:{week}|{camp}\n2|1,0,0|A", $"scores:{week}|{camp}\n2|1,0,0,0",
                         $"scores:{week}|{camp}\n2|1,0,0,0|" + new string('x', 5000),
                     })
                guest.Lobby.Receive(1, bad);
            Assert.AreEqual(before, guest.Show());
            guest.Lobby.Receive(1, $"scores:{week}|{camp}\n1|5,0,0,0|A\u202E\u0007<b>very long name that goes on and on</b>");
            string name = guest.Scores.Lines().Single(l => l.Id == 1).Name;
            Assert.AreEqual("Player 1", name, "the lobby's own name is used for players who are here");
            Assert.AreEqual("Anne", CampScores.CleanName("An|ne\u202E"));
            Assert.LessOrEqual(CampScores.CleanName(new string('w', 90)).Length, CampScores.LongestName);
            Assert.AreEqual("Someone", CampScores.CleanName(" "));
        }

        [Test]
        public void ManyVisitorsFitOnTheBoardAndInOneMessage()
        {
            var net = new Net();
            Scorer host = JoinScores(net, 1), last = null;
            for (ulong id = 2; id < 30; id++)
            {
                if (last != null) net.Leave(last.Lobby);
                last = JoinScores(net, id);
                TalkScores(net, host, last);
                last.Scores.Record(CampScores.Gathering, (int)id * 10);
                TalkScores(net, host, last);
                Assert.AreEqual((int)id * 10, host.Done(id)[0], "a player who is here always has a place");
            }
            Assert.LessOrEqual(host.Scores.Lines().Count, CampScores.MostLines);
            Assert.AreEqual(host.Show(), last.Show());
            Assert.Less(host.Scores.CampMessage().Length, 1500);
            Assert.AreEqual(host.Scores.Lines().Count, Reopen(host.Session).Scores.Lines().Count);
        }
    }
}
