using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Dungeons together between several games in a pretend camp: getting ready, the waves, leaving, crashes and the pay.</summary>
    public partial class CampCoopTests
    {
        private static readonly DateTime Tuesday = new(2026, 12, 15, 20, 0, 0);
        private static string Camp8 => RaidBoss.DungeonBossId("hobgoblin_camp"); // level 8, open to everyone
        private static string Sanctum => RaidBoss.DungeonBossId("ashen_sanctum"); // level 30, needs kills and a map

        private static Raider JoinDungeon(Net net, ulong id, int level = 35, GameSession session = null, bool open = true)
        {
            session ??= RaidSimulation.Crafted(Database(), level);
            if (open) DungeonSimulation.Open(session, "ashen_sanctum");
            return JoinRaid(net, id, session, now: Tuesday);
        }

        private static void ReadyAll(Net net, string dungeon, params Raider[] raiders)
        {
            raiders[0].Raids.ChooseDungeon(dungeon);
            Pass(net, 3, raiders);
            foreach (var raider in raiders)
                Assert.IsTrue(raider.Raids.SetReadyForDungeon(true), raider.Raids.WhyNotDungeon(raider.Raids.ChosenDungeon));
            Pass(net, 2, raiders);
        }

        private static (Net net, Raider host, Raider guest) StartedDungeon(string dungeon = null, int level = 35)
        {
            var net = new Net();
            var host = JoinDungeon(net, 1, level);
            var guest = JoinDungeon(net, 2, level);
            ReadyAll(net, dungeon ?? Sanctum, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon(), host.Raids.WhyNotStartDungeon());
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.IsFighting && guest.Raids.IsFighting);
            return (net, host, guest);
        }

        private static void Finish(Net net, params Raider[] raiders)
        {
            for (int i = 0; i < 3600 && raiders[0].Raids.IsFightOn; i++)
            {
                Pass(net, 1, raiders);
            }
            Pass(net, 2, raiders);
        }

        [Test]
        public void InADungeonTogetherOnlyTheDraughtAgainstItsBossRunsOn()
        {
            var (_, host, guest) = StartedDungeon(); // the Ashen Sanctum, where Karn is
            foreach (string id in new[] { "clear_mind", "cooling_draught", "tide_draught" }) host.Session.Inventory.Add(id, 1);
            foreach (var (id, waits) in new[] { ("clear_mind", true), ("tide_draught", true), ("cooling_draught", false) })
            {
                Assert.IsTrue(host.Session.DrinkBrew(id));
                double before = host.Session.Brews.FightSeconds;
                host.Session.TickAlchemy(60, false);
                Assert.AreEqual(waits ? before : before - 60, host.Session.Brews.FightSeconds, id);
                Assert.AreEqual(waits ? "Brews do not work here. Yours waits." : "", host.Session.BrewNote, id);
            }
            Assert.AreEqual("", guest.Session.BrewNote, "nothing to say to who drank nothing");
        }

        [Test]
        public void ADungeonNeedsCompanyButNoWeekendAndNoSupplies()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            Pass(net, 1, host);
            StringAssert.Contains("2 to 4 players", host.Raids.WhyNotDungeon(host.Raids.ChosenDungeon));
            Assert.IsFalse(host.Raids.SetReadyForDungeon(true));
            Assert.IsFalse(host.Raids.StartDungeon());
            var guest = JoinDungeon(net, 2);
            Assert.IsFalse(host.Raids.IsOpen, "a Tuesday");
            ReadyAll(net, Sanctum, host, guest);
            CollectionAssert.AreEquivalent(new[] { "1", "2" }, guest.Raids.Board.dungeon.ready);
            Assert.IsFalse(guest.Raids.StartDungeon(), "only the host starts");
            guest.Raids.ChooseDungeon(Camp8);
            Assert.AreEqual(Sanctum, guest.Raids.ChosenDungeon.Id, "only the host picks");
            Assert.IsTrue(host.Raids.StartDungeon());
            Pass(net, 2, host, guest);
            Assert.AreEqual(Sanctum, guest.Raids.Fighter.Boss.Id);
            Assert.IsEmpty(host.Raids.Board.dungeon.ready);
            Assert.IsFalse(host.Raids.IsReadyForDungeon || guest.Raids.IsReadyForDungeon);
        }

        [Test]
        public void WhoCanNotEnterSaysWhyToEveryone()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            host.Raids.ChooseDungeon(Sanctum); // before the others came
            var low = JoinDungeon(net, 2, 20);
            var lost = JoinDungeon(net, 3, open: false);
            Pass(net, 4, host, low, lost);
            Assert.IsFalse(low.Raids.SetReadyForDungeon(true));
            Assert.IsFalse(lost.Raids.SetReadyForDungeon(true));
            foreach (var raider in new[] { host, low, lost })
            {
                StringAssert.Contains("level 30", raider.Raids.Board.dungeon.cannot.Single(c => c.player == "2").why);
                StringAssert.Contains("Crystal Golems", raider.Raids.Board.dungeon.cannot.Single(c => c.player == "3").why);
            }
            // The same words as for the player alone.
            Assert.IsFalse(lost.Session.Combat.StartDungeon(lost.Raids.ChosenDungeon.Dungeon, lost.Raids.Style));
            Assert.AreEqual(lost.Session.Combat.LastMessage, lost.Raids.WhyNotDungeon(lost.Raids.ChosenDungeon));
            // The host doesn't take a guest's word for the level.
            host.Raids.HearDungeon(2, new DungeonReadyMessage { dungeon = Sanctum, ready = true, why = "", style = "melee", kit = new RaidKit { melee = 20 } });
            Assert.IsEmpty(host.Raids.Board.dungeon.ready);
            // Once the way is open nobody has to say so again.
            DungeonSimulation.Open(lost.Session, "ashen_sanctum");
            Pass(net, 3, host, low, lost);
            Assert.IsFalse(host.Raids.Board.dungeon.cannot.Any(c => c.player == "3"));
            Assert.IsFalse(lost.Raids.SetReadyForDungeon(true), "the other one is still too low");
            net.Leave(low.Lobby);
            Pass(net, 3, host, lost);
            Assert.IsTrue(lost.Raids.SetReadyForDungeon(true));
        }

        [Test]
        public void AnOpenTradeOrTheTowerKeepsAPlayerOut()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            var guest = JoinDungeon(net, 2, 65);
            bool trading = false;
            guest.Raids.IsTrading = () => trading;
            ReadyAll(net, Sanctum, host, guest);
            trading = true;
            Pass(net, 2, host, guest);
            Assert.IsFalse(guest.Raids.IsReadyForDungeon);
            StringAssert.Contains("trade", host.Raids.Board.dungeon.cannot.Single().why);
            Assert.IsFalse(host.Raids.StartDungeon());
            trading = false;
            Pass(net, 2, host, guest);
            Assert.IsEmpty(host.Raids.Board.dungeon.cannot);
            Assert.IsTrue(guest.Session.Tower.Enter(), guest.Session.Tower.WhyNot());
            Pass(net, 2, host, guest);
            StringAssert.Contains("Tower", host.Raids.Board.dungeon.cannot.Single().why);
            guest.Session.Tower.Leave();
            Pass(net, 2, host, guest);
            ReadyAll(net, Sanctum, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon());
            Pass(net, 1, host, guest);
            Assert.IsFalse(guest.Session.Tower.Enter(), "not in a fight with the camp");
        }

        [Test]
        public void NobodyAsksForATradeFromInsideADungeon()
        {
            var (net, host, guest) = StartedDungeon();
            var trade = new Pachari.Online.TradeSync(guest.Lobby);
            trade.SetSession(guest.Session, Database());
            Assert.IsFalse(trade.CanTrade);
            Assert.IsFalse(trade.Ask(1));
            host.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            Pass(net, 3, host, guest);
            Assert.IsTrue(trade.CanTrade);
        }

        [Test]
        public void OneFightAtATimeInACamp()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            var guest = JoinDungeon(net, 2);
            foreach (var raider in new[] { host, guest }) raider.Clock.LocalNow = Saturday;
            Pass(net, 1, host, guest);
            Stock(host, RaidCatalog.Bosses[0], 2);
            Stock(host, RaidCatalog.Giant, 2);
            ReadyAll(net, Sanctum, host, guest);
            foreach (var raider in new[] { host, guest }) Assert.IsTrue(raider.Raids.SetReady(true));
            Pass(net, 1, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon());
            Pass(net, 1, host, guest);
            Assert.IsFalse(host.Raids.StartRaid());
            StringAssert.Contains("dungeon", host.Raids.WhyNotStart());
            Assert.IsFalse(guest.Raids.JoinGiant());
            Assert.IsEmpty(host.Raids.Board.ready, "asking for the raid again comes after the dungeon");
            host.Raids.LeaveFight();
            guest.Raids.LeaveFight();
            Pass(net, 3, host, guest);

            // And the other way round.
            Assert.IsTrue(host.Raids.JoinGiant(), host.Raids.WhyNotGiant());
            Pass(net, 1, host, guest);
            StringAssert.Contains("giant", host.Raids.WhyNotStartDungeon());
            Assert.IsFalse(host.Raids.StartDungeon());
        }

        [Test]
        public void TheWavesComeInOrderWithTheirOwnHealthForEveryPlayer()
        {
            var (net, host, guest) = StartedDungeon();
            var boss = guest.Raids.Fighter.Boss;
            Assert.AreEqual(boss.Dungeon.Waves.Count, boss.Phases);
            Assert.AreEqual(2.0 * boss.Dungeon.Waves.Sum(w => (double)w.Enemy.MaximumHealth * w.Count), host.Raids.Board.fight.maximum);
            var (left, full, enemies) = boss.WaveHealth(0, host.Raids.Board.fight.health, host.Raids.Board.fight.maximum);
            Assert.AreEqual(2.0 * boss.Dungeon.Waves[0].Enemy.MaximumHealth * boss.Dungeon.Waves[0].Count, full);
            Assert.AreEqual((full, boss.Dungeon.Waves[0].Count), (left, enemies));
            var seen = new List<int> { 0 };
            while (host.Raids.IsFightOn)
            {
                var fight = guest.Raids.Board.fight;
                if (seen.Last() != fight.phase) seen.Add(fight.phase);
                Assert.AreEqual(RaidTemper.Steady, fight.Temper);
                Assert.IsFalse(fight.recovering);
                Assert.AreSame(boss.Dungeon.Waves[fight.phase].Enemy, boss.Foe(fight.phase, 35));
                Pass(net, .5, host, guest);
            }
            CollectionAssert.AreEqual(Enumerable.Range(0, boss.Phases), seen);
        }

        [Test]
        public void BetweenTwoWavesNobodyHitsAndEveryoneRecoversALittle()
        {
            var (net, host, guest) = StartedDungeon(level: 45);
            while (guest.Raids.WaveRestLeft <= 0 && host.Raids.IsFightOn) Pass(net, .5, host, guest);
            Assert.AreEqual(1, guest.Raids.Board.fight.phase);
            Assert.Greater(guest.Raids.WaveRestLeft, 4, "two enemies, so twice the wait");
            double damage = guest.Raids.Fighter.Damage;
            int health = guest.Raids.Fighter.Health;
            Pass(net, 3, host, guest);
            Assert.AreEqual((damage, health), (guest.Raids.Fighter.Damage, guest.Raids.Fighter.Health));
            Pass(net, 8, host, guest);
            Assert.AreEqual(0, guest.Raids.WaveRestLeft);
            Assert.Greater(guest.Raids.Fighter.Damage, damage);
        }

        [Test]
        public void EveryoneGetsTheChestTheDropsAndTheCountOnce()
        {
            var (net, host, guest) = StartedDungeon();
            var dungeon = guest.Raids.Fighter.Boss.Dungeon;
            long gold = guest.Session.Gold, xp = RaidFighter.Styles.Sum(guest.Session.Skills.GetXp), defence = guest.Session.Skills.GetXp("defence");
            long raidsWon = guest.Session.Stats.Get(GameStats.RaidsWon), raids = guest.Session.Stats.Get(GameStats.RaidsJoined);
            int saves = 0;
            guest.Raids.Settled += () => saves++;
            string style = guest.Raids.Fighter.Style;
            int more = guest.Session.LevelGoals.EnemyGoldFor(style) + guest.Session.Tools.EnemyGoldFor(style) + guest.Session.Combat.GearPerkFor(style, Items.GearPerk.EnemyGold);
            Finish(net, host, guest);
            foreach (var raider in new[] { host, guest })
            {
                var result = raider.Results.Single();
                Assert.IsTrue(result.Won, result.Reason);
                Assert.IsFalse(result.SmallPart);
                Assert.AreEqual(1, raider.Has(dungeon.Chest.Id));
                Assert.AreEqual(1, raider.Session.Combat.DefeatedCount("ashen_sanctum"));
                Assert.AreEqual(1, raider.Session.Combat.DefeatedCount("kiln_king"));
                Assert.AreEqual(2, raider.Session.Combat.DefeatedCount("ash_elemental"));
                Assert.AreEqual(0, raider.Raids.TrophyCount);
            }
            Assert.AreEqual(dungeon.Waves.Sum(w => (long)w.Count * CombatManager.GoldFor(w.Enemy)) * (100 + more) / 100.0, guest.Session.Gold - gold, 1, $"the same gold as alone, with their own {more}% on top");
            Assert.GreaterOrEqual(RaidFighter.Styles.Sum(guest.Session.Skills.GetXp) - xp, dungeon.Waves.Sum(w => w.Count * w.Enemy.ExperienceReward) - 3);
            Assert.Greater(guest.Session.Skills.GetXp("defence"), defence);
            Assert.AreEqual((raidsWon, raids), (guest.Session.Stats.Get(GameStats.RaidsWon), guest.Session.Stats.Get(GameStats.RaidsJoined)), "it is not a raid");
            Assert.AreEqual(1, saves, "saved when it is paid");
            // Hearing the end again pays nothing more.
            var board = JsonUtility.ToJson(host.Raids.Board);
            for (int i = 0; i < 3; i++) { host.Lobby.SendTo(2, "raid.board:" + board); Pass(net, 1, host, guest); }
            Assert.AreEqual(1, guest.Results.Count);
            Assert.AreEqual(1, guest.Has(dungeon.Chest.Id));
        }

        [Test]
        public void DoubledMessagesChangeNothing()
        {
            var (net, host, guest) = StartedDungeon();
            for (int i = 0; i < 3600 && host.Raids.IsFightOn; i++)
            {
                foreach (var raider in new[] { host, guest }) { raider.Raids.Tick(.5f); raider.Sync.Tick(.5f); }
                foreach (var mail in net.Mail.ToArray()) net.Mail.Enqueue(mail); // everything arrives twice
                net.Deliver();
            }
            Pass(net, 2, host, guest);
            Assert.AreEqual(1, guest.Results.Count);
            Assert.AreEqual(1, host.Results.Count);
            var fight = host.Raids.Board.fight;
            Assert.LessOrEqual(fight.fighters.Sum(f => f.damage), fight.maximum * 1.1);
        }

        [Test]
        public void FallingIsForTheRestOfTheDungeonAndCostsNothing()
        {
            // Too weak for it by far: both fall.
            var (net, host, guest) = StartedDungeon(level: 30);
            foreach (var raider in new[] { host, guest }) raider.Session.Inventory.Set(raider.Session.Equipment.GetItemId("combat", Pachari.Items.EquipmentSlot.Potion), 0);
            var xp = guest.Session.Skills.All.ToDictionary(p => p.Key, p => p.Value);
            int gear = guest.Session.Equipment.All.Count();
            guest.Raids.LeaveFight();
            Assert.IsTrue(guest.Raids.Fighter.IsDown);
            Pass(net, 5, host, guest);
            Assert.IsTrue(guest.Raids.IsFighting, "waits for the end");
            Assert.IsTrue(host.Raids.Board.fight.Find("2").gone);
            Assert.IsFalse(host.Raids.Board.fight.recovering, "one player may finish it");
            Finish(net, host, guest);
            foreach (var pair in guest.Session.Skills.All) Assert.GreaterOrEqual(pair.Value, xp[pair.Key]);
            Assert.AreEqual(gear, guest.Session.Equipment.All.Count());
            Assert.IsFalse(guest.Session.Combat.IsDead);
            Assert.AreEqual(1, guest.Results.Count);
            Assert.AreEqual(0, guest.Has(host.Raids.FindBoss(Sanctum).Dungeon.Chest.Id), "gave up at once: no part, no chest");
        }

        [Test]
        public void WhenTheHostLeavesNobodyLosesAnythingAndNobodyIsPaid()
        {
            var (net, host, guest) = StartedDungeon();
            Pass(net, 15, host, guest);
            long gold = guest.Session.Gold;
            net.Leave(host.Lobby);
            Pass(net, 3, host, guest);
            Assert.IsTrue(guest.Results.Single().CutShort);
            Assert.AreEqual(gold, guest.Session.Gold);
            Assert.IsFalse(guest.Raids.IsFighting || host.Raids.IsFighting);
            Assert.AreEqual(0, guest.Has(guest.Raids.FindBoss(Sanctum).Dungeon.Chest.Id));
        }

        [Test]
        public void AGuestWhoLeavesDoesNotStopTheOthers()
        {
            var net = new Net();
            var raiders = new[] { JoinDungeon(net, 1, 45), JoinDungeon(net, 2, 45), JoinDungeon(net, 3, 45) };
            ReadyAll(net, Sanctum, raiders);
            Assert.IsTrue(raiders[0].Raids.StartDungeon());
            Pass(net, 12, raiders);
            net.Leave(raiders[2].Lobby);
            Pass(net, 1, raiders);
            Assert.IsTrue(raiders[2].Results.Single().CutShort);
            Finish(net, raiders[0], raiders[1]);
            Assert.IsTrue(raiders[0].Results.Single().Won, "the enemies keep their health, two strong players still make it");
            Assert.IsTrue(raiders[1].Results.Single().Won);
            Assert.AreEqual(1, raiders[2].Results.Count);
        }

        [Test]
        public void ACrashedGuestIsOutAndIsPaidAtMostOnce()
        {
            var (net, host, guest) = StartedDungeon(level: 45);
            Pass(net, 10, host, guest);
            var chest = guest.Raids.Fighter.Boss.Dungeon.Chest.Id;
            // The game dies and comes back from its last save, still in the camp.
            var reloaded = Reload(guest.Session);
            net.Leave(guest.Lobby);
            var back = JoinRaid(net, 2, reloaded, now: Tuesday);
            Finish(net, host, back);
            Assert.AreEqual(1, host.Results.Count);
            Assert.LessOrEqual(back.Results.Count, 1);
            Assert.AreEqual(0, back.Has(chest), "left the camp in the middle: out of this dungeon");
            // Another try with both works as if nothing had happened.
            host.Raids.CloseResult();
            ReadyAll(net, Sanctum, host, back);
            Assert.IsTrue(host.Raids.StartDungeon());
            Finish(net, host, back);
            Assert.AreEqual(1, back.Has(chest));
        }

        /// <summary>Who has fallen only watches: nothing is left that the draught against the boss could do for them.</summary>
        [Test]
        public void TheDraughtAgainstTheBossWaitsForAPlayerWhoHasFallen()
        {
            var (net, host, guest) = StartedDungeon();
            Pass(net, 6, host, guest);
            guest.Session.Inventory.Add("cooling_draught", 1);
            Assert.IsTrue(guest.Session.DrinkBrew("cooling_draught"));
            double full = guest.Session.Brews.FightSeconds;
            guest.Session.TickAlchemy(10, false);
            Assert.AreEqual(full - 10, guest.Session.Brews.FightSeconds, .01, "it works, so its time runs");
            guest.Raids.Fighter.GiveUp();
            Assert.IsTrue(guest.Raids.IsFighting && guest.Raids.Fighter.IsDown);
            guest.Session.TickAlchemy(10, false);
            Assert.AreEqual(full - 10, guest.Session.Brews.FightSeconds, .01, "it does nothing any more, so it waits");
            StringAssert.Contains("Yours waits", guest.Session.BrewNote);
        }

        [Test]
        public void AHostsMadeUpClearPaysNoChest()
        {
            var (net, host, guest) = StartedDungeon();
            Pass(net, 6, host, guest);
            var board = JsonUtility.FromJson<RaidBoard>(JsonUtility.ToJson(host.Raids.Board));
            board.fight.state = (int)RaidState.Won;
            board.fight.Find("2").damage = 1e9;
            guest.Raids.HearBoard(board);
            guest.Raids.Tick(.01f);
            var result = guest.Results.Single();
            Assert.IsTrue(result.SmallPart);
            Assert.IsEmpty(result.Loot);
            Assert.AreEqual(0, guest.Session.Combat.DefeatedCount("ashen_sanctum"));
        }

        [Test]
        public void MessagesAboutDungeonsThatMakeNoSenseAreIgnored()
        {
            var net = new Net();
            var (host, guest) = (JoinDungeon(net, 1), JoinDungeon(net, 2));
            ReadyAll(net, Sanctum, host, guest);
            foreach (string text in new[] { "raid.dungeon", "raid.dungeon:", "raid.dungeon:{}", "raid.dungeon:nonsense", "raid.dungeon:{\"dungeon\":\"dungeon.nowhere\",\"ready\":true}" })
            {
                guest.Lobby.SendTo(1, text);
                host.Lobby.SendTo(2, text);
            }
            Pass(net, 2, host, guest);
            CollectionAssert.AreEquivalent(new[] { "1", "2" }, host.Raids.Board.dungeon.ready);
            // A host with an older game has no dungeon line.
            var board = JsonUtility.FromJson<RaidBoard>(JsonUtility.ToJson(host.Raids.Board));
            board.dungeon = null;
            guest.Raids.HearBoard(board);
            Assert.IsNotNull(guest.Raids.ChosenDungeon);
        }

        [Test]
        public void AnotherDungeonAsksEveryoneAgain()
        {
            var net = new Net();
            var (host, guest) = (JoinDungeon(net, 1), JoinDungeon(net, 2));
            ReadyAll(net, Sanctum, host, guest);
            host.Raids.ChooseDungeon(Camp8);
            Pass(net, 3, host, guest);
            Assert.IsEmpty(host.Raids.Board.dungeon.ready);
            Assert.IsFalse(guest.Raids.IsReadyForDungeon);
            Assert.AreEqual(Camp8, guest.Raids.ChosenDungeon.Id);
        }

        [Test]
        public void ClosingTheGameInADungeonWithFriendsKeepsItsNameForTheNextStart()
        {
            var (_, _, guest) = StartedDungeon();
            string name = guest.Raids.Fighter.Boss.Name;
            // What GameManager does when the game closes: let go of the camp, then save.
            guest.Session.NoteGroupDungeon();
            guest.Sync.SetRaids(null);
            Assert.AreEqual(name, guest.Session.ToSaveData(System.DateTime.UtcNow).closedInDungeon);
        }
    }
}
