using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The brews for work and for fights: they help a little, for a while, and no warning ever counts on them.</summary>
    public class BrewTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New(params string[] bottles)
        {
            var session = GameSession.CreateNew(0, "Drinker", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (string id in bottles) session.Inventory.Add(id, 10);
            return session;
        }

        [Test]
        public void EveryBrewCanBeMadeAndSaysWhatItDoes()
        {
            var known = BossRules.Every.Select(r => r.BossId).ToHashSet();
            foreach (var brew in BrewCatalog.All)
            {
                Assert.IsNotNull(database.FindItem(brew.ItemId), brew.ItemId);
                var recipe = database.FindSourceAction(brew.ItemId);
                Assert.AreEqual("alchemy", recipe?.Skill.Id, brew.ItemId);
                Assert.AreEqual(brew.IsForFights ? "Fight Brews" : "Work Brews", recipe.Category, brew.ItemId);
                if (brew.Effect == BrewEffect.Rule) Assert.AreEqual(0, brew.Percent, brew.ItemId);
                else Assert.That(brew.Percent, Is.InRange(5, 8), $"{brew.ItemId}: felt, but no must");
                Assert.That(brew.Hours, Is.InRange(1, 3), brew.ItemId);
                foreach (string whom in brew.For)
                    Assert.IsTrue(brew.Effect == BrewEffect.Rule ? known.Contains(whom) : database.Get(whom) != null, $"{brew.ItemId} for {whom}");
            }
            foreach (var recipe in database.Get("alchemy").Actions.Where(a => a.Category is "Fight Brews" or "Work Brews"))
                Assert.IsNotNull(BrewCatalog.Of(recipe.Item.Id), $"{recipe.Item.Id} does something");
        }

        [Test]
        public void AWorkBrewMakesItsSkillFasterForItsTime()
        {
            var session = New("miners_brew", "lumber_tonic");
            int before = session.ExtraActionSpeedBonusPercent("mining");
            Assert.IsTrue(session.DrinkBrew("miners_brew"));
            Assert.AreEqual(before + 5, session.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(9, session.Inventory.Count("miners_brew"));
            CollectionAssert.Contains(session.SpeedBonusSources("mining"), "brew");
            session.TickAlchemy(7000, true);
            Assert.AreEqual(before + 5, session.ExtraActionSpeedBonusPercent("mining"));
            session.TickAlchemy(300, true);
            Assert.AreEqual(before, session.ExtraActionSpeedBonusPercent("mining"), "over after two hours");
            session.DrinkBrew("miners_brew");
            session.DrinkBrew("lumber_tonic");
            Assert.AreEqual(before, session.ExtraActionSpeedBonusPercent("mining"), "one for work at a time");
        }

        [Test]
        public void MoreOfTheSameLastsLongerUpToFourBottles()
        {
            var session = New("miners_brew");
            for (int i = 0; i < 4; i++) Assert.IsTrue(session.DrinkBrew("miners_brew"));
            Assert.AreEqual(4 * 7200f, session.Brews.WorkSeconds);
            Assert.IsFalse(session.DrinkBrew("miners_brew"), "a fifth would be wasted");
            Assert.AreEqual(6, session.Inventory.Count("miners_brew"));
            Assert.IsFalse(session.DrinkBrew("iron_ore"));
        }

        [Test]
        public void HoursOfABrewRunDownOnAFastScreenToo()
        {
            var session = New("plant_food");
            for (int i = 0; i < 4; i++) Assert.IsTrue(session.DrinkBrew("plant_food"));
            for (int frame = 0; frame < 10_000; frame++) session.Brews.Tick(.001f); // ten seconds with a thousand pictures a second
            Assert.That(session.Brews.SecondsLeft(false), Is.EqualTo(12 * 3600 - 10).Within(.1));
        }

        [Test]
        public void TimeAwayNeitherUsesABrewUpNorCountsIt()
        {
            var session = New("miners_brew", "steady_hand");
            session.DrinkBrew("miners_brew");
            session.DrinkBrew("steady_hand");
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("mining.stone")));
            var plain = New();
            Assert.IsTrue(plain.Runner.TryStart(database.FindAction("mining.stone")));
            var now = DateTime.UtcNow;
            Assert.AreEqual(plain.ApplyOfflineProgress(now.AddMinutes(-20), now).Completions, session.ApplyOfflineProgress(now.AddMinutes(-20), now).Completions);
            var loaded = GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(session.ToSaveData(now))), database);
            Assert.AreEqual(("miners_brew", 7200d), (loaded.Brews.Work.ItemId, loaded.Brews.WorkSeconds));
            Assert.AreEqual(("steady_hand", 3600d), (loaded.Brews.Fight.ItemId, loaded.Brews.FightSeconds));
        }

        [Test]
        public void PlantFoodRipensTheCropsSooner()
        {
            var session = New("plant_food");
            var now = DateTime.UtcNow;
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", now));
            long ripe = session.Farming.GetPlot(0).nextHarvestUtcTicks;
            session.DrinkBrew("plant_food");
            session.TickAlchemy(600, true);
            Assert.That(TimeSpan.FromTicks(ripe - session.Farming.GetPlot(0).nextHarvestUtcTicks).TotalSeconds, Is.EqualTo(48).Within(.1));
        }

        [Test]
        public void AFightBrewHelpsInTheFightButNotInAWarningOrARaid()
        {
            var session = New("brew_of_strength", "stoneskin_draught");
            session.Skills.SetXp("melee", XpTable.XpForLevel(40));
            session.Skills.SetXp("defence", XpTable.XpForLevel(40));
            var area = database.CombatAreas[0]; // open from the start
            var foe = area.Enemies[0];
            session.Combat.StartAreaCombat(area, foe, "melee");
            Assert.IsTrue(session.Combat.IsActive);
            int hit = session.Combat.PlayerDamage(), blow = session.Combat.IncomingDamageFrom(foe, "melee");
            double raid = session.Combat.RaidHit(foe, "melee");
            session.DrinkBrew("brew_of_strength");
            Assert.That(session.Combat.PlayerDamage(), Is.EqualTo(hit * 1.05).Within(1));
            Assert.AreEqual(raid, session.Combat.RaidHit(foe, "melee"), "it does not count in a raid");
            session.DrinkBrew("stoneskin_draught");
            Assert.AreEqual(blow, session.Combat.IncomingDamageFrom(foe, "melee"), "what the cards and the warnings reckon with stays the same");
        }

        [Test]
        public void InTheTowerTheBrewsWait()
        {
            var session = RaidSimulation.Crafted(database, 60);
            foreach (string id in new[] { "brew_of_strength", "miners_brew", "plant_food" }) session.Inventory.Add(id, 5);
            Assert.IsTrue(session.DrinkBrew("brew_of_strength") && session.DrinkBrew("miners_brew"));
            Assert.AreEqual("", session.BrewNote);
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            session.TickAlchemy(600, false);
            Assert.AreEqual((3600d, 7200d), (session.Brews.FightSeconds, session.Brews.WorkSeconds));
            Assert.AreEqual("Brews do not work here. Yours wait.", session.BrewNote);
            StringAssert.EndsWith("1 h left, waits during this fight", session.BrewSummary(true));
            Assert.IsTrue(session.DrinkBrew("plant_food"), "in place of the other one");
            session.TickAlchemy(600, false);
            Assert.AreEqual((3600d, 3 * 3600d - 600), (session.Brews.FightSeconds, session.Brews.WorkSeconds), "the crops grow on, and faster");
            Assert.AreEqual("Brews do not work here. Yours waits.", session.BrewNote);
            session.Tower.Leave();
            Assert.AreEqual("", session.BrewNote);
            session.TickAlchemy(600, true);
            Assert.AreEqual(3000d, session.Brews.FightSeconds, "and down again it goes on");
        }

        [Test]
        public void OnlyADifferentBrewOfTheSameKindTakesTheTimeOfAnother()
        {
            var session = New("miners_brew", "lumber_tonic", "steady_hand");
            var (miner, lumber, hand) = (BrewCatalog.Of("miners_brew"), BrewCatalog.Of("lumber_tonic"), BrewCatalog.Of("steady_hand"));
            Assert.IsNull(session.BrewLostBy(miner), "nothing runs");
            session.DrinkBrew("miners_brew");
            session.TickAlchemy(1200, true);
            Assert.IsNull(session.BrewLostBy(miner), "more of the same adds its time");
            Assert.IsNull(session.BrewLostBy(hand), "one for fights has its own place");
            Assert.AreEqual((miner, 6000d), session.BrewLostBy(lumber));
            Assert.AreEqual((miner, 6000d), (session.Brews.Work, session.Brews.WorkSeconds), "asking changes nothing");
        }

        [Test]
        public void TheCardOfABossNamesTheDraughtBeforeAndAfterItIsDrunk()
        {
            var session = New("tide_draught");
            string Card()
            {
                var card = new Pachari.UI.BossRuleCard();
                card.Show(BossRules.Of("drowned_crown"), "melee", session.Combat, database);
                return card.Q<Label>(className: "boss-rule__help").text;
            }
            Assert.AreEqual("What helps: a spear. You hold none. A Tide Draught helps as well.", Card());
            session.DrinkBrew("tide_draught");
            Assert.AreEqual("Your Tide Draught takes care of it.", Card());
        }

        [Test]
        public void EachDraughtTakesTheRuleOfItsBossAwayAndNoOther()
        {
            foreach (var brew in BrewCatalog.All.Where(b => b.Effect == BrewEffect.Rule))
            {
                var session = New(brew.ItemId);
                foreach (var rule in BossRules.Every) Assert.IsFalse(session.Combat.AnsweredByBrew(rule), rule.Name);
                Assert.IsTrue(session.DrinkBrew(brew.ItemId));
                foreach (var rule in BossRules.Every)
                    Assert.AreEqual(brew.For.Contains(rule.BossId), session.Combat.AnsweredByBrew(rule), $"{brew.ItemId}, {rule.Name}");
                foreach (string boss in brew.For)
                {
                    Assert.IsTrue(session.Combat.IsReadyFor(BossRules.Of(boss), "melee"));
                    var dungeon = database.Dungeons.First(d => d.Waves[^1].Enemy.Id == boss);
                    Assert.LessOrEqual(database.FindSourceAction(brew.ItemId).RequiredLevel, dungeon.RecommendedLevel, $"{brew.ItemId} is there when {boss} is");
                }
            }
        }

        [Test]
        public void TheOverviewNamesTheBrew()
        {
            var session = New("miners_brew");
            Assert.IsTrue(session.DrinkBrew("miners_brew"));
            var parts = session.SpeedBonusParts("mining");
            Assert.AreEqual(5, parts.Single(p => p.source == "Brew").percent);
            CollectionAssert.DoesNotContain(parts.Select(p => p.source).ToList(), "High level");
            Assert.AreEqual(session.ExtraActionSpeedBonusPercent("mining"), parts.Sum(p => p.percent));
        }
    }
}
