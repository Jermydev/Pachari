using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The town page of a guest: the host's town with its name, what can be given there, and the way to the own town and back.</summary>
    public class HostTownPageTests : PageTests
    {
        private const string House = TownGiftTests.House;
        private TownGiftTests.Camp camp;
        private TownGiftTests.Player host, guest;
        private string item;
        private long count;

        private TownView Town => (TownView)Get("town");
        private VisualElement Window => root.Q("town-rebuild");
        private string Title => root.Q("town-view").Q(className: "town__header").Q<Label>(className: "detail__name").text;
        private Button Switch => root.Q<Button>("town-switch");
        private static bool Shown(VisualElement e) => e != null && e.style.display != DisplayStyle.None;

        private static void Click(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private void Begin()
        {
            camp = new TownGiftTests.Camp();
            host = TownGiftTests.NewHost(camp, out item, out count, out _);
            guest = TownGiftTests.NewPlayer(camp, 2);
            Call("Bind", guest.Session);
            Call("ListenToHostTown", guest.Sync);
            camp.Play(12);
            Call("ShowTown");
        }

        [TearDown]
        public void Quiet() { if (guest != null) Call("ListenToHostTown", new object[] { null }); }

        private VisualElement Row(string name) => Window.Query(className: "town-need").ToList().First(r => Shown(r) && r.Q<Label>(className: "town-need__name").text == name);
        private Button GiveIn(VisualElement row) => row.Q<Button>(className: "town-need__give");

        [Test]
        public void AGuestSeesTheHostsTownUnderTheHostsName()
        {
            Begin();
            Assert.AreEqual($"P1's town · level {host.Session.Town.TotalLevels}", Title);
            Town.Select(House); Call("RefreshTownRebuild");
            string name = database.FindItem(item).DisplayName;
            Assert.AreEqual($"0 / {count:N0}", Row(name).Q<Label>(className: "town-need__amount").text);
            StringAssert.Contains($"Guests can still give {TownState.MostFromGuests(new TownNeed(item, count)):N0}", Row(name).Q<Label>(className: "town-need__guests").text);
            StringAssert.Contains("Only P1 can pay", Row("Gold").Q<Label>(className: "town-need__guests").text);
            Assert.IsFalse(Shown(GiveIn(Row("Gold"))));

            guest.Session.Inventory.Add(item, 5);
            Call("RefreshTownRebuild");
            Assert.AreEqual("Give 5", GiveIn(Row(name)).text);
            Click(GiveIn(Row(name)));
            Assert.AreEqual("Giving…", GiveIn(Row(name)).text);
            Assert.AreEqual(5, guest.Session.Inventory.Count(item));
            camp.Play(5);
            Call("RefreshTownRebuild");
            Assert.AreEqual((0L, 5L), (guest.Session.Inventory.Count(item), host.Session.Town.Given(House, 1)));
            Assert.AreEqual($"5 / {count:N0}", Row(name).Q<Label>(className: "town-need__amount").text);
        }

        [Test]
        public void TheOwnTownIsOneClickAwayAndTheTownButtonLeadsBack()
        {
            Begin();
            Assert.IsTrue(Shown(Switch));
            Assert.AreEqual("Go to my town", Switch.text);
            Click(Switch);
            Assert.AreEqual($"Your town · level {guest.Session.Town.TotalLevels}", Title);
            Assert.AreEqual("Go to P1's town", Switch.text);
            camp.Play(12);
            StringAssert.StartsWith("Your town", Title);
            Town.Select(TownConditions.Hall); Call("RefreshTownRebuild");
            Assert.IsTrue(Shown(Window.Q(className: "town-rebuild__condition")), "their own hall waits for the story");
            Call("OpenTown");
            StringAssert.StartsWith("P1's town", Title);

            // The camp ends: the own town is back, also when the page is open.
            camp.Leave(guest);
            Assert.AreEqual($"Town · level {guest.Session.Town.TotalLevels}", Title);
            Assert.IsFalse(Shown(Switch));
        }

        [Test]
        public void ALinkToAnOwnBuildingShowsTheOwnTown()
        {
            Begin();
            Call("PreferOwnTown");
            StringAssert.StartsWith("Your town", Title);
        }

        [Test]
        public void TheHostReadsWhatGuestsGave()
        {
            var session = GameSession.CreateNew(0, "Host", DateTime.UtcNow, database);
            session.Town.SetLevel(TownConditions.Hall, 2);
            session.Town.SetLevel(House, 1);
            session.Town.GiveFromGuest(House, 1, 7);
            Call("Bind", session);
            Call("ShowTown");
            StringAssert.StartsWith("Town ·", Title);
            Town.Select(House); Call("RefreshTownRebuild");
            var need = session.Town.NextNeeds(House)[1];
            var row = Row(database.FindItem(need.ItemId).DisplayName);
            Assert.AreEqual($"From guests: 7 of up to {TownState.MostFromGuests(need):N0}", row.Q<Label>(className: "town-need__guests").text);
        }

        /// <summary>The host closes the camp while a gift is on its way: the page says so calmly until the two meet again.</summary>
        [Test]
        public void AGiftThatWaitsIsNamedInTheTown()
        {
            Begin();
            var line = root.Q<Label>("town-gifts");
            Assert.IsFalse(Shown(line));
            guest.Session.Inventory.Add(item, 5);
            camp.Lost = text => text.StartsWith("build:yours");
            guest.Sync.Give(guest.Need(item), 5);
            camp.Play(2);
            Assert.AreEqual(5, guest.Held(item));
            Call("RefreshGiftsOnTheWay");
            Assert.IsFalse(Shown(line), "the host is here, so it is a matter of seconds");
            camp.Leave(host);
            Call("RefreshGiftsOnTheWay");
            Assert.IsTrue(Shown(line));
            Assert.AreEqual($"On the way to P1's town: 5 {database.FindItem(item).DisplayName}. It gets there when you meet again.", line.text);
            StringAssert.StartsWith("Town ·", Title);
            // Also after the game was closed, and without any camp.
            guest.Save();
            var later = GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<Pachari.Save.SaveData>(guest.Disk), database);
            Call("Bind", later);
            Call("RefreshGiftsOnTheWay");
            Assert.IsTrue(Shown(line));
            Call("Bind", guest.Session);
            camp.Lost = _ => false;
            camp.Here.Insert(0, host);
            camp.Update();
            camp.Play(15);
            Call("RefreshGiftsOnTheWay");
            Assert.AreEqual((0L, 5L), (guest.Held(item), host.Session.Town.Given(House, 1)));
            Assert.IsFalse(Shown(line));
        }

        /// <summary>The box with the host's name has two or three rows, also with normal letters: the signs of high houses, which stand close to it, move down.</summary>
        [Test] public void NoSignTouchesTheBoxWithTheHostsName() => Cases.Run(this);
        private void NoSignTouchesTheBoxWithTheHostsName([Values(1UL, 8888888888888UL)] ulong hostId)
        {
            camp = new TownGiftTests.Camp();
            host = TownGiftTests.NewPlayer(camp, hostId);
            foreach (var building in TownCatalog.Buildings) host.Session.Town.SetLevel(building.Id, TownCatalog.MaxLevel);
            guest = TownGiftTests.NewPlayer(camp, 2);
            Call("Bind", guest.Session);
            Call("ListenToHostTown", guest.Sync);
            camp.Play(12);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            Call("ShowTown");
            var any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            foreach (bool own in new[] { false, true })
            {
                if (own) Click(Switch);
                foreach (int width in new[] { 1920, 1600 }) // the page is 1920 wide on every screen, and 1600 with the largest buttons: a small screen has fewer pixels for it
                    foreach (int screenWidth in new[] { 1280, 1920 })
                        foreach (int text in new[] { 100, 110, 125, 140 })
                        {
                            PixelsPerPoint((float)screenWidth / width);
                            typeof(VisualElement).GetMethod("SetSize", any).Invoke(root.panel.visualTree, new object[] { new UnityEngine.Vector2(width, width * 9 / 16) });
                            TextAt(text);
                            NoSignTouchesTheBox($"own town {own}, page {width}, screen {screenWidth}, text {text}");
                        }
            }
        }

        private void NoSignTouchesTheBox(string where)
        {
            for (int i = 0; i < 4; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null);
            var box = root.Q("town-view").Q(className: "town__header").worldBound;
            Assert.Greater(box.height, 40, "the name and its buttons");
            var signs = root.Q("town-tags").Children().Select(t => (t.Q<Label>().text, at: t.worldBound)).ToList();
            foreach (var (name, at) in signs)
            {
                Assert.IsFalse(at.Overlaps(new UnityEngine.Rect(box.x, box.y, box.width + 6, box.height + 6)), $"{where}: {name} at {at}, the box at {box}");
                Assert.IsFalse(signs.Any(s => s.text != name && s.at.Overlaps(at)), $"{where}: {name} lies on another sign");
            }
        }

        /// <summary>The name comes from another player: no styles, and never too long for the title.</summary>
        [Test]
        public void NamesFromOthersStayPlainAndShort()
        {
            var shorten = typeof(MainScreenController).GetMethod("ShortName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.AreEqual("bMia", shorten.Invoke(null, new object[] { "<b>Mia" }));
            Assert.AreEqual("Maximilian th…", shorten.Invoke(null, new object[] { "Maximilian the Great" }));
            Assert.AreEqual("", shorten.Invoke(null, new object[] { null }));
        }
    }
}
