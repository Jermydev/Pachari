using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Online;
using UnityEngine.TestTools;

namespace Pachari.Tests
{
    /// <summary>A player on an older version still sends the scoreboard that was taken out: nobody minds, and nothing else changes.</summary>
    public partial class CampCoopTests
    {
        [Test] public void TheOldScoreboardsMessagesAreIgnored() => Cases.Run(this);
        [Case("score:740000|12,0,3,4")]
        [Case("scores:740000|1;Wren;12,0,3,4|2;Ash;0,0,0,1")]
        [Case("scores:")]
        private void TheOldScoreboardsMessagesAreIgnored(string message)
        {
            var net = new Net();
            var old = net.Join(1);
            var me = net.Join(2);
            old.sync.SetLocalTraining("mining", 42, "magic");
            net.Deliver();
            var chat = new ChatSync(me.lobby);
            var goals = new CampGoals(DateTime.UtcNow);
            using var goalSync = new CampGoalSync(me.lobby);
            goalSync.SetGoals(goals);
            int heard = 0;
            me.sync.Changed += () => heard++;
            chat.LineReceived += _ => heard++;
            chat.Notice += _ => heard++;
            goals.Changed += () => heard++;

            old.lobby.SendToAll(message);
            net.Deliver();

            Assert.AreEqual(0, heard);
            Assert.AreEqual(42, me.sync.Players.First(p => p.Id == 1).Level);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
