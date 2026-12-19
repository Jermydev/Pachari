using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;

namespace Pachari.Tests
{
    /// <summary>Campmates borrowing the host's town while they are in the camp.</summary>
    public partial class CampCoopTests
    {
        private sealed class TownCamper
        {
            public FakeLobby Lobby;
            public TownShareSync Sync;
            public GameSession Session;
        }

        private static TownCamper JoinTown(Net net, ulong id, params (string building, int level)[] levels)
        {
            var camper = new TownCamper { Lobby = net.Join(id).lobby, Session = GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database()) };
            foreach (var (building, level) in levels) camper.Session.Town.SetLevel(building, level);
            camper.Sync = new TownShareSync(camper.Lobby);
            camper.Sync.SetTown(camper.Session.Town);
            return camper;
        }

        private static void TalkTown(Net net, params TownCamper[] campers)
        {
            for (int i = 0; i < 3; i++)
            {
                foreach (var camper in campers) camper.Sync.Tick(TownShareSync.RepeatSeconds);
                net.Deliver();
            }
        }

        [Test]
        public void GuestsGetTheHostsTownForSkillsWhileInTheCamp()
        {
            var net = new Net();
            var host = JoinTown(net, 1, ("library", 4), ("blacksmith", 5), ("chapel", 5), ("bakery", 1));
            var guest = JoinTown(net, 2, ("library", 1), ("bakery", 3));
            TalkTown(net, host, guest);

            Assert.AreEqual(4, guest.Session.Town.EffectiveLevel("library"));
            Assert.AreEqual(5, guest.Session.Town.EffectiveLevel("blacksmith"));
            Assert.AreEqual(3, guest.Session.Town.EffectiveLevel("bakery"), "their own is better");
            Assert.AreEqual(0, guest.Session.Town.EffectiveLevel("chapel"), "not a skill building");
            Assert.AreEqual(4 + 6, guest.Session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(0, guest.Session.ExtraXpBonusPercent("farming"));
            Assert.AreEqual(0, guest.Session.ExtraXpBonusPercent("melee"));
            Assert.IsTrue(guest.Session.XpBonusSources("mining").Exists(s => s.source.Contains("host")));
            Assert.AreEqual(0, host.Session.Town.SharedLevel("library"), "the host borrows nothing");
            Assert.AreEqual(1, guest.Session.Town.GetLevel("library"), "and the guest's own town is not changed");
            Assert.AreEqual(0, GameSession.FromSave(0, guest.Session.ToSaveData(DateTime.UtcNow), Database()).Town.SharedLevel("library"), "never saved");
        }

        [Test]
        public void LeavingTheCampEndsTheBorrowing()
        {
            var net = new Net();
            var host = JoinTown(net, 1, ("library", 4));
            var guest = JoinTown(net, 2);
            TalkTown(net, host, guest);
            Assert.AreEqual(4, guest.Session.Town.EffectiveLevel("library"));
            net.Leave(guest.Lobby);
            Assert.AreEqual(0, guest.Session.Town.EffectiveLevel("library"));

            var again = JoinTown(net, 3);
            TalkTown(net, host, again);
            Assert.AreEqual(4, again.Session.Town.EffectiveLevel("library"));
            net.Leave(host.Lobby);
            Assert.AreEqual(0, again.Session.Town.EffectiveLevel("library"), "the host left: the camp is gone");
        }

        [Test]
        public void AHostThatGoesQuietStopsCounting()
        {
            var net = new Net();
            var host = JoinTown(net, 1, ("library", 4));
            var guest = JoinTown(net, 2);
            TalkTown(net, host, guest);
            guest.Sync.Tick(TownShareSync.QuietSeconds - 1);
            Assert.AreEqual(4, guest.Session.Town.EffectiveLevel("library"));
            guest.Sync.Tick(2);
            Assert.AreEqual(0, guest.Session.Town.EffectiveLevel("library"));
        }

        [Test]
        public void TheHostsUpgradeReachesGuestsAndOnlyTheHostIsHeard()
        {
            var net = new Net();
            var host = JoinTown(net, 1, ("library", 1));
            var guest = JoinTown(net, 2);
            var cheat = JoinTown(net, 3);
            TalkTown(net, host, guest, cheat);
            host.Session.Town.SetLevel("library", 3);
            host.Sync.Tick(1f);
            net.Deliver();
            Assert.AreEqual(3, guest.Session.Town.EffectiveLevel("library"), "sent soon after it changed");

            // A guest saying the same thing is not the host: nobody borrows from it.
            cheat.Lobby.SendToAll("town:library=5,blacksmith=5");
            net.Deliver();
            Assert.AreEqual(3, guest.Session.Town.EffectiveLevel("library"));
            Assert.AreEqual(0, host.Session.Town.SharedLevel("blacksmith"));
        }

        [Test]
        public void MadeUpTownMessagesAreIgnored()
        {
            var net = new Net();
            var host = JoinTown(net, 1);
            var guest = JoinTown(net, 2);
            void Say(string text) { host.Lobby.SendToAll("town:" + text); net.Deliver(); }
            foreach (string bad in new[] { "library=99", "library=-1", "library=0", "library", "=3", "castle=3", "chapel=5", "library=x", ",,,", "" })
                Say(bad);
            Assert.IsFalse(guest.Session.Town.HasShared);
            Say("library=2,chapel=5,library=4x,bakery=3");
            Assert.AreEqual(2, guest.Session.Town.EffectiveLevel("library"));
            Assert.AreEqual(3, guest.Session.Town.EffectiveLevel("bakery"));
            Assert.AreEqual(0, guest.Session.Town.EffectiveLevel("chapel"));
        }

        [Test]
        public void AloneNothingIsBorrowed()
        {
            var net = new Net();
            var host = JoinTown(net, 1, ("library", 5));
            TalkTown(net, host);
            Assert.IsFalse(host.Session.Town.HasShared);
            var parsed = TownShareSync.Parse(TownShareSync.Describe(host.Session.Town));
            Assert.AreEqual(5, parsed["library"]);
            Assert.AreEqual(1, parsed.Count);
        }
    }
}
