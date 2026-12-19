using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The trading fee table only has steps that items really use.</summary>
    public class TradeFeeTableTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        [Test]
        public void EveryStepOfTheFeeTableIsUsedByAnItem()
        {
            var used = Database().AllItems.Select(i => i.Rarity).Where(r => !string.IsNullOrEmpty(r)).ToHashSet();
            used.Add("Common"); // what items with no rarity pay
            foreach (string step in TradeRules.FeeRarities)
                Assert.Contains(step, used.ToList(), $"nobody has the rarity {step}: a dead step in the table");
        }

        [Test]
        public void EveryRarityInUseHasItsFeeAndTheRestPayTheCommonFee()
        {
            var db = Database();
            foreach (var item in db.AllItems)
            {
                int fee = TradeRules.FeePercent(item);
                bool listed = TradeRules.FeeRarities.Contains(item.Rarity, System.StringComparer.OrdinalIgnoreCase);
                Assert.AreEqual(listed ? fee : 5, fee, item.Id);
                Assert.Greater(fee, 0, item.Id);
            }
            Assert.AreEqual(5, TradeRules.FeePercent(db.FindItem("copper_bar")));
            Assert.AreEqual(12, TradeRules.FeePercent(db.FindItem("pearl")));
        }
    }
}
