using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>Friends' big moments: what is told, to whom, how often, and what is not believed.</summary>
    public partial class CampCoopTests
    {
        private sealed class Watcher
        {
            public FakeLobby Lobby;
            public MomentSync Sync;
            public GameSession Session;
            public float Clock;
            public readonly List<(float at, string text)> Shown = new();
            public readonly List<string> News = new();
        }

        private static Watcher JoinWatcher(Net net, ulong id, GameSession session = null)
        {
            var w = new Watcher { Lobby = net.Join(id).lobby, Session = session ?? GameSession.CreateNew(0, "P" + id, DateTime.UtcNow, Database()) };
            w.Sync = new MomentSync(w.Lobby);
            w.Sync.Show += m => w.Shown.Add((w.Clock, m.Text));
            w.Sync.News += (who, text) => w.News.Add(who + " " + text);
            w.Sync.SetSession(w.Session, Database());
            return w;
        }

        private static void Pass(Net net, float seconds, params Watcher[] all)
        {
            for (float t = 0; t < seconds; t += .5f) { foreach (var w in all) { w.Clock += .5f; w.Sync.Tick(.5f); } net.Deliver(); }
        }

        private static void Reach(Watcher who, string skill, int level) => who.Session.Skills.AddXp(skill, XpTable.XpForLevel(level) - who.Session.Skills.GetXp(skill));

        [Test]
        public void FriendsHearOfLevelsCompanionsAndFirstWinsButNotOfTheirOwn()
        {
            var db = Database();
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2), c = JoinWatcher(net, 3);
            Pass(net, 2, a, b, c);
            Reach(b, "mining", 49); Pass(net, 2, a, b, c);
            CollectionAssert.IsEmpty(a.News);
            Reach(b, "mining", 50); Pass(net, 2, a, b, c);
            Reach(b, "mining", 98); Pass(net, 2, a, b, c);
            Reach(b, "mining", 99); Pass(net, 2, a, b, c);
            b.Session.Companions.Add(CompanionCatalog.All[0]);
            Pass(net, 30, a, b, c);
            CollectionAssert.AreEqual(new[] { "Player 2 reached level 50 in Mining!", "Player 2 reached level 99 in Mining, the highest there is!", $"Player 2 found a companion: {CompanionCatalog.All[0].Name} the {CompanionCatalog.All[0].Kind}!" }, a.Shown.Select(s => s.text));
            Assert.AreEqual(3, c.Shown.Count);
            Assert.AreEqual("2 reached level 50 in Mining!", c.News[0]);
            CollectionAssert.IsEmpty(b.Shown);
            CollectionAssert.IsEmpty(b.News);
            for (int i = 1; i < a.Shown.Count; i++) Assert.GreaterOrEqual(a.Shown[i].at - a.Shown[i - 1].at, MomentSync.SecondsBetween);
        }

        [Test]
        public void WhatWasReachedBeforeTheProfileOpenedIsNoNews()
        {
            var old = GameSession.CreateNew(0, "Old", DateTime.UtcNow, Database());
            old.Skills.SetXp("mining", XpTable.MaxXp);
            old.Companions.Add(CompanionCatalog.All[1]);
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2, old);
            Pass(net, 10, a, b);
            CollectionAssert.IsEmpty(a.News);
            b.Sync.SetSession(GameSession.CreateNew(1, "New", DateTime.UtcNow, Database()), Database());
            Pass(net, 3, a, b);
            b.Sync.SetSession(old, Database());
            Pass(net, 10, a, b);
            CollectionAssert.IsEmpty(a.News);
        }

        [Test]
        public void AFriendsWordOfARaidThisPlayerIsJustWinningTooIsDropped()
        {
            var boss = RaidCatalog.Bosses[0];
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2);
            b.Lobby.SendToAll("moment:1|raid|" + boss.Id);
            Pass(net, 1, a, b);
            typeof(MomentSync).GetMethod("OnRaidWon", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(a.Sync, new object[] { boss });
            Pass(net, 20, a, b);
            CollectionAssert.IsEmpty(a.Shown);
        }

        [Test]
        public void ALevelLostByFallingAndWonBackIsToldOnce()
        {
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2);
            Pass(net, 2, a, b);
            Reach(b, "melee", 50); Pass(net, 2, a, b);
            b.Session.Skills.SetXp("melee", XpTable.XpForLevel(50) - 1); Pass(net, 2, a, b);
            Assert.AreEqual(49, b.Session.Skills.GetLevel("melee"));
            Reach(b, "melee", 50); Pass(net, 20, a, b);
            Assert.AreEqual(1, a.News.Count);
        }

        [Test]
        public void ARaidWonTogetherIsToldOnceAndNotToThoseWhoWonIt()
        {
            string boss = RaidCatalog.Bosses[0].Id;
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2), c = JoinWatcher(net, 3);
            b.Lobby.SendToAll("moment:1|raid|" + boss);
            c.Lobby.SendToAll("moment:1|raid|" + boss);
            Pass(net, 20, a, b, c);
            CollectionAssert.AreEqual(new[] { $"Player 2 won a raid against {RaidCatalog.Bosses[0].Name}!" }, a.Shown.Select(s => s.text));
            Pass(net, MomentSync.RaidSeconds, a, b, c);
            b.Lobby.SendToAll("moment:1|raid|" + boss);
            Pass(net, 20, a, b, c);
            Assert.AreEqual(2, a.Shown.Count);
        }

        [Test]
        public void NonsenseFloodsMutedPlayersAndStrangersShowNothing()
        {
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2);
            foreach (string bad in new[] { "", "1|level", "1|level|mining.51", "1|level|nothing.50", "1|level|.50", "1|pet|x", "1|boss|goblin_x", "1|dungeon|x", "1|raid|x", "1|legendary|free gold", "2|level|mining.50", "1|level|mining.50|x" })
                a.Lobby.Receive(2, "moment:" + bad);
            a.Lobby.Receive(77, "moment:1|level|mining.50");
            a.Lobby.Receive(1, "moment:1|level|mining.50");
            Pass(net, 10, a, b);
            CollectionAssert.IsEmpty(a.News);
            for (int i = 0; i < 100; i++) a.Lobby.Receive(2, "moment:1|level|mining.50");
            Assert.AreEqual(MomentSync.MostInAMinute, a.News.Count);
            Pass(net, 120, a, b);
            Assert.AreEqual(MomentSync.MostWaiting, a.Shown.Count);
            a.Shown.Clear();
            a.Sync.IsMuted = id => id == 2;
            a.Lobby.Receive(2, "moment:1|level|mining.99");
            a.Sync.HearLegendary(2, "found a legendary: X!");
            Pass(net, 10, a, b);
            CollectionAssert.IsEmpty(a.Shown);
            a.Sync.IsMuted = null;
            a.Sync.HearLegendary(1, "found a legendary: X!");
            a.Sync.HearLegendary(2, "found a legendary: X!");
            Pass(net, 10, a, b);
            CollectionAssert.AreEqual(new[] { "Player 2 found a legendary: X!" }, a.Shown.Select(s => s.text));
        }

        [Test]
        public void ADungeonClearedForTheFirstTimeIsToldOnceWithoutItsBoss()
        {
            var db = Database();
            var dungeon = db.Dungeons[0];
            var net = new Net();
            Watcher a = JoinWatcher(net, 1), b = JoinWatcher(net, 2);
            Pass(net, 1, a, b);
            foreach (string id in dungeon.Waves.Select(w => w.Enemy.Id).Append(dungeon.Id)) b.Session.Combat.Note(id);
            Pass(net, 20, a, b);
            CollectionAssert.AreEqual(new[] { $"Player 2 cleared {dungeon.DisplayName} for the first time!" }, a.Shown.Select(s => s.text));
            b.Session.Combat.Note(dungeon.Id);
            Pass(net, 20, a, b);
            Assert.AreEqual(1, a.Shown.Count);
        }
    }
}
