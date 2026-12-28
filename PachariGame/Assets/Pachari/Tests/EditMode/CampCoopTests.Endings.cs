using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Who a shared fight is for, how it ends when the host goes in that very moment, and what a strange host can't do.</summary>
    public partial class CampCoopTests
    {
        // Who is in the fight --------------------------------------------------------------------------

        [Test]
        public void AnotherProfileOfTheSamePlayerIsNotInTheDungeonTheFirstOneJoined()
        {
            var (net, host, guest) = StartedDungeon();
            // Back to the profile screen and into another profile, still in the same camp.
            guest.Sync.SetRaids(null);
            Assert.IsTrue(guest.Results.Single().CutShort);
            var other = new Raider { Id = 2, Session = RaidSimulation.Crafted(Database(), 20), Clock = new TestClock { LocalNow = Tuesday }, Lobby = guest.Lobby, Sync = guest.Sync };
            other.Raids.Clock = other.Clock;
            other.Raids.FightEnded += r => other.Results.Add(r);
            other.Sync.SetRaids(other.Raids);
            Pass(net, 5, host, other);
            Assert.IsTrue(other.Raids.IsFightOn, "it sees the fight");
            Assert.IsNotEmpty(other.Raids.WhyNotDungeon(other.Raids.FindBoss(Sanctum)));
            Assert.IsFalse(other.Raids.IsFighting, "but is not in it");
            long gold = other.Session.Gold;
            Finish(net, host, other);
            Assert.IsEmpty(other.Results);
            Assert.AreEqual((gold, 0L), (other.Session.Gold, other.Session.Combat.DefeatedCount("ashen_sanctum")));
        }

        [Test]
        public void AnotherProfileIsNotInTheRaidOrAtTheGiantEither()
        {
            foreach (bool giant in new[] { false, true })
            {
                var (net, host, guest) = giant ? AtTheGiant() : StartedRaid();
                if (giant) { Assert.IsTrue(host.Raids.JoinGiant() && guest.Raids.JoinGiant()); Pass(net, 3, host, guest); }
                Assert.IsTrue(guest.Raids.IsFighting);
                guest.Sync.SetRaids(null);
                var low = new Raider { Id = 2, Session = RaidSimulation.Crafted(Database(), 10), Clock = new TestClock { LocalNow = Saturday }, Lobby = guest.Lobby, Sync = guest.Sync };
                low.Raids.Clock = low.Clock;
                low.Sync.SetRaids(low.Raids);
                Pass(net, 5, host, low);
                Assert.IsTrue(low.Raids.IsFightOn);
                Assert.IsFalse(low.Raids.IsFighting, giant ? "giant" : "raid");
            }
        }

        [Test]
        public void WhoSaidReadyIsInAlsoWhenTheHostPicksTheNextDungeonAtOnce()
        {
            var net = new Net();
            var (host, guest) = (JoinDungeon(net, 1), JoinDungeon(net, 2));
            ReadyAll(net, Sanctum, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon());
            host.Raids.ChooseDungeon(Camp8); // before the guest heard of the start
            Pass(net, 3, host, guest);
            Assert.AreEqual(Sanctum, guest.Raids.Fighter?.Boss.Id);
        }

        [Test]
        public void NobodyJoinsTheRaidOrTheGiantFromInsideTheTower()
        {
            var net = new Net();
            var (host, guest) = (JoinRaid(net, 1), JoinRaid(net, 2, level: 65));
            Stock(host, RaidCatalog.Giant, 2);
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Session.Tower.Enter(), guest.Session.Tower.WhyNot());
            StringAssert.Contains("Tower", guest.Raids.WhyNotReady(RaidCatalog.Bosses[0]));
            StringAssert.Contains("Tower", guest.Raids.WhyNotGiant());
            Assert.IsFalse(guest.Raids.SetReady(true) || guest.Raids.JoinGiant());
            guest.Session.Tower.Leave();
            Assert.IsTrue(guest.Raids.SetReady(true), guest.Raids.WhyNotReady(guest.Raids.Chosen));
        }

        // Different versions ---------------------------------------------------------------------------

        [Test]
        public void DungeonsTogetherAreClosedForADifferentVersion()
        {
            var net = new Net();
            var (host, guest) = (JoinDungeon(net, 1), JoinDungeon(net, 2));
            string why = "";
            host.Raids.WhyClosed = guest.Raids.WhyClosed = () => why;
            ReadyAll(net, Sanctum, host, guest);
            why = "Checking that Player 3 has the same version of Pachari.";
            Pass(net, 2, host, guest);
            Assert.AreEqual(why, host.Raids.WhyNotStartDungeon());
            Assert.IsFalse(host.Raids.StartDungeon());
            Assert.AreEqual(why, guest.Raids.WhyNotDungeon(guest.Raids.ChosenDungeon));
            // It was only the check after someone came in: nobody has to say ready again.
            why = "";
            Pass(net, 1, host, guest);
            Assert.IsTrue(guest.Raids.IsReadyForDungeon);
            Assert.IsTrue(host.Raids.StartDungeon(), host.Raids.WhyNotStartDungeon());
        }

        [Test]
        public void TheReasonForDifferentVersionsNamesDungeonsToo()
        {
            var net = new Net();
            VersionSync old = new(net.Join(1).lobby), young = new(net.Join(2).lobby, VersionSync.Current + 1);
            net.Deliver();
            StringAssert.Contains("ungeons", old.Problem);
            StringAssert.Contains("ungeons", young.Problem);

        }

        // The end ----------------------------------------------------------------------------------------

        private enum HostGoes { InTheSameFrame, WhenTheLastHitArrives }

        /// <summary>Fights until the host's game knows that the fight is won, and not a moment longer. False if it did not end that way.</summary>
        private static bool UntilWon(Net net, Raider host, Raider guest, HostGoes when)
        {
            // A raid boss has far more health than a wave, and a guest leaves a host who is silent for Raids.HostSilentSeconds: so in a raid the host stops later.
            double stop = host.Raids.Fighter.Boss.IsDungeon ? .1 : .02;
            float still = 0;
            for (int i = 0; i < 8000; i++)
            {
                foreach (var raider in new[] { host, guest })
                {
                    // For the guest's last hit the host's own frames stop just before the end.
                    if (raider == host && when == HostGoes.WhenTheLastHitArrives && host.Raids.Board.fight is var end && end.health < end.maximum * stop)
                    {
                        Assert.Less(still += .25f, Raids.HostSilentSeconds, "the host stands still for less time than a guest waits");
                        continue;
                    }
                    raider.Clock.LocalNow = raider.Clock.LocalNow.AddSeconds(.25);
                    raider.Raids.Tick(.25f);
                    bool won = raider == host && host.Results.Count > 0;
                    // A real frame: the raid first, then the messages. In between nobody can go.
                    raider.Sync.Tick(.25f);
                    if (won) return when != HostGoes.WhenTheLastHitArrives;
                }
                while (net.Mail.Count > 0)
                {
                    var (from, to, text) = net.Mail.Dequeue();
                    net.Order.FirstOrDefault(o => o.Id == to)?.Receive(from, text);
                    if (host.Results.Count > 0) return when == HostGoes.WhenTheLastHitArrives;
                }
            }
            // The dice let the group lose now and then, or the boss stays up while the host stands still: another run tells.
            return false;
        }

        [Test] public void AWinIsPaidToBothExactlyOnceWhenTheHostGoesInThatVeryMoment() => Cases.Run(this);
        private void AWinIsPaidToBothExactlyOnceWhenTheHostGoesInThatVeryMoment([Values] bool dungeon, [Values(true, false)] bool lastHitFromTheGuest)
        {
            int tried = 0;
            for (int run = 0; run < 40 && tried < 4; run++)
            {
                var (net, host, guest) = dungeon ? StartedDungeon(Camp8, 35 - run % 6) : StartedRaid(45); // other levels hit at other moments
                if (!UntilWon(net, host, guest, lastHitFromTheGuest ? HostGoes.WhenTheLastHitArrives : HostGoes.InTheSameFrame)) continue;
                tried++;
                // What was sent still arrives; then the camp is closed. The guest's own game has not had another frame.
                net.Deliver();
                net.Slow = true;
                net.Leave(host.Lobby);
                host.Sync.SetRaids(null);
                Pass(net, 3, guest);
                host.Raids.Tick(.25f);
                foreach (var raider in new[] { host, guest })
                {
                    var result = raider.Results.Single();
                    Assert.IsTrue(result.Won && !result.CutShort, $"run {run}, player {raider.Id}: {result.Reason}");
                    if (dungeon && !result.SmallPart) Assert.AreEqual(1, raider.Session.Combat.DefeatedCount("hobgoblin_camp"));
                }
                if (!dungeon) AssertSupplies(Reload(host.Session).Raids, 0, "paid, so used");
            }
            Assert.Greater(tried, 0, "the moment came up");
        }

        [Test]
        public void TheEndHeardAgainAndAgainPaysOnce()
        {
            var (net, host, guest) = StartedDungeon(Camp8);
            Finish(net, host, guest);
            string board = JsonUtility.ToJson(host.Raids.Board);
            long gold = guest.Session.Gold;
            for (int i = 0; i < 4; i++) { host.Lobby.SendTo(2, "raid.board:" + board); net.Deliver(); }
            Pass(net, 2, host, guest);
            Assert.AreEqual((1, gold), (guest.Results.Count, guest.Session.Gold));
        }

        // A host whose numbers make no sense --------------------------------------------------------------

        [Test, Timeout(20000)]
        public void AWaveNumberFromAStrangeHostDoesNotStopTheGame()
        {
            foreach (int phase in new[] { 2_000_000_000, -2_000_000_000 })
            {
                var (net, host, guest) = StartedDungeon(Camp8);
                var board = JsonUtility.FromJson<RaidBoard>(JsonUtility.ToJson(host.Raids.Board));
                board.fight.phase = phase;
                guest.Raids.HearBoard(board);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                guest.Raids.Tick(.1f);
                Assert.Less(watch.ElapsedMilliseconds, 500);
                Assert.LessOrEqual(guest.Raids.WaveRestLeft, 60);
            }
        }

        // Alone --------------------------------------------------------------------------------------------

        [Test]
        public void AlonePlayersKeepTheirBoardUntilSomethingOnItChanges()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, now: Saturday.Date.AddSeconds(-20)); // Friday, just before midnight
            Pass(net, 2, host);
            var board = host.Raids.Board;
            Pass(net, 10, host);
            Assert.AreSame(board, host.Raids.Board, "nothing new, so no new board");
            Assert.AreEqual(8, host.Raids.UntilChange.TotalSeconds, 1);
            Pass(net, 10, host);
            Assert.IsTrue(host.Raids.IsOpen, "the weekend began");
            Stock(host, RaidCatalog.Bosses[0], 1);
            Assert.AreEqual(RaidCatalog.Bosses[0].Supplies[0].PerPlayer, host.Raids.Stocked(RaidCatalog.Bosses[0], RaidCatalog.Bosses[0].Supplies[0].ItemId));
            host.Clock.LocalNow = Saturday.Date.AddDays(2).AddSeconds(-1);
            Pass(net, 3, host);
            Assert.IsFalse(host.Raids.IsOpen);
        }

        [Test]
        public void AskingWhyNotDungeonMovesNothing()
        {
            var session = RaidSimulation.Crafted(Database(), 35);
            var stone = Database().FindItem("stone");
            session.Combat.RestoreLoot(stone, 3);
            long had = session.Inventory.Count("stone");
            var dungeon = session.Raids.FindBoss(Camp8).Dungeon;
            Assert.AreEqual("", session.Combat.WhyNotDungeon(dungeon, "melee"));
            Assert.AreEqual((had, 1), (session.Inventory.Count("stone"), session.Combat.PendingLoot.Count));
            Assert.IsTrue(session.Combat.StartDungeon(dungeon, "melee"), session.Combat.LastMessage);
            Assert.AreEqual((had + 3, 0), (session.Inventory.Count("stone"), session.Combat.PendingLoot.Count));
            // Without room it is a reason.
            session.Combat.Stop();
            foreach (var item in Database().AllItems) if (item.Id != "stone" && !session.Inventory.IsFull) session.Inventory.AddSilently(item.Id, 1);
            session.Combat.RestoreLoot(Database().AllItems.First(i => session.Inventory.Count(i.Id) == 0), 1);
            StringAssert.Contains("Free a bank slot", session.Combat.WhyNotDungeon(dungeon, "melee"));
        }
    }
}
