using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Raid supplies cost real work, and a group far above the boss is paid less.</summary>
    public class RaidFixesTests
    {
        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void EachRaidTakesEachPlayerAboutHalfAnHourOfWorkToSupply()
        {
            var effort = new ItemEffort(Database());
            foreach (var boss in RaidCatalog.Bosses.Append(RaidCatalog.Giant))
            {
                // Plain action times; gear makes the real time a little shorter, so 30 to 40 minutes in play.
                double minutes = boss.Supplies.Sum(s => effort.SecondsFor(s.ItemId) * s.PerPlayer) / 60;
                Assert.That(minutes, Is.InRange(36, 50), boss.Name);
            }
        }

        [Test]
        public void GoldAndXpFallSmoothlyForAPlayerFarAboveTheBossButNotBefore()
        {
            Assert.AreEqual(1, RaidRewards.LevelShare(30, 30), 1e-9);
            Assert.AreEqual(1, RaidRewards.LevelShare(40, 30), 1e-9, "ten levels above still pays in full");
            Assert.AreEqual(.25, RaidRewards.LevelShare(70, 30), 1e-9, "a quarter at forty above");
            Assert.AreEqual(.25, RaidRewards.LevelShare(99, 30), 1e-9, "and no less");
            double last = 1;
            for (int level = 40; level <= 70; level++)
            {
                double share = RaidRewards.LevelShare(level, 30);
                Assert.LessOrEqual(share, last + 1e-9, $"level {level}");
                Assert.Less(last - share, .1, $"level {level}: no jumps");
                last = share;
            }
        }

        [Test]
        public void AStrongGroupGetsLessGoldAndXpButTheSameShards()
        {
            var db = Database();
            var boss = RaidCatalog.Bosses[0];
            RaidResult Win(int level)
            {
                var result = new RaidResult { Boss = boss, Won = true };
                RaidRewards.Roll(result, 1, level, style => style == "melee" ? 1 : 0, db, new System.Random(3));
                return result;
            }
            var even = Win(boss.Level);
            var strong = Win(90);
            Assert.AreEqual(boss.Gold, even.Gold);
            Assert.AreEqual(boss.Gold * .25, strong.Gold, 1);
            Assert.Less(strong.Xp.Sum(x => x.xp), even.Xp.Sum(x => x.xp) * .3 + 1);
            Assert.AreEqual(even.Loot.Count, strong.Loot.Count);
            Assert.AreEqual(even.Loot.Sum(l => l.count), strong.Loot.Sum(l => l.count), "the shards stay");
        }
    }
}
