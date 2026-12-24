using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Pachari.Tests
{
    public class ReadableTextTests
    {
        [Test]
        public void NoTextOnTheMainScreensIsSmallerThanFourteenPixels()
        {
            var small = new List<string>();
            foreach (string sheet in new[] { "MainScreen.uss", "Records.uss", "Feel.uss", "WoodTheme.uss" })
            {
                string uss = Regex.Replace(File.ReadAllText(Path.Combine(Application.dataPath, "Pachari/UI", sheet)), @"/\*.*?\*/", "", RegexOptions.Singleline);
                foreach (Match rule in Regex.Matches(uss, @"([^{}]+)\{([^{}]*)\}"))
                {
                    var size = Regex.Match(rule.Groups[2].Value, @"font-size:\s*(?:var\(--text-)?(\d+)");
                    // The strip is the tiny window for playing beside other work: it has its own sizes.
                    if (size.Success && int.Parse(size.Groups[1].Value) < 14 && !rule.Groups[1].Value.Contains(".strip"))
                        small.Add($"{sheet}: {rule.Groups[1].Value.Trim()} {size.Groups[1].Value}px");
                }
            }
            Assert.IsEmpty(small, string.Join("\n", small));
        }
    }
}
