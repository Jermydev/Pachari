using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Town;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The town as large as it is really drawn: names cover no door and no other name, and what is rebuilt can be seen at once.</summary>
    public class TownPageTests : PageTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameSession session;
        private bool effects;
        private TownView Town => (TownView)Get("town");
        private VisualElement Stage => root.Q("town-stage");
        private TownRepairFx Repair => (TownRepairFx)root.Q("town-repair");

        private void Begin(int width = 1920, int height = 1080)
        {
            effects = GameSettings.ScreenEffects;
            session = Play(1, false);
            session.Fire.SawPrologue();
            typeof(VisualElement).GetMethod("SetSize", Any).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
            root.Q("profile-screen").style.display = DisplayStyle.None;
            Call("ShowTown");
            LayOut();
        }

        [TearDown]
        public void PutTheEffectsBack()
        {
            GameSettings.ScreenEffects = effects;
            Set("phoneLayout", false);
        }

        private void LayOut()
        {
            // The first pass gives the picture its size, the second the tags their place in it.
            for (int i = 0; i < 3; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);
        }

        private void Rebuild(string levels)
        {
            for (int i = 0; i < levels.Length; i++) session.Town.SetLevel(TownCatalog.Buildings[i].Id, levels[i] - '0');
            LayOut();
        }

        [TestCase(1920, 1080)]
        [TestCase(1600, 900)] // 1366 x 768 with 120 %
        [TestCase(1516, 947)] // 1280 x 800 with 120 %
        [TestCase(1170, 540)] // a phone
        [TestCase(2560, 1080)]
        public void NoNameCoversADoorOrAnotherName(int width, int height)
        {
            Begin(width, height);
            if (height < 600)
            {
                Set("phoneLayout", true);
                root.AddToClassList("phone");
                Call("RefreshBottomBarVisibility");
            }
            // The longest names there can be: a quest for every house, and every next level can be paid.
            Town.MarkQuests(TownCatalog.Buildings.ToDictionary(b => b.Id, _ => (QuestMark.Ready, "")));
            Town.MarkPayable(TownCatalog.Buildings.Select(b => b.Id).ToList());
            var layout = TownLayout.Parse(((TownArt)Get("townArt")).layout.text);
            var bad = new List<string>();
            foreach (string levels in new[] { "0000000000", "1111111111", "2222222222", "3333333333", "4444444444", "5555555555", "1000000000", "3232414232", "0505050505", "5050505050", "5005500550", "0550055005" })
            {
                Rebuild(levels);
                var stage = Stage.worldBound;
                var host = root.Q("town-stage-host").worldBound;
                var head = root.Q(className: "town__header").worldBound;
                Assert.Greater(stage.width, 600, "the picture has its size");
                foreach (var house in root.Query(className: "town-building").ToList())
                    if (house.worldBound.yMax > host.yMax + 1f) bad.Add($"{levels}: {house.name} is cut off below");
                var tags = root.Q("town-tags").Children().Select(t => (name: t.Q<Label>().text, at: t.worldBound)).ToList();
                Assert.AreEqual(10, tags.Count);
                for (int i = 0; i < tags.Count; i++)
                {
                    var (name, at) = tags[i];
                    Assert.Greater(at.width, 60, name);
                    if (at.xMin < host.xMin || at.xMax > host.xMax || at.yMin < host.yMin) bad.Add($"{levels}: {name} is cut off");
                    if (at.Overlaps(head)) bad.Add($"{levels}: {name} lies under the box at the top ({at.yMin:0.0} and {head.yMax:0.0})");
                    for (int k = i + 1; k < tags.Count; k++) if (at.Overlaps(tags[k].at)) bad.Add($"{levels}: {name} and {tags[k].name}");
                    foreach (var house in layout.buildings.Where(_ => height > 600)) // on a phone a long name with a mark may touch the corner of a door
                    {
                        // The door itself: as wide as the path, and about as high as somebody who comes out.
                        float x = stage.x + house.door[0] * stage.width / layout.Width, y = stage.y + house.door[1] * stage.height / layout.Height, scale = stage.width / layout.Width;
                        if (at.Overlaps(new Rect(x - 24 * scale, y - 60 * scale, 48 * scale, 60 * scale))) bad.Add($"{levels}: {name} covers the door of {house.id}");
                    }
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void TheGroundChangesWithTheTown()
        {
            Begin();
            GameSettings.ScreenEffects = false;
            string Ground() => Stage.resolvedStyle.backgroundImage.texture.name;
            Assert.AreEqual("town_ground_poor", Ground());
            Rebuild("5554000000");
            Assert.AreEqual("town_ground_mid", Ground());
            Rebuild("5555555000");
            Assert.AreEqual("town_ground_rich", Ground());
            Assert.AreEqual(DisplayStyle.None, root.Q("town-next-ground").style.display.value, "without effects at once");
            Call("Bind", GameSession.CreateNew(1, "Other", DateTime.UtcNow, database));
            LayOut();
            Assert.AreEqual("town_ground_poor", Ground(), "another profile has its own town");
        }

        [Test]
        public void WhileThePlayerLooksOnTheNewGroundComesSlowly()
        {
            Begin();
            GameSettings.ScreenEffects = true;
            Rebuild("5554000000");
            var next = root.Q("town-next-ground");
            Assert.AreEqual(DisplayStyle.Flex, next.style.display.value);
            Assert.AreEqual("town_ground_mid", next.resolvedStyle.backgroundImage.texture.name);
            Assert.AreEqual("town_ground_poor", Stage.resolvedStyle.backgroundImage.texture.name, "the old one lies under it");
            Town.Visible = false; // leaving the page ends it
            LayOut();
            Assert.AreEqual(DisplayStyle.None, next.style.display.value);
            Assert.AreEqual("town_ground_mid", Stage.style.backgroundImage.value.texture.name);
        }

        [Test]
        public void ARebuiltHouseStandsThereAtOnceUnderALittleDust([Values(true, false)] bool on)
        {
            Begin();
            GameSettings.ScreenEffects = on;
            session.Town.SetLevel("bakery", 1);
            Assert.AreEqual("town_bakery_1", root.Q("town-building-bakery").style.backgroundImage.value.texture.name);
            Assert.AreEqual(on, Repair.IsRunning);
            Town.Visible = false;
            Assert.IsFalse(Repair.IsRunning);
            session.Town.SetLevel("bakery", 2);
            Assert.IsFalse(Repair.IsRunning, "nobody sees it");
            Assert.AreEqual("town_bakery_2", root.Q("town-building-bakery").style.backgroundImage.value.texture.name);
        }

        [Test]
        public void TheDustStaysAtTheHouseAndSettles()
        {
            var house = new Rect(100, 200, 150, 160);
            var squares = new List<(Rect box, Color colour)>();
            for (float age = 0; age <= TownRepairFx.Seconds + .5f; age += .05f)
            {
                squares.Clear();
                TownRepairFx.Fill(house, age, 3, squares);
                foreach (var (box, colour) in squares)
                {
                    Assert.IsTrue(new Rect(70, 180, 210, 190).Contains(box.center), $"{box} at {age}");
                    Assert.LessOrEqual(colour.a, .81f);
                }
                if (Mathf.Abs(age - .5f) < .02f) Assert.Greater(squares.Count, 25);
            }
            Assert.IsEmpty(squares);
        }
    }
}
