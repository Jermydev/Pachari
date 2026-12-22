using System;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>A name with &lt; or &gt; in it loses these marks, so it is never read as formatting (a "&lt;b&gt;" would make the header bold).</summary>
    public class PlainNameTests
    {
        private static SkillDatabase Database => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [TestCase("Finn", "Finn")]
        [TestCase("<b>Finn</b>", "bFinn/b")]
        [TestCase("<color=red>Ann", "color=redAnn")]
        [TestCase("a > b", "a b")]
        [TestCase("<>", "Rowan")]
        [TestCase("", "Rowan")]
        [TestCase(null, "Rowan")]
        public void TheNameLosesTheMarksThatReadAsFormatting(string typed, string shown) => Assert.AreEqual(shown, HeroNames.Plain(typed));

        [Test]
        public void AProfileKeepsOnlyThePlainName()
        {
            var session = GameSession.CreateNew(0, "<size=60>Big", DateTime.UtcNow, Database);
            Assert.AreEqual("size=60Big", session.ProfileName);
        }
    }
}
