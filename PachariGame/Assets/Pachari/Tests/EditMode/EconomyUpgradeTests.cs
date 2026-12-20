using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The shop's gold upgrades beyond the tool ranks, and the bank slots sold for gold.</summary>
    public class EconomyUpgradeTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private GameSession NewSession(long gold = 0, string skill = null, int level = 1)
        {
            var session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database);
            if (skill != null) session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            if (gold > 0) session.AddTestGold(gold);
            return session;
        }

        private GameSession Reload(GameSession session) => GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database);

        private void BuyAll(GameSession session, string skill)
        {
            foreach (var upgrade in ToolUpgrades.ForSkill(database, skill))
            {
                foreach (var cost in upgrade.Materials) session.Inventory.Set(cost.ItemId, cost.Count);
                Assert.IsTrue(session.BuyToolUpgrade(upgrade.Id), upgrade.Id + ": " + string.Join(", ", session.MissingFor(upgrade)));
            }
        }

        [Test]
        public void EverySkillHasAboutAScoreOfUpgradesFromLevelOneUp()
        {
            Assert.AreEqual(16, database.Skills.Count);
            foreach (var skill in database.Skills)
            {
                var list = ToolUpgrades.ForSkill(database, skill.Id);
                Assert.That(list.Count, Is.InRange(12, 18), skill.Id);
                Assert.AreEqual(1, list[0].RequiredLevel, skill.Id);
                Assert.That(list[0].GoldCost, Is.InRange(50, 500), $"{skill.Id}: the first gold has a use in the first minutes");
                CollectionAssert.IsOrdered(list.Select(u => u.RequiredLevel));
                Assert.GreaterOrEqual(list[list.Count - 1].RequiredLevel, 90, skill.Id);
                Assert.GreaterOrEqual(list.SelectMany(u => u.Effects).Select(e => e.kind).Distinct().Count(), 3, $"{skill.Id}: several kinds");
                Assert.IsTrue(list.All(u => !string.IsNullOrWhiteSpace(u.EffectSummary)));
            }
            var all = ToolUpgrades.All(database);
            Assert.AreEqual(all.Count, all.Select(u => u.Id).Distinct().Count());
            foreach (var upgrade in all.Where(u => u.PreviousId != null))
            {
                var before = ToolUpgrades.Find(database, upgrade.PreviousId);
                Assert.IsNotNull(before, upgrade.Id);
                Assert.Less(before.GoldCost, upgrade.GoldCost, upgrade.Id);
            }
            foreach (var skill in database.Skills)
            {
                var dear = ToolUpgrades.ForSkill(database, skill.Id).Where(u => u.IsDear).ToList();
                Assert.GreaterOrEqual(dear.Count, 3, skill.Id);
                Assert.That(dear.Min(u => u.GoldCost), Is.InRange(200_000, 10_000_000), skill.Id);
                Assert.That(dear.Max(u => u.GoldCost), Is.InRange(12_000_000, 40_000_000), skill.Id);
            }
            Assert.IsTrue(ToolUpgrades.ForSkill(database, SkillUpgradeCatalog.Everything).Any(u => u.GoldCost >= 20_000_000), "something for the richest");
        }

        [Test]
        public void CombatUpgradesAreComfortAndNeverPower()
        {
            var comfort = new[] { UpgradeKind.Respawn, UpgradeKind.EnemyGold, UpgradeKind.EnemyLoot, UpgradeKind.PotionLimit, UpgradeKind.PotionSave };
            foreach (string id in CombatSkills.Ids)
                foreach (var effect in ToolUpgrades.ForSkill(database, id).SelectMany(u => u.Effects))
                    CollectionAssert.Contains(comfort, effect.kind, id);
            var session = NewSession(500_000_000);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
            session.Combat.StartAreaCombat(database.CombatAreas[0], database.CombatAreas[0].Enemies[0], "melee");
            int damage = session.Combat.PlayerDamage(), health = session.Combat.PlayerMaximumHealth, block = session.Combat.BlockChancePercent;
            int potion = session.Combat.AutoPotionPercent;
            foreach (string id in CombatSkills.Ids) BuyAll(session, id);
            Assert.AreEqual((damage, health, block), (session.Combat.PlayerDamage(), session.Combat.PlayerMaximumHealth, session.Combat.BlockChancePercent));
            Assert.AreEqual(0, session.ExtraActionSpeedBonusPercent("melee"));
            Assert.AreEqual(potion + 18, session.Combat.AutoPotionPercent);
            session.Tools.PotionLimitLess = 6;
            Assert.AreEqual(potion + 12, Reload(session).Combat.AutoPotionPercent, "the player's own setting is kept");
            session.Tools.PotionLimitLess = 99;
            Assert.AreEqual(potion, session.Combat.AutoPotionPercent, "never lower than without the belt");
            Assert.That(session.Combat.RespawnDelaySeconds, Is.EqualTo(CombatManager.EnemyRespawnDelaySeconds - .7f).Within(.001f));
            Assert.AreEqual(16, session.Tools.EnemyGoldFor("melee"));
        }

        // Runs an action for many rounds with and without every upgrade of its skill.
        private (GameSession plain, GameSession lucky, SkillAction action, long rounds) Compare(string actionId, long rounds)
        {
            var action = database.FindAction(actionId);
            Assert.IsNotNull(action, actionId);
            GameSession Run(bool upgrades)
            {
                var session = NewSession(100_000_000, action.Skill.Id, 99);
                if (upgrades) BuyAll(session, action.Skill.Id);
                foreach (var input in action.Ingredients) session.Inventory.Set(input.item.Id, rounds * input.quantity);
                session.Runner.Random = new Random(7);
                Assert.IsTrue(session.Runner.TryStart(action), actionId);
                session.Runner.Tick(session.Runner.CurrentDuration * rounds * 1.5 + .001);
                session.Runner.Stop();
                return session;
            }
            return (Run(false), Run(true), action, rounds);
        }

        [Test]
        public void SavingMaterialsMakesMoreFromTheSameBankAndUsesItAllUp()
        {
            var (plain, lucky, action, rounds) = Compare("smithing.iron_bar", 20_000);
            foreach (var input in action.Ingredients)
            {
                Assert.Less(plain.Inventory.Count(input.item.Id), input.quantity);
                Assert.Less(lucky.Inventory.Count(input.item.Id), input.quantity, "the freed materials are used as well, also in one long time away");
            }
            double ratio = lucky.Inventory.Count(action.Item.Id) / (double)plain.Inventory.Count(action.Item.Id);
            // 14% of rounds free = 1/0.86 more rounds; 12% doubles and 4% yield on top of Mastery's 5%.
            Assert.That(ratio, Is.EqualTo(1 / .86 * (1.09 + .12) / 1.05).Within(.03));
        }

        [Test]
        public void GemsTurnUpWhileMiningOnlyWithTheLantern()
        {
            string action = database.Get("mining").Actions.First(a => a.RequiredLevel == 1).Id;
            var (plain, lucky, done, rounds) = Compare(action, 20_000);
            string gem = ActionRunner.GemFor(1);
            Assert.IsNotNull(database.FindItem(ActionRunner.GemFor(99)));
            Assert.AreEqual(0, plain.Inventory.Count(gem));
            double percent = lucky.Inventory.Count(gem) / (rounds * 1.5) * 100;
            Assert.That(percent, Is.EqualTo(2.5).Within(.4));
        }

        [Test]
        public void FarmersGetBiggerAndSometimesDoubleHarvests()
        {
            var session = NewSession(100_000_000, "farming", 99);
            var crop = session.Farming.Crops[0];
            long plainGrowth = session.Farming.GrowthTicks(crop);
            BuyAll(session, "farming");
            Assert.Less(session.Farming.GrowthTicks(crop), plainGrowth);
            var start = DateTime.UtcNow;
            session.Inventory.Set(crop.SeedItem.Id, 5);
            session.Farming.Random = new Random(3);
            long got = 0;
            session.Farming.Harvested += (_, n) => got += n;
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, start));
            session.Farming.Tick(start.AddDays(60));
            long rounds = session.Statistics.ForSkill("farming").ActionsCompleted;
            Assert.That(got / (double)(rounds * crop.HarvestQuantity), Is.EqualTo(1.27 + .12).Within(.04));
        }

        [Test]
        public void UpgradesForEverythingAskForATotalLevelAndHelpEachKind()
        {
            var session = NewSession(400_000_000);
            var first = ToolUpgrades.ForSkill(database, SkillUpgradeCatalog.Everything)[0];
            Assert.IsFalse(session.BuyToolUpgrade(first.Id), "a new player's total level is 16");
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            int gather = session.ExtraActionSpeedBonusPercent("mining"), craft = session.ExtraActionSpeedBonusPercent("smithing");
            BuyAll(session, SkillUpgradeCatalog.Everything);
            Assert.AreEqual(gather + 3, session.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(craft + 3, session.ExtraActionSpeedBonusPercent("smithing"));
            Assert.AreEqual(0, session.ExtraActionSpeedBonusPercent("ranged"));
            Assert.AreEqual(30, Reload(session).Tools.SharedSum(UpgradeKind.BankPrice));
            Assert.AreEqual(BankSpace.PriceOfSlot(0) * 70 / 100, session.BankSlotPrice(1));
        }

        [Test]
        public void PricesFollowWhatTheSkillEarns()
        {
            // The earnings table behind the prices stays within a factor of two of what the best work of the level sells for.
            foreach (string id in new[] { "mining", "woodcutting", "fishing", "herbalism", "hunting" })
                foreach (int level in new[] { 10, 30, 50, 70, 90 })
                {
                    double real = UpgradeBuyer.Gathering(database.Get(id), level).Max(w => w.Gold / w.OwnSeconds) * 3600;
                    Assert.That(SkillUpgradeCatalog.EarningsPerHour(id, level) / real, Is.InRange(.5, 2), $"{id} at level {level}: {real:0} gold an hour");
                }
            foreach (var upgrade in ToolUpgrades.All(database).Where(u => u.Id.StartsWith("up.") && !u.IsForEverything && !u.IsDear))
            {
                double hours = upgrade.GoldCost / SkillUpgradeCatalog.EarningsPerHour(upgrade.SkillId, upgrade.RequiredLevel);
                if (upgrade.RequiredLevel >= 80) Assert.That(hours, Is.InRange(14, 21), upgrade.Id);
                else Assert.That(hours, Is.LessThan(15), upgrade.Id);
            }
        }

        // ---- Bank space ----

        [Test]
        public void OnlyABigSumForBankSlotsTakesASecondClickOnTheSameButton()
        {
            Assert.IsFalse(BankSpace.AsksFirst(BankSpace.PriceOfSlot(0), "bank", null), "cheap slots take one click");
            Assert.IsFalse(BankSpace.AsksFirst(99_999, "bank", null));
            Assert.IsTrue(BankSpace.AsksFirst(100_000, "bank", null));
            Assert.IsTrue(BankSpace.AsksFirst(4_000_000, "bank", "shop1"), "another button was asked about");
            Assert.IsFalse(BankSpace.AsksFirst(4_000_000, "bank", "bank"), "the second click");
        }

        [Test]
        public void EachBankSlotCostsMoreThanTheLastUpToTwoHundredSlots()
        {
            Assert.AreEqual(500, BankSpace.PriceOfSlot(0));
            Assert.AreEqual(4_000_000, BankSpace.PriceOfSlot(BankSpace.MostExtra - 1));
            for (int i = 1; i < BankSpace.MostExtra; i++) Assert.Greater(BankSpace.PriceOfSlot(i), BankSpace.PriceOfSlot(i - 1), $"slot {i + 1}");
            var session = NewSession(499);
            Assert.IsFalse(session.BuyBankSlots(1));
            Assert.AreEqual((499L, 60), (session.Gold, session.Inventory.Capacity), "nothing changes without the gold");
            session.AddTestGold(1_000_000_000);
            long before = session.Gold, price = session.BankSlotPrice(10);
            Assert.IsTrue(session.BuyBankSlots(10));
            Assert.AreEqual((before - price, 70), (session.Gold, session.Inventory.Capacity));
            Assert.IsTrue(session.BuyBankSlots(130));
            Assert.AreEqual(200, session.Inventory.Capacity);
            Assert.IsFalse(session.BuyBankSlots(1), "200 is the most");
        }

        [Test]
        public void BoughtSlotsAreKeptAndHoldItemsAndOldSavesHaveSixty()
        {
            var session = NewSession(1_000_000);
            for (int i = 0; !session.Inventory.IsFull; i++) session.Inventory.Set("filler" + i, 1);
            Assert.IsFalse(session.Inventory.CanAdd("oak_logs"));
            Assert.IsTrue(session.BuyBankSlots(2));
            Assert.IsTrue(session.Inventory.Add("oak_logs", 5));
            Assert.IsFalse(session.Inventory.IsFull);
            var loaded = Reload(session);
            Assert.AreEqual(62, loaded.Inventory.Capacity);
            Assert.AreEqual(61, loaded.Inventory.UsedSlots);
            var old = session.ToSaveData(DateTime.UtcNow);
            old.extraBankSlots = 0;
            Assert.AreEqual(60, GameSession.FromSave(0, old, database).Inventory.Capacity);
            old.extraBankSlots = 9999; // a damaged save never gives more than the shop sells
            Assert.AreEqual(200, GameSession.FromSave(0, old, database).Inventory.Capacity);
        }
    }
}
