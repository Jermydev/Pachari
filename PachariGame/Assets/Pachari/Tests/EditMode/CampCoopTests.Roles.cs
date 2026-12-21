using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Roles between several games: everyone sees them, they go into the fight, and odd messages do no harm.</summary>
    public partial class CampCoopTests
    {
        [Test]
        public void EveryoneSeesTheRolesAndTheyCountInTheFight()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            guest.Raids.UseRole(GroupRoles.Hunter); // before the host has said a word
            Pass(net, 8, host, guest);
            Assert.AreEqual(GroupRoles.Hunter, host.Raids.PickedRole("2"));
            host.Raids.UseRole(GroupRoles.Protector);
            Pass(net, 3, host, guest);
            Assert.AreEqual(GroupRoles.Protector, guest.Raids.PickedRole("1"));

            Stock(host, RaidCatalog.Bosses[0], 2);
            host.Raids.SetReady(true);
            guest.Raids.SetReady(true);
            Pass(net, 3, host, guest);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            Pass(net, 9, host, guest);
            foreach (var raider in new[] { host, guest })
            {
                Assert.AreEqual(new GroupBoost(.1, .1, 0), raider.Raids.Fighter.Group);
                CollectionAssert.AreEqual(new[] { GroupRoles.Protector, GroupRoles.Hunter }, raider.Raids.Board.fight.fighters.Select(f => f.role));
            }
            guest.Raids.UseRole(GroupRoles.Warder);
            Pass(net, 3, host, guest);
            Assert.AreEqual(GroupRoles.Hunter, host.Raids.Board.fight.Find("2").role, "in a fight the role stays");
            Assert.AreEqual(GroupRoles.Warder, host.Raids.PickedRole("2"), "the new one is for the next fight");
        }

        [Test]
        public void TheyCountInADungeonTogetherToo()
        {
            var net = new Net();
            var host = JoinDungeon(net, 1);
            var guest = JoinDungeon(net, 2);
            host.Raids.UseRole(GroupRoles.Warder);
            guest.Raids.UseRole(GroupRoles.Warder);
            ReadyAll(net, Sanctum, host, guest);
            Assert.IsTrue(host.Raids.StartDungeon(), host.Raids.WhyNotStartDungeon());
            Pass(net, 9, host, guest);
            Assert.AreEqual(new GroupBoost(0, 0, .13), guest.Raids.Fighter.Group);
            Assert.Greater(guest.Raids.Fighter.MaximumShield, 0);
            Finish(net, host, guest);
            Assert.IsTrue(guest.Results.Single().Won);
        }

        [Test]
        public void WithoutRolesTheFightKnowsOfNone()
        {
            var (net, host, guest) = StartedRaid();
            Pass(net, 9, host, guest);
            Assert.IsTrue(host.Raids.Fighter.Group.IsNone);
            Assert.IsTrue(guest.Raids.Fighter.Group.IsNone);
            Assert.IsEmpty(host.Raids.Board.roles);
        }

        [Test]
        public void ARoleFromANewerGameOrAStrangerIsNone()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            Pass(net, 3, host, guest);
            host.Raids.HearRole(2, new RaidRoleMessage { role = "star singer" });
            host.Raids.HearRole(2, new RaidRoleMessage());
            host.Raids.HearRole(2, null);
            host.Raids.HearRole(9, new RaidRoleMessage { role = GroupRoles.Hunter });
            Assert.IsEmpty(host.Raids.Board.roles);
            guest.Raids.HearRole(1, new RaidRoleMessage { role = GroupRoles.Hunter });
            Assert.AreEqual("", guest.Raids.PickedRole("1"), "only the host keeps the list");
            // A board of a newer host with a role nobody here knows, and one of an older host without the list.
            var board = JsonUtility.FromJson<RaidBoard>(JsonUtility.ToJson(host.Raids.Board));
            board.roles = new() { new RaidRoleLine { player = "1", role = "star singer" }, null };
            guest.Raids.HearBoard(board);
            Assert.AreEqual("", guest.Raids.PickedRole("1"));
            board.roles = null;
            guest.Raids.HearBoard(board);
            Assert.AreEqual("", guest.Raids.PickedRole("1"));
        }

        [Test]
        public void WhoLeavesTakesTheirRoleAlongAndAFullBoardStaysSmall()
        {
            var net = new Net();
            var all = Enumerable.Range(1, 4).Select(i => JoinRaid(net, (ulong)i)).ToArray();
            Pass(net, 3, all);
            foreach (var raider in all) raider.Raids.UseRole(GroupRoles.Protector);
            Pass(net, 3, all);
            Assert.AreEqual(4, all[1].Raids.Board.roles.Count);
            Assert.Less(JsonUtility.ToJson(all[0].Raids.Board).Length, LobbyInbox.LongestMessage / 10);
            net.Leave(all[3].Lobby);
            Pass(net, 6, all[0], all[1], all[2]);
            Assert.AreEqual(3, all[0].Raids.Board.roles.Count);
            Assert.AreEqual("", all[1].Raids.PickedRole("4"));
        }
    }
}
