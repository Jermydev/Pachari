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
    }
}
