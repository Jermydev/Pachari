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
    /// <summary>What a meal promises on its card it gives, wherever its skill is trained, for as long as it lasts and no longer.</summary>
    public class MealBonusTests
    {
        private static readonly DateTime T0 = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private static string MealFor(string style) => style switch { "melee" => "cooked_swordfish", "ranged" => "night_watch_pie", _ => "stargazer_tea" };

        private ItemDefinition Eat(GameSession session, string mealId)
        {
            session.Inventory.Add(mealId, 1);
            Assert.IsTrue(session.ConsumeFood(mealId, database), mealId);
            return database.FindItem(mealId);
        }

        /// <summary>A fighter whose bar is full of potions, in the easiest land, against one kind of enemy.</summary>
        private GameSession Fighter(string style, int level = 90)
        {
            var session = RaidSimulation.Crafted(database, level).WithoutPetLuck();
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note("summit_map");
            session.Combat.SetStance(style, Stance.Attack);
            var (area, foe) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && x.e.Level <= level - 20).OrderByDescending(x => x.e.Level).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, foe, style), session.Combat.LastMessage);
            return session;
        }

        // The XP of the next win, for the weapon alone.
        private static long XpOfAWin(GameSession session, string style)
        {
            long won = 0, before = session.Skills.GetXp(style);
            session.Combat.EnemyDefeated += _ => { if (won == 0) won = -1; };
            for (int i = 0; i < 20000 && won == 0; i++) session.Combat.Tick(.1f);
            return session.Skills.GetXp(style) - before;
        }

        [Test] public void AMealPaysItsXpForAWin() => Cases.Run(this);
        private void AMealPaysItsXpForAWin([Values("melee", "ranged", "magic")] string style)
        {
            var plain = Fighter(style);
            var fed = Fighter(style);
            var meal = Eat(fed, MealFor(style));
            int others = fed.XpBonusSources(style).Where(s => s.source != "Meal").Sum(s => s.percent);
            double reward = plain.Combat.XpOf(plain.Combat.CurrentEnemy, style), without = XpOfAWin(plain, style), with = XpOfAWin(fed, style);
            Assert.Greater(with, without, style);
            Assert.That((with - without) / reward, Is.EqualTo(meal.SkillBuffXpPercent / 100.0).Within(1.1 / reward + .002), $"{style}: {without} without and {with} with the meal, {others}% from the rest");
        }

        [Test] public void AMealMakesTheHitsQuickerAndNoForecastCountsOnIt() => Cases.Run(this);
        private void AMealMakesTheHitsQuickerAndNoForecastCountsOnIt([Values("melee", "ranged", "magic")] string style)
        {
            var session = Fighter(style);
            var combat = session.Combat;
            var dungeon = database.Dungeons.OrderBy(d => d.RecommendedLevel).Last(d => d.RecommendedLevel <= 80);
            string Said() => $"{combat.EstimatedKillsPerHour:0.0000} kills, {combat.EstimatedDamagePerFight:0.0000} health, {combat.EstimatedSecondsToFall:0.00} s to the fall, {combat.NeedOf(dungeon, style).CanFinish} {combat.NeedOf(dungeon, style).Potions}, " +
                string.Join(" ", database.HealingItems.Select(p => combat.IsStrongEnough(p, combat.CurrentEnemy, style)));
            float every = combat.AttackSeconds;
            string said = Said();
            int gear = Math.Clamp(session.Equipment.ActionSpeedBonusPercent(style, database) + session.ExtraActionSpeedBonusPercent(style), 0, 80);
            var meal = Eat(session, MealFor(style));
            Assert.That(combat.AttackSeconds / every, Is.EqualTo((100f - gear - meal.SkillBuffActionSpeedPercent) / (100f - gear)).Within(.0005), style);
            Assert.AreEqual(said, Said(), style);
            session.TickFoodBuff(meal.SkillBuffDurationSeconds * 3f);
            Assert.AreEqual(every, combat.AttackSeconds, .0001f);
        }

        [Test]
        public void AFarmingMealPaysItsXpForWhatIsHarvestedWhileItWorks()
        {
            long Harvest(bool eats, double seconds)
            {
                var session = GameSession.CreateNew(0, "Farmer", T0, database).WithoutPetLuck();
                Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
                if (eats) Eat(session, "farmers_pan");
                session.TickFoodBuff((float)seconds);
                long before = session.Skills.GetXp("farming");
                session.Farming.HarvestAll(new DateTime(session.Farming.GetPlot(0).nextHarvestUtcTicks, DateTimeKind.Utc).AddSeconds(1));
                return session.Skills.GetXp("farming") - before;
            }
            double without = Harvest(false, 0), with = Harvest(true, 0);
            Assert.That(with / without, Is.EqualTo(1 + database.FindItem("farmers_pan").SkillBuffXpPercent / 100.0).Within(1.1 / without));
            Assert.AreEqual(without, Harvest(true, 2000), "the meal is over");
        }

        [Test]
        public void NoMealForTheFarmPromisesASpeedThatNoCropCanTake()
        {
            var meals = database.AllItems.Where(i => i != null && i.HasSkillBuff && i.SkillBuffSkillId == "farming").ToList();
            Assert.AreEqual(5, meals.Count);
            foreach (var meal in meals) Assert.AreEqual(0, meal.SkillBuffActionSpeedPercent, meal.Id);
        }

        // The profile as it is on the disk when the player leaves, and opened again.
        private GameSession Reopened(GameSession session)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = T0.Ticks;
            return GameSession.FromSave(0, data, database).WithoutPetLuck();
        }

        /// <summary>In the last time away before the update to save version 35 crops still came in by themselves.</summary>
        [Test]
        public void AnOldCropThatRipenedAwayGetsTheMealOnlyWhileItLasted()
        {
            long Harvest(bool eats, double ripeAfter)
            {
                var session = GameSession.CreateNew(0, "Farmer", T0, database).WithoutPetLuck();
                double grows = TimeSpan.FromTicks(session.Farming.GrowthTicks(session.Farming.GetCrop("wheat"))).TotalSeconds;
                Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0.AddSeconds(ripeAfter - grows)));
                if (eats) Eat(session, "farmers_pan");
                session.Farming.OldRule = true;
                var data = session.ToSaveData(T0);
                data.lastSavedUtcTicks = data.clockMarkUtcTicks = T0.Ticks;
                var plot = data.farmingPlots[0];
                plot.noReplant = true;
                data.farmingPlots[0] = plot;
                var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), database).WithoutPetLuck();
                long before = back.Skills.GetXp("farming");
                back.ApplyOfflineProgress(T0, T0.AddHours(9));
                Assert.AreEqual(0, back.FoodBuffRemainingSeconds, "it is over by now");
                Assert.IsEmpty(back.FoodBuffSkillId);
                return back.Skills.GetXp("farming") - before;
            }
            double without = Harvest(false, 400);
            Assert.That(Harvest(true, 400) / without, Is.EqualTo(1 + database.FindItem("farmers_pan").SkillBuffXpPercent / 100.0).Within(1.1 / without), "ripe while it worked");
            Assert.AreEqual(without, Harvest(true, 480), "ripe a little after it");
        }

        /// <summary>However long the player is away: the meal works for its minutes, and the hours after it are like those of anybody.</summary>
        [Test] public void AMealWorksAwayForExactlyItsMinutes() => Cases.Run(this);
        private void AMealWorksAwayForExactlyItsMinutes([Values("mining", "melee", "ranged", "magic")] string skill)
        {
            string mealId = skill == "mining" ? database.AllItems.First(i => i.HasSkillBuff && i.SkillBuffSkillId == "mining" && i.SkillBuffActionSpeedPercent > 0).Id : MealFor(skill);
            bool fights = skill != "mining";
            var meal = database.FindItem(mealId);
            GameSession Start(bool eats)
            {
                var session = fights ? Fighter(skill) : GameSession.CreateNew(0, "Miner", T0, database).WithoutPetLuck();
                if (!fights) { session.Skills.SetXp("mining", XpTable.XpForLevel(90)); Assert.IsTrue(session.Runner.TryStart(database.FindAction("mining.stone"))); }
                if (eats) Eat(session, mealId);
                return Reopened(session);
            }
            double Gained(bool eats, double seconds, out double count)
            {
                var session = Start(eats);
                UnityEngine.Random.InitState(3);
                double before = session.Skills.GetXp(skill);
                var report = session.ApplyOfflineProgress(T0, T0.AddSeconds(seconds));
                count = fights ? report.Fight.Kills : report.Completions;
                Assert.AreEqual(Math.Max(0, meal.SkillBuffDurationSeconds - seconds) > 0, session.FoodBuffRemainingSeconds > 0, $"{seconds} s");
                return session.Skills.GetXp(skill) - before;
            }
            double minutes = meal.SkillBuffDurationSeconds;
            // The first minutes with it, the rest without: that is all there is in three hours.
            double during = Gained(true, minutes, out double duringCount), whole = Gained(true, 3 * 3600, out double wholeCount), plain = Gained(false, 3 * 3600, out double plainCount);
            Assert.Greater(during / duringCount, plain / plainCount * (1 + meal.SkillBuffXpPercent / 200.0), "each one pays more while it works");
            double extra = whole - wholeCount * plain / plainCount, one = plain / plainCount;
            Assert.That(extra, Is.EqualTo(during - duringCount * one).Within(Math.Max(one, during * .02)), $"{skill}: {during} in the first minutes, {whole} in three hours, {plain} without");
        }

        /// <summary>In the tower a floor pays the same however long it takes, so the meal is all that is different. It is added to the other bonuses, as in the lands.</summary>
        [Test]
        public void AMealCountsInTheTower()
        {
            Dictionary<string, long> Climb(bool eats)
            {
                var session = RaidSimulation.Crafted(database, 80);
                session.Tower.Clock = new TowerSimulation.Clock();
                session.Tower.Mark = new ClockMark();
                if (eats) Eat(session, "cooked_swordfish");
                session.Tower.UseStyle("melee");
                Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
                var before = session.Skills.GetXp("melee");
                for (int i = 0; i < 100000 && session.Tower.IsRunning && session.Tower.Floor.Number <= 5; i++) session.Tower.Tick(.5f);
                return new Dictionary<string, long> { ["melee"] = session.Skills.GetXp("melee") - before, ["floors"] = session.Tower.Floor.Number };
            }
            var plain = Climb(false);
            var fed = Climb(true);
            Assert.AreEqual(plain["floors"], fed["floors"]);
            int others = RaidSimulation.Crafted(database, 80).Combat.XpBonusElsewhere("melee", "melee");
            Assert.That(fed["melee"] / (double)plain["melee"], Is.EqualTo((107.0 + others) / (100 + others)).Within(.002));
        }

        [Test] public void AHostLetsTheHitsOfAGuestWithAMealPass() => Cases.Run(this);
        private void AHostLetsTheHitsOfAGuestWithAMealPass([Values("melee", "ranged", "magic")] string style)
        {
            var session = RaidSimulation.Crafted(database, 90);
            var boss = RaidCatalog.Find("nightmaw");
            double Seconds() { var me = new RaidFighter(session, database, boss, 1, style, new System.Random(2)); int hits = 0; me.Struck += (s, _) => { if (s == RaidStrike.Hit) hits++; }; for (double t = 0; t < 4000; t += .25) me.Tick(.25f, new RaidMoment(boss.Foe(0, 90), 1 + RaidCatalog.TemperStrength, 0)); Assert.LessOrEqual(me.Damage / 4000, RaidKit.Of(session.Skills, session.Equipment).MostDamagePerSecond(database, boss), style); return 4000.0 / hits; }
            double without = Seconds();
            int gear = Math.Clamp(session.Equipment.ActionSpeedBonusPercent(style, database), 0, 80);
            var meal = Eat(session, MealFor(style));
            Assert.That(Seconds() / without, Is.EqualTo((100.0 - gear - meal.SkillBuffActionSpeedPercent) / (100 - gear)).Within(.004), $"{style}: it hits quicker in a raid as well");
        }
    }
}
