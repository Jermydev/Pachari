using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The "Best XP" mark: on the one open gathering card that gives this player the most XP per hour.</summary>
    public class BestXpTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New(string skill, int level)
        {
            var session = GameSession.CreateNew(0, "Best", DateTime.UtcNow, database);
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            return session;
        }

        [Test] public void ItIsTheOpenCardWithTheMostXpAndMovesUpWithTheLevel() => Cases.Run(this);
        private void ItIsTheOpenCardWithTheMostXpAndMovesUpWithTheLevel([Values("woodcutting", "mining", "herbalism", "hunting")] string skillId)
        {
            var skill = database.Get(skillId);
            string before = null;
            foreach (int level in new[] { 20, 40, 60, 80, 99 })
            {
                var session = New(skillId, level);
                var best = BestXp.For(session, skill);
                Assert.IsNotNull(best, $"{skillId} {level}");
                Assert.IsTrue(best.IsUnlocked(session.Skills));
                double rate = BestXp.PerHour(session, best);
                foreach (var other in skill.Actions.Where(a => a.IsUnlocked(session.Skills) && a.Ingredients.Count == 0 && session.Runner.HasTool(a)))
                    Assert.GreaterOrEqual(rate, BestXp.PerHour(session, other), other.Id);
                // The number in the tooltip is what the work really pays.
                long start = session.Skills.GetXp(skillId);
                if (level < 99)
                {
                    Assert.IsTrue(session.Runner.TryStart(best));
                    int rounds = session.Runner.Tick(session.Runner.DurationFor(best) * 20.5);
                    double paid = (session.Skills.GetXp(skillId) - start) / (rounds * session.Runner.DurationFor(best)) * 3600;
                    Assert.That(rate, Is.EqualTo(paid).Within(paid * .05), $"{skillId} {level}");
                }
                Assert.AreNotEqual(before, best.Id, "a new tier is better");
                before = best.Id;
            }
        }

        [Test]
        public void ForFishingItFollowsTheRodInTheHand()
        {
            var fishing = database.Get("fishing");
            var session = New("fishing", 60);
            Assert.IsNull(BestXp.For(session, fishing), "no rod, no fish");
            string last = null;
            foreach (var rod in fishing.EquipmentItems.Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit") && i.RequiredSkillLevel <= 60).OrderBy(i => i.ToolTier).Skip(1))
            {
                session.Inventory.Set(rod.Id, 1);
                Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, session.Inventory, 60), rod.Id);
                var best = BestXp.For(session, fishing);
                Assert.IsNotNull(best, rod.Id);
                Assert.LessOrEqual(best.RequiredToolTier, rod.ToolTier);
                last = best.Id;
            }
            Assert.AreNotEqual("fishing.creek", last, "a good rod makes a better water the best one");
        }

        [Test]
        public void NoMarkWhereThereIsNothingToCompare()
        {
            Assert.IsNull(BestXp.For(New("woodcutting", 1), database.Get("woodcutting")), "one card only");
            Assert.IsNull(BestXp.For(New("farming", 80), database.Get("farming")));
            Assert.IsNull(BestXp.For(New("smithing", 80), database.Get("smithing")));
            Assert.IsNull(BestXp.For(New("melee", 80), database.Get("melee")));
        }
    }
}
