using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>
    /// A change of the page touches only what is seen of it. A class that is put on a big container makes Unity match the styles of all below it again,
    /// and the fight page with its 1,500 parts is always there.
    /// </summary>
    public class PageChangeTests : PageTests
    {
        private VisualElement Stage => root.Q("combat-stage");

        private void PageOf(float width, float height)
        {
            typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
            for (int i = 0; i < 3; i++) Picture(300);
        }

        private string AroundTheFight()
        {
            var classes = new List<string>();
            for (var e = Stage.parent; e != null; e = e.parent) classes.Add(string.Join(" ", e.GetClasses().OrderBy(c => c)));
            return string.Join(" | ", classes);
        }

        [Test]
        public void NoSkillChangesTheContainersOfTheFightPage()
        {
            Play(60, false);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            Call("Select", database.Get("mining"));
            string before = AroundTheFight();
            foreach (var skill in database.Skills)
            {
                Call("Select", skill);
                Assert.AreEqual(before, AroundTheFight(), skill.Id);
                Call("ShowCombatPage");
                Assert.AreEqual(before, AroundTheFight(), $"fights after {skill.Id}");
            }
        }

        [Test]
        public void EverySkillHasOnlyItsOwnLook()
        {
            Play(60, false);
            VisualElement page = root.Q("skill-detail"), card = root.Q("gather-panel"), behind = root.Q("skill-backdrop");
            static string Look(VisualElement e) => string.Join(" ", e.GetClasses().Where(c => c.StartsWith("scene-")));
            foreach (var skill in database.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                Call("ShowCombatPage");
                Assert.Contains(Look(behind), new[] { "scene-magic", "scene-melee", "scene-ranged" }, "the ground of a fight has nothing of the skill before");
                Call("Select", skill);
                foreach (var part in new[] { page, card, behind }) Assert.AreEqual("scene-" + skill.Id, Look(part), $"{part.name} on {skill.Id}");
                Assert.AreEqual(page.ClassListContains("skill-detail-host--place"), card.ClassListContains("skill-detail-host--place"), skill.Id);
                Assert.AreEqual((bool)Get("isPlacePage"), page.ClassListContains("skill-detail-host--place"), skill.Id);
            }
        }

        [Test]
        public void AHiddenFightPageDoesNotCountAsNarrow()
        {
            Play(60, false);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            foreach (var (width, narrow) in new[] { (1920f, false), (1500f, true), (1920f, false) })
            {
                PageOf(width, 1080f);
                Call("ShowCombatPage");
                PageOf(width, 1080f);
                Assert.AreEqual(narrow, Stage.ClassListContains("combat-stage--narrow"), $"seen at {width}");
                Call("Select", database.Get("mining"));
                PageOf(width, 1080f);
                Assert.AreEqual(DisplayStyle.None, Stage.resolvedStyle.display);
                Assert.AreEqual(narrow, Stage.ClassListContains("combat-stage--narrow"), $"hidden at {width}");
            }
        }

        private static List<string> Names(VisualElement window, string row, string name) =>
            window.Query(className: row).ToList().Select(r => r.Q<Label>(className: name).text).ToList();

        /// <summary>The first picture of a long list shows all that fits, and its bar at the side is as long as it stays. Soon after, every row is there, with the numbers of now.</summary>
        [Test]
        public void ALongListIsWholeOnItsFirstPictureAndSoonToItsEnd()
        {
            var session = Play(99, true);
            session.Fire.SawPrologue();
            root.Q("profile-screen").style.display = DisplayStyle.None;
            PageOf(1920f, 1080f);
            foreach (int count in new[] { 500, 7 })
            {
                foreach (var item in database.AllItems) session.Inventory.Set(item.Id, count);
                Open("spare-gear", "spare-row", "sold-row__name", () => Call("ShowSpareGear"), SpareGear.Find(session, database).Select(s => $"{s.Count:N0} × {s.Item.DisplayName}").ToList());
            }
            Open("better-gear", "better-gear__row", "better-gear__name", () => Call("ShowBetterGear", (object)null), BetterGear.ForAll(session, database).Select(s => s.New.DisplayName).ToList());

            void Open(string window, string row, string name, System.Action open, List<string> all)
            {
                open();
                Picture(0);
                var list = root.Q(window).Q<ScrollView>();
                var first = Names(list, row, name);
                Assert.Greater(all.Count, first.Count, $"{window}: long enough to come in parts");
                CollectionAssert.AreEqual(all.Take(first.Count), first, window);
                Assert.Greater(list.Query(className: row).ToList().Last().worldBound.yMax, list.contentViewport.worldBound.yMax, $"{window}: the first picture is full");
                float height = list.contentContainer.layout.height;
                for (int i = 0; i < 40; i++) Picture(17);
                CollectionAssert.AreEqual(all, Names(list, row, name), window);
                Assert.AreEqual(all.Count, list.childCount, $"{window}: nothing but rows");
                Assert.AreEqual(1f, height / list.contentContainer.layout.height, .1f, $"{window}: the bar at the side does not jump");
                Call("CloseFightWindow");
            }
        }
    }
}
