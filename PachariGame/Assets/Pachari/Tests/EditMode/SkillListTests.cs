using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The list of skills beside every page: with thirteen of them it still fits, and nobody has to scroll to find the last one.</summary>
    public class SkillListTests : PageTests
    {
        private bool folded;

        [SetUp] public void Begin() => folded = GameSettings.SkillListCollapsed;

        [TearDown] public void PutBack() => GameSettings.SkillListCollapsed = folded;

        [Test]
        public void AllSkillsAreSeenWithoutScrollingOpenAndFolded()
        {
            Play(60, true);
            root.Q("profile-screen").style.display = DisplayStyle.None;
            Call("Select", database.Get("runecarving"));
            var list = root.Q<ScrollView>("skill-list");
            var setSize = typeof(VisualElement).GetMethod("SetSize", Hidden);
            foreach (var (size, larger) in new[] { (new Vector2(1920, 1080), 1f), (new Vector2(1600, 900), 1.2f), (new Vector2(1517, 948), 1.2f) })
                foreach (bool fold in new[] { false, true })
                {
                    PixelsPerPoint(larger);
                    setSize.Invoke(root.panel.visualTree, new object[] { size });
                    GameSettings.SkillListCollapsed = fold;
                    Call("ApplySkillListCollapsed");
                    for (int i = 0; i < 6; i++) Picture(300);
                    string where = $"{size.x}x{size.y}, {(fold ? "folded" : "open")}";
                    var rows = list.Query(className: "skill-row").ToList().Where(r => !r.ClassListContains("nav-tile") && r.worldBound.height > 0).ToList();
                    Assert.AreEqual(database.Skills.Count(s => s.Group != Skills.SkillGroup.Combat), rows.Count, where);
                    Assert.LessOrEqual(list.contentContainer.layout.height, list.contentViewport.layout.height + 1f, $"{where}: the list has to be scrolled");
                    Assert.LessOrEqual(rows.Max(r => r.worldBound.yMax), list.worldBound.yMax, where);
                    foreach (var name in rows.Select(r => r.Q<Label>(className: "skill-row__name")).Where(n => !fold))
                        Assert.LessOrEqual(name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, name.contentRect.width + 1.5f, $"{where}: {name.text} is cut off");
                }
        }
    }
}
