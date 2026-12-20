using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The made-up campmates of development builds: they come, get ready, bring supplies, fight, and go again.</summary>
    public class TestPartyTests
    {
        private SkillDatabase database;
        private GameSession player;
        private RaidSync link;
        private VersionSync version;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase").First()));
            player = TestParty.MakePlayer("Tester", 60, database);
            player.Raids.SaveNow = () => true;
            TestParty.Empty(); // the last Play Mode may have left one behind
            OnlineServices.Register(new IdleLobby());
            TestParty.Fill(player, database);
            link = new RaidSync(OnlineServices.Lobby);
            version = new VersionSync(OnlineServices.Lobby);
            player.Raids.WhyClosed = () => version.Problem;
            link.SetRaids(player.Raids);
        }

        [TearDown]
        public void TearDown()
        {
            TestParty.Empty();
            link.Dispose();
            version.Dispose();
            OnlineServices.Register(new OfflineLobby());
        }

        private void Pass(double seconds, Func<bool> until = null)
        {
            for (double t = 0; t < seconds && until?.Invoke() != true; t += .1)
            {
                player.Raids.Tick(.1f);
                link.Tick(.1f);
                version.Tick(.1f);
                TestParty.Tick(player, .1f);
            }
        }

        [Test]
        public void ARaidRunsFromReadyToResult()
        {
            Pass(5);
            Assert.AreEqual(4, player.Raids.PlayersInCamp);
            Assert.AreEqual("", player.Raids.WhyNotReady(player.Raids.Chosen));
            Assert.AreEqual(0, player.Raids.Stocked(player.Raids.Chosen, player.Raids.Chosen.Supplies[0].ItemId), "they wait for the player");
            Assert.IsTrue(player.Raids.SetReady(true));
            Pass(90, () => player.Raids.Board.ready.Count == 4 && player.Raids.WhyNotStart() == "");
            Assert.AreEqual("", player.Raids.WhyNotStart());
            Assert.IsTrue(player.Raids.StartRaid());
            Pass(3600, () => player.Raids.Result != null);
            Assert.IsNotNull(player.Raids.Result);
            Assert.AreEqual(4, player.Raids.Result.Group.Count);
            Assert.IsTrue(player.Raids.Result.Group.All(f => f.damage > 0), "everyone fought");
            Assert.IsTrue(player.Raids.Result.Won, player.Raids.Result.Reason);
        }

        [Test]
        public void EveryDungeonThePlayerMayEnterIsOpenToThemToo()
        {
            Pass(5);
            foreach (var dungeon in player.Raids.Dungeons.Where(d => player.Raids.WhyNotDungeon(d) == "").ToList())
            {
                player.Raids.ChooseDungeon(dungeon.Id);
                Pass(2);
                Assert.IsTrue(player.Raids.SetReadyForDungeon(true), dungeon.Name);
                Pass(20, () => player.Raids.Board.dungeon.ready.Count == 4);
                Assert.AreEqual(4, player.Raids.Board.dungeon.ready.Count, dungeon.Name);
                player.Raids.SetReadyForDungeon(false);
                Pass(3);
            }
        }

        [Test]
        public void GoingAwayGivesTheRealLobbyBack()
        {
            Pass(3);
            OnlineServices.Lobby.Leave();
            Assert.IsFalse(TestParty.IsOn);
            Assert.IsInstanceOf<IdleLobby>(OnlineServices.Lobby);
            link.Bind(OnlineServices.Lobby);
            Assert.IsFalse(player.Raids.InCamp);
            Assert.IsFalse(player.Raids.OpenForTesting);
        }

        private sealed class IdleLobby : ILobbyService
        {
            public LobbyState State => LobbyState.Idle;
            public string PlatformName => "";
            public string Status => "";
            public bool IsHost => false;
            public System.Collections.Generic.IReadOnlyList<LobbyMember> Members => Array.Empty<LobbyMember>();
            public event Action Changed { add { } remove { } }
            public event Action<ulong, string> MessageReceived { add { } remove { } }
            public void Host(string profileName) { }
            public void SetProfileName(string profileName) { }
            public void Leave() { }
            public void OpenInviteDialog() { }
            public void SendToAll(string message) { }
            public void SendTo(ulong memberId, string message) { }
        }
    }
}
