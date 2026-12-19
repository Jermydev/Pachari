using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    public class SkillIconTests
    {
        [Test]
        public void EverySkillHasACrispPixelIcon()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase missing: run Pachari/Create Default Skills");
            Assert.IsNotEmpty(database.Skills);
            foreach (var skill in database.Skills)
            {
                Assert.IsNotNull(skill.Icon, $"{skill.DisplayName} has no icon: run Art/Icons/build_icons.py, then Pachari/Create Default Skills");
                Assert.AreEqual(32, skill.Icon.width, skill.DisplayName);
                Assert.AreEqual(32, skill.Icon.height, skill.DisplayName);
                Assert.AreEqual(FilterMode.Point, skill.Icon.filterMode, skill.DisplayName);
            }
        }

        [TestCase("nav_camp.png")]
        [TestCase("nav_bank.png")]
        [TestCase("nav_quests.png")]
        [TestCase("nav_shop.png")]
        public void NavButtonsHaveCrispPixelIcons(string file)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Pachari/Art/Icons/" + file);
            Assert.IsNotNull(icon, $"{file} missing: run Art/Icons/build_icons.py");
            Assert.AreEqual(32, icon.width);
            Assert.AreEqual(32, icon.height);
            Assert.AreEqual(FilterMode.Point, icon.filterMode);
        }

        [Test]
        public void EveryItemHasACrispPixelIcon()
        {
            var guids = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Pachari/Data" });
            Assert.IsNotEmpty(guids);
            foreach (var guid in guids)
            {
                var item = AssetDatabase.LoadAssetAtPath<Pachari.Items.ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(item.Icon, $"{item.DisplayName} has no icon: run Art/Icons/build_icons.py");
                // Painted (AI made) icons are marked "smooth" in their .meta file: 256 px, bilinear, mipmaps.
                bool painted = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(item.Icon)).userData == "smooth";
                int size = painted ? 256 : 32;
                Assert.AreEqual(size, item.Icon.width, item.DisplayName);
                Assert.AreEqual(size, item.Icon.height, item.DisplayName);
                Assert.AreEqual(painted ? FilterMode.Bilinear : FilterMode.Point, item.Icon.filterMode, item.DisplayName);
            }
        }
    }
}
