using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>"Larger text" in Settings reaches a text only when its size is a variable of UI/TextSizes.uss. Run Tools/text_sizes.py after adding or changing one.</summary>
    public class LargerTextTests : PageTests
    {
        private const string Folder = "Assets/Pachari/UI/", Table = "TextSizes.uss";


        private static IEnumerable<string> Sheets => Directory.GetFiles(Folder, "*.*ss").Where(f => f.EndsWith(".uss") || f.EndsWith(".tss")).Where(f => Path.GetFileName(f) != Table);

        [Test]
        public void EveryFontSizeFollowsTheSetting()
        {
            var plain = Sheets.SelectMany(f => File.ReadLines(f).Select((line, i) => (f, line, i)))
                .Where(l => Regex.IsMatch(l.line, @"font-size:\s*\d") && !l.line.Contains("/* stays */")).Select(l => $"{Path.GetFileName(l.f)}:{l.i + 1} {l.line.Trim()}");
            CollectionAssert.IsEmpty(plain, "run Tools/text_sizes.py");
        }

        [Test]
        public void TheTableHasEverySizeAtEveryStep()
        {
            var used = Sheets.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"var\(--text-(\d+)\)").Select(m => int.Parse(m.Groups[1].Value))).Distinct().OrderBy(s => s).ToList();
            Assert.Greater(used.Count, 10);
            string table = File.ReadAllText(Folder + Table);
            foreach (int percent in GameSettings.TextPercents)
            {
                GameSettings.TextPercent = percent;
                string name = percent == 100 ? ":root" : ".text-" + percent;
                string rule = Regex.Match(table, Regex.Escape(name) + @"\s*\{([^}]*)\}").Groups[1].Value;
                var sizes = Regex.Matches(rule, @"--text-(\d+):\s*([\d.]+)px").ToDictionary(m => int.Parse(m.Groups[1].Value), m => float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                CollectionAssert.AreEqual(used, sizes.Keys.OrderBy(s => s), $"{name}: run Tools/text_sizes.py");
                foreach (var (size, grown) in sizes) Assert.AreEqual(GameSettings.TextSize(size), grown, 0.051f, $"{size} at {percent}%");
            }
        }

        [Test]
        public void TheSettingReachesTheWholePanel()
        {
            var picker = root.Q<DropdownField>("settings-larger-text");
            var panel = root.panel.visualTree;
            for (int i = picker.choices.Count - 1; i >= 0; i--)
            {
                using (var change = ChangeEvent<string>.GetPooled(picker.value, picker.choices[i])) { picker.SetValueWithoutNotify(picker.choices[i]); change.target = picker; picker.SendEvent(change); }
                Assert.AreEqual(GameSettings.TextPercents[i], GameSettings.TextPercent);
                CollectionAssert.AreEqual(new[] { "text-" + GameSettings.TextPercents[i] }, panel.GetClasses().Where(c => c.StartsWith("text-")));
            }
        }

        [Test]
        public void AStepThatIsNoLongerThereIsTheNormalSize()
        {
            GameSettings.TextPercent = 133;
            Assert.AreEqual(100, GameSettings.TextPercent);
        }
    }
}
