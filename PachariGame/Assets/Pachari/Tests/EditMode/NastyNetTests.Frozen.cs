using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>
    /// Somebody's game stands still (a slow disk, a dragged window, a computer that slept) while Steam still shows everyone in the camp, or the
    /// line between two of them is dead: at every step of a trade, a gift, a raid, a dungeon and at the giant. Nobody is stuck, and everything is
    /// counted afterwards. NASTY_FINE=1 looks at every quarter of a second instead of every second.
    /// </summary>
    public partial class NastyNetTests
    {
        private static double FineStep => Number("NASTY_FINE", 0) > 0 ? .25 : 1;

        /// <summary>What the players do and when. Who stands still does it afterwards.</summary>
        private sealed class Plan
        {
            private readonly List<(double at, Player who, Action what)> lines = new();
            public double Now;
            public void At(double time, Player who, Action what) => lines.Add((time, who, what));
            public void Look()
            {
                Now += Step;
                foreach (var line in lines.Where(l => l.at <= Now && !l.who.IsFrozen && l.who.Session != null).ToList())
                {
                    lines.Remove(line);
                    line.what();
                }
            }
        }

        private static Evening InOneCamp(int seed, int players)
        {
            var evening = new Evening(seed, players, Saturday);
            foreach (var p in evening.Players) p.Start(0);
            evening.Meet(evening.Players[0], evening.Players.Skip(1).ToArray());
            evening.Pass(15); // the versions are compared
            foreach (var p in evening.Players) Assert.AreEqual("", p.Problem, evening.Name);
            return evening;
        }

        private static void CountEverything(Evening evening, string who)
        {
            // A window may still be open, with one of them waiting for the other: that ends here, with the host there to say so.
            foreach (var p in evening.Players) if (p.Trade.Stage != TradeStage.None) p.Trade.Cancel();
            evening.Pass(10);
            foreach (var p in evening.Players) Assert.AreEqual((TradeStage.None, false), (p.Trade.Stage, p.Session.Trade.HasPending), $"{who}: {p.Id} is out of the trade");
            foreach (var p in evening.Players) p.Close();
            evening.Pass(2);
            foreach (var disk in evening.Disks)
                Assert.AreEqual((0, 0, 0, 0), (disk.tradePendingId.Length, disk.tradesAside.Count, disk.campHeldGifts.Count, disk.raidHeldGifts.Count), who + ": nothing is held any more");
            evening.CheckCounts();
            CollectionAssert.IsEmpty(evening.Steam.Errors.Distinct(), who);
        }

        // A trade ------------------------------------------------------------------------------------

        private int finished, calledOff, leftHeld;

        [Test] public void AHostWhoStandsStillAtAnyStepOfATradeLosesAndDoublesNothing() => Cases.Run(this);
        private void AHostWhoStandsStillAtAnyStepOfATradeLosesAndDoublesNothing([Values(10, 40, 50, 90)] int nap, [Values] bool hostTrades, [Values] bool messagesFirst)
        {
            finished = calledOff = leftHeld = 0;
            for (double at = .5; at <= 10; at += FineStep) TradeInTrouble(at, nap, hostTrades, wantsOut: (int)(at * 2) % 4 < 2, host => host.Freeze(nap, messagesFirst), () => { });
            Assert.Greater(finished, 0, "some of them were finished");
            Assert.Greater(calledOff, 0, "and some were not");
            if (nap >= 40) Assert.Greater(leftHeld, 0, "and somebody left one they had accepted");
        }

        [Test] public void ADeadLineToTheHostAtAnyStepOfATradeLosesAndDoublesNothing() => Cases.Run(this);
        private void ADeadLineToTheHostAtAnyStepOfATradeLosesAndDoublesNothing([Values(10, 60)] int seconds, [Values] bool hostTrades)
        {
            finished = calledOff = leftHeld = 0;
            for (double at = .5; at <= 10; at += FineStep)
            {
                Steam steam = null;
                TradeInTrouble(at, seconds, hostTrades, wantsOut: (int)(at * 2) % 4 < 2, host => { }, () => { }, s => { steam = s; s.Dead = (1, 2); }, () => steam.Dead = default);
            }
            Assert.Greater(finished + calledOff, 0);
            if (seconds >= 40) Assert.Greater(leftHeld, 0, "and somebody left one they had accepted");
        }

        /// <param name="at">When the trouble begins, in seconds after the first click.</param>
        /// <param name="wantsOut">The guest presses Cancel two seconds later.</param>
        private void TradeInTrouble(double at, int seconds, bool hostTrades, bool wantsOut, Action<Player> begins, Action none, Action<Steam> cut = null, Action mend = null)
        {
            var evening = InOneCamp((int)(at * 4) * 7 + seconds + (hostTrades ? 1000 : 0), 3);
            Player host = evening.Players[0], a = evening.Players[1], b = hostTrades ? host : evening.Players[2];
            string who = $"{evening.Name}, {seconds} seconds from {at}, {(hostTrades ? "with the host" : "two guests")}";
            var plan = new Plan();
            void With(Player p, TradeStage stage, Action<TradeSync> what) { if (p.Trade.Stage == stage) what(p.Trade); }
            plan.At(.25, a, () => Assert.IsTrue(a.Trade.Ask(b.Id), who));
            plan.At(1.5, b, () => With(b, TradeStage.Asked, t => t.Reply(true)));
            plan.At(3, a, () => With(a, TradeStage.Open, t => t.SetItem("iron_bar", 40)));
            plan.At(3.25, b, () => With(b, TradeStage.Open, t => t.SetGold(500)));
            plan.At(4, b, () => With(b, TradeStage.Open, t => t.SetItem("coal", 10)));
            plan.At(5, a, () => With(a, TradeStage.Open, t => t.Accept()));
            plan.At(6, a, () => With(a, TradeStage.Open, t => t.Unaccept()));
            plan.At(7, a, () => With(a, TradeStage.Open, t => t.Accept()));
            plan.At(8, b, () => With(b, TradeStage.Open, t => t.Accept()));
            double pressed = -1;
            if (wantsOut) plan.At(at + 2, a, () =>
            {
                if (a.Trade.Stage == TradeStage.Open && a.Trade.MyAccepted) pressed = plan.Now;
                a.Trade.Cancel();
            });
            bool began = false, over = false;
            evening.Pass(at + seconds + 5, () =>
            {
                if (!began && plan.Now >= at) { began = true; begins(host); cut?.Invoke(evening.Steam); }
                if (!over && plan.Now >= at + seconds) { over = true; mend?.Invoke(); }
                plan.Look();
                if (pressed < 0 || plan.Now < pressed + TradeSync.HostSilentSeconds + 1 || a.Trade.Stage != TradeStage.Open || over) return;
                Assert.Fail($"{who}: {a.Id} wanted out {plan.Now - pressed} seconds ago and still sits in the window");
            });
            if (pressed >= 0 && a.Told.Any(t => t.StartsWith("No answer from Player 1."))) leftHeld++;
            evening.QuietMinute(); // looks whether anything still waits for somebody who is here
            if (evening.Ledger.Trades == 0) calledOff++;
            else { Assert.AreEqual(2, evening.Ledger.Trades, who + ": for both or for nobody"); finished++; }
            CountEverything(evening, who);
        }

        // Gifts --------------------------------------------------------------------------------------

        [Test] public void AGameThatStandsStillAtAnyStepOfAGiftLosesAndDoublesNothing() => Cases.Run(this);
        private void AGameThatStandsStillAtAnyStepOfAGiftLosesAndDoublesNothing([Values(10, 40, 90)] int nap, [Values] bool hostSleeps, [Values] bool messagesFirst)
        {
            for (double at = 2; at <= 8; at += FineStep / 2)
            {
                var evening = InOneCamp((int)(at * 4) * 11 + nap + (hostSleeps ? 500 : 0), 3);
                Player host = evening.Players[0], a = evening.Players[1], c = evening.Players[2], sleeper = hostSleeps ? host : a;
                string who = $"{evening.Name}, {sleeper.Id} for {nap} seconds from {at}";
                var plan = new Plan();
                void Give(Player giver, Player asker, int count)
                {
                    foreach (var (id, _, request) in giver.Requests.Open().Where(o => o.id == asker.Id).ToList()) giver.Requests.Give(id, request.id, count);
                }
                foreach (var p in evening.Players) foreach (var old in p.Session.Requests.Own.ToList()) p.Session.Requests.Remove(old.id);
                plan.At(.25, host, () => Assert.IsTrue(host.Session.Requests.Ask("coal", 60), who));
                plan.At(.25, a, () => Assert.IsTrue(a.Session.Requests.Ask("oak_logs", 40), who));
                // Two give everything that is asked for, nearly in the same moment, and a second time while the first is on its way.
                plan.At(3, a, () => Give(a, host, 60));
                plan.At(3 + evening.Steam.Random.Next(6) * .25, c, () => Give(c, host, 60));
                plan.At(4, a, () => Give(a, host, 60));
                plan.At(3.5, host, () => Give(host, a, 25));
                plan.At(5, c, () => Give(c, a, 100));
                var boss = host.Raids.Chosen;
                plan.At(4.5, a, () => a.Raids.Give(boss, boss.Supplies[0].ItemId, 30, true));
                bool began = false;
                evening.Pass(at + nap + 5, () =>
                {
                    if (!began && plan.Now >= at) { began = true; sleeper.Freeze(nap, messagesFirst); }
                    plan.Look();
                });
                evening.QuietMinute();
                Assert.AreEqual(660, host.Session.Inventory.Count("coal"), who + ": what was asked for, and no more");
                Assert.AreEqual(640, a.Session.Inventory.Count("oak_logs"), who);
                CountEverything(evening, who);
            }
        }

        // Raids and dungeons -------------------------------------------------------------------------

        [Test] public void AHostWhoStandsStillInAFightKeepsNobodyInItAndPaysAllOrNobody() => Cases.Run(this);
        private void AHostWhoStandsStillInAFightKeepsNobodyInItAndPaysAllOrNobody([Values("duskwyrm", "dungeon.void_citadel")] string fight,
            [Values("start", "middle", "fallen", "end")] string moment, [Values(10, 30, 40, 50, 90)] int nap, [Values] bool messagesFirst)
        {
            var (evening, boss) = InAFight(nap + fight.Length * 100 + moment.Length, 3, fight, _ => Stance.Attack);
            if (!boss.IsDungeon) foreach (var supply in boss.Supplies) evening.Ledger.Add(supply.ItemId, supply.PerPlayer * 3); // brought from nowhere for this test
            Player host = evening.Players[0], a = evening.Players[1], c = evening.Players[2];
            string who = $"{evening.Name}, {fight}, {moment}, {nap} seconds";
            var ends = evening.Players.ToDictionary(p => p, _ => new List<RaidResult>());
            foreach (var p in evening.Players) p.Raids.FightEnded += r => ends[p].Add(r);

            evening.Pass(moment == "start" ? 2 : 25);
            if (moment == "fallen") { a.Raids.LeaveFight(); evening.Pass(3); }
            // Looked at with every step: three players can do the last three hundredths within a second.
            for (int step = 0; moment == "end" && step < 1200 / Step && host.Raids.Board.fight is { State: RaidState.Running } board && board.health > board.maximum * (boss.IsDungeon ? .06 : .03); step++) evening.Pass(Step);
            foreach (var p in evening.Players) { Assert.IsTrue(p.Raids.IsFighting, $"{who}: {p.Id}"); p.MayMiss = nap; }
            int old = host.Raids.Board.fight.id;

            host.Freeze(nap, messagesFirst);
            evening.Pass(Math.Min(nap - .5, 40));
            foreach (var p in new[] { a, c }) Assert.IsTrue(p.Raids.IsFighting, $"{who}: {p.Id} waits for the host");
            if (nap >= 50)
            {
                evening.Pass(8);
                foreach (var p in new[] { a, c })
                {
                    Assert.IsFalse(p.Raids.IsFighting, $"{who}: {p.Id} has their own work again");
                    var cut = ends[p].Single();
                    Assert.IsTrue(cut.CutShort, who);
                    StringAssert.StartsWith("Player 1's game does not answer", cut.Reason);
                }
            }
            bool pulledBack = false;
            evening.Pass(nap - 40 > 0 ? nap - 40 + 5 : 5, () => pulledBack |= nap >= 50 && ends[a].Count > 0 && (a.Raids.IsFighting || c.Raids.IsFighting));
            Assert.IsFalse(pulledBack, who + ": nobody is pulled into the old fight again");
            for (int second = 0; second < 1300 && evening.Players.Any(p => p.Raids.IsFighting); second++) evening.Pass(1);
            evening.Pass(5);

            var paid = evening.Players.Select(p => ends[p].Count(r => !r.CutShort)).ToList();
            Assert.AreEqual(1, paid.Distinct().Count(), $"{who}: all are paid or nobody ({string.Join(" ", paid)})");
            if (nap <= 40)
            {
                Assert.AreEqual(1, paid[0], who + ": a short standstill changes nothing");
                foreach (var p in evening.Players) Assert.AreEqual(1, ends[p].Count, $"{who}: {p.Id}");
            }
            else if (moment != "end") Assert.AreEqual(0, paid[0], who);
            if (paid[0] > 0) Assert.AreEqual(1, evening.Players.Select(p => ends[p].Single(r => !r.CutShort).Won).Distinct().Count(), who + ": the same end for all");
            if (!boss.IsDungeon)
                foreach (var supply in boss.Supplies)
                    Assert.AreEqual(paid[0] > 0 ? 0 : supply.PerPlayer * 3, host.Raids.Stocked(boss, supply.ItemId), $"{who}: {supply.ItemId}, used if it was paid, else back");

            // And on they go together: everybody can get ready for the next one.
            foreach (var p in evening.Players)
            {
                p.Raids.CloseResult();
                if (boss.IsDungeon) DungeonSimulation.Open(p.Session, boss.Dungeon.Id);
            }
            evening.Pass(5);
            foreach (var p in evening.Players) Assert.IsTrue(boss.IsDungeon ? p.Raids.SetReadyForDungeon(true) : p.Raids.SetReady(true), $"{who}: {p.Id} {p.Raids.WhyNotReady(boss)}");
            evening.Pass(5);
            Assert.AreEqual(3, boss.IsDungeon ? host.Raids.Board.dungeon.ready.Count : host.Raids.Board.ready.Count, who);
            foreach (var p in evening.Players) Assert.AreNotEqual(old, p.Raids.Fighter?.FightId, who);
            CountEverything(evening, who);
        }

        [Test] public void ADeadLineToTheHostInAFightLetsThatGuestGoAndTheOthersFinishIt() => Cases.Run(this);
        private void ADeadLineToTheHostInAFightLetsThatGuestGoAndTheOthersFinishIt([Values("duskwyrm", "dungeon.void_citadel")] string fight, [Values(20, 60)] int seconds)
        {
            var (evening, boss) = InAFight(seconds + fight.Length, 3, fight, _ => Stance.Attack);
            if (!boss.IsDungeon) foreach (var supply in boss.Supplies) evening.Ledger.Add(supply.ItemId, supply.PerPlayer * 3);
            Player host = evening.Players[0], a = evening.Players[1], c = evening.Players[2];
            string who = $"{evening.Name}, {fight}, {seconds} seconds";
            var ends = evening.Players.ToDictionary(p => p, _ => new List<RaidResult>());
            foreach (var p in evening.Players) { p.Raids.FightEnded += r => ends[p].Add(r); p.MayMiss = 10_000; }
            evening.Pass(boss.IsDungeon ? 5 : 20); // three good players are through the dungeon in little more than a minute
            evening.Steam.Dead = (1, 2);
            evening.Pass(seconds);
            evening.Steam.Dead = default;
            bool free = seconds > Raids.HostSilentSeconds;
            Assert.AreEqual((free ? 1 : 0, !free, true, true), (ends[a].Count, a.Raids.IsFighting, host.Raids.IsFighting, c.Raids.IsFighting), who);
            for (int second = 0; second < 1300 && evening.Players.Any(p => p.Raids.IsFighting); second++)
            {
                evening.Pass(1);
                if (free) Assert.IsFalse(a.Raids.IsFighting, who + ": not pulled in again");
            }
            evening.Pass(5);
            // Like someone who fell: their part is paid when the others are done, once.
            foreach (var p in evening.Players) Assert.AreEqual(1, ends[p].Count(r => !r.CutShort), $"{who}: {p.Id}");
            CountEverything(evening, who);
        }

        [Test] public void AHostWhoStandsStillAtTheGiantLetsTheGuestsGoAndTheyCanComeBack() => Cases.Run(this);
        private void AHostWhoStandsStillAtTheGiantLetsTheGuestsGoAndTheyCanComeBack([Values(10, 40, 50, 90)] int nap, [Values] bool messagesFirst)
        {
            var evening = new Evening(nap + 3, 3, Saturday);
            evening.WoundTheGiant();
            foreach (var p in evening.Players) p.Start(0);
            Player host = evening.Players[0], a = evening.Players[1], c = evening.Players[2];
            evening.Meet(host, a, c);
            evening.Pass(15);
            string who = $"{evening.Name}, {nap} seconds";
            foreach (var p in new[] { host, a, c }) { Assert.IsTrue(p.Raids.JoinGiant(), $"{who}: {p.Raids.WhyNotGiant()}"); p.MayMiss = nap; }
            evening.Pass(2);
            foreach (var p in evening.Players) Assert.IsTrue(p.Raids.IsFighting, $"{who}: {p.Id}");
            host.Freeze(nap, messagesFirst);
            evening.Pass(Math.Min(nap - .5, 40));
            Assert.IsTrue(a.Raids.IsFighting && c.Raids.IsFighting, who);
            evening.Pass(nap > 40 ? nap - 40 + 5 : 5);
            if (nap >= 50) Assert.IsFalse(a.Raids.IsFighting || c.Raids.IsFighting, who);
            for (int minute = 0; minute < 30 && !host.Raids.Board.giant.down; minute++)
            {
                foreach (var p in evening.Players) if (!p.Raids.IsFighting) { p.Raids.CloseResult(); p.Raids.JoinGiant(); }
                evening.Pass(5);
                if (!host.Raids.Board.giant.down) foreach (var p in evening.Players) Assert.IsTrue(p.Raids.IsFighting, $"{who}: {p.Id} is back at the giant");
                evening.Pass(55);
            }
            Assert.IsTrue(host.Raids.Board.giant.down, who);
            foreach (var p in evening.Players) p.Raids.CloseResult();
            evening.Pass(20);
            CountEverything(evening, who);
            evening.CheckTheGiant();
        }
    }
}
