using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The one page for fights: the Combat button, the three classes on top, and every way that led to one of the four old pages.</summary>
    public class CombatPageTests : PageTests
    {
        private static readonly string[] Classes = { "melee", "ranged", "magic" };

        [TearDown] public void AComputerAgain() { Set("phoneLayout", false); root.RemoveFromClassList("phone"); }

        private string PageClass => root.Q("skill-detail-host").style.display.value == DisplayStyle.Flex ? ((Skills.SkillDefinition)Get("selected"))?.Id : null;
        private VisualElement CombatButton => root.Q("nav-combat");
        private static bool IsOn(VisualElement button) => button.ClassListContains("skill-row--selected");

        private static void Click(VisualElement button)
        {
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }

        [Test]
        public void CombatStandsLeftOfTheCampAndTheListHasNoFightingSkills()
        {
            Play(5, false);
            Assert.AreEqual(0, CombatButton.parent.IndexOf(CombatButton));
            var list = root.Q("skill-list");
            Assert.AreEqual(12, list.Query(className: "skill-row").ToList().Count(r => !r.ClassListContains("nav-tile")));
            foreach (string id in Classes.Append("defence")) Assert.IsFalse(list.Contains(root.Q("class-" + id)), id);
        }

        [Test]
        public void EveryLinkToAFightingSkillOpensItsClass()
        {
            Play(5, false);
            foreach (string id in Classes)
            {
                var ways = new Dictionary<string, Action>
                {
                    ["its own way"] = () => Call("Select", database.Get(id)),
                    ["its button"] = () => { Call("ShowCombatPage"); Click(root.Q("class-" + id)); },
                    ["its key"] = () => Call("RunShortcut", Shortcuts.SkillPrefix + id),
                    ["the search"] = () => Call("OpenFound", new SearchEntry { Group = SearchGroup.Skills, Id = id }),
                    ["a page for fights"] = () => Call("ShowFightingPage", id),
                    ["the Mastery of it"] = () => { Call("OpenMasteryOf", database.Get(id)); Call("CloseSkillMastery"); },
                };
                foreach (var (name, open) in ways)
                {
                    Call("ShowBank");
                    Assert.IsFalse(IsOn(CombatButton));
                    open();
                    Assert.AreEqual(id, PageClass, name);
                    Assert.IsTrue(IsOn(CombatButton), name);
                    foreach (string other in Classes) Assert.AreEqual(other == id, IsOn(root.Q("class-" + other)), $"{name}: {other}");
                }
            }
        }

        [Test]
        public void CombatOpensTheClassThatWasLookedAtLast()
        {
            Play(5, false);
            Call("Select", database.Get("magic"));
            Call("Select", database.Get("mining"));
            Assert.IsFalse(IsOn(CombatButton));
            Assert.IsTrue((bool)Call("RunShortcut", Shortcuts.Combat));
            Assert.AreEqual("magic", PageClass);
        }

        [Test]
        public void DefenseIsALevelOnThePageAndOpensItsRewards()
        {
            Play(5, false);
            Call("Select", database.Get("ranged"));
            Call("ShowBank");
            Call("Select", database.Get("defence"));
            Assert.AreEqual("ranged", PageClass, "no page of its own");
            Click(root.Q("class-defence"));
            Assert.AreEqual("Defense Mastery", root.Q<Label>("skill-mastery-title").text);
            Assert.AreEqual("ranged", PageClass);
            Click(root.Q("skill-mastery-modal").Q("class-tab-magic"));
            Assert.AreEqual("Mage Mastery", root.Q<Label>("skill-mastery-title").text);
            Call("CloseSkillMastery");
            Call("ShowBonuses");
            Click(root.Q("bonus-modal").Q("class-tab-defence"));
            Assert.AreEqual("Defense bonuses", root.Q("bonus-modal").Q<Label>(className: "modal__title").text);
        }

        [Test]
        public void ASurgeShowsOnTheClassAndOnTheCombatButton()
        {
            var session = Play(5, false);
            var dot = CombatButton.Q<Label>(className: "nav-tile__count");
            Assert.IsFalse(dot.ClassListContains("nav-tile__count--dot"));
            session.SkillEvents.Start("ranged");
            Call("RefreshSkillSurge");
            Assert.IsTrue(root.Q("class-ranged").ClassListContains("skill-row--surge"));
            Assert.IsTrue(dot.ClassListContains("nav-tile__count--dot"));
        }

        [Test]
        public void APhoneKeepsTheFourInItsMenu()
        {
            Set("phoneLayout", true);
            root.AddToClassList("phone");
            Play(5, false);
            Assert.IsNull(CombatButton);
            Assert.AreEqual(16, root.Q("skill-list").Query(className: "skill-row").ToList().Count(r => !r.ClassListContains("nav-tile")));
            Call("Select", database.Get("defence"));
            Assert.AreEqual("defence", PageClass);
        }

        [Test]
        public void TheKeyOfCombatTakesNobodysOwnKey()
        {
            var table = new Shortcuts(database);
            var key = table.KeyOf(Shortcuts.Combat);
            table.Set(Shortcuts.Party, key);
            Assert.AreEqual(Shortcuts.Party, table.ActionFor(key).Id);
        }
    }
}
