using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// The Party page of a player with nobody at the fire: all of it can be read, and nothing can be started or changed.
    /// And what the page says about the supplies with more of them there.
    /// </summary>
    public class PartyAloneTests
    {
        private static readonly DateTime Saturday = RaidSimulation.ComingSaturday;
        private SkillDatabase database;
        [SetUp] public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private sealed class Clock : IRaidClock { public DateTime LocalNow => Saturday; }

        private (GameSession session, RaidView view) Page(bool friend = false)
        {
            var session = RaidSimulation.Crafted(database, 60);
            session.Raids.Clock = new Clock();
            session.Raids.Mark = new ClockMark(); // this clock is earlier than the real one
            if (friend) session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan") });
            session.Raids.Tick(1);
            var view = new RaidView(database) { InviteFriends = () => { }, BringFriend = () => { } };
            view.Bind(session);
            view.Visible = true;
            return (session, view);
        }

        /// <summary>What every game in the camp tells the host by itself: the class it would bring, and its level.</summary>
        private static void Says(Raids raids, ulong id, int level) =>
            raids.HearDungeon(id, new DungeonReadyMessage { dungeon = raids.ChosenDungeon.Id, style = "melee", level = level, why = "", kit = new RaidKit() });

        private static bool IsShown(VisualElement element)
        {
            for (; element != null; element = element.parent) if (element.style.display == DisplayStyle.None) return false;
            return true;
        }

        private static string[] Buttons(RaidView view) => view.Element.Query<Button>().ToList()
            .Where(b => IsShown(b) && b.enabledSelf && !b.ClassListContains("party-tab")).Select(b => b.text).ToArray();

        private static string Texts(RaidView view) => string.Join("\n", view.Element.Query<Label>().ToList().Where(IsShown).Select(l => l.text));

        [Test]
        public void EverythingCanBeReadAndTheOnlyButtonIsToBringAFriend()
        {
            var (session, view) = Page();
            Assert.IsTrue(session.Raids.IsOpen, "it is Saturday");
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
            {
                view.ShowPage(false);
                view.LookAt(boss.Id);
                CollectionAssert.AreEqual(new[] { "Bring a friend" }, Buttons(view), boss.Name);
                string texts = Texts(view);
                StringAssert.Contains(boss.Description, texts);
                StringAssert.Contains(database.FindItem(boss.Supplies[0].ItemId).DisplayName, texts);
                if (!boss.IsGiant) StringAssert.Contains(database.FindItem(boss.GearIds[0]).DisplayName, texts);
                StringAssert.Contains("2 ", texts, "why nothing can be started");
            }
            view.ShowPage(true);
            CollectionAssert.AreEqual(new[] { "Bring a friend" }, Buttons(view));
            StringAssert.Contains(session.Raids.ChosenDungeon.Dungeon.Chest.DisplayName, Texts(view));
        }

        [Test]
        public void TheSuppliesAreCountedForWhoIsReadyAndThePageSaysSo()
        {
            var (session, view) = Page();
            var raids = session.Raids;
            raids.SetCamp(true, 1, 1, new[] { (1UL, "Me"), (2UL, "Rowan"), (3UL, "Hazel"), (4UL, "Marlow") });
            var boss = raids.Chosen;
            var supply = boss.Supplies[0];
            view.LookAt(boss.Id);
            StringAssert.Contains("for 2 players. When all 4 of you are ready, it takes more.", Texts(view));
            StringAssert.Contains($"0 / {supply.PerPlayer * 2:N0}", Texts(view));
            StringAssert.Contains($"{supply.PerPlayer * 4:N0} for all 4 of you", Texts(view));
            foreach (var each in boss.Supplies)
            {
                session.Inventory.Set(each.ItemId, 10000);
                Assert.IsTrue(raids.Give(boss, each.ItemId, each.PerPlayer * 2));
            }
            for (ulong id = 1; id <= 4; id++) Says(raids, id, 60);
            for (ulong id = 1; id <= 4; id++)
                raids.HearReady(id, new RaidReadyMessage { boss = boss.Id, ready = true, style = "melee", kit = RaidKit.Of(session.Skills, session.Equipment) });
            view.Refresh();
            StringAssert.Contains("for 4 players", Texts(view));
            StringAssert.Contains($"{supply.PerPlayer * 2:N0} / {supply.PerPlayer * 4:N0}", Texts(view));
            Assert.IsFalse(raids.StartRaid(), "what is there is enough for two");
            StringAssert.Contains("for 4 players", raids.WhyNotStart());
            foreach (var each in boss.Supplies) raids.Give(boss, each.ItemId, each.PerPlayer * 2);
            Assert.IsTrue(raids.StartRaid(), raids.WhyNotStart());
            foreach (var each in boss.Supplies) Assert.AreEqual(0, raids.Stocked(boss, each.ItemId), "all of it was for the four");
        }

        [Test]
        public void TheRulesRefuseEverythingAloneToo()
        {
            var raids = Page().session.Raids;
            string chosen = raids.Board.boss;
            Assert.IsFalse(raids.SetReady(true));
            Assert.IsFalse(raids.StartRaid());
            Assert.IsFalse(raids.JoinGiant());
            Assert.IsFalse(raids.SetReadyForDungeon(true));
            Assert.IsFalse(raids.StartDungeon());
            Assert.IsFalse(raids.IsFighting);
            Assert.AreEqual(chosen, raids.Board.boss);
        }

        [Test]
        public void WhatIsTooHighForTheLowestInTheCampIsLockedAndSaysWho()
        {
            var (session, view) = Page(friend: true);
            Says(session.Raids, 2, 48);
            view.Refresh();
            VisualElement Card(string name) => view.Element.Q(name);
            void IsLocked(string name, bool locked, string why)
            {
                Assert.AreEqual(locked, Card(name).ClassListContains("raid-card--locked"), name);
                Assert.AreEqual(locked, Card(name).Query<Label>().ToList().Any(l => l.text == "Locked"), name);
                Assert.AreEqual(why, Card(name).tooltip ?? "", name);
            }
            foreach (var boss in RaidCatalog.Bosses)
                IsLocked("raid-card-" + boss.Id, boss.MinimumLevel > 48, boss.MinimumLevel > 60 ? $"Level {boss.MinimumLevel} needed. You are level 60 as a Knight."
                    : boss.MinimumLevel > 48 ? $"Level {boss.MinimumLevel} needed. Rowan is level 48 as a Knight." : "");
            IsLocked("raid-card-" + RaidCatalog.Giant.Id, false, "");
            view.LookAt("galeshriek");
            StringAssert.Contains("Level 60 needed. Rowan is level 48 as a Knight.", Texts(view));
            CollectionAssert.DoesNotContain(Buttons(view), "I am ready");

            view.ShowPage(true);
            foreach (var dungeon in session.Raids.Dungeons)
                Assert.AreEqual(dungeon.Level > 48, Card(dungeon.Id.Replace('.', '-')).ClassListContains("raid-card--locked"), dungeon.Name);

            Says(session.Raids, 2, 60);
            view.ShowPage(false);
            view.LookAt("galeshriek");
            StringAssert.DoesNotContain("Rowan is level", Texts(view));
            IsLocked("raid-card-galeshriek", false, "");
        }

        [Test]
        public void TheDuskwyrmsCardSaysTheLevelToEnterAndThePageTheOneOfItsGear()
        {
            var (_, view) = Page();
            var levels = view.Element.Q("raid-card-duskwyrm").Query<Label>(className: "raid-card__level").ToList();
            Assert.AreEqual("Level 95", levels.Single().text);
            foreach (var boss in RaidCatalog.Bosses)
            {
                view.LookAt(boss.Id);
                Assert.AreEqual(boss.Id == "duskwyrm", Texts(view).Contains("You need level 99 to use its gear."), boss.Name);
                foreach (string id in boss.GearIds)
                    Assert.IsTrue(database.FindItem(id).RequiredSkillLevel <= boss.MinimumLevel || boss.Id == "duskwyrm", id);
            }
        }

        [Test]
        public void WithAFriendTheButtonsAreBackAndGoAgainWhenTheyLeave()
        {
            var (session, view) = Page(friend: true);
            CollectionAssert.Contains(Buttons(view), "I am ready");
            CollectionAssert.DoesNotContain(Buttons(view), "Bring a friend");
            view.ShowPage(true);
            CollectionAssert.Contains(Buttons(view), "I am ready");
            session.Raids.SetCamp(true, 1, 1, new[] { (1UL, "Me") });
            view.Refresh();
            CollectionAssert.Contains(Buttons(view), "Bring a friend");
            CollectionAssert.DoesNotContain(Buttons(view), "I am ready");
        }
    }
}
