using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>"Action animations" is called "Combat animations" now. What a player chose before the new name still counts.</summary>
    public class CombatAnimationsSettingTests
    {
        private const string StoredSince = "pachari.settings.action-animations";

        [Test]
        public void AChoiceFromBeforeTheNewNameIsKept()
        {
            bool had = PlayerPrefs.HasKey(StoredSince);
            int before = PlayerPrefs.GetInt(StoredSince, 1);
            try
            {
                PlayerPrefs.SetInt(StoredSince, 0);
                Assert.IsFalse(GameSettings.ActionAnimations, "switched off long ago");
                GameSettings.ActionAnimations = true;
                Assert.AreEqual(1, PlayerPrefs.GetInt(StoredSince), "and stored in the same place");
                PlayerPrefs.DeleteKey(StoredSince);
                Assert.IsTrue(GameSettings.ActionAnimations, "on for a new player");
            }
            finally { if (had) PlayerPrefs.SetInt(StoredSince, before); else PlayerPrefs.DeleteKey(StoredSince); }
        }

        [Test]
        public void TheNewNameIsInTheSettingsTheSearchAndTheLanguages()
        {
            var root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Pachari/UI/MainScreen.uxml").CloneTree();
            var toggle = root.Q<Toggle>("settings-action-animation");
            Assert.AreEqual("Combat animations", toggle.label);
            StringAssert.Contains("Fighters", toggle.tooltip);
            Assert.AreEqual("Combat animations", GamePages.Find(GamePages.Setting + "settings-action-animation")?.Name);
            var row = PachariLocalizationContent.Rows.Single(r => r.Key == "settings.action_animations").Values;
            Assert.AreEqual("Combat animations", row[0]);
            Assert.AreEqual(PachariLocalizationContent.Languages.Length, row.Distinct().Count());
        }
    }
}
