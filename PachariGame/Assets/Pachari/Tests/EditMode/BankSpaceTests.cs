using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Bank space: 120 slots for everybody, and four steps of 20 more in each of eleven skills, 1,000 in all.</summary>
    public class BankSpaceTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New(long gold = 0, int level = 1)
        {
            var session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database);
            if (level > 1) foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            if (gold > 0) session.AddTestGold(gold);
            return session;
        }

        private GameSession Load(SaveData data) => GameSession.FromSave(0, data, database);
        private GameSession Reload(GameSession session) => Load(session.ToSaveData(DateTime.UtcNow));
        private ToolUpgrade[] Steps(string skill) => ToolUpgrades.ForSkill(database, skill).Where(u => u.IsBankSpace).OrderBy(u => u.Rank).ToArray();

        [Test]
        public void ElevenSkillsSellFourStepsAndAllOfThemMakeExactlyAThousandSlots()
        {
            var sellers = database.Skills.Where(s => Steps(s.Id).Length > 0).ToList();
            Assert.AreEqual(11, sellers.Count);
            Assert.IsEmpty(Steps("farming"));
            Assert.IsFalse(sellers.Any(s => s.Group == SkillGroup.Combat));
            foreach (var skill in sellers)
            {
                var steps = Steps(skill.Id);
                CollectionAssert.AreEqual(new[] { 20, 40, 60, 80 }, steps.Select(s => s.MadeFor).ToArray(), skill.Id);
                CollectionAssert.AreEqual(new[] { 7_500L, 40_000L, 150_000L, 750_000L }, steps.Select(s => s.GoldCost).ToArray(), skill.Id);
                Assert.IsTrue(steps.All(s => s.Materials.Count == 0 && s.EffectSummary == "+20 bank slots"));
            }
            Assert.AreEqual(120, BankSpace.StartSlots);
            Assert.AreEqual(1_000, BankSpace.MostSlots);

            var session = New(100_000_000, 99);
            foreach (var step in ToolUpgrades.All(database).Where(u => u.IsBankSpace)) Assert.IsTrue(session.BuyToolUpgrade(step.Id), step.Id);
            Assert.AreEqual(1_000, session.Inventory.Capacity);
            Assert.AreEqual(1_000, Reload(session).Inventory.Capacity);
            Assert.IsNull(BankSpace.CheapestFor(session, database));
        }

        [Test]
        public void AStepNeedsItsLevelItsGoldAndTheStepBefore()
        {
            var session = New(7_499, 1);
            string first = "up.mining.bank.1", second = "up.mining.bank.2";
            void Refused(string id, string why)
            {
                long gold = session.Gold;
                Assert.IsFalse(session.BuyToolUpgrade(id), why);
                Assert.AreEqual(gold, session.Gold, why);
            }
            int level = ToolUpgrades.Find(database, first).RequiredLevel;
            session.Skills.SetXp("mining", XpTable.XpForLevel(level));
            Refused(first, "one gold short");
            session.AddTestGold(1_000_000);
            session.Skills.SetXp("mining", XpTable.XpForLevel(level) - 1);
            Refused(first, "one level short");
            session.Skills.SetXp("mining", XpTable.XpForLevel(45));
            Refused(second, "the first step comes first");
            CollectionAssert.AreEqual(new[] { "Buy Bank Space I first" }, session.MissingFor(ToolUpgrades.Find(database, second)));
            Assert.AreEqual(120, session.Inventory.Capacity);

            long before = session.Gold;
            Assert.IsTrue(session.BuyToolUpgrade(first));
            Assert.AreEqual((before - 7_500, 140), (session.Gold, session.Inventory.Capacity), "the room is there at once");
            Refused(first, "only once");
            Assert.IsTrue(session.BuyToolUpgrade(second));
            Assert.AreEqual(160, session.Inventory.Capacity);
            Assert.AreEqual(160, Reload(Reload(session)).Inventory.Capacity);
        }

        [Test]
        public void OldSlotsAndTheBankClerkArePaidBackOnce()
        {
            var old = New(1_000).ToSaveData(DateTime.UtcNow);
            old.extraBankSlots = 2;
            old.toolUpgradeIds.Add("up.all.bank.1");
            old.toolUpgradeIds.Add("up.all.bank.2");
            old.pinnedGoals.Add(new PinnedGoal(GoalKind.BankSlots, "bank", 5).Save());

            var loaded = Load(old);
            Assert.AreEqual(1_000 + 500 + 530 + 2_000 + 200_000, loaded.Gold);
            Assert.AreEqual(120, loaded.Inventory.Capacity);
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("203,030 gold")));
            Assert.IsEmpty(loaded.Pins.Goals);
            Assert.AreEqual(New(1_000).Stats.Get(GameStats.GoldEarned), loaded.Stats.Get(GameStats.GoldEarned), "gold coming back is not earned");

            var again = Reload(loaded);
            Assert.AreEqual(loaded.Gold, again.Gold);
            Assert.IsEmpty(again.LoadNotes);
            Assert.AreEqual(again.Gold, Reload(again).Gold);
        }

        [Test]
        public void ADamagedSaveNeverGetsMoreThanAThousandSlotsOrMoreGoldThanWasSpent()
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            data.extraBankSlots = 140;
            long most = Load(data).Gold;
            data.extraBankSlots = 9_999;
            Assert.AreEqual(most, Load(data).Gold);
            data.extraBankSlots = -5;
            Assert.AreEqual(0, Load(data).Gold);
            for (int i = 0; i < 3; i++)
                foreach (var step in ToolUpgrades.All(database).Where(u => u.IsBankSpace)) data.toolUpgradeIds.Add(step.Id);
            data.toolUpgradeIds.Add("up.farming.bank.1");
            data.toolUpgradeIds.Add("up.mining.bank.5");
            Assert.AreEqual(1_000, Load(data).Inventory.Capacity);
        }

        [Test]
        public void ABankThatHoldsMoreKindsThanItHasSlotsLosesNothing()
        {
            var session = New(10_000);
            var items = database.AllItems.Where(i => !i.IsEquipment).Take(150).ToList();
            Assert.AreEqual(150, items.Count);
            foreach (var item in items) session.Inventory.Set(item.Id, 3);
            int kinds = session.Inventory.UsedSlots;
            var loaded = Reload(session);
            Assert.AreEqual((120, kinds), (loaded.Inventory.Capacity, loaded.Inventory.UsedSlots));
            Assert.IsTrue(items.All(i => loaded.Inventory.Count(i.Id) == 3));
            Assert.IsTrue(loaded.Inventory.Add(items[0].Id, 1), "what has a slot still stacks");
            loaded.Skills.SetXp("fishing", XpTable.XpForLevel(20));
            Assert.IsTrue(loaded.BuyToolUpgrade("up.fishing.bank.1"));
            Assert.AreEqual((140, kinds), (loaded.Inventory.Capacity, loaded.Inventory.UsedSlots));
        }

        [Test]
        public void MoreSpaceIsSuggestedOnlyWhenTheBankIsNearlyFull()
        {
            var session = New(30_000, 45);
            bool Hinted() => NextSteps.For(session, database).Any(s => s.Id == "bankspace");
            Assert.IsFalse(Hinted());
            Assert.IsFalse(GoldUses.For(session, database).Any(u => u.Buy is { IsBankSpace: true }));
            for (int i = 0; session.Inventory.UsedSlots < 102; i++) session.Inventory.Set("filler" + i, 1);
            Assert.AreEqual(7_500, BankSpace.CheapestFor(session, database).GoldCost);
            Assert.IsTrue(GoldUses.For(session, database)[0].Buy.IsBankSpace);
            session.Quests.Restore(Array.Empty<QuestProgressEntry>());
            Assert.IsTrue(Hinted());
        }
    }
}
