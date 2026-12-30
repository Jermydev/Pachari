using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Leather and cloth armour get better from set to set as metal does, and stay lighter than metal.</summary>
    public class ArmourGuardTests
    {
        private static readonly int[] Levels = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private static string Family(string style) => style switch { "ranged" => "_leather_", "magic" => "_cloth_", _ => "_" };

        /// <summary>The crafted set of a style for a level: helmet, chest, legs and boots.</summary>
        private ItemDefinition[] Set(string style, int level)
        {
            var set = database.AllItems.Where(i => i.EquipmentSkillId == "defence" && ItemDefinition.IsBodyArmour(i.EquipmentSlot)
                && i.ArmourStyle == style && i.RequiredSkillLevel == level && i.Id.Contains(Family(style))).OrderBy(i => i.EquipmentSlot).ToArray();
            Assert.AreEqual(4, set.Length, $"{style} level {level}");
            return set;
        }

        private int Guard(string style, int level) => Set(style, level).Sum(i => i.CombatGuard);

        [Test]
        public void EverySetProtectsMoreThanTheOneBefore([Values("ranged", "magic")] string style)
        {
            for (int i = 1; i < Levels.Length; i++)
                Assert.Greater(Guard(style, Levels[i]), Guard(style, Levels[i - 1]), $"{style} level {Levels[i]}");
        }

        [Test]
        public void LaterSetsKeepTheirShareOfMetalGuard([Values("ranged", "magic")] string style)
        {
            double share = style == "ranged" ? .7 : .65;
            // Guard is in whole numbers, so the share is not exact.
            foreach (int level in Levels.Where(l => l >= 20))
                Assert.AreEqual(share, Guard(style, level) / (double)Guard("melee", level), .04, $"{style} level {level}");
        }

        [Test]
        public void MetalIsTheBestAtEveryLevelAndClothIsNeverAboveLeather()
        {
            foreach (int level in Levels)
            {
                ItemDefinition[] metal = Set("melee", level), leather = Set("ranged", level), cloth = Set("magic", level);
                for (int i = 0; i < 4; i++)
                {
                    Assert.Less(leather[i].CombatGuard, metal[i].CombatGuard, leather[i].Id);
                    Assert.LessOrEqual(cloth[i].CombatGuard, leather[i].CombatGuard, cloth[i].Id);
                }
            }
            // The starter kits too.
            foreach (string piece in new[] { "helmet", "chest", "legs", "boots" })
            {
                int Kit(string style) => database.FindItem($"{style}_{piece}_kit").CombatGuard;
                Assert.Greater(Kit("melee"), Kit("ranged"), piece);
                Assert.LessOrEqual(Kit("magic"), Kit("ranged"), piece);
            }
        }

        [Test]
        public void TheFirstSets()
        {
            CollectionAssert.AreEqual(new[] { 5, 21, 37, 53 }, new[] { 1, 10, 20, 30 }.Select(l => Guard("ranged", l)));
            CollectionAssert.AreEqual(new[] { 9, 32, 52, 72 }, new[] { 1, 10, 20, 30 }.Select(l => Guard("melee", l)));
            CollectionAssert.AreEqual(new[] { 5, 17, 33, 49 }, new[] { 1, 10, 20, 30 }.Select(l => Guard("magic", l)));
        }

        [Test]
        public void DistanceHelpsLessThanBeforeAndLessAgainstStrongEnemies()
        {
            foreach (string style in new[] { "ranged", "magic" })
            {
                for (int level = 1; level <= 99; level++)
                {
                    // What it was until December 2026: 40% less, and from level 50 to 95 down to 20% (archers) and 30% (mages).
                    float before = UnityEngine.Mathf.Lerp(.6f, style == "ranged" ? .8f : .7f, UnityEngine.Mathf.InverseLerp(50, 95, level));
                    float now = ClassBalance.Taken(style, level);
                    Assert.Greater(now, before, $"{style} {level}");
                    Assert.Less(now, 1f, $"{style} {level}");
                    if (level > 1) Assert.GreaterOrEqual(now, ClassBalance.Taken(style, level - 1));
                }
            }
            Assert.AreEqual(.92f, ClassBalance.Taken("melee", 99), "the knight stands in the thick of it");
        }

        [Test] public void TheBestSetTakesNoticeablyLessFromAStrongEnemyThanTheOneBefore() => Cases.Run(this);
        private void TheBestSetTakesNoticeablyLessFromAStrongEnemyThanTheOneBefore([Values("melee", "ranged", "magic")] string style)
        {
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).Where(e => !e.IsBoss).OrderByDescending(e => e.AttackDamage).First();
            int Blow(int gear)
            {
                var session = GameSession.CreateNew(0, "Guard", System.DateTime.UtcNow, database);
                session.Skills.SetXp("defence", XpTable.XpForLevel(99));
                foreach (var piece in Set(style, gear))
                    Assert.IsTrue(session.Equipment.Restore(style, piece.EquipmentSlot, piece.Id, database, 99), piece.Id);
                return session.Combat.IncomingDamageFrom(enemy, style);
            }
            Assert.Less(Blow(95), Blow(90) * .97f);
            Assert.Less(Blow(90), Blow(70) * .9f);
        }
    }
}
