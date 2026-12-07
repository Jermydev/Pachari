using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Checks the real gathering data against the pacing targets, assuming the player always
    /// runs the best unlocked action: about 30 days from level 1 to 99, split 1-40 ~1.25 days,
    /// 40-60 ~3.75 days, 60-80 ~8.75 days and 80-99 ~16.9 days.
    /// </summary>
    public class BalanceTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private const double Day = 86400;
        private const double Tolerance = 0.10;

        private static readonly (int from, int to, double days)[] Bands =
        {
            (1, 40, 1.25),
            (40, 60, 3.75),
            (60, 80, 8.75),
            (80, 99, 16.9),
        };

        private static readonly string[] GatheringSkills = { "mining", "woodcutting", "fishing", "herbalism", "hunting" };

        /// <summary>Seconds to go from one level to another, always using the fastest-XP unlocked action.</summary>
        private static double SecondsBetween(SkillDefinition skill, int fromLevel, int toLevel)
        {
            double seconds = 0;
            for (int level = fromLevel; level < toLevel; level++)
            {
                double bestRate = skill.Actions
                    .Where(a => a != null && a.RequiredLevel <= level)
                    .Max(a => a.Xp / (double)a.Duration);
                seconds += (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / bestRate;
            }
            return seconds;
        }

        [Test]
        public void GatheringSkillsHitTheLevelTimeTargets([ValueSource(nameof(GatheringSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            var skill = database.Get(skillId);
            Assert.IsNotNull(skill, skillId);

            foreach (var (from, to, days) in Bands)
            {
                double actualDays = SecondsBetween(skill, from, to) / Day;
                Assert.That(actualDays, Is.EqualTo(days).Within(days * Tolerance),
                    $"{skill.DisplayName} {from}-{to}: {actualDays:0.00} days, target {days} days");
            }
        }

        [Test]
        public void LevelOneTo99TakesAbout30Days([ValueSource(nameof(GatheringSkills))] string skillId)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            double days = SecondsBetween(database.Get(skillId), 1, 99) / Day;
            Assert.That(days, Is.EqualTo(30).Within(30 * 0.05), $"{skillId}: {days:0.00} days to 99");
        }

        [Test]
        public void FirstLevelUpComesQuickly()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            double seconds = SecondsBetween(database.Get("mining"), 1, 2);
            Assert.Less(seconds, 180, $"level 2 takes {seconds:0}s");
        }

        [Test]
        public void EachTierGivesMoreXpPerSecond()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            foreach (var skillId in GatheringSkills)
            {
                var rates = database.Get(skillId).Actions.OrderBy(a => a.RequiredLevel)
                    .Select(a => a.Xp / (double)a.Duration).ToArray();
                for (int i = 1; i < rates.Length; i++)
                    Assert.Greater(rates[i], rates[i - 1], $"{skillId} tier {i + 1}");
            }
        }
    }
}
