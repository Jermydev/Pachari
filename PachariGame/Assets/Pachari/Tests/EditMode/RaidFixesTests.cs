using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Raid supplies cost real work.</summary>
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
    }
}
