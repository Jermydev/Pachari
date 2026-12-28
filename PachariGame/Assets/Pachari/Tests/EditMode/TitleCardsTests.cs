using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The saves on the title screen have room for all their lines, with every size of text.</summary>
    public class TitleCardsTests : PageTests
    {
        private string folder;
        private GameManager game;
        private ProfileScreenController title;

        [SetUp]
        public void OpenTheTitle()
        {
            folder = Path.Combine(Path.GetTempPath(), "pachari title " + Guid.NewGuid().ToString("N"));
            game = screen.GetComponent<GameManager>();
            typeof(GameManager).GetProperty("Saves").SetValue(game, new SaveSystem(folder));
            title = screen.GetComponent<ProfileScreenController>();
            foreach (var (field, value) in new (string, object)[] { ("game", game), ("profileScreen", root.Q("profile-screen")), ("slotList", root.Q("slot-list")) })
                typeof(ProfileScreenController).GetField(field, Hidden).SetValue(title, value);
        }

        [TearDown]
        public void CloseTheTitle()
        {
            typeof(GameManager).GetProperty("Current").SetValue(game, null);
            typeof(GameManager).GetProperty("Saves").SetValue(game, null);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static string Words(VisualElement of) => string.Join("\n", of.Query<TextElement>().ToList().Select(t => t.text)).Replace("\u200B", "");

        [Test]
        public void EveryCardHasRoomForItsLines([Values(100, 110, 125, 140)] int text)
        {
            TextAt(text);
            var old = GameSession.CreateNew(0, "Leatherworker", DateTime.UtcNow, database);
            foreach (var skill in database.Skills) old.Skills.SetXp(skill.Id, Pachari.Skills.XpTable.XpForLevel(skill.Id == "leatherworking" ? 99 : 90));
            old.AddTestGold(12345678);
            game.Saves.Save(0, old.ToSaveData(DateTime.UtcNow));
            typeof(ProfileScreenController).GetMethod("Refresh", Hidden).Invoke(title, null); // a profile and two empty places
            Picture(50);
            Picture(50);
            Assert.That(Words(root.Q("slot-list")[0]), Does.Contain("Leatherworking · Lv 99").And.Contain("12,345,678 gold"), "the longest lines there are");
            Rect page = root.Q("profile-screen").worldBound;
            foreach (var card in root.Q("slot-list").Children())
            {
                VisualElement lines = card[0], buttons = card[1];
                Assert.LessOrEqual(lines.Children().Max(line => line.worldBound.yMax), buttons.Children().Min(button => button.worldBound.y) + .5f, "the last line ends above the buttons: " + Words(card));
                Assert.LessOrEqual(buttons.Children().Max(button => button.worldBound.yMax), card.worldBound.yMax);
                Assert.IsTrue(card.worldBound.x >= page.x && card.worldBound.xMax <= page.xMax && card.worldBound.yMax <= page.yMax, "in the window");
                foreach (var line in lines.Query<Label>().Where(l => l.ClassListContains("slot__line") || l.ClassListContains("slot__stats")).ToList())
                    Assert.LessOrEqual(line.MeasureTextSize(line.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, line.contentRect.width + 1f, "not cut off: " + line.text);
            }
        }
    }
}
