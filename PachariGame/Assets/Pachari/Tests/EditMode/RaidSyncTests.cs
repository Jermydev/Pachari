using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Raids between several games in a pretend camp: supplies, getting ready, the fight, leaving, the giant and its rewards.</summary>
    public partial class CampCoopTests
    {
        private sealed class TestClock : IRaidClock { public DateTime LocalNow { get; set; } }
        private static readonly DateTime Saturday = new(2026, 12, 19, 12, 0, 0);

        private sealed class Raider
        {
            public ulong Id;
            public FakeLobby Lobby;
            public RaidSync Sync;
            public GameSession Session;
            public TestClock Clock;
            public List<RaidResult> Results = new();
            public List<string> Told = new(), Story = new();
            public int Openings;
            public Raids Raids => Session.Raids;
            public long Has(string item) => Session.Inventory.Count(item);
        }

        private static Raider JoinRaid(Net net, ulong id, GameSession session = null, int level = 30, DateTime? now = null)
        {
            var raider = new Raider { Id = id, Session = session ?? RaidSimulation.Crafted(Database(), level), Clock = new TestClock { LocalNow = now ?? Saturday } };
            raider.Raids.Clock = raider.Clock;
            raider.Raids.Mark = new ClockMark(); // these tests set their own clock, which may be earlier than the real one
            raider.Raids.FightEnded += r => raider.Results.Add(r);
            raider.Raids.Told += t => raider.Told.Add(t);
            raider.Raids.Opened += () => raider.Openings++;
            raider.Lobby = net.Join(id).lobby;
            raider.Sync = new RaidSync(raider.Lobby);
            raider.Sync.SetRaids(raider.Raids);
            return raider;
        }

        /// <summary>Lets time pass in every game at once, with the messages between them.</summary>
        private static void Pass(Net net, double seconds, params Raider[] raiders)
        {
            const float step = .5f;
            for (double t = 0; t < seconds; t += step)
            {
                foreach (var raider in raiders)
                {
                    raider.Clock.LocalNow = raider.Clock.LocalNow.AddSeconds(step);
                    raider.Raids.Tick(step);
                    raider.Sync.Tick(step);
                }
                net.Deliver();
            }
        }

        private static void Stock(Raider host, RaidBoss boss, int players)
        {
            foreach (var supply in boss.Supplies)
            {
                host.Session.Inventory.Add(supply.ItemId, supply.PerPlayer * players);
                Assert.IsTrue(host.Raids.Give(boss, supply.ItemId, supply.PerPlayer * players, alsoInUse: true), supply.ItemId);
            }
        }

        private static (Net net, Raider host, Raider guest) StartedRaid(int level = 30, int boss = 0)
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: level);
            var guest = JoinRaid(net, 2, level: level);
            guest.Raids.Joined += b => guest.Story.Add("joined " + b.Id);
            guest.Raids.Won += b => guest.Story.Add("won " + b.Id);
            host.Raids.Choose(RaidCatalog.Bosses[boss].Id);
            Stock(host, RaidCatalog.Bosses[boss], 2);
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.SetReady(true));
            Assert.IsTrue(guest.Raids.SetReady(true), guest.Raids.WhyNotReady(guest.Raids.Chosen));
            net.Deliver();
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            Pass(net, 2, host, guest);
            return (net, host, guest);
        }

        /// <summary>With potions without end the dice decide whether a weak group falls in time. With five each it falls for sure.</summary>
        private static void FewPotions(params Raider[] raiders)
        {
            foreach (var raider in raiders)
                raider.Session.Inventory.Set(raider.Session.Equipment.GetItemId("combat", EquipmentSlot.Potion), 5);
        }

        [Test]
        public void GuestsFollowTheHostsClockAndSeeTheSameBoard()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, now: Saturday.AddHours(-13)); // Friday 23:00
            var guest = JoinRaid(net, 2, now: Saturday.AddHours(-12.5)); // Friday 23:30 where they live
            Pass(net, 6, host, guest);
            Assert.IsFalse(guest.Raids.IsOpen);
            Assert.AreEqual(60, guest.Raids.UntilChange.TotalMinutes, .2);
            StringAssert.Contains("Saturday and Sunday", guest.Raids.WhyNotReady(RaidCatalog.Bosses[0]));
            Assert.IsFalse(guest.Raids.SetReady(true));

            host.Clock.LocalNow = Saturday;
            host.Raids.Choose(RaidCatalog.Bosses[1].Id);
            Pass(net, 6, host, guest);
            Assert.IsTrue(guest.Raids.IsOpen);
            Assert.AreEqual(RaidCatalog.Bosses[1], guest.Raids.Chosen);
            guest.Raids.Choose(RaidCatalog.Bosses[2].Id);
            Assert.AreEqual(RaidCatalog.Bosses[1], guest.Raids.Chosen, "only the host picks");
        }

        [Test]
        public void AloneTheRaidsAreClosedWithAReasonAndOpenWithCompany()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            Pass(net, 1, host);
            StringAssert.Contains("Nobody can beat these bosses alone", host.Raids.WhyNotReady(RaidCatalog.Bosses[0]));
            Assert.IsFalse(host.Raids.SetReady(true));
            Assert.IsFalse(host.Raids.StartRaid());
            Assert.IsFalse(host.Raids.JoinGiant());
            var guest = JoinRaid(net, 2);
            Pass(net, 1, host, guest);
            Assert.AreEqual("", host.Raids.WhyNotReady(RaidCatalog.Bosses[0]));
            // Too far below the last boss, and the host doesn't take the guest's word for it either.
            host.Raids.Choose("nightmaw");
            Pass(net, 2, host, guest);
            StringAssert.Contains("level 75", guest.Raids.WhyNotReady(guest.Raids.Chosen));
            host.Raids.HearReady(2, new RaidReadyMessage { boss = host.Raids.Chosen.Id, ready = true, kit = new RaidKit { melee = 30 } });
            Assert.IsEmpty(host.Raids.Board.ready);
        }

        [Test]
        public void SuppliesLeaveTheBankAtOnceAndCountOnce()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 2, host, guest);
            var boss = RaidCatalog.Bosses[0];
            var supply = boss.Supplies[2];
            guest.Session.Inventory.Add(supply.ItemId, 300);
            Assert.IsTrue(guest.Raids.Give(boss, supply.ItemId, 15));
            Assert.AreEqual(285, guest.Has(supply.ItemId), "held until the host answers");
            Assert.IsFalse(guest.Raids.Give(boss, supply.ItemId, 1), "one at a time");
            var asked = net.Mail.Single(m => m.text.StartsWith("raid.give:"));
            net.Mail.Enqueue(asked); // the same question again
            Pass(net, 2, host, guest);
            Assert.AreEqual(285, guest.Has(supply.ItemId));
            Assert.AreEqual(15, host.Raids.Stocked(boss, supply.ItemId));
            Assert.AreEqual(15, guest.Raids.Stocked(boss, supply.ItemId));
            var line = guest.Raids.Board.gifts.Single();
            Assert.AreEqual(("Player 2", supply.ItemId, 15), (line.name, line.item, line.count));
            StringAssert.Contains("You gave 15", guest.Told.Single());

            // More than a full camp needs stays in the bank.
            guest.Raids.Give(boss, supply.ItemId, 285);
            Pass(net, 2, host, guest);
            Assert.AreEqual(supply.PerPlayer * 4, host.Raids.Stocked(boss, supply.ItemId));
            Assert.AreEqual(300 - supply.PerPlayer * 4, guest.Has(supply.ItemId));
            Assert.AreEqual(0, guest.Raids.RoomFor(boss, supply.ItemId));
            Assert.IsFalse(guest.Raids.Give(boss, "stone", 5), "not something this boss needs");
        }

        [Test]
        public void AGiftIsOutOfTheBankWhileTheAnswerIsOnItsWay()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 2, host, guest);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 20);
            guest.Raids.Give(boss, item, 20);
            Assert.IsFalse(guest.Session.Inventory.TryRemove(item, 1), "it cannot be sold or used as well");
            Pass(net, 2, host, guest);
            Assert.AreEqual(0, guest.Has(item));
            Assert.AreEqual(20, host.Raids.Stocked(boss, item));
        }

        [Test]
        public void AnOldGiftThatComesOnceMoreAfterANewerOneIsNotTakenAgain()
        {
            var net = new Net();
            Raider host = JoinRaid(net, 1), guest = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[0].ItemId;
            guest.Session.Inventory.Set(item, 100);
            Pass(net, 2, host, guest);
            net.Slow = true;
            string first = null;
            foreach (int count in new[] { 10, 20 })
            {
                Assert.IsTrue(guest.Raids.Give(boss, item, count, alsoInUse: true));
                first ??= net.Mail.Last(m => m.text.StartsWith("raid.give:")).text;
                Pass(net, 4, host, guest);
            }
            Assert.AreEqual(30, host.Raids.Stocked(boss, item));
            host.Lobby.Receive(2, first); // the line broke and the last messages came twice
            Pass(net, 2, host, guest);
            Assert.AreEqual((30, 70L), (host.Raids.Stocked(boss, item), guest.Has(item)));
        }

        [Test]
        public void BothSidesSaveWhenAGiftIsSettled()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var boss = RaidCatalog.Bosses[0];
            string item = boss.Supplies[3].ItemId;
            guest.Session.Inventory.Add(item, 80);
            Pass(net, 2, host, guest);
            // What a save at that moment holds, as GameManager makes one.
            var saved = new List<(string who, long bank, int stock)>();
            host.Raids.Settled += () => { var s = Reload(host.Session); saved.Add(("host", s.Inventory.Count(item), s.Raids.Stocked(boss, item))); };
            guest.Raids.Settled += () => { var s = Reload(guest.Session); saved.Add(("guest", s.Inventory.Count(item), s.Raids.Stocked(boss, item))); };
            guest.Raids.Give(boss, item, 80);
            Pass(net, 2, host, guest);
            CollectionAssert.AreEqual(new[] { ("guest", 0L, 0), ("host", 0L, 80), ("guest", 0L, 0) }, saved, "held, then taken, then settled");
        }

        [Test]
        public void MessagesThatMakeNoSenseAreIgnored()
        {
            var (net, host, guest) = StartedRaid();
            foreach (string text in new[] { "raid.", "raid.board", "raid.board:{}", "raid.board:nonsense", "raid.hit:", "raid.hit:{}", "raid.ready:{}", "raid.giant:{}", "raid.give:{}", "raid.gave:{}", "raid.undo:{}", "raid.paid:{}", "raid.gear:{}", "raid.new:{}" })
            {
                host.Lobby.SendTo(2, text);
                guest.Lobby.SendTo(1, text);
            }
            int id = host.Raids.Board.fight.id;
            guest.Lobby.SendTo(1, "raid.board:" + JsonUtility.ToJson(new RaidBoard { boss = "mirejaw" })); // not the host
            Pass(net, 3, host, guest);
            Assert.AreEqual(id, guest.Raids.Board.fight.id);
            Assert.IsTrue(host.Raids.IsFighting && guest.Raids.IsFighting);
        }

        [Test]
        public void AHostsMadeUpDamageDoesNotPay()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 8, host, guest);
            double own = guest.Raids.Fighter.Damage;
            var board = JsonUtility.FromJson<RaidBoard>(JsonUtility.ToJson(host.Raids.Board));
            board.fight.state = (int)RaidState.Won;
            board.fight.Find("2").damage = 1e9;
            guest.Raids.HearBoard(board);
            guest.Raids.Tick(.01f);
            var result = guest.Results.Single();
            Assert.AreEqual(own, result.Damage);
            Assert.IsTrue(result.SmallPart);
            Assert.IsFalse(result.NewTrophy);
            Assert.IsEmpty(result.Loot);
            Assert.Less(result.Gold, RaidCatalog.Bosses[0].Gold * .2);
        }

        [Test]
        public void TheRaidNeedsSuppliesForEveryoneAndUsesThemUp()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var second = JoinRaid(net, 2);
            var third = JoinRaid(net, 3);
            var boss = RaidCatalog.Bosses[0];
            Stock(host, boss, 2);
            Pass(net, 2, host, second, third);
            foreach (var raider in new[] { host, second, third }) Assert.IsTrue(raider.Raids.SetReady(true));
            Pass(net, 2, host, second, third);
            Assert.AreEqual(boss.Supplies[0].PerPlayer * 3, second.Raids.Needed(boss, boss.Supplies[0]));
            Assert.IsFalse(host.Raids.StartRaid());
            StringAssert.Contains("supplies", host.Raids.WhyNotStart());
            Stock(host, boss, 2);
            Assert.IsFalse(second.Raids.StartRaid(), "only the host starts");
            Assert.IsTrue(host.Raids.StartRaid());
            foreach (var supply in boss.Supplies) Assert.AreEqual(supply.PerPlayer, host.Raids.Stocked(boss, supply.ItemId), "what is left over stays");
            Assert.IsFalse(host.Raids.StartRaid(), "one raid at a time");
            Pass(net, 2, host, second, third);
            Assert.IsTrue(host.Raids.IsFighting && second.Raids.IsFighting && third.Raids.IsFighting);
            Assert.IsFalse(host.Raids.JoinGiant());
        }

        [Test]
        public void AStrongGroupWinsAndEveryoneIsPaidOnce()
        {
            var (net, host, guest) = StartedRaid(45);
            long gold = guest.Session.Gold;
            long hostXp = host.Session.Skills.GetXp("melee") + host.Session.Skills.GetXp("ranged") + host.Session.Skills.GetXp("magic");
            Assert.AreEqual(host.Raids.Board.fight.id, guest.Raids.Board.fight.id);
            Pass(net, 900, host, guest);
            foreach (var raider in new[] { host, guest })
            {
                var result = raider.Results.Single();
                Assert.IsTrue(result.Won, result.Reason);
                Assert.IsTrue(result.NewTrophy);
                Assert.IsFalse(raider.Raids.IsFighting);
                Assert.AreEqual(1, raider.Raids.XpBonusFor("mining"));
            }
            CollectionAssert.AreEqual(new[] { "joined mirejaw", "won mirejaw" }, guest.Story);
            Assert.AreEqual(gold + RaidCatalog.Bosses[0].Gold * RaidRewards.LevelShare(45, RaidCatalog.Bosses[0].Level), guest.Session.Gold, 1);
            Assert.Greater(host.Session.Skills.GetXp("melee") + host.Session.Skills.GetXp("ranged") + host.Session.Skills.GetXp("magic"), hostXp);
            Assert.AreEqual(guest.Raids.Board.fight.Find("2").damage, guest.Results[0].Damage, 1);
        }

        /// <summary>
        /// A guest whose game still has the XP of before next to a host with the new one: nothing about pay goes from game to game, only who did how much
        /// and whether the boss fell. So each gets exactly what their own page promised, nobody gets less than before, and it takes no other online version.
        /// </summary>
        [Test]
        public void EachGameWorksOutItsOwnXpFromTheSameWin()
        {
            var (net, host, guest) = StartedRaid(84, 3);
            var boss = RaidCatalog.Find("cinderhorn");
            foreach (string style in RaidFighter.Styles) guest.Session.Skills.SetXp(style, XpTable.XpForLevel(74)); // another level than the host's
            string sent = JsonUtility.ToJson(host.Raids.Board.For("2")).ToLowerInvariant();
            foreach (string word in new[] { "xp", "gold", "pay" }) StringAssert.DoesNotContain(word, sent);
            Pass(net, 900, host, guest);
            foreach (var (raider, level) in new[] { (host, 84), (guest, 74) })
            {
                var result = raider.Results.Single();
                Assert.IsTrue(result.Won, result.Reason);
                Assert.IsFalse(result.SmallPart);
                var (style, xp) = result.Xp.Single(x => x.skillId != "defence");
                double bonus = 1 + raider.Session.Combat.XpBonusElsewhere(style, style, false) / 100.0, before = boss.Xp * RaidRewards.LevelShare(level, boss.Level) * bonus;
                Assert.AreEqual(before * System.Math.Pow(1.13, level - 70), xp, xp * .01, $"level {level}");
                Assert.Greater(xp, before, "what a game of before pays for the same win");
            }
        }

        [Test]
        public void AWeakGroupFallsAndLosesNothing()
        {
            var (net, host, guest) = StartedRaid(20);
            FewPotions(host, guest);
            var xp = guest.Session.Skills.All.ToDictionary(p => p.Key, p => p.Value);
            int gear = guest.Session.Equipment.All.Count();
            Pass(net, 900, host, guest);
            var result = guest.Results.Single();
            Assert.IsFalse(result.Won);
            Assert.AreEqual("Everyone has fallen.", result.Reason);
            Assert.Greater(result.Gold, 0, "a part for the damage done");
            Assert.Less(result.Gold, RaidCatalog.Bosses[0].Gold * .5);
            Assert.IsEmpty(result.Loot);
            Assert.AreEqual(0, guest.Raids.TrophyCount);
            foreach (var pair in guest.Session.Skills.All) Assert.GreaterOrEqual(pair.Value, xp[pair.Key]);
            Assert.AreEqual(gear, guest.Session.Equipment.All.Count());
            Assert.IsFalse(guest.Session.Combat.IsDead);
        }

        [Test]
        public void GivingUpIsNotToldAsAFall()
        {
            var (net, host, guest) = StartedRaid(45);
            Pass(net, 40, host, guest);
            guest.Raids.LeaveFight();
            Pass(net, 2, host, guest);
            host.Raids.LeaveFight();
            Pass(net, 5, host, guest);
            foreach (var raider in new[] { host, guest })
            {
                var result = raider.Results.Single();
                Assert.IsFalse(result.Won);
                Assert.IsTrue(result.Left);
                Assert.Greater(result.Gold, 0, "the damage done is still paid");
            }

            (net, host, guest) = StartedRaid(20);
            FewPotions(host, guest);
            Pass(net, 900, host, guest);
            Assert.IsFalse(guest.Results.Single().Left, "this one fell");
        }

        [Test]
        public void WhenTheHostLeavesTheRaidEndsWithoutLoss()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 60, host, guest);
            long gold = guest.Session.Gold;
            net.Leave(host.Lobby);
            Pass(net, 2, host, guest);
            Assert.IsFalse(guest.Raids.IsFighting);
            Assert.IsTrue(guest.Results.Single().CutShort);
            Assert.AreEqual(gold, guest.Session.Gold);
            Assert.IsFalse(host.Raids.IsFighting);
            Assert.IsTrue(host.Results.Single().CutShort);
            AssertSupplies(host.Raids, 2, "nobody was paid, so nothing was used");
            Assert.AreEqual(RaidCatalog.Bosses[0].Supplies.Count, host.Raids.Board.gifts.Count, "and it still says who gave them");
            AssertSupplies(Reload(host.Session).Raids, 2, "once, not again on loading");
        }

        private static void AssertSupplies(Raids raids, int players, string why)
        {
            foreach (var supply in RaidCatalog.Bosses[0].Supplies)
                Assert.AreEqual(supply.PerPlayer * players, raids.Stocked(RaidCatalog.Bosses[0], supply.ItemId), $"{supply.ItemId}: {why}");
        }

        [Test]
        public void WhenTheHostsGameDiesInARaidTheSuppliesAreBackWhenItComesBack()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 180, host, guest);
            AssertSupplies(host.Raids, 0, "in use");
            var saved = Reload(host.Session); // an autosave in the middle of the raid, then the crash
            AssertSupplies(saved.Raids, 2, "back");
            Assert.IsEmpty(host.Results);
            AssertSupplies(Reload(saved).Raids, 2, "once");
            net.Leave(host.Lobby);
            Assert.IsTrue(guest.Results.Single().CutShort, "and the guest was not paid");
        }

        [Test]
        public void AHostWhoOnlyWatchesAlsoWritesDownThatTheSuppliesAreUsed()
        {
            var net = new Net();
            var (host, second, third) = (JoinRaid(net, 1), JoinRaid(net, 2), JoinRaid(net, 3));
            Stock(host, RaidCatalog.Bosses[0], 2);
            Pass(net, 2, host, second, third);
            Assert.IsTrue(second.Raids.SetReady(true) && third.Raids.SetReady(true));
            Pass(net, 1, host, second, third);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            var last = Reload(host.Session);
            host.Raids.Settled += () => last = Reload(host.Session);
            Pass(net, 15, host, second, third);
            AssertSupplies(last.Raids, 2, "still going on");
            second.Raids.LeaveFight();
            third.Raids.LeaveFight();
            for (int i = 0; i < 40 && second.Results.Count + third.Results.Count == 0; i++) Pass(net, .5, host, second, third);
            Assert.IsFalse(second.Results.Concat(third.Results).First().CutShort);
            AssertSupplies(last.Raids, 0, "saved before the first of them was paid");
        }

        [Test]
        public void ARaidThatPaidAnyoneHasUsedItsSuppliesWheneverTheHostsGameDies()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 20, host, guest);
            var last = Reload(host.Session);
            host.Raids.Settled += () => last = Reload(host.Session);
            host.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            for (int i = 0; i < 40 && guest.Results.Count + host.Results.Count == 0; i++) Pass(net, .5, host, guest);
            AssertSupplies(last.Raids, 0, "used as soon as the first is paid");
            Pass(net, 3, host, guest);
            Assert.IsFalse(guest.Results.Single().CutShort);
            AssertSupplies(last.Raids, 0, "the last save of the host knows that they are used");
            net.Leave(host.Lobby);
            AssertSupplies(host.Raids, 0, "leaving afterwards brings nothing back");
        }

        [Test]
        public void AGuestWhoLeavesStopsCountingAndOneWhoJoinsWatches()
        {
            var net = new Net();
            var (host, second, third) = (JoinRaid(net, 1), JoinRaid(net, 2), JoinRaid(net, 3));
            Stock(host, RaidCatalog.Bosses[0], 3);
            Pass(net, 2, host, second, third);
            foreach (var raider in new[] { host, second, third }) raider.Raids.SetReady(true);
            Pass(net, 1, host, second, third);
            Assert.IsTrue(host.Raids.StartRaid());
            Pass(net, 30, host, second, third);
            net.Leave(third.Lobby);
            var late = JoinRaid(net, 4);
            double before = host.Raids.Board.fight.Find("3").damage;
            Pass(net, 30, host, second, third, late);
            Assert.IsTrue(third.Results.Single().CutShort);
            Assert.AreEqual(before, host.Raids.Board.fight.Find("3").damage);
            Assert.IsTrue(host.Raids.Board.fight.Find("3").gone);
            Assert.IsTrue(late.Raids.IsFightOn);
            Assert.AreEqual(host.Raids.Board.fight.id, late.Raids.Board.fight.id);
            Assert.IsFalse(late.Raids.IsFighting, "watches");
            Assert.AreEqual(3.0 * RaidCatalog.Bosses[0].HealthPerPlayer, late.Raids.Board.fight.maximum);
            Assert.IsFalse(host.Raids.Board.fight.recovering, "two are still at it");
            net.Leave(second.Lobby);
            net.Leave(late.Lobby);
            Pass(net, 2, host);
            Assert.AreEqual((true, "Everyone else has left the camp, so the fight is over. You lost nothing."), (host.Results.Single().CutShort, host.Results.Single().Reason));
            AssertSupplies(host.Raids, 3, "back for the whole group");
        }

        [Test]
        public void WhenTheOnlyGuestLeavesTheRaidEndsWithoutLoss()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 60, host, guest);
            Assert.Greater(host.Raids.Fighter.Damage, 0);
            AssertSupplies(host.Raids, 0, "in use");
            var (gold, xp) = (host.Session.Gold, RaidFighter.Styles.Append("defence").Sum(s => host.Session.Skills.GetXp(s)));
            net.Leave(guest.Lobby);
            Pass(net, 2, host, guest);
            Assert.IsFalse(host.Raids.IsFighting || host.Raids.IsFightOn);
            Assert.IsTrue(host.Results.Single().CutShort && guest.Results.Single().CutShort);
            AssertSupplies(host.Raids, 2, "as when the host leaves");
            Assert.AreEqual(RaidCatalog.Bosses[0].Supplies.Count, host.Raids.Board.gifts.Count, "and it still says who gave them");
            Assert.AreEqual((gold, xp), (host.Session.Gold, RaidFighter.Styles.Append("defence").Sum(s => host.Session.Skills.GetXp(s))), "nobody is paid for a raid whose supplies come back");
            AssertSupplies(Reload(host.Session).Raids, 2, "once, not again on loading");

            // The same two go again with them.
            var back = JoinRaid(net, 3);
            Pass(net, 2, host, back);
            Assert.IsTrue(host.Raids.SetReady(true) && back.Raids.SetReady(true));
            Pass(net, 1, host, back);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            AssertSupplies(host.Raids, 0, "used for this one");
        }

        [Test]
        public void AFightGoingOnAtClosingTimeMayFinish()
        {
            var (net, host, guest) = StartedRaid();
            host.Clock.LocalNow = Saturday.Date.AddDays(2).AddSeconds(-5);
            Pass(net, 20, host, guest);
            Assert.IsFalse(host.Raids.IsOpen);
            Assert.IsTrue(host.Raids.IsFighting && guest.Raids.IsFighting);
            host.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            Pass(net, 3, host, guest);
            Assert.AreEqual(1, guest.Results.Count);
            Assert.IsFalse(host.Raids.SetReady(true));
        }

        [Test]
        public void TheOpeningIsToldOnceAWeekendAlsoOnTheFirstLoad()
        {
            var net = new Net();
            var player = JoinRaid(net, 1, now: Saturday.Date.AddSeconds(-3));
            Pass(net, 2, player);
            Assert.AreEqual(0, player.Openings);
            Pass(net, 5, player);
            Assert.AreEqual(1, player.Openings);
            var loaded = JoinRaid(new Net(), 1, Reload(player.Session));
            Pass(net, 5, loaded);
            Assert.AreEqual(0, loaded.Openings, "told already this weekend");
            loaded.Clock.LocalNow = Saturday.AddDays(8);
            Pass(net, 1, loaded);
            Assert.AreEqual(1, loaded.Openings);
        }

        private static GameSession Reload(GameSession session)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            return GameSession.FromSave(0, data, Database());
        }

        // The weekend giant ------------------------------------------------------------------------

        private static (Net net, Raider host, Raider guest) AtTheGiant()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 1, host, guest);
            StringAssert.Contains("supplies", host.Raids.WhyNotGiant());
            Stock(host, RaidCatalog.Giant, 2);
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Raids.Board.giant.supplied);
            Assert.AreEqual(0, host.Raids.Stocked(RaidCatalog.Giant, RaidCatalog.Giant.Supplies[0].ItemId));
            return (net, host, guest);
        }

        [Test]
        public void TheGiantKeepsItsWoundsGrowsWithPlayersAndNeedsTwo()
        {
            var (net, host, guest) = AtTheGiant();
            Assert.IsTrue(host.Raids.JoinGiant());
            Pass(net, 30, host, guest);
            Assert.AreEqual(0, host.Raids.Board.giant.parts.Single().damage, "one player's hits don't count");
            Assert.IsFalse(host.Raids.Board.fight.counting);
            Assert.IsTrue(guest.Raids.JoinGiant());
            Pass(net, 60, host, guest);
            var giant = host.Raids.Board.giant;
            Assert.AreEqual(RaidCatalog.GiantPool(30) * 2, giant.maximum, .01);
            Assert.Less(giant.health, giant.maximum - 1000);
            Assert.AreEqual(giant.maximum - giant.parts.Sum(p => p.damage), giant.health, 20, "but for a wound that bit since the board was drawn");

            host.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            Pass(net, 3, host, guest);
            Assert.IsFalse(guest.Raids.IsFightOn);
            Assert.IsEmpty(guest.Results);
            double done = host.Raids.Board.giant.parts.Sum(p => p.damage);

            // Another day of the same weekend, with a third player.
            net.Leave(guest.Lobby);
            net.Leave(host.Lobby);
            net = new Net();
            host = JoinRaid(net, 1, Reload(host.Session), now: Saturday.AddHours(20));
            guest = JoinRaid(net, 2);
            var third = JoinRaid(net, 3);
            Pass(net, 2, host, guest, third);
            Assert.AreEqual(done, host.Raids.Board.giant.parts.Sum(p => p.damage), .01);
            Assert.IsTrue(guest.Raids.JoinGiant(), guest.Raids.WhyNotGiant());
            Assert.IsTrue(third.Raids.JoinGiant());
            Pass(net, 2, host, guest, third);
            giant = host.Raids.Board.giant;
            Assert.AreEqual(RaidCatalog.GiantPool(30) * 3, giant.maximum, .01);
            Assert.GreaterOrEqual(giant.parts.Sum(p => p.damage), done);

            // Next weekend it is a new one.
            host.Clock.LocalNow = Saturday.AddDays(2);
            Pass(net, 3, host, guest, third);
            Assert.AreEqual(0, host.Raids.Board.giant.maximum);
            Assert.IsFalse(host.Raids.Board.giant.supplied);
            Assert.IsFalse(guest.Raids.IsFighting);
        }

        [Test]
        public void StoppingAtTheGiantNeitherHealsNorSkipsThePause()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2, RaidSimulation.Crafted(Database(), 30, 0));
            Pass(net, 1, host, guest);
            Stock(host, RaidCatalog.Giant, 2);
            Pass(net, 2, host, guest);
            host.Raids.JoinGiant();
            guest.Raids.JoinGiant();
            void StepOut(int seconds)
            {
                guest.Raids.LeaveFight();
                Pass(net, seconds, host, guest);
                Assert.IsFalse(guest.Raids.IsFighting);
                Assert.IsTrue(guest.Raids.JoinGiant());
                Pass(net, 3, host, guest);
                Assert.IsTrue(guest.Raids.IsFighting);
            }
            for (int i = 0; i < 600 && !(guest.Raids.Fighter?.Health < guest.Raids.Fighter?.MaximumHealth / 2); i++) Pass(net, .5, host, guest);
            int health = guest.Raids.Fighter.Health;
            Assert.Greater(health, 0);
            StepOut(5);
            Assert.LessOrEqual(guest.Raids.Fighter.Health, health);

            for (int i = 0; i < 1200 && !guest.Raids.Fighter.IsDown; i++) Pass(net, .5, host, guest);
            Assert.IsTrue(guest.Raids.Fighter.IsDown);
            StepOut(5);
            Assert.IsTrue(guest.Raids.Fighter.IsDown);
            Assert.That(guest.Raids.Fighter.PauseLeft, Is.InRange(45f, 56f));
            StepOut(60);
            Assert.Greater(guest.Raids.Fighter.Health, guest.Raids.Fighter.MaximumHealth / 2, "a minute's rest is enough");
        }

        private static GameSession With(int level, Action<SaveData> change)
        {
            var data = RaidSimulation.Crafted(Database(), level).ToSaveData(DateTime.UtcNow);
            change(data);
            return GameSession.FromSave(0, data, Database());
        }

        [Test]
        public void EachGiantPaysTheProfileThatFoughtItOnce()
        {
            // One host, two profiles, each with a giant that fell this weekend; the guest fought both.
            GameSession Host(int giant) => With(30, d => d.raidOwed.Add(new RaidOwedLine { player = "2", giant = giant, level = 30 }));
            var fighter = With(30, d => d.raidFoughtGiants.AddRange(new[] { 111, 222 }.Select(g => new RaidFoughtGiant { giant = g, damage = RaidCatalog.GiantPool(30) })));
            var other = With(1, _ => { });
            var lazy = With(30, d => d.raidFoughtGiants.Add(new RaidFoughtGiant { giant = 111, damage = 5 }));

            var net = new Net();
            var host = JoinRaid(net, 1, Host(111));
            foreach (var wrong in new[] { other, lazy })
            {
                var visitor = JoinRaid(net, 2, wrong);
                Pass(net, 5, host, visitor);
                Assert.IsEmpty(visitor.Results);
                Assert.AreEqual(1, host.Raids.Board.owed.Count, "it waits for the profile that earned it");
                net.Leave(visitor.Lobby);
            }
            foreach (int giant in new[] { 111, 222, 111 })
            {
                net = new Net();
                host = JoinRaid(net, 1, Host(giant));
                var guest = JoinRaid(net, 2, fighter);
                long gold = fighter.Gold;
                Pass(net, 5, host, guest);
                Assert.IsEmpty(host.Raids.Board.owed);
                bool again = giant == 111 && guest.Results.Count == 0;
                Assert.AreEqual(again ? gold : gold + RaidCatalog.GiantGold(30), fighter.Gold);
                guest.Raids.CloseResult();
                net.Leave(guest.Lobby);
            }
            Assert.AreEqual(2 * RaidCatalog.GiantGold(30), fighter.Gold, "twice, not three times");
        }

        [Test]
        public void EveryoneWhoDidAFairPartIsPaidOnceAlsoIfTheyWereAway()
        {
            var (net, host, guest) = AtTheGiant();
            var idler = JoinRaid(net, 3);
            Pass(net, 2, host, guest, idler);
            guest.Raids.Joined += b => guest.Story.Add("joined " + b.Id);
            foreach (var raider in new[] { host, guest, idler }) Assert.IsTrue(raider.Raids.JoinGiant());
            Pass(net, 2, host, guest, idler);
            idler.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            Pass(net, 2, host, guest, idler);
            Assert.IsTrue(guest.Raids.JoinGiant());
            Assert.IsFalse(guest.Raids.Board.giant.down);
            // A good hour and a half of real work for two, so a fair part for both...
            for (int minute = 0; minute < 100; minute++)
            {
                Pass(net, 60, host, guest, idler);
            }
            CollectionAssert.AreEqual(new[] { "joined weekend_giant" }, guest.Story, "once for a giant, not for every stay");
            foreach (var part in host.Raids.Board.giant.parts.Where(p => p.player != "3")) Assert.Greater(part.damage, part.pool * RaidCatalog.FairPart, part.name);
            // ...and the rest of the weekend put straight into the host's book.
            foreach (var part in host.Raids.Board.giant.parts) part.damage = part.player == "1" ? part.pool * 1.999 : part.player == "2" ? part.pool * .9995 : 10;
            net.Leave(guest.Lobby);
            var fourth = JoinRaid(net, 4);
            Pass(net, 2, host, idler, fourth);
            Assert.IsFalse(host.Raids.Board.giant.down);
            long gold = host.Session.Gold;
            idler.Raids.JoinGiant();
            Pass(net, 60, host, idler, fourth);
            Assert.IsTrue(host.Raids.Board.giant.down);
            var paid = host.Results.Single(r => r.Boss == RaidCatalog.Giant);
            Assert.IsTrue(paid.Won && paid.NewTrophy);
            Assert.AreEqual(gold + RaidCatalog.GiantGold(30), host.Session.Gold, "by the level they joined at");
            Assert.IsEmpty(idler.Results, "too small a part");
            Assert.IsEmpty(fourth.Results);
            CollectionAssert.AreEqual(new[] { "2" }, host.Raids.Board.owed.Select(o => o.player));

            // A week later the guest comes by again, the host's game started anew in between.
            host = JoinRaid(net = new Net(), 1, Reload(host.Session), now: Saturday.AddDays(9));
            guest = JoinRaid(net, 2, Reload(guest.Session), now: Saturday.AddDays(9));
            Pass(net, 5, host, guest);
            Assert.IsTrue(guest.Results.Single().Won);
            Assert.IsEmpty(host.Raids.Board.owed);
            Assert.IsEmpty(host.Results);
            Pass(net, 10, host, guest);
            Assert.AreEqual(1, guest.Results.Count);
        }
    }
}
