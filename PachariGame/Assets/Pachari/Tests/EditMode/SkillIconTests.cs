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

        [TestCase("mining")]
        [TestCase("woodcutting")]
        [TestCase("fishing")]
        [TestCase("herbalism")]
        [TestCase("hunting")]
        public void GatheredItemsHaveCrispPixelIcons(string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase missing: run Pachari/Create Default Skills");
            var skill = database.Get(skillId);
            Assert.IsNotNull(skill, skillId);
            Assert.IsNotEmpty(skill.Actions);
            // A fishing water has no single item: everything its rods can catch must have an icon.
            var gathered = skill.Actions.SelectMany(action => action.CatchesFromTool
                ? action.RodTables.SelectMany(t => t.catches).Select(c => (action, c.item))
                : new[] { (action, action.Item) }).Distinct();
            foreach (var (action, item) in gathered)
            {
                Assert.IsNotNull(item, action.DisplayName);
                Assert.IsNotNull(item.Icon, $"{item.DisplayName} has no icon: run Art/Icons/build_icons.py, then Pachari/Create Gathering Actions");
                Assert.AreEqual(32, item.Icon.width, item.DisplayName);
                Assert.AreEqual(32, item.Icon.height, item.DisplayName);
                Assert.AreEqual(FilterMode.Point, item.Icon.filterMode, item.DisplayName);
            }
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
                Assert.AreEqual(32, item.Icon.width, item.DisplayName);
                Assert.AreEqual(32, item.Icon.height, item.DisplayName);
                Assert.AreEqual(FilterMode.Point, item.Icon.filterMode, item.DisplayName);
            }
        }
    }
}
