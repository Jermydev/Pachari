using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The choice between two bonuses at some steps of Mastery: its rules, that both are worth the same, and how much it all shortens the way.</summary>
    public class MasteryChoiceTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New() => GameSession.CreateNew(0, "Choices", DateTime.UtcNow, database).WithoutPetLuck();
        private static void Level(GameSession session, string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));

        private static readonly string[] Skills = MasteryChoiceCatalog.All.Select(c => c.SkillId).Distinct().ToArray();

        [Test]
        public void EverySkillWithMasteryHasThreeChoicesAndFightingNone()
        {
            CollectionAssert.AreEquivalent(database.Skills.Where(s => s.Group != SkillGroup.Combat).Select(s => s.Id), Skills);
            foreach (string id in Skills)
            {
                var choices = MasteryChoiceCatalog.ForSkill(id).ToList();
                Assert.AreEqual(3, choices.Count, id);
                foreach (var choice in choices)
                {
                    Assert.IsNotNull(SkillMasteryCatalog.Find(database, choice.MilestoneId), choice.Id);
                    Assert.AreNotEqual(choice.First.Name, choice.Second.Name);
                    Assert.AreNotEqual(choice.First.Perk, choice.Second.Perk);
                    foreach (var option in new[] { choice.First, choice.Second }) Assert.IsNotEmpty(option.Text(id), choice.Id);
                }
            }
        }

        [Test]
        public void TheFirstPickIsFreeAndChangingCostsGold()
        {
            var session = New();
            var choice = MasteryChoiceCatalog.Find("mining", 2);
            Level(session, "mining", 19);
            Assert.IsFalse(session.Choices.Choose(choice, 1), "not earned");
            Assert.AreEqual(0, session.Choices.OpenCount);
            Level(session, "mining", 20);
            Assert.IsTrue(session.Choices.IsOpen(choice));
            Assert.AreEqual("mining", session.Choices.NextOpenSkill("fishing"));
            Assert.IsTrue(NextSteps.For(session, database).Any(s => s.Id == "mastery"));
            int speed = session.ExtraActionSpeedBonusPercent("mining"), more = session.ExtraYieldBonusPercent("mining");
            Assert.IsFalse(session.Choices.Choose(choice, 3));
            Assert.IsTrue(session.Choices.Choose(choice, 1));
            Assert.AreEqual(speed + 2, session.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(0, session.Choices.OpenCount);
            Assert.IsFalse(session.Choices.Choose(choice, 1), "that is the one already");

            Assert.IsFalse(session.Choices.Choose(choice, 2), "no gold");
            Assert.AreEqual(1, session.Choices.PickOf(choice));
            session.AddTestGold(choice.ChangeCost + 1);
            Assert.IsTrue(session.Choices.Choose(choice, 2));
            Assert.AreEqual(1, session.Gold);
            Assert.AreEqual(speed, session.ExtraActionSpeedBonusPercent("mining"), "the old one is gone");
            Assert.AreEqual(more + 5, session.ExtraYieldBonusPercent("mining"));
        }

        [Test]
        public void EveryChoiceWorksAndIsInTheBonusWindow()
        {
            foreach (string id in Skills)
                foreach (int pick in new[] { 1, 2 })
                {
                    var session = New();
                    Level(session, id, 86);
                    foreach (var choice in MasteryChoiceCatalog.ForSkill(id))
                    {
                        Assert.IsTrue(session.Choices.Choose(choice, pick));
                        var option = choice.Option(pick);
                        var luck = session.LuckFor(id);
                        int has = option.Perk switch
                        {
                            GearPerk.Speed => session.ExtraActionSpeedBonusPercent(id) - SkillMasteryCatalog.ForSkill(database, id).Sum(m => m.SpeedBonusPercent) - (id == "woodcutting" ? 3 : 0),
                            GearPerk.Yield => session.ExtraYieldBonusPercent(id) - SkillMasteryCatalog.ForSkill(database, id).Sum(m => m.YieldBonusPercent) - session.LevelGoals.Sum(id, GearPerk.Yield),
                            GearPerk.Xp => session.ExtraXpBonusPercent(id) - SkillMasteryCatalog.ForSkill(database, id).Sum(m => m.XpBonusPercent) - session.LevelGoals.Sum(id, GearPerk.Xp),
                            GearPerk.Save => luck.SavePercent, GearPerk.Again => luck.AgainPercent, GearPerk.Insight => id == "farming" && choice.Tier == 5 ? luck.InsightPercent - session.Choices.Sum(id, GearPerk.Insight) + option.Amount : luck.InsightPercent,
                            GearPerk.Double => luck.DoublePercent, _ => option.Amount,
                        };
                        Assert.AreEqual(option.Amount, has, $"{choice.Id} {option.Name}");
                        Assert.IsTrue(BonusOverview.For(session, database, id).Any(l => l.Kind == option.Perk && l.Parts.Any(p => p.source == "Mastery" && p.amount >= option.Amount)), $"{choice.Id} {option.Name} is listed");
                    }
                }
        }

        [Test]
        public void GoodTraderEarnsItsShareOfWhatWasGathered()
        {
            var session = New();
            Level(session, "mining", 60);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find("mining", 4), 2));
            var action = database.Get("mining").Actions.Where(a => a.RequiredLevel <= 55).OrderBy(a => a.RequiredLevel).Last();
            Assert.IsTrue(session.Runner.TryStart(action));
            session.Runner.Tick(session.Runner.DurationFor(action) * 2000.5);
            double worth = session.Inventory.Count(action.Item.Id) * (double)action.Item.BaseValue;
            Assert.Greater(worth, 0);
            Assert.That(session.Gold, Is.InRange(worth * .0295, worth * .0305));
        }

        [Test]
        public void ChoicesAreKeptAndDamagedOnesAreLeftOut()
        {
            var session = New();
            Level(session, "weaving", 60);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find("weaving", 2), 2));
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find("weaving", 4), 1));
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.masteryChoices.Add(new ItemCountEntry { id = "weaving.5", count = 1 }); // not earned
            data.masteryChoices.Add(new ItemCountEntry { id = "melee.2", count = 1 });
            data.masteryChoices.Add(new ItemCountEntry { id = "mining.2", count = 7 });
            var loaded = GameSession.FromSave(0, data, database);
            Assert.AreEqual(2, loaded.Choices.PickOf(MasteryChoiceCatalog.Find("weaving", 2)));
            Assert.AreEqual(1, loaded.Choices.PickOf(MasteryChoiceCatalog.Find("weaving", 4)));
            Assert.AreEqual(0, loaded.Choices.PickOf(MasteryChoiceCatalog.Find("weaving", 5)));
            Assert.AreEqual(2, loaded.ToSaveData(DateTime.UtcNow).masteryChoices.Count);
            Assert.AreEqual(session.ExtraXpBonusPercent("weaving"), loaded.ExtraXpBonusPercent("weaving"));
            data.masteryChoices = null;
            Assert.AreEqual(2, GameSession.FromSave(0, data, database).Choices.OpenCount);
        }

        // ---- Measured: how much XP and how many things an hour gives ----

        /// <summary>A player of this level who bought every upgrade of the skill up to it, with nothing worn.</summary>
        private GameSession Normal(string skillId, int level)
        {
            var session = New();
            foreach (var skill in database.Skills) Level(session, skill.Id, level);
            foreach (var upgrade in ToolUpgrades.ForSkill(database, skillId).Where(u => u.RequiredLevel <= level && !u.IsBankSpace)) session.Tools.Grant(upgrade, database);
            return session;
        }

        /// <summary>What one option, or everything in <paramref name="with"/>, makes of an hour. Materials count with the time they take.</summary>
        private (double xp, double goods) PerHour(GameSession session, string skillId, int level, IEnumerable<(GearPerk perk, int amount)> with, bool materialsFromTheBank = false)
        {
            int Add(GearPerk perk) => with.Where(w => w.perk == perk).Sum(w => w.amount);
            // What the session has already without goals and choices.
            int Old(GearPerk perk) => session.LevelGoals.Sum(skillId, perk) + session.Choices.Sum(skillId, perk);
            var luck = session.LuckFor(skillId);
            double xpBonus = 1 + (session.ExtraXpBonusPercent(skillId) - Old(GearPerk.Xp) + Add(GearPerk.Xp)) / 100.0;
            double speed = 1 - (session.ExtraActionSpeedBonusPercent(skillId) - Old(GearPerk.Speed) + Add(GearPerk.Speed)) / 100.0;
            double yield = 1 + (session.ExtraYieldBonusPercent(skillId) - Old(GearPerk.Yield) + Add(GearPerk.Yield)) / 100.0;
            double save = (luck.SavePercent - Old(GearPerk.Save) + Add(GearPerk.Save)) / 100.0, twice = (luck.DoublePercent - Old(GearPerk.Double) + Add(GearPerk.Double)) / 100.0;
            double again = (luck.AgainPercent - Old(GearPerk.Again) + Add(GearPerk.Again)) / 100.0, insight = (luck.InsightPercent - Old(GearPerk.Insight) + Add(GearPerk.Insight)) / 100.0;
            double gold = 1 + Add(GearPerk.Gold) / 100.0;

            IEnumerable<(double xp, double own, double materials, double worth)> works;
            var skill = database.Get(skillId);
            if (skillId == "farming") works = skill.Crops.Where(c => c.RequiredLevel <= level).Select(c => ((double)c.Xp, c.GrowthHours * 3600.0, 0.0, c.HarvestQuantity * (double)c.ProduceItem.BaseValue));
            else if (skill.Group == SkillGroup.Gathering) works = UpgradeBuyer.Gathering(skill, level).Select(w => (w.Xp, w.OwnSeconds, 0.0, w.Gold));
            else
            {
                cost ??= BalanceTests.SecondsPerItem(database);
                works = skill.Actions.Where(a => a != null && a.RequiredLevel <= level && a.Category != "Relics" && (a.Item == null || a.Item.GearRarity == GearRarity.None))
                    .Select(a => ((double)a.Xp, (double)a.Duration, a.Ingredients.Sum(i => i.quantity * BalanceTests.IngredientSeconds(database, cost, i)), UpgradeBuyer.ValueOf(a))).Where(w => !double.IsInfinity(w.Item3));
            }
            var best = works.OrderByDescending(w => w.xp / (w.own + w.materials)).First();
            double seconds = best.own * speed + (materialsFromTheBank ? 0 : best.materials * (1 - save));
            return (best.xp * xpBonus * (1 + again + insight) / seconds * 3600, best.worth * ((1 + again) * yield + twice) * gold / seconds * 3600);
        }
        private Dictionary<string, double> cost;

        [Test] public void BothBonusesOfAChoiceAreWorthTheSame() => Cases.Run(this);
        private void BothBonusesOfAChoiceAreWorthTheSame([ValueSource(nameof(Skills))] string skillId)
        {
            foreach (var choice in MasteryChoiceCatalog.ForSkill(skillId))
            {
                int from = SkillMasteryCatalog.Find(database, choice.MilestoneId).RequiredLevel;
                var ratios = new List<double>();
                foreach (int level in new[] { from, (from + 99) / 2, 98 })
                {
                    var session = Normal(skillId, level);
                    var plain = PerHour(session, skillId, level, Array.Empty<(GearPerk, int)>());
                    double Worth(MasteryOption option)
                    {
                        var now = PerHour(session, skillId, level, new[] { (option.Perk, option.Amount) });
                        return (now.xp / plain.xp - 1 + now.goods / plain.goods - 1) * 100;
                    }
                    double first = Worth(choice.First), second = Worth(choice.Second);
                    ratios.Add(first / second);
                    TestContext.WriteLine($"{choice.Id} level {level}: {choice.First.Name} {first:0.0}, {choice.Second.Name} {second:0.0}");
                    Assert.That(first / second, Is.InRange(.65, 1.5), $"{choice.Id} at level {level}: {first:0.00} against {second:0.00}");
                }
                Assert.That(ratios.Average(), Is.InRange(.8, 1.25), choice.Id);
            }
        }

        /// <summary>The owner's limit: everything new here together stays under 8% more XP an hour for a normal level 60 player.</summary>
        [Test] public void GoalsAndChoicesTogetherStayUnderEightPercentXpAtLevelSixty() => Cases.Run(this);
        private void GoalsAndChoicesTogetherStayUnderEightPercentXpAtLevelSixty([ValueSource(nameof(Skills))] string skillId)
        {
            foreach (bool bought in new[] { true, false })
            {
                var session = Normal(skillId, 60);
                if (!bought) { session = New(); Level(session, skillId, 60); }
                var plain = PerHour(session, skillId, 60, Array.Empty<(GearPerk, int)>());
                var open = MasteryChoiceCatalog.ForSkill(skillId).Where(c => SkillMasteryCatalog.Find(database, c.MilestoneId).RequiredLevel <= 60).ToList();
                Assert.AreEqual(2, open.Count);
                double most = 0, mostBank = 0;
                foreach (int a in new[] { 1, 2 })
                    foreach (int b in new[] { 1, 2 })
                    {
                        var all = LevelGoalCatalog.ForSkill(skillId).Where(g => g.Level <= 60).Select(g => (g.Perk, g.Amount))
                            .Append((open[0].Option(a).Perk, open[0].Option(a).Amount)).Append((open[1].Option(b).Perk, open[1].Option(b).Amount)).ToList();
                        most = Math.Max(most, PerHour(session, skillId, 60, all).xp / plain.xp - 1);
                        mostBank = Math.Max(mostBank, PerHour(session, skillId, 60, all, true).xp / PerHour(session, skillId, 60, Array.Empty<(GearPerk, int)>(), true).xp - 1);
                    }
                TestContext.WriteLine($"{skillId}, {(bought ? "with" : "without")} upgrades: at most +{most:P1} XP an hour, {mostBank:P1} with materials from the bank");
                Assert.Less(most, .08, skillId);
                Assert.Less(mostBank, .08, skillId);
                Assert.Greater(most, .03, "and it can be felt");
            }
        }

        [Test]
        public void FightingGoalsStayUnderThreePercentXpAtLevelSixty()
        {
            foreach (string id in CombatSkills.Ids)
                Assert.LessOrEqual(LevelGoalCatalog.ForSkill(id).Where(g => g.Level <= 60 && g.Perk == GearPerk.Xp).Sum(g => g.Amount), 2, id);
        }
    }
}
