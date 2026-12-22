using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>What a new player sees in the first minutes, on the real screen: one thing at a time, and what "Go there" leads to stands out.</summary>
    public class FirstMinutesTests : PageTests
    {
        private TownView Town => (TownView)Get("town");
        private List<string> Held => (List<string>)Get("heldNotices");
        private VisualElement Notice => (VisualElement)Get("statusText");

        [Test]
        public void TheNewsOfTheFirstQuestWaitsUntilThePrologueIsRead()
        {
            var session = Play(1, false);
            Held.Clear();
            Notice.RemoveFromClassList("status-notice--shown");
            Assert.IsTrue(session.Fire.PrologueWaits);
            Call("ShowNotice", "New quest: Wet Wood.", true);
            Assert.IsFalse(Notice.ClassListContains("status-notice--shown"), "it would be over before the prologue is");
            CollectionAssert.AreEqual(new[] { "New quest: Wet Wood." }, Held);
            session.Fire.SawPrologue();
            Call("ShowNotice", "Something else", true);
            Assert.IsTrue(Notice.ClassListContains("status-notice--shown"));
        }

        [Test]
        public void ALineThatAWindowCoversComesAgainAfterIt()
        {
            Play(1, false).Fire.SawPrologue();
            Held.Clear();
            Call("ShowNotice", "3 new quests.", true);
            Call("TickHeldNews");
            Assert.IsTrue(Notice.ClassListContains("status-notice--shown"), "nothing lies over it");
            Set("petGift", new VisualElement()); // the companion after act 1 comes in the same moment
            Call("TickHeldNews");
            Assert.IsFalse(Notice.ClassListContains("status-notice--shown"));
            CollectionAssert.AreEqual(new[] { "3 new quests." }, Held);
            Set("petGift", null);
        }

        [Test]
        public void TheCompanionAfterActOneComesWhenItsEndAndTheNextBeginningAreRead()
        {
            var session = Play(20, false);
            Set("bankRow", null); // nothing is laid out, see EveryPageTests
            TownPeopleTests.ComeTo(session, "quest.act2.deep-veins");
            session.Quests.RestoreActNews(1);
            session.Companions.GiveFree();
            Held.Clear();
            Notice.RemoveFromClassList("status-notice--shown");
            Call("ShowNotice", "3 new quests.", true);
            CollectionAssert.AreEqual(new[] { "3 new quests." }, Held, "it would be covered in a moment");
            Call("ShowPetGift");
            Assert.IsNull(root.Q("pet-gift"));
            var titles = new List<string>();
            for (Call("ShowActEnding"); root.Q("act-ending") != null; Call("CloseActEnding"))
            {
                titles.Add(root.Q("act-ending").Q<Label>(className: "pet-gift__eyebrow").text);
                Call("ShowPetGift");
                Assert.IsNull(root.Q("pet-gift"), "not between two leaves");
            }
            CollectionAssert.IsSubsetOf(new[] { "ACT 1 FINISHED", "ACT 2" }, titles);
            Call("ShowPetGift");
            Assert.IsNotNull(root.Q("pet-gift"));
            Call("ClosePetGift");
        }

        [Test]
        public void TheBankOfAnotherProfileSaysNothingOfAChestOfTheLastOne()
        {
            Play(1, false);
            var finds = typeof(BankView).GetField("lastChestFinds", Hidden);
            finds.SetValue(Get("bank"), "You found 3 Rubies.");
            Play(1, false);
            Assert.IsNull(finds.GetValue(Get("bank")));
        }

        [Test]
        public void TheGoldOfAWinIsWrittenLikeEverywhereElse()
        {
            var session = Play(1, false);
            var area = database.CombatAreas.Single(a => a.Id == BeginnerGuide.FirstAreaId);
            session.Combat.GoldBonusPercent = _ => 100_000;
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(), "melee"), session.Combat.LastMessage);
            typeof(CombatManager).GetMethod("OnEnemyDefeated", Hidden).Invoke(session.Combat, null);
            StringAssert.IsMatch(@"\+\d{1,3}(,\d{3})+ gold", session.Combat.LastMessage);
        }

        [Test]
        public void NoTipCoversSomebodyInTheTownWhoTalks()
        {
            var session = Play(1, false);
            session.Fire.SawPrologue();
            session.Quests.TakeNext();
            Call("ShowTown");
            Assert.IsFalse((bool)Call("get_IsGuideQuiet"));
            Town.Select("blacksmith");
            Call("RefreshTownRebuild");
            Assert.IsTrue((bool)Call("get_IsGuideQuiet"));
            Call("ShowQuests");
            Assert.IsFalse((bool)Call("get_IsGuideQuiet"), "the window of the town is left behind");
        }

        [Test]
        public void WhatGoThereLeadsToGetsALineOfItsOwn()
        {
            var card = new VisualElement();
            card.AddToClassList("action-card");
            root.Add(card);
            MainScreenController.LightUp(card);
            MainScreenController.LightUp(card);
            Assert.AreEqual(1, card.Query(className: "search-found__line").ToList().Count, "twice in a row is still one");
            Assert.AreEqual(PickingMode.Ignore, card.Q(className: "search-found__line").pickingMode, "the card stays a button");
            Assert.IsTrue(card.ClassListContains("search-found"));
        }
    }
}
