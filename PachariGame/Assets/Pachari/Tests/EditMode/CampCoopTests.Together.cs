using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Online;
using Pachari.Skills;

namespace Pachari.Tests
{
    /// <summary>Doing the same skill at the same time: 5% more XP for each friend, only while they do it.</summary>
    public partial class CampCoopTests
    {
        private static GameSession Worker(string actionId)
        {
            var session = GameSession.CreateNew(0, "Worker", DateTime.UtcNow, Database()).WithoutPetLuck();
            foreach (var skill in Database().Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(40));
            if (actionId != null) Assert.IsTrue(session.Runner.TryStart(Database().FindAction(actionId)), actionId);
            return session;
        }

        /// <summary>What GameManager does each time the camp changes.</summary>
        private static void Apply(GameSession session, CampSync camp) =>
            session.Camp.SetCampmates(camp.Players.Where(p => !p.IsLocal).Select(p => (p.SkillId, p.Level)).ToList());

        [Test]
        public void EachFriendInTheSameSkillGivesFivePercentAndItEndsWithThem()
        {
            var net = new Net();
            var players = new ulong[] { 1, 2, 3, 4 }.Select(id => (camp: net.Join(id), session: Worker(null))).ToList();
            foreach (var (camp, session) in players) camp.sync.Changed += () => Apply(session, camp.sync);
            int Bonus(int player) => players[player].session.ExtraXpBonusPercent("mining");
            int none = Bonus(0);

            players[0].camp.sync.SetLocalTraining("mining", 0);
            net.Deliver();
            Assert.AreEqual(none, Bonus(0), "alone in it");
            // It counts at once, also before they finished their first rock.
            for (int friends = 1; friends <= 3; friends++)
            {
                players[friends].camp.sync.SetLocalTraining("mining", 0);
                net.Deliver();
                for (int i = 0; i <= friends; i++) Assert.AreEqual(none + 5 * friends, Bonus(i), $"player {i} with {friends} friends");
            }
            Assert.AreEqual(none, players[0].session.ExtraXpBonusPercent("woodcutting"), "only in that skill");

            players[1].camp.sync.SetLocalTraining("woodcutting", 5);
            net.Deliver();
            Assert.AreEqual(none + 10, Bonus(0), "one does something else now");
            net.Leave(players[2].camp.lobby);
            Assert.AreEqual(none + 5, Bonus(0), "one left");
            Assert.AreEqual(none, Bonus(2), "and has nobody any more");
            // A friend whose game froze without leaving stops counting too.
            players[0].camp.sync.Tick(CampSync.QuietSeconds + 1);
            Assert.AreEqual(none, Bonus(0));
        }

        [Test]
        public void TheHostClosingTheCampEndsItForEverybody()
        {
            var net = new Net();
            var (hostCamp, guestCamp) = (net.Join(1), net.Join(2));
            var guest = Worker(null);
            guestCamp.sync.Changed += () => Apply(guest, guestCamp.sync);
            int none = guest.ExtraXpBonusPercent("mining");
            hostCamp.sync.SetLocalTraining("mining", 9);
            net.Deliver();
            Assert.AreEqual(none + 5, guest.ExtraXpBonusPercent("mining"));
            net.Leave(hostCamp.lobby);
            net.Leave(guestCamp.lobby);
            Assert.AreEqual(none, guest.ExtraXpBonusPercent("mining"));
        }

        [Test]
        public void NeverForFarmingOrFights()
        {
            var session = Worker(null);
            foreach (string skill in new[] { "farming", "melee", "ranged", "magic", "defence" })
            {
                int before = session.ExtraXpBonusPercent(skill);
                session.Camp.SetCampmates(Mates((skill, 50), (skill, 50), (skill, 50)));
                Assert.AreEqual(before, session.ExtraXpBonusPercent(skill), skill);
                Assert.AreEqual(0, session.Camp.XpBonusFor(skill), skill);
            }
        }

        [Test]
        public void TheWorkReallyPaysItAndTheOverviewNamesIt()
        {
            long Earned(int friends)
            {
                var session = Worker("mining.iron_ore");
                session.Camp.SetCampmates(Enumerable.Repeat(("mining", 40), friends).ToArray());
                long before = session.Skills.GetXp("mining");
                session.Runner.Completed += (_, _) => { };
                int done = 0;
                session.Runner.Completed += (_, n) => done += n;
                for (int i = 0; i < 100000 && done < 200; i++) session.Runner.Tick(.1f);
                return (session.Skills.GetXp("mining") - before) / Math.Max(1, done / 200);
            }
            long alone = Earned(0), three = Earned(3);
            Assert.That(three / (double)alone, Is.InRange(1.10, 1.20));

            var with = Worker("mining.iron_ore");
            with.Camp.SetCampmates(Mates(("mining", 40)));
            var line = BonusOverview.For(with, Database(), "mining").Single(l => l.Kind == GearPerk.Xp);
            Assert.AreEqual(5, line.Parts.Single(p => p.source == "Working with friends").amount);
        }

        [Test]
        public void NothingOfItCountsWhileTheGameIsClosed()
        {
            var session = Worker("mining.iron_ore");
            session.Camp.SetCampmates(Mates(("mining", 40), ("mining", 40), ("mining", 40)));
            var saved = session.ToSaveData(DateTime.UtcNow.AddHours(-10));
            session.Camp.SetCampmates(Mates());
            var savedAlone = session.ToSaveData(DateTime.UtcNow.AddHours(-10));
            long Away(Pachari.Save.SaveData data)
            {
                // The mining companion is found by luck while away and gives a little XP from then on. Both have it
                // from the start, so luck cannot tell the two apart.
                data.companionsFound = new System.Collections.Generic.List<string> { "pet.mining" };
                var opened = GameSession.FromSave(0, data, Database());
                Assert.AreEqual(0, opened.Camp.XpBonusFor("mining"));
                opened.ApplyOfflineProgress(data.LastSavedUtc, data.LastSavedUtc.AddHours(10));
                return opened.Skills.GetXp("mining");
            }
            Assert.AreEqual(Away(savedAlone), Away(saved));
        }
    }
}
