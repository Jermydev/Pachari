using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Mining must not earn far more gold than the other gathering skills at the same level.</summary>
    public class GemVeinTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        // What an action sells for in an hour: the item, what it finds as well and its by-products.
        private static double GoldPerHour(SkillAction a) =>
            (a.Quantity * (a.Item?.BaseValue ?? 0)
             + a.ChanceDrops.Sum(d => d.item.BaseValue * d.chancePercent / 100.0 * (d.Minimum + d.Maximum) / 2.0)
             + a.Byproducts.Sum(b => b.item.BaseValue * b.quantity)) * 3600 / a.Duration;

        private static double Best(SkillDatabase db, string skill, int level) =>
            db.Get(skill).Actions.Where(a => a != null && a.RequiredLevel <= level).Max(GoldPerHour);

        [Test]
        public void NoMiningActionPaysMoreThanOneAndAHalfTimesTheOtherGatheringSkills()
        {
            var db = Database();
            string[] others = { "woodcutting", "herbalism", "hunting" };
            foreach (var action in db.Get("mining").Actions)
            {
                int level = action.RequiredLevel;
                double mean = others.Average(s => Best(db, s, level));
                Assert.LessOrEqual(GoldPerHour(action), 1.5 * mean, $"{action.Id} at level {level}");
            }
        }

        [Test]
        public void EveryGemStillWorthSomethingAndJewelleryStaysWorthMoreThanItsGem()
        {
            var db = Database();
            foreach (var gem in new[] { "jade", "amethyst", "topaz", "sapphire", "emerald", "ruby", "diamond" })
            {
                var uncut = db.FindItem("uncut_" + gem);
                Assert.Greater(uncut.BaseValue, 0, gem);
                foreach (var piece in new[] { gem + "_ring", gem + "_necklace" })
                    if (db.FindItem(piece) is { } jewel) Assert.Greater(jewel.BaseValue, uncut.BaseValue, piece);
            }
        }
    }
}
