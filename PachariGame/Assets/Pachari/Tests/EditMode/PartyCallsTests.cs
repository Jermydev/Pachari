using System.Linq;
using NUnit.Framework;
using Pachari.Game;

namespace Pachari.Tests
{
    /// <summary>When the Party button calls a player: friends who are ready, or who fight the giant. Two games in a pretend camp.</summary>
    public partial class CampCoopTests
    {
        private static PartyCall Look(PartyCalls calls, Raider raider, float seconds = .25f)
        {
            calls.Tick(raider.Raids, seconds);
            return calls.Current;
        }

        [Test]
        public void AFriendWhoIsReadyCallsOnceAndJoiningAnswers()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var calls = new PartyCalls();
            Pass(net, 2, host, guest);
            Assert.IsNull(Look(calls, guest), "nobody is ready");

            Assert.IsTrue(host.Raids.SetReadyForDungeon(true));
            Pass(net, 1, host, guest);
            var call = Look(calls, guest);
            Assert.AreEqual(PartyCallKind.Ready, call.Kind);
            Assert.AreSame(guest.Raids.ChosenDungeon, call.Boss);
            StringAssert.Contains(" is ready for ", call.Title);
            Assert.IsTrue(calls.IsNew);
            var own = new PartyCalls();
            Assert.IsNull(Look(own, host), "nobody calls themselves");

            Assert.IsTrue(calls.Join(guest.Raids));
            Assert.IsTrue(guest.Raids.IsReadyForDungeon);
            Assert.IsNull(Look(calls, guest));
        }

        [Test]
        public void NotNowIsHeardAndTheSameCallDoesNotComeBackAtOnce()
        {
            var net = new Net();
            var host = JoinRaid(net, 1);
            var guest = JoinRaid(net, 2);
            var calls = new PartyCalls();
            host.Raids.SetReady(true);
            Pass(net, 2, host, guest);
            Assert.AreSame(guest.Raids.Chosen, Look(calls, guest).Boss);
            calls.Answer(calls.Current.Boss.Id);
            Assert.IsFalse(calls.IsNew);
            Assert.IsNotNull(Look(calls, guest, 500), "the button still says it");
            Assert.IsFalse(calls.IsNew, "however long it goes on");

            // Ready off and on again is the same question, until some time has passed.
            void Again() { host.Raids.SetReady(false); Pass(net, 1, host, guest); Assert.IsNull(Look(calls, guest)); host.Raids.SetReady(true); Pass(net, 1, host, guest); }
            calls.Answer(calls.Current.Boss.Id);
            Again();
            Look(calls, guest);
            Assert.IsFalse(calls.IsNew);
            host.Raids.SetReady(false);
            Pass(net, 1, host, guest);
            Look(calls, guest, PartyCalls.QuietSeconds + 1);
            host.Raids.SetReady(true);
            Pass(net, 1, host, guest);
            Look(calls, guest);
            Assert.IsTrue(calls.IsNew, "a new call after a while");
        }

        [Test]
        public void NobodyIsCalledToAFightTheyCannotJoin()
        {
            var net = new Net();
            var host = JoinRaid(net, 1, level: 99);
            var strong = JoinRaid(net, 2, level: 99);
            var weak = JoinRaid(net, 3, level: 10);
            host.Raids.Choose(RaidCatalog.Bosses[0].Id);
            Stock(host, RaidCatalog.Bosses[0], 2);
            Pass(net, 2, host, strong, weak);
            Assert.IsFalse(host.Raids.SetReady(true), "nobody goes where the lowest one can't");
            Pass(net, 1, host, strong, weak);
            var weakCalls = new PartyCalls();
            Assert.Less(10, RaidCatalog.Bosses[0].MinimumLevel);
            Assert.IsNull(Look(weakCalls, weak), "the level is too low");
            var strongCalls = new PartyCalls();
            Assert.IsNull(Look(strongCalls, strong));
            net.Leave(weak.Lobby);
            Pass(net, 1, host, strong);
            Assert.IsTrue(host.Raids.SetReady(true));
            Pass(net, 1, host, strong);
            Assert.IsNotNull(Look(strongCalls, strong));
            strongCalls.Join(strong.Raids);
            Pass(net, 1, host, strong, weak);
            Assert.IsTrue(host.Raids.StartRaid(), host.Raids.WhyNotStart());
            Pass(net, 1, host, strong, weak);
            Assert.IsNull(Look(strongCalls, strong), "they are in it");
        }

        [Test]
        public void AFightWithTheGiantInvitesAndSteppingOutIsAnAnswer()
        {
            var (net, host, guest) = AtTheGiant();
            var calls = new PartyCalls();
            Assert.IsNull(Look(calls, guest));
            Assert.IsTrue(host.Raids.JoinGiant(), host.Raids.WhyNotGiant());
            Pass(net, 2, host, guest);
            Assert.AreEqual(PartyCallKind.Invite, Look(calls, guest).Kind);
            Assert.IsTrue(calls.IsNew);
            Assert.IsTrue(calls.Join(guest.Raids));
            Pass(net, 2, host, guest);
            Assert.IsTrue(guest.Raids.IsFighting);
            Assert.IsNull(Look(calls, guest));
            guest.Raids.LeaveFight();
            Pass(net, 1, host, guest);
            Assert.AreEqual(PartyCallKind.Invite, Look(calls, guest)?.Kind, "they can come back");
            Assert.IsFalse(calls.IsNew, "but nothing pops up");
        }

        [Test]
        public void TheCallNamesEveryoneAndEndsWithTheCamp()
        {
            var net = new Net();
            var raiders = new ulong[] { 1, 2, 3 }.Select(id => JoinRaid(net, id)).ToArray();
            Pass(net, 2, raiders);
            raiders[0].Raids.SetReadyForDungeon(true);
            raiders[1].Raids.SetReadyForDungeon(true);
            Pass(net, 1, raiders);
            var calls = new PartyCalls();
            Assert.AreEqual(2, Look(calls, raiders[2]).Callers.Count);
            StringAssert.Contains(" and ", calls.Current.Title);
            StringAssert.Contains(" are ready for ", calls.Current.Title);
            raiders[2].Raids.SetCamp(false, 3, 0, null);
            Assert.IsNull(Look(calls, raiders[2]));
            Assert.IsFalse(calls.IsNew);
        }

        [Test] public void AFriendsReasonReadsWellUnderTheirName() => Cases.Run(this);
        [Case("You are in a fight.", "Is in a fight")]
        [Case("You are in the Endless Tower. Leave it first.", "Is in the Endless Tower")]
        [Case("You have a trade open. Finish it first.", "Has a trade open")]
        [Case("To fight as a Ranger you need a bow or a crossbow. Make a Roughwood Bow with Woodworking (level 1), then start the fight again.", "Has no weapon for this class")]
        [Case("This dungeon needs Knight level 30.", "This dungeon needs Knight level 30.")]
        private void AFriendsReasonReadsWellUnderTheirName(string told, string shown) => Assert.AreEqual(shown, Pachari.UI.RaidView.AboutFriend(told));
    }
}
