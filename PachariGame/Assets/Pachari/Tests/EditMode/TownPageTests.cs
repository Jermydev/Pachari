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

        [Test] public void NoNameCoversADoorOrAnotherName() => Cases.Run(this);
        [Case(1920, 1080, 100, 110, 125, 140)]
        [Case(1600, 900, 100, 110, 125, 140)] // 1366 x 768 with 120 %
        [Case(1516, 947, 100)] // 1280 x 800 with 120 %
        [Case(1170, 540, 100)] // a phone
        [Case(2560, 1080, 100)]
        private void NoNameCoversADoorOrAnotherName(int width, int height, params int[] texts)
        {
            Begin(width, height);
            root.EnableInClassList("computer", height >= 600);
            if (height < 600)
            {
                Set("phoneLayout", true);
                root.AddToClassList("phone");
                Call("RefreshBottomBarVisibility");
            }
            // The longest names there can be: a quest for every house, and every next level can be paid.
            Town.MarkQuests(TownCatalog.Buildings.ToDictionary(b => b.Id, _ => (QuestMark.Ready, "")));
            Town.MarkPayable(TownCatalog.Buildings.Select(b => b.Id).ToList());
            foreach (int text in texts)
            {
                TextAt(text);
                foreach (float pixels in height < 600 ? new[] { 1f } : new[] { 1f, 7f / 6f, 4f / 3f }) // screens of different sizes; the letters and so the box at the top come out a little higher or lower
                {
                    PixelsPerPoint(pixels);
                    LayOut();
                    NamesStandFree(height, text, $"text {text}, {pixels:0.00} pixels");
                }
            }
        }

        private void NamesStandFree(int height, int text, string where)
        {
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
                Assert.AreEqual(11, tags.Count, "ten buildings and the notice board");
                foreach (var tag in root.Q("town-tags").Children())
                {
                    if (tag.style.marginTop.keyword == StyleKeyword.Null) continue;
                    // The market makes room for the name of the notice board, and no more than it needs.
                    if (tag.name == "town-tag-market") Assert.Less(tag.worldBound.yMin - root.Q("town-tag-" + TownBoard.Id).worldBound.yMax, 7f, $"{levels}: {tag.name} has moved too far down");
                    else if (text == 100) Assert.Fail($"{levels}: {tag.name} has moved for the box by {tag.resolvedStyle.marginTop}, {tag.worldBound} and {head}");
                }
                var board = root.Q("town-board").worldBound;
                Assert.IsTrue(host.Contains(board.min) && host.Contains(board.max), $"{levels}: the notice board is cut off");
                if (height > 600) foreach (var tag in tags.Where(t => !t.name.StartsWith(TownBoard.Title))) Assert.IsFalse(tag.at.Overlaps(board), $"{levels}: {tag.name} at {tag.at} lies on the notice board at {board}");
                for (int i = 0; i < tags.Count; i++)
                {
                    var (name, at) = tags[i];
                    Assert.Greater(at.width, 60, name);
                    if (at.xMin < host.xMin || at.xMax > host.xMax || at.yMin < host.yMin) bad.Add($"{levels}: {name} is cut off");
                    var near = text == 100 ? head : new Rect(head.x, head.y, head.width + 6f, head.height + 6f); // some air, and not only no touch
                    if (at.Overlaps(near)) bad.Add($"{levels}: {name} lies under the box at the top ({at.yMin:0.0} and {head.yMax:0.0})");
                    for (int k = i + 1; k < tags.Count; k++) if (at.Overlaps(tags[k].at)) bad.Add($"{levels}: {name} and {tags[k].name}");
                    foreach (var house in layout.buildings.Where(_ => height > 600)) // on a phone a long name with a mark may touch the corner of a door
                    {
                        // The door itself: as wide as the path, and about as high as somebody who comes out.
                        float x = stage.x + house.door[0] * stage.width / layout.Width, y = stage.y + house.door[1] * stage.height / layout.Height, scale = stage.width / layout.Width;
                        if (at.Overlaps(new Rect(x - 24 * scale, y - 60 * scale, 48 * scale, 60 * scale))) bad.Add($"{levels}: {name} covers the door of {house.id}");
                    }
                }
            }
            Assert.IsEmpty(bad, where + ":\n" + string.Join("\n", bad));
        }

        [Test]
        public void TheGroundChangesWithTheTown()
        {
            Begin();
            GameSettings.ScreenEffects = false;
            string Ground() => Stage.resolvedStyle.backgroundImage.texture.name;
            Assert.AreEqual("town_ground_poor", Ground());
            Rebuild("5500000000");
            Assert.AreEqual("town_ground_1", Ground());
            Rebuild("5555000000");
            Assert.AreEqual("town_ground_mid", Ground());
            Rebuild("5555552000");
            Assert.AreEqual("town_ground_3", Ground());
            Rebuild("5555555540");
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
            Rebuild("5555000000");
            var next = root.Q("town-next-ground");
            Assert.AreEqual(DisplayStyle.Flex, next.style.display.value);
            Assert.AreEqual("town_ground_mid", next.resolvedStyle.backgroundImage.texture.name);
            Assert.AreEqual("town_ground_1", Stage.resolvedStyle.backgroundImage.texture.name, "the old one lies under it");
            Town.Visible = false; // leaving the page ends it
            LayOut();
            Assert.AreEqual(DisplayStyle.None, next.style.display.value);
            Assert.AreEqual("town_ground_mid", Stage.style.backgroundImage.value.texture.name);
        }

        // ---- the town level, the night and the eyes ----

        private TownEyes Eyes => (TownEyes)root.Q("town-eyes");
        private TownVeil Veil => (TownVeil)root.Q("town-veil");

        // What a scheduled look at the names does a moment later in the open game.
        private void ClearTheEyes()
        {
            LayOut();
            typeof(TownView).GetMethod("KeepEyesClear", Any).Invoke(Town, null);
        }

        [Test]
        public void TheNameDoesWhatTheBuildingDoes()
        {
            Begin(1920, 1080);
            LayOut();
            var outline = root.Q("town-outlines")[1];
            var card = root.Q("town-info");
            void Mouse<T>(VisualElement at) where T : PointerEventBase<T>, new()
            {
                using var evt = PointerEventBase<T>.GetPooled(new Event { type = EventType.MouseMove, mousePosition = at.worldBound.center });
                evt.target = at;
                at.SendEvent(evt);
            }
            foreach (var building in TownCatalog.Buildings)
            {
                var (house, tag) = (root.Q("town-building-" + building.Id), root.Q("town-tag-" + building.Id));
                Assert.AreEqual(tag, root.panel.Pick(tag.worldBound.center), building.Id + ": the mouse finds the name");
                Mouse<PointerEnterEvent>(house);
                var (lit, at, words) = (outline.style.backgroundImage.value.texture, outline.style.left.value, root.Q<Label>("town-info-name").text);
                Assert.IsNotNull(lit, building.Id);
                Assert.AreEqual(DisplayStyle.Flex, outline.style.display.value);
                Mouse<PointerLeaveEvent>(house);
                Assert.AreEqual(DisplayStyle.None, outline.style.display.value);
                Mouse<PointerEnterEvent>(tag);
                Assert.AreEqual(DisplayStyle.Flex, outline.style.display.value, building.Id + ": its name lights it up");
                Assert.AreEqual((lit, at, words), (outline.style.backgroundImage.value.texture, outline.style.left.value, root.Q<Label>("town-info-name").text));
                Assert.AreEqual(DisplayStyle.Flex, card.style.display.value);
                Assert.IsTrue(tag.ClassListContains("town-tag--active"));
                // From the name down to the house: the name is left last or first, the house stays lit.
                Mouse<PointerLeaveEvent>(tag);
                Mouse<PointerEnterEvent>(house);
                Assert.AreEqual(DisplayStyle.Flex, outline.style.display.value);
                Mouse<PointerLeaveEvent>(house);
                using (var click = ClickEvent.GetPooled())
                {
                    click.target = tag;
                    tag.SendEvent(click);
                }
                Assert.AreEqual(building.Id, Town.SelectedId, "a click on the name chooses the building");
                Town.Select(null);
            }
        }

        // ---- The notice board ----

        [Test]
        public void TheNoticeBoardStandsWhereTheGroundIsFree()
        {
            var layout = TownLayout.Parse(((TownArt)Get("townArt")).layout.text);
            var place = TownBoard.Place;
            foreach (var house in layout.buildings)
            {
                foreach (var level in house.levels)
                {
                    var body = level.Body(layout.Cell);
                    // The posts begin a little below the top of its box: nothing painted of a house lies behind them, and a line of grass shows between.
                    if (body.xMax > place.x && body.x < place.xMax && body.y < place.y) Assert.Less(body.yMax, place.y + place.height * .13f, $"{house.id} {level.level}");
                    else Assert.IsFalse(place.Overlaps(new Rect(body.x, body.y, body.width, body.height)), $"{house.id} {level.level}");
                }
                Assert.IsFalse(place.Overlaps(new Rect(house.door[0] - 24, house.door[1] - 60, 48, 60)), house.id);
            }
            foreach (var ground in layout.grounds)
                for (int i = 0; i + 1 < ground.lamps.Length; i += 2)
                    Assert.IsFalse(place.Overlaps(new Rect(ground.lamps[i] - 8, ground.lamps[i + 1] - 20, 16, 40)), $"{ground.name}: the light of the lantern at {ground.lamps[i]}");
            Assert.IsFalse(place.Overlaps(new Rect(1177, 520, 100, 115)), "the fire");
            Assert.IsFalse(place.Overlaps(new Rect(897, 430, 41, 34)), "the reading desk of the library");
        }

        [Test]
        public void TheNoticeBoardOpensTheContractsAndSaysHowTheyStand()
        {
            Begin();
            string Few() => root.Q("town-tag-" + TownBoard.Id).Q<Label>().text;
            var board = root.Q<Button>("town-board");
            Assert.IsNull(root.Q("town-garrick"), "the old card is gone");
            Call("RefreshNoticeBoard");
            StringAssert.Contains($"Needs level {Contracts.MinimumLevel}", Few());
            session.Skills.SetXp("melee", Pachari.Skills.XpTable.XpForLevel(40));
            session.Contracts.Look();
            Call("RefreshNoticeBoard");
            StringAssert.Contains("New contracts", Few());

            void Opens(Action click, string how)
            {
                click();
                Assert.IsTrue((bool)typeof(MainScreenController).GetProperty("IsContractsOpen", Hidden).GetValue(screen), how);
                Call("CloseFightWindow");
            }
            Opens(() => { using var submit = NavigationSubmitEvent.GetPooled(); submit.target = board; board.SendEvent(submit); }, "the board");
            var tag = root.Q("town-tag-" + TownBoard.Id);
            Opens(() => { using var click = ClickEvent.GetPooled(); click.target = tag; tag.SendEvent(click); }, "its name");
            Assert.IsNull(Town.SelectedId);

            var job = session.Contracts.Offered[0];
            session.Contracts.Take(job);
            StringAssert.Contains($"0 of {job.Goal:N0}", Few());
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = board; board.SendEvent(enter); }
            Assert.AreEqual("Notice Board", root.Q<Label>("town-info-name").text);
            StringAssert.Contains(session.Contracts.EnemyOf(job).DisplayName, root.Q<Label>("town-info-next").text);
            Assert.AreEqual(DisplayStyle.Flex, board.Q("town-board-outline").style.display.value, "it lights up");
            using (var leave = PointerLeaveEvent.GetPooled()) { leave.target = board; board.SendEvent(leave); }
            Assert.AreEqual(DisplayStyle.None, board.Q("town-board-outline").style.display.value);
            Assert.AreEqual(DisplayStyle.None, root.Q("town-info").style.display.value);
            // A building after it has its own card again.
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = root.Q("town-building-inn"); root.Q("town-building-inn").SendEvent(enter); }
            Assert.AreEqual("Inn", root.Q<Label>("town-info-name").text);
            foreach (string part in new[] { "town-info-state", "town-info-next", "town-info-bonus", "town-info-description" }) Assert.AreEqual(DisplayStyle.Flex, root.Q(part).style.display.value, part);

            for (int i = 0; i < job.Goal; i++) typeof(Contracts).GetMethod("Record", Any).Invoke(session.Contracts, new object[] { job.EnemyId });
            StringAssert.Contains("Contract done", Few());
        }

        [Test]
        public void TheTitleSaysTheTownLevel()
        {
            Begin();
            var title = root.Q(className: "town__header").Q<Label>(className: "detail__name");
            Assert.AreEqual("Town · level 1", title.text, "the inn stands from the beginning");
            Rebuild("3321000000");
            Assert.AreEqual("Town · level 9", title.text);
        }

        [Test] public void NobodyLooksOutFromUnderANameOrABox() => Cases.Run(this);
        [Case(1920, 1080)]
        [Case(1600, 900)]
        [Case(1516, 947)]
        private void NobodyLooksOutFromUnderANameOrABox(int width, int height)
        {
            Begin(width, height);
            GameSettings.ScreenEffects = false;
            foreach (string levels in new[] { "0000000000", "1111111111", "2222222222", "3333333333", "5555500000", "0000055555", "4444444440", "5555555555" })
            {
                Rebuild(levels);
                ClearTheEyes();
                int level = levels.Sum(c => c - '0');
                Assert.AreEqual(TownEyes.CountFor(level), Eyes.Watching.Count(), levels + ": there is room for all of them");
                var stage = Stage.worldBound;
                float scale = stage.width / 2508f;
                var over = root.Q("town-tags").Children().Append(root.Q(className: "town__header")).Append(root.Q("town-board")).Where(e => e.resolvedStyle.display != DisplayStyle.None).ToList();
                foreach (int place in Eyes.Watching)
                {
                    var box = TownEyes.Places[place].Box;
                    var at = new Rect(stage.x + box.x * scale, stage.y + box.y * scale, box.width * scale, box.height * scale);
                    foreach (var element in over) Assert.IsFalse(at.Overlaps(element.worldBound), $"{levels}: eyes at {TownEyes.Places[place].At} under {element.name} {string.Join(".", element.GetClasses())}");
                    Assert.GreaterOrEqual(at.yMin, root.Q("town-stage-host").worldBound.yMin - 1f);
                    Assert.LessOrEqual(at.yMax, root.Q("town-stage-host").worldBound.yMax + 1f);
                }
            }
        }

        [Test]
        public void TheEyesNextToARebuiltHouseClose()
        {
            Begin();
            GameSettings.ScreenEffects = true;
            bool motion = GameSettings.BackgroundMotion;
            GameSettings.BackgroundMotion = true;
            try
            {
                Rebuild("1111111111"); // the strange ones were the first to go
                Assert.IsFalse(Eyes.Watching.Any(p => TownEyes.Places[p].IsStrange));
                ClearTheEyes();
                var door = new Vector2(554, 1090);
                int near = Eyes.Watching.OrderBy(p => (TownEyes.Places[p].At - door).sqrMagnitude).First();
                int before = Eyes.Watching.Count();
                Assert.AreEqual(TownEyes.CountFor(10), before);
                for (int level = 2; level <= 5; level++) session.Town.SetLevel("apothecary", level);
                CollectionAssert.DoesNotContain(Eyes.Watching, near, "it closed for good");
                Assert.AreEqual(TownEyes.CountFor(14), Eyes.Watching.Count());
                for (int i = 0; i < 100; i++) Eyes.Tick(.05f);
                Assert.AreEqual(TownEyes.CountFor(14), Eyes.Watching.Count());
                GameSettings.ScreenEffects = false;
                var still = Eyes.Watching.ToList();
                typeof(TownEyes).GetMethod("Step", Any).Invoke(Eyes, null);
                CollectionAssert.IsSubsetOf(Eyes.Watching, still);
            }
            finally { GameSettings.BackgroundMotion = motion; }
        }

        [Test]
        public void TheTownLivesOnlyWhereSomebodySeesIt()
        {
            Begin();
            var life = (TownLife)root.Q("town-life");
            bool motion = GameSettings.BackgroundMotion;
            try
            {
                GameSettings.ScreenEffects = GameSettings.BackgroundMotion = true;
                life.Look();
                Assert.IsTrue(life.IsMoving);
                Assert.IsTrue(life.visible);
                foreach (Action<bool> setting in new Action<bool>[] { on => GameSettings.ScreenEffects = on, on => GameSettings.BackgroundMotion = on })
                {
                    setting(false);
                    life.Look();
                    Assert.IsFalse(life.IsMoving);
                    Assert.IsFalse(life.visible, "switched off means gone");
                    setting(true);
                    life.Look();
                    Assert.IsTrue(life.IsMoving);
                }
                Town.Visible = false;
                Assert.IsFalse(life.IsMoving, "another page is open");
                Town.Visible = true;
                Assert.IsTrue(life.IsMoving);
                // It never paints the night again.
                int painted = Veil.Painted;
                typeof(TownLife).GetMethod("Step", Any).Invoke(life, null);
                Assert.AreEqual(painted, Veil.Painted);
            }
            finally { GameSettings.BackgroundMotion = motion; }
        }

        [Test]
        public void WhatHangsOnAHouseSwingsOnlyWhereSomebodySeesIt()
        {
            Begin();
            bool motion = GameSettings.BackgroundMotion;
            try
            {
                GameSettings.ScreenEffects = GameSettings.BackgroundMotion = true;
                foreach (var building in TownCatalog.Buildings) session.Town.SetLevel(building.Id, 3);
                var house = root.Q("town-building-tavern");
                var life = house.Q<SceneLife>();
                Texture Living() => life.style.backgroundImage.value.renderTexture;
                void See()
                {
                    // Its mask is unpacked beside the game.
                    for (int i = 0; i < 100 && Living() == null; i++) { life.Look(); System.Threading.Thread.Sleep(10); }
                }
                See();
                if (Living() == null && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics card");
                StringAssert.StartsWith("town_tavern_3", Living().name);
                Assert.AreEqual(0f, house.style.unityBackgroundImageTintColor.value.a, "the still lantern is not seen under the one that swings");
                GameSettings.BackgroundMotion = false;
                life.Look();
                Assert.IsTrue(Living() == null && house.style.unityBackgroundImageTintColor.keyword == StyleKeyword.Null, "switched off means the still picture");
                GameSettings.BackgroundMotion = true;
                See();
                Assert.IsTrue(Living() != null);
                Town.Visible = false;
                Assert.IsTrue(Living() == null && !life.IsMoving, "another page is open: its memory is free");
            }
            finally { GameSettings.BackgroundMotion = motion; }
        }

        [Test]
        public void TheWindBlowsOnlyWhereSomebodySeesIt()
        {
            Begin();
            var wind = (SceneLife)root.Q("town-wind");
            Texture Living() => wind.style.backgroundImage.value.renderTexture;
            void See()
            {
                for (int i = 0; i < 300 && Living() == null; i++) { wind.Look(); System.Threading.Thread.Sleep(10); }
            }
            bool motion = GameSettings.BackgroundMotion;
            try
            {
                GameSettings.ScreenEffects = GameSettings.BackgroundMotion = true;
                See();
                if (Living() == null && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics card");
                StringAssert.StartsWith("town_ground_poor", Living().name);
                GameSettings.BackgroundMotion = false;
                wind.Look();
                Assert.IsTrue(Living() == null && !wind.visible, "switched off means the still picture");
                GameSettings.BackgroundMotion = true;
                See();
                Assert.IsTrue(Living() != null && wind.IsMoving);
                Town.Visible = false;
                Assert.IsTrue(Living() == null && !wind.IsMoving, "another page is open: its memory is free");
                Town.Visible = true;
                See();
                var before = Living();
                Assert.IsTrue(before != null);
                // Another ground: the old one goes, the new one lives.
                GameSettings.ScreenEffects = false;
                foreach (var building in TownCatalog.Buildings) session.Town.SetLevel(building.Id, 5);
                GameSettings.ScreenEffects = true;
                wind.Look();
                See();
                StringAssert.StartsWith("town_ground_rich", Living().name);
                Assert.IsTrue(before == null, "only one ground lives");
            }
            finally { GameSettings.BackgroundMotion = motion; }
        }

        [Test]
        public void TheNightIsPaintedOnlyWhenSomethingChanges()
        {
            Begin();
            GameSettings.ScreenEffects = false;
            session.Town.SetLevel("library", 1);
            int painted = Veil.Painted;
            Town.Select("library");
            Town.Select(null);
            LayOut();
            Assert.AreEqual(painted, Veil.Painted);
            session.Town.SetLevel("library", 2);
            Assert.AreEqual(painted + 1, Veil.Painted);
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
