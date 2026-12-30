using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>What an achievement asks for can be read at a glance: two lines at most on its card.</summary>
    public class AchievementPageTests : PageTests
    {
        // In points of the page: a computer, the Steam Deck and a small computer (both with larger pages).
        private static readonly (float width, float height, float scale)[] Windows = { (1920, 1080, 1f), (1518, 949, .84f), (1600, 900, 1.2f) };

        private static int LinesOf(Label label)
        {
            float line = label.MeasureTextSize("X", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
            float all = label.MeasureTextSize(label.text, label.contentRect.width + 1, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined).y;
            return Mathf.RoundToInt(all / line);
        }

        [Test]
        public void EveryTextStandsOnTwoLinesAtMost()
        {
            var session = Play(30, false);
            Call("Bind", session);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            var wrong = new List<string>();
            foreach (var (width, height, scale) in Windows)
                foreach (int percent in GameSettings.TextPercents)
                {
                    string where = $"{width}x{height}, {percent}%";
                    PixelsPerPoint(scale);
                    typeof(VisualElement).GetMethod("SetSize", Hidden).Invoke(root.panel.visualTree, new object[] { new Vector2(width, height) });
                    TextAt(percent);
                    Call("OpenBoardTab", Enum.Parse(typeof(Pachari.UI.MainScreenController).GetNestedType("BoardTab", Hidden), "Achievements"));
                    for (int i = 0; i < 5; i++) Picture(100);
                    var cards = root.Query<Label>(className: "achievement-card__text").ToList();
                    Assert.AreEqual(AchievementCatalog.ShownTo(session.Achievements).Count, cards.Count, where);
                    Assert.Greater(cards[0].contentRect.width, 100, where);
                    wrong.AddRange(cards.Where(c => LinesOf(c) > 2).Select(c => $"{where}: {c.text}"));
                }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }
    }
}
