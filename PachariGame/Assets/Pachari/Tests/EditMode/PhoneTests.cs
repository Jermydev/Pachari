using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>What the phone does differently: the size of everything, the words for a finger, and the slower drawing.</summary>
    public class PhoneTests
    {
        [TearDown]
        public void AComputerAgain() => PhoneWords.On = false;

        [TestCase(3120, 1440)] // Galaxy S26 Ultra
        [TestCase(2340, 1080)]
        [TestCase(1600, 720)]
        public void ThePhoneIsAlwaysAsManyUnitsHigh(int width, int height)
        {
            // What the panel does by itself with 1920x1080 and a match of one half.
            float panel = Mathf.Sqrt(width / 1920f * (height / 1080f));
            float units = height / (panel * MainScreenController.PhonePanelScale(width, height));
            Assert.AreEqual(MainScreenController.PhoneLayoutHeight, units, 0.5f);
        }

        [Test]
        public void ScreensWithoutASizeChangeNothing() => Assert.AreEqual(1f, MainScreenController.PhonePanelScale(0, 0));

        [Test]
        public void OnAComputerNoWordChanges()
        {
            const string text = "Click a card. Hover for odds.";
            Assert.AreSame(text, PhoneWords.For(text));
        }

        [TestCase("Click a building to see it.", "Tap a building to see it.")]
        [TestCase("Buy it with one click", "Buy it with one tap")]
        [TestCase("One reward per chest. Hover for odds.", "One reward per chest. Hold your finger on it for the odds.")]
        [TestCase("Bank full", "Bank full")]
        [TestCase("The clicker clicked", "The clicker tapped")]
        public void AFingerTaps(string text, string said)
        {
            PhoneWords.On = true;
            Assert.AreEqual(said, PhoneWords.For(text));
        }

        /// <summary>A new help card about the mouse needs its own words for the phone.</summary>
        [Test]
        public void NoHelpOnThePhoneSpeaksOfAMouse()
        {
            PhoneWords.On = true;
            foreach (var card in HelpBook.Pages.Where(p => p.Id != HelpBook.BesideWork).SelectMany(p => p.Cards))
                foreach (string word in new[] { "right click", "right tap", "Right tap", "drag", "mouse", "Point at", "Hover" })
                    StringAssert.DoesNotContain(word, PhoneWords.For(card.Text), card.Title);
        }

        /// <summary>The search leads only to settings that a phone shows.</summary>
        [TestCase("larger text")]
        [TestCase("keyboard")]
        [TestCase("fullscreen")]
        [TestCase("windows")]
        [TestCase("alt tab")]
        public void NothingLeadsToASettingThePhoneDoesNotHave(string words) =>
            CollectionAssert.IsEmpty(GamePages.All.Where(p => GamePages.IsHere(p, true) && $"{p.Name} {p.Words}".ToLowerInvariant().Contains(words)).Select(p => p.Name));

        /// <summary>The phone has no "Larger text", but the size of everything can be set there.</summary>
        [TestCase("font")]
        [TestCase("letters")]
        [TestCase("text size")]
        public void WhoLooksForLargerLettersFindsTheSizeOfEverything(string words)
        {
            var database = UnityEditor.AssetDatabase.LoadAssetAtPath<Pachari.Skills.SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var session = GameSession.CreateNew(0, "Search", System.DateTime.UtcNow, database);
            string First() => new EverythingSearch(session, database).Find(words).Groups.Where(g => g.group == SearchGroup.Pages).SelectMany(g => g.entries).FirstOrDefault()?.Id;
            PhoneWords.On = true;
            Assert.AreEqual("setting.settings-ui-scale", First());
            PhoneWords.On = false;
            if (words != "text size") Assert.AreEqual("setting.settings-larger-text", First(), "on a computer");
        }

        [TestCase(60, 30)]
        [TestCase(30, 30)]
        [TestCase(-1, 30)]
        public void AnUntouchedPhoneDrawsMoreSlowly(int usual, int calm) => Assert.AreEqual(calm, PhoneHost.FramesWhenCalm(usual));

        [Test]
        public void TheClockOfTheDeviceGoesOn()
        {
            int before = UpTime.Milliseconds;
            System.Threading.Thread.Sleep(40);
            Assert.Greater(unchecked(UpTime.Milliseconds - before), 0);
        }
    }
}
