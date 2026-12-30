using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>The lowest player in the camp decides which raids and dungeons the group can choose, and a win pays everyone the same.</summary>
    public partial class CampCoopTests
    {
        private const string Galeshriek = "galeshriek"; // level 60

        [Test]
        public void AGroupCanOnlyChooseRaidsItsLowestPlayerCanEnter()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: 65);
            var guest = JoinRaid(net, 2, level: 48);
            Pass(net, 2, host, guest);
            string first = host.Raids.Chosen.Id;
            host.Raids.Choose(Galeshriek);
            Assert.AreEqual(first, host.Raids.Chosen.Id, "the guest is too low for it");
            StringAssert.StartsWith("Level 60 needed. Player 2 is level 48 as a ", host.Raids.WhyTooHigh(RaidCatalog.Find(Galeshriek)));
            StringAssert.StartsWith("Level 60 needed. You are level 48 as a ", guest.Raids.WhyNotReady(RaidCatalog.Find(Galeshriek)));
            Assert.AreEqual("", host.Raids.WhyTooHigh(RaidCatalog.Bosses[0]));

            net.Leave(guest.Lobby);
            var other = JoinRaid(net, 3, level: 60);
            Pass(net, 3, host, other);
            host.Raids.Choose(Galeshriek);
            Assert.AreEqual(Galeshriek, host.Raids.Chosen.Id, "exactly the level is enough");
            Pass(net, 2, host, other);
            Assert.AreEqual("", other.Raids.WhyNotReady(other.Raids.Chosen));
        }

        [Test]
        public void SomebodyTooLowWhoJoinsLaterStopsTheStart()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: 65);
            var guest = JoinRaid(net, 2, level: 65);
            Pass(net, 2, host, guest);
            host.Raids.Choose(Galeshriek);
            Stock(host, RaidCatalog.Find(Galeshriek), 2);
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.SetReady(true) && guest.Raids.SetReady(true));
            Pass(net, 1, host, guest);
            Assert.AreEqual("", host.Raids.WhyNotStart());

            var low = JoinRaid(net, 3, level: 59);
            Assert.IsFalse(host.Raids.StartRaid(), "its game has said nothing yet");
            Pass(net, 2, host, guest, low);
            Assert.IsFalse(host.Raids.StartRaid());
            StringAssert.Contains("Player 3 is level 59", host.Raids.WhyNotStart());
            Assert.IsFalse(low.Raids.SetReady(true));

            net.Leave(low.Lobby);
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
        }

        [Test]
        public void TheHostTakesNobodyBelowTheBoss()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: 30);
            var guest = JoinRaid(net, 2, level: 30);
            Pass(net, 2, host, guest);
            foreach (int level in new[] { 29, 30 })
            {
                host.Raids.HearReady(2, new RaidReadyMessage { boss = host.Raids.Chosen.Id, ready = true, style = "melee", kit = new RaidKit { melee = level, ranged = 99, magic = 99 } });
                Assert.AreEqual(level == 30 ? 1 : 0, host.Raids.Board.ready.Count, $"level {level} in the class they bring");
            }
        }

        [Test]
        public void TheClassAPlayerBringsCounts()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: 35);
            var guest = JoinRaid(net, 2, level: 35);
            guest.Session.Skills.SetXp("magic", XpTable.XpForLevel(20));
            Assert.IsTrue(guest.Raids.UseStyle("melee"));
            Pass(net, 2, host, guest);
            var mirejaw = RaidCatalog.Bosses[0];
            Assert.AreEqual("", host.Raids.WhyTooHigh(mirejaw));
            Assert.IsTrue(guest.Raids.SetReady(true));
            Pass(net, 1, host, guest);
            CollectionAssert.Contains(host.Raids.Board.ready, "2");

            Assert.IsTrue(guest.Raids.UseStyle("magic"));
            Pass(net, 2, host, guest);
            CollectionAssert.DoesNotContain(host.Raids.Board.ready, "2");
            Assert.AreEqual("Level 30 needed. Player 2 is level 20 as a Mage.", host.Raids.WhyTooHigh(mirejaw));
            Assert.AreEqual("Level 30 needed. You are level 20 as a Mage.", guest.Raids.WhyNotReady(mirejaw));

            guest.Raids.UseStyle("ranged");
            Pass(net, 2, host, guest);
            Assert.AreEqual("", host.Raids.WhyTooHigh(mirejaw));
        }

        [Test]
        public void AGroupCanOnlyChooseDungeonsItsLowestPlayerCanEnter()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            var low = JoinDungeon(net, 2, 20);
            Pass(net, 2, host, low);
            host.Raids.ChooseDungeon(Sanctum);
            Assert.AreNotEqual(Sanctum, host.Raids.ChosenDungeon.Id);
            host.Raids.ChooseDungeon(Camp8);
            Assert.AreEqual(Camp8, host.Raids.ChosenDungeon.Id);

            net.Leave(low.Lobby);
            var guest = JoinDungeon(net, 3);
            ReadyAll(net, Sanctum, host, guest);
            Assert.AreEqual("", host.Raids.WhyNotStartDungeon());
            low = JoinDungeon(net, 4, 20);
            Pass(net, 2, host, guest, low);
            Assert.IsFalse(host.Raids.StartDungeon(), "somebody too low came along");
            StringAssert.StartsWith("Level 30 needed. Player 4 is level 20 as a ", host.Raids.WhyNotStartDungeon());
            net.Leave(low.Lobby);
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon(), host.Raids.WhyNotStartDungeon());
        }

        [Test]
        public void AGameThatSaysNoLevelHoldsTheStart()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Stock(host, RaidCatalog.Bosses[0], 3);
            net.Join(3); // nothing of raids is ever heard from it, like an older version
            Pass(net, 3, host, guest);
            Assert.IsTrue(host.Raids.SetReady(true) && guest.Raids.SetReady(true));
            Pass(net, 1, host, guest);
            Assert.IsFalse(host.Raids.StartRaid());
            Assert.AreEqual("Waiting for Player 3's game.", host.Raids.WhyNotStart());
        }

        [Test]
        public void TheDuskwyrmIsOpenFromLevel95AndStaysTheSameBoss()
        {
            var duskwyrm = RaidCatalog.Find("duskwyrm");
            Assert.AreEqual((99, 95), (duskwyrm.Level, duskwyrm.MinimumLevel));
            foreach (var boss in RaidCatalog.Bosses.Where(b => b != duskwyrm)) Assert.AreEqual(boss.Level, boss.MinimumLevel, boss.Name);
            Assert.AreEqual(95, duskwyrm.With(1000, 10).MinimumLevel, "also when other numbers are tried out");

            // One of 94 keeps everybody out, also those of 99. With 95 they can go.
            var net = new Net();
            var host = JoinRaid(net, 1, level: 99);
            var guest = JoinRaid(net, 2, level: 94);
            Pass(net, 2, host, guest);
            host.Raids.Choose("duskwyrm");
            Assert.AreNotEqual("duskwyrm", host.Raids.Chosen.Id);
            StringAssert.StartsWith("Level 95 needed. Player 2 is level 94 as a ", host.Raids.WhyTooHigh(duskwyrm));
            StringAssert.StartsWith("Level 95 needed. You are level 94 as a ", guest.Raids.WhyNotReady(duskwyrm));

            foreach (string style in RaidFighter.Styles) guest.Session.Skills.SetXp(style, XpTable.XpForLevel(95));
            Pass(net, 2, host, guest);
            host.Raids.Choose("duskwyrm");
            Stock(host, duskwyrm, 2);
            Pass(net, 2, host, guest);
            Assert.AreEqual("duskwyrm", guest.Raids.Chosen.Id);
            foreach (int level in new[] { 94, 95 })
            {
                host.Raids.HearReady(2, new RaidReadyMessage { boss = "duskwyrm", ready = true, style = "melee", kit = new RaidKit { melee = level } });
                Assert.AreEqual(level == 95, host.Raids.Board.ready.Contains("2"), $"the host's own look at level {level}");
            }
            Assert.IsTrue(host.Raids.SetReady(true) && guest.Raids.SetReady(true));
            Pass(net, 1, host, guest);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            Pass(net, 2, host, guest);
            Assert.IsTrue(host.Raids.IsFighting && guest.Raids.IsFighting);
        }

        [Test]
        public void AloneSuppliesCanStillBePutAsideForAnyRaid()
        {
            var host = JoinRaid(new Net(), 1);
            host.Raids.Choose("duskwyrm");
            Assert.AreEqual("duskwyrm", host.Raids.Chosen.Id);
            StringAssert.StartsWith("Level 95 needed. You are level 30 as a ", host.Raids.WhyTooHigh(host.Raids.Chosen));
        }

        [Test]
        public void ARaidPaysALevel99PlayerAsMuchAsOneOfItsLevel()
        {
            var net = new Net();
            var even = JoinRaid(net, 1, level: 30);
            var strong = JoinRaid(net, 2, level: 99);
            var boss = RaidCatalog.Bosses[0];
            Stock(even, boss, 2);
            Pass(net, 2, even, strong);
            long before = even.Session.Gold, beforeStrong = strong.Session.Gold;
            Assert.IsTrue(even.Raids.SetReady(true) && strong.Raids.SetReady(true));
            net.Deliver();
            Assert.IsTrue(even.Raids.StartRaid(), even.Raids.WhyNotStart());
            Pass(net, 900, even, strong);
            Assert.IsTrue(even.Results.Single().Won && strong.Results.Single().Won);
            Assert.AreEqual(boss.Gold, strong.Session.Gold - beforeStrong);
            // The lower one did less of the damage; from a fair part on that changes nothing.
            var mine = even.Raids.Board.fight.Find("1");
            if (mine.damage >= boss.HealthPerPlayer * RaidCatalog.FairPart) Assert.AreEqual(boss.Gold, even.Session.Gold - before);
        }
    }
}
