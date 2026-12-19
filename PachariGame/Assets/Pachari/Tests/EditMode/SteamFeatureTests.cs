using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Online;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Achievements and the friends' line against a pretend Steam.</summary>
    public class SteamFeatureTests
    {
        private sealed class FakeSteam : IPlatformService
        {
            public bool Ready = true, Online = true;
            public readonly HashSet<string> Known = new(AchievementCatalog.All.Select(a => a.SteamId)), Earned = new();
            public int Gives, Sends, Shown, Cleared;
            public string Line = "";
            public bool IsReady => Ready;
            public bool HasAchievement(string id) => Earned.Contains(id);
            public bool GiveAchievement(string id) { Gives++; return Known.Contains(id) && Earned.Add(id); }
            public bool SendAchievements() { Sends++; return Online; }
            public void ShowStatus(string text, IReadOnlyDictionary<string, string> values) { Shown++; Line = FriendStatus.InWords(text, values); }
            public void ClearStatus() { Cleared++; Line = ""; }
            public bool IsHandheld => false;
            public bool OpenKeyboard(RectInt field) => false;
            public void CloseKeyboard() { }
        }

        private SkillDatabase database;
        private GameSession session;
        private FakeSteam steam;
        private bool friendStatusBefore;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Steam", DateTime.UtcNow, database);
            steam = new FakeSteam();
            friendStatusBefore = GameSettings.FriendStatus;
            GameSettings.FriendStatus = true;
        }

        [TearDown]
        public void TearDown() => GameSettings.FriendStatus = friendStatusBefore;

        // Achievements ---------------------------------------------------------------------------

        [Test]
        public void EarnedAchievementsReachSteamOnce()
        {
            using var link = new PlatformAchievements();
            link.Bind(steam);
            link.SetSession(session);
            session.Achievements.Check();
            session.Skills.SetXp("mining", XpTable.XpForLevel(10));
            session.Achievements.Check();
            for (int i = 0; i < 5; i++) link.Tick(1f);
            CollectionAssert.AreEqual(new[] { "ACH_LEVEL_10" }, steam.Earned);
            Assert.AreEqual((1, 1), (steam.Gives, steam.Sends), "one call each, not one a frame");
        }

        [Test]
        public void WhatWasEarnedWithoutSteamIsCaughtUpWhenAProfileOpens()
        {
            session.Skills.SetXp("mining", XpTable.XpForLevel(30));
            session.Achievements.Check();
            var later = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);

            using var link = new PlatformAchievements();
            steam.Ready = false;
            link.Bind(steam);
            link.SetSession(later);
            link.Tick(1f);
            Assert.AreEqual(0, steam.Gives, "Steam is not there yet");
            steam.Ready = true;
            link.Tick(1f);
            CollectionAssert.AreEquivalent(new[] { "ACH_LEVEL_10", "ACH_LEVEL_30" }, steam.Earned);
            Assert.AreEqual(1, steam.Sends, "both go together");
        }

        [Test]
        public void AFailedSendIsTriedAgainAndUnknownIdsAreLeftAlone()
        {
            session.Skills.SetXp("mining", XpTable.XpForLevel(30));
            session.Achievements.Check();
            steam.Known.Remove("ACH_LEVEL_30");
            steam.Online = false;
            using var link = new PlatformAchievements();
            link.Bind(steam);
            link.SetSession(session);
            link.Tick(1f);
            link.Tick(1f);
            Assert.AreEqual((2, 1), (steam.Gives, steam.Sends));
            steam.Online = true;
            link.Tick(PlatformAchievements.RetrySeconds);
            link.Tick(1f);
            link.Tick(1f);
            Assert.AreEqual((2, 2), (steam.Gives, steam.Sends));
            Assert.AreEqual(0, link.WaitingCount);
        }

        [Test]
        public void WithoutSteamNothingHappens()
        {
            using var link = new PlatformAchievements();
            link.SetSession(session);
            var status = new FriendStatus();
            Assert.DoesNotThrow(() => { for (int i = 0; i < 20; i++) { link.Tick(1f); status.Tick(session, 3, 1f); } });
        }

        // The line friends see --------------------------------------------------------------------

        private string Line(int friends = 0)
        {
            var (text, values) = FriendStatus.Describe(session, friends);
            return FriendStatus.InWords(text, values);
        }

        [Test]
        public void TheLineFollowsWhatThePlayerDoes()
        {
            var (title, none) = FriendStatus.Describe(null, 2);
            Assert.AreEqual("At the title screen", FriendStatus.InWords(title, none));
            Assert.AreEqual("Taking a break", Line());
            Assert.AreEqual("Sitting in camp with 1 friend", Line(1));

            var mining = database.Get("mining");
            Assert.IsTrue(session.Runner.TryStart(mining.Actions.First(a => a.RequiredLevel <= 1)));
            Assert.AreEqual("Mining, level 1", Line());
            Assert.AreEqual("Mining, level 1, in camp with 3 friends", Line(3));
            session.Runner.Stop();

            session = RaidSimulation.Crafted(database, 70, 10);
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            Assert.AreEqual($"Fighting: {area.Enemies[0].DisplayName}", Line());
            session.Combat.Stop();

            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            Assert.AreEqual("Endless Tower, floor 1", Line());
        }

        [Test]
        public void EveryTextFillsInCompletely()
        {
            var all = new Dictionary<string, string>
            {
                ["skill"] = "mining", ["level"] = "42", ["enemy"] = "Wolf", ["place"] = "Old Mine", ["wave"] = "2", ["waves"] = "5",
                ["boss"] = "Giant", ["floor"] = "12", ["friends"] = "3"
            };
            foreach (string text in FriendStatus.Texts.Keys)
            {
                string line = FriendStatus.InWords(text, all);
                StringAssert.DoesNotContain("%", line);
                StringAssert.DoesNotContain("{", line);
                Assert.Less(line.Length, 100);
            }
            foreach (var skill in database.Skills.Where(s => s != null))
                Assert.IsTrue(FriendStatus.Texts.ContainsKey("#Skill_" + skill.Id), "Steam needs a name for " + skill.Id);
        }

        [Test]
        public void SteamIsToldOnlyWhenTheLineChangesAndTheSwitchClearsIt()
        {
            var status = new FriendStatus();
            status.Bind(steam);
            for (int i = 0; i < 100; i++) status.Tick(session, 0, 1f);
            Assert.AreEqual(1, steam.Shown);
            GameSettings.FriendStatus = false;
            status.LookNow();
            for (int i = 0; i < 100; i++) status.Tick(session, 1, 1f);
            Assert.AreEqual((1, 1, ""), (steam.Shown, steam.Cleared, steam.Line));
            GameSettings.FriendStatus = true;
            status.LookNow();
            status.Tick(session, 1, 1f);
            Assert.AreEqual("Sitting in camp with 1 friend", steam.Line);
        }

        // What the owner copies to the Steamworks page -------------------------------------------

        [Test]
        public void TheListsForTheSteamworksPageAreUpToDate()
        {
            const string how = "Run Pachari > Steam > Write the Steamworks lists and commit the docs folder";
            StringAssert.Contains(SteamLists.AchievementTable(), SteamLists.Plain(File.ReadAllText(SteamLists.SetupPath)), how);
            Assert.AreEqual(SteamLists.FriendTexts(), SteamLists.Plain(File.ReadAllText(SteamLists.TextsPath)), how);
        }
    }
}
