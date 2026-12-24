using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>"Tutorials" in Settings: what opens by itself, and what closes when it is switched off.</summary>
    public class TutorialTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Key = "pachari.settings.help-opens";
        private bool had;
        private int before;
        private GameObject host;
        private MainScreenController screen;

        [SetUp]
        public void SetUp()
        {
            had = PlayerPrefs.HasKey(Key);
            before = PlayerPrefs.GetInt(Key);
            PlayerPrefs.DeleteKey(Key);
            host = new GameObject("screen");
            host.SetActive(false);
            screen = host.AddComponent<MainScreenController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
            if (had) PlayerPrefs.SetInt(Key, before); else PlayerPrefs.DeleteKey(Key);
        }

        private void Set(string name, object value) => typeof(MainScreenController).GetField(name, Hidden).SetValue(screen, value);
        private object Get(string name) => typeof(MainScreenController).GetField(name, Hidden).GetValue(screen);
        private void Switch(bool on) => typeof(MainScreenController).GetMethod("SetTutorials", Hidden).Invoke(screen, new object[] { on });

        [Test]
        public void TheyAreOnUntilSomebodySwitchesThemOff()
        {
            Assert.IsTrue(GameSettings.Tutorials);
            GameSettings.Tutorials = false;
            Assert.IsFalse(GameSettings.Tutorials);
        }

        [Test]
        public void SwitchingThemOffClosesTheOpenWindowAndTip()
        {
            var root = new VisualElement();
            var window = new VisualElement();
            var tip = new VisualElement();
            var frame = new VisualElement();
            root.Add(window);
            Set("helpWindow", window);
            Set("guideBox", tip);
            Set("guideFrame", frame);
            tip.style.display = frame.style.display = DisplayStyle.Flex;
            Switch(false);
            Assert.IsFalse(GameSettings.Tutorials);
            Assert.IsNull(window.parent);
            Assert.IsNull(Get("helpWindow"));
            Assert.AreEqual(DisplayStyle.None, tip.style.display.value);
            Assert.AreEqual(DisplayStyle.None, frame.style.display.value);
        }
    }
}
