using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The top bar on a phone: every button with its picture, name and number stands on the wood between the gold edges.</summary>
    public class PhoneBarTests : PageTests
    {
        private const float UpperEdge = 7f, LowerEdge = 9f; // the gold of header_bar.png as the phone draws it
        private const float CameraHole = 105f; // of 2340 pixels, as on a Galaxy S26 Ultra

        [TearDown]
        public void AComputerAgain() { Set("phoneLayout", false); Pachari.Game.PhoneWords.On = false; root.RemoveFromClassList("phone"); root.AddToClassList("computer"); }

        [Test]
        public void EverythingStandsInsideTheBar([Values(2340, 3120)] int width, [Values] bool numbers, [Values(100, 110, 120)] int size)
        {
            float height = 1080 * width / 2340f;
            float units = Mathf.Sqrt(width / 1920f * (height / 1080f)) * MainScreenController.PhonePanelScale(width, height) * size / 100f;
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = ((width - CameraHole * width / 2340f) / units, height / units);
            Play(60, true);
            root.Q("main-screen").style.display = DisplayStyle.Flex;
            root.Q("profile-screen").style.display = DisplayStyle.None;
            LayOut();
            // Only now: the screen looks at its new size, sees that this is a computer and would take it off again.
            Set("phoneLayout", true);
            root.AddToClassList("phone");
            root.RemoveFromClassList("computer");
            Call("BuildSkillList"); // no Combat button there
            var tiles = root.Q("header-nav").Children().ToList();
            Assert.AreEqual(8, tiles.Count);
            var texts = new[] { "12", "12", "1000/1000", "12", "9+", "12", "12", "59:59" };
            for (int i = 0; i < tiles.Count; i++)
            {
                var number = tiles[i].Q<Label>(className: "nav-tile__count");
                number.text = texts[i];
                number.style.display = numbers ? DisplayStyle.Flex : DisplayStyle.None;
                number.EnableInClassList("nav-tile__count--full", i == 2);
            }
            if (numbers) root.Q<Label>("gold-balance").text = "987,654";
            LayOut();

            var bar = root.Q("header").worldBound;
            Assert.LessOrEqual(bar.height, 68f, "height is scarce on a phone");
            var wood = Rect.MinMaxRect(bar.xMin, bar.yMin + UpperEdge, bar.xMax, bar.yMax - LowerEdge);
            var right = root.Q(className: "header__right").Children().Where(IsThere).ToList();
            var wrong = new List<string>();
            foreach (var tile in tiles)
            {
                var name = tile.Q<Label>(className: "nav-tile__name");
                var picture = tile.Q(className: "nav-tile__icon");
                if (tile.worldBound.height < bar.height - 1f) wrong.Add($"{name.text}: only {tile.worldBound.height} high for the finger");
                if (name.resolvedStyle.fontSize < 12f) wrong.Add($"{name.text}: its name is too small");
                if (name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > tile.worldBound.width + 1f) wrong.Add($"{name.text}: wider than its button");
                if (name.worldBound.yMin < picture.worldBound.yMax - 1f || name.worldBound.yMin > picture.worldBound.yMax + 4f) wrong.Add($"{name.text}: picture and name do not stand together");
                foreach (var part in new[] { name, picture, tile.Q(className: "nav-tile__count") }.Where(IsThere))
                {
                    var at = part.worldBound;
                    if (at.yMin < wood.yMin - 0.6f || at.yMax > wood.yMax + 0.6f || at.xMin < wood.xMin || at.xMax > wood.xMax) wrong.Add($"{name.text}: {part.GetClasses().Last()} at {at} is not inside {wood}");
                }
                // A number stands on the upper corner of the picture; the long ones of the bank and the Peddler stand in the place of the name, which they hide whole.
                if (tile.Q(className: "nav-tile__count") is { } count && IsThere(count) && count.worldBound.yMax > name.worldBound.yMin + 0.6f)
                {
                    float wide = name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                    if (count.worldBound.width < wide + 1f || count.worldBound.yMin > name.worldBound.yMin + 1f || count.worldBound.yMax < name.worldBound.yMax - 1f) wrong.Add($"{name.text}: its number {count.worldBound} covers a part of the name {name.worldBound}");
                    if (count.worldBound.yMin < picture.worldBound.yMax - 2f) wrong.Add($"{name.text}: its number covers the picture");
                }
                foreach (var other in right) if (other.worldBound.xMin < tile.worldBound.xMax - 1f) wrong.Add($"{name.text} lies under {other.name}");
            }
            foreach (var part in right)
                if (Mathf.Abs(part.worldBound.center.y - bar.center.y) > 1.5f || part.worldBound.xMax > bar.xMax) wrong.Add($"{part.name} at {part.worldBound} is off the middle line of {bar}");
            CollectionAssert.IsEmpty(wrong);
        }

        /// <summary>The longest lines of "Where it comes from" and "What it is for" there are, for a new player ("not yet") and an old one.</summary>
        [Test]
        public void NoWordOfAnItemsWayLeavesItsRow([Values(1, 99)] int level, [Values] bool larger)
        {
            float units = MainScreenController.PhonePanelScale(2340, 1080) * Mathf.Sqrt(2340 / 1920f);
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = ((2340 - CameraHole) / units, 1080 / units);
            var session = Play(level, true);
            LayOut();
            Set("phoneLayout", true);
            root.AddToClassList("phone");
            root.RemoveFromClassList("computer");
            root.EnableInClassList("larger-text", larger);
            Call("ShowItemInfo", database.FindItem("barnacled_chest"), false);
            var routes = database.AllItems.SelectMany(i => ItemRoutes.Sources(session, database, i).Concat(ItemRoutes.Uses(session, database, i)))
                .GroupBy(r => (r.Text, r.Note, r.Open)).Select(g => g.First()).ToList();
            var list = root.Q(className: "item-window__list") as ScrollView;
            list.Clear();
            foreach (var route in routes.OrderByDescending(r => (r.Note ?? "").Length).Take(60).Concat(routes.OrderByDescending(r => (r.Text ?? "").Length).Take(60))
                         .Concat(routes.OrderByDescending(r => (r.Text ?? "").Length + (r.Note ?? "").Length).Take(60)).Distinct()) list.Add((VisualElement)Call("RouteRow", route));
            LayOut();
            var wrong = new List<string>();
            foreach (var row in list.Children())
                foreach (var word in row.Query<Label>().ToList())
                {
                    var at = word.contentRect;
                    float high = word.MeasureTextSize(word.text, at.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                    float one = word.MeasureTextSize("X", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                    float middle = word.worldBound.center.y;
                    if (middle - high / 2f < row.worldBound.yMin - 0.6f || middle + high / 2f > row.worldBound.yMax + 0.6f || word.worldBound.xMax > row.worldBound.xMax + 0.6f) wrong.Add($"\"{word.text}\" is {high:0} high in a row of {row.worldBound.height:0}");
                    if (high > one * 2.5f) wrong.Add($"\"{word.text}\" has {high / one:0} lines");
                }
            Assert.Greater(list.childCount, 60);
            root.RemoveFromClassList("larger-text");
            CollectionAssert.IsEmpty(wrong);
        }

        private void LayOut() { for (int i = 0; i < 4; i++) root.panel.GetType().GetMethod("ValidateLayout").Invoke(root.panel, null); }

        private static bool IsThere(VisualElement e) => e.resolvedStyle.display != DisplayStyle.None && e.worldBound.width > 0f;
    }
}
