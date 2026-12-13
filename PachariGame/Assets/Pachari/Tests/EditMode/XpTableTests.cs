using NUnit.Framework;
using Pachari.Skills;

namespace Pachari.Tests
{
    public class XpTableTests
    {
        [Test]
        public void EveryLevelCostsMoreThanTheLast()
        {
            long previousCost = 0;
            for (int level = 2; level <= XpTable.MaxLevel; level++)
            {
                long cost = XpTable.XpForLevel(level) - XpTable.XpForLevel(level - 1);
                Assert.GreaterOrEqual(cost, previousCost, $"level {level}");
                previousCost = cost;
            }
        }

        [Test]
        public void LevelsStartAtOneAndMatchEveryThreshold()
        {
            for (int level = 1; level <= XpTable.MaxLevel; level++)
            {
                long xp = XpTable.XpForLevel(level);
                Assert.AreEqual(level, XpTable.LevelForXp(xp), $"at threshold of {level}");
                if (level > 1)
                    Assert.AreEqual(level - 1, XpTable.LevelForXp(xp - 1), $"just below {level}");
            }

            Assert.AreEqual(1, XpTable.LevelForXp(0));
            Assert.AreEqual(0, XpTable.XpForLevel(1));

            Assert.AreEqual((long)XpTable.BaseXp, XpTable.XpForLevel(2));
            Assert.AreEqual(1, XpTable.LevelForXp((long)XpTable.BaseXp - 1));
            Assert.AreEqual(2, XpTable.LevelForXp((long)XpTable.BaseXp));
        }

        [Test]
        public void LevelIsCappedAt99()
        {
            Assert.AreEqual(99, XpTable.MaxLevel);
            Assert.AreEqual(99, XpTable.LevelForXp(XpTable.MaxXp));
            Assert.AreEqual(99, XpTable.LevelForXp(long.MaxValue));
            Assert.AreEqual(1f, XpTable.ProgressInLevel(XpTable.MaxXp));
            Assert.AreEqual(0, XpTable.XpToNextLevel(XpTable.MaxXp));
        }

        [Test]
        public void PlayerSkillsKeepXpBetweenZeroAndMax()
        {
            var skills = new PlayerSkills();
            skills.AddXp("mining", XpTable.MaxXp * 2);
            Assert.AreEqual(XpTable.MaxXp, skills.GetXp("mining"), "XP stops at the level 99 cap");
            Assert.AreEqual(99, skills.GetLevel("mining"));

            skills.AddXp("cooking", 500);
            skills.AddXp("cooking", -100);
            Assert.AreEqual(500, skills.GetXp("cooking"), "negative XP is ignored");
        }

        [Test]
        public void PlayerSkillsRaiseLevelChangedEvent()
        {
            var skills = new PlayerSkills();
            int oldLevel = 0, newLevel = 0;
            skills.XpChanged += (_, o, n) => { oldLevel = o; newLevel = n; };
            skills.AddXp("fishing", XpTable.XpForLevel(2));
            Assert.AreEqual(1, oldLevel);
            Assert.AreEqual(2, newLevel);
        }

    }
}
