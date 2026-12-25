using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The four rewards that every skill gives for its levels.</summary>
    public class LevelGoalTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New() => GameSession.CreateNew(0, "Goals", DateTime.UtcNow, database);
        private static void Level(GameSession session, string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private static SaveData Copy(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        private GameSession Load(SaveData data) => GameSession.FromSave(0, Copy(data), database);

        [Test]
        public void EverySkillHasFourGoalsWithRewardsThatExist()
        {
            var titles = TitleCatalog.For(database);
            CollectionAssert.AreEquivalent(database.Skills.Select(s => s.Id), LevelGoalCatalog.All.Select(g => g.SkillId).Distinct());
            foreach (var skill in database.Skills)
            {
                var goals = LevelGoalCatalog.ForSkill(skill.Id).ToList();
                CollectionAssert.AreEqual(skill.Group == SkillGroup.Combat ? new[] { 25, 50, 75, 99 } : new[] { 30, 50, 70, 99 }, goals.Select(g => g.Level), skill.Id);
                CollectionAssert.AreEqual(new[] { 25, 50, 75, 99 }.Select(n => $"{skill.Id}.{n}"), goals.Select(g => g.Id), "the names in saves never change");
                Assert.IsNotNull(titles.Find(goals[1].TitleId), skill.Id);
                Assert.IsNotNull(MainScreenController.TitlePicture(titles.Find(goals[1].TitleId), database), $"{skill.Id}: the badge needs a picture");
                Assert.IsNotNull(titles.Find(goals[3].TitleId), skill.Id);
                Assert.IsTrue(Wardrobe.IsGoalLook(Wardrobe.Find(goals[2].LookId)), skill.Id);
                foreach (var goal in goals) Assert.IsNotEmpty(goal.BonusText, goal.Id);
            }
            var looks = Wardrobe.Items.Concat(Wardrobe.HunterItems).Concat(LevelGoalCatalog.Dyes.Select(d => d.dye)).ToList();
            CollectionAssert.AllItemsAreUnique(looks.Select(l => l.Id));
            CollectionAssert.AllItemsAreUnique(looks.Select(l => l.Name));
            var dyes = looks.Where(l => l.IsDye).ToList();
            foreach (var dye in LevelGoalCatalog.Dyes.Select(d => d.dye))
                foreach (var other in dyes.Where(d => d != dye))
                    Assert.Greater(Math.Abs(dye.Colour.r - other.Colour.r) + Math.Abs(dye.Colour.g - other.Colour.g) + Math.Abs(dye.Colour.b - other.Colour.b), 40, $"{dye.Name} looks like {other.Name}");
        }

        [Test]
        public void AGoalPaysOnceAndALostLevelTakesNothing()
        {
            var session = New();
            var heard = new List<string>();
            session.LevelGoals.Reached += g => heard.Add(g.Id);
            Level(session, "mining", 29);
            Assert.IsEmpty(heard);
            Assert.AreEqual(30, session.LevelGoals.NextFor("mining").Level);
            int xp = session.ExtraXpBonusPercent("mining");
            Level(session, "mining", 30);
            CollectionAssert.AreEqual(new[] { "mining.25" }, heard);
            Assert.AreEqual(xp + 2, session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(6, session.XpBonusSources("mining").Single(s => s.source == "Mastery").percent, "2 each for levels 10, 20 and 30");
            Assert.AreEqual(0, session.LevelGoals.Sum("fishing", GearPerk.Xp), "only its own skill");

            int more = session.ExtraYieldBonusPercent("mining");
            Level(session, "mining", 86);
            CollectionAssert.AreEqual(new[] { "mining.25", "mining.50", "mining.75" }, heard);
            Assert.AreEqual(more + 3 + 3, session.ExtraYieldBonusPercent("mining"), "3 from the goal at 50, one for each of three steps of Mastery");
            Assert.IsTrue(session.Wardrobe.Owns("cobalt"));
            Level(session, "mining", 20);
            Level(session, "mining", 86);
            Assert.AreEqual(3, heard.Count, "no second time");
            Assert.AreEqual(4, session.LevelGoals.Sum("mining", GearPerk.Xp));
            session.Titles.Check();
            Assert.IsTrue(session.Titles.IsEarned("goal.mining"));
            Level(session, "mining", 99);
            Assert.IsNull(session.LevelGoals.NextFor("mining"));
            foreach (var line in BonusOverview.For(session, database, "mining")) Assert.AreEqual(line.Total, line.Parts.Sum(p => p.amount), line.Kind.ToString());
            Assert.AreEqual(13, BonusOverview.For(session, database, "mining").Single(l => l.Kind == GearPerk.Yield).Parts.Single(p => p.source == "Mastery").amount, "8 from the level goals, 5 from the steps");
        }

        [Test]
        public void TheTitleOfAGoalIsNotToldTwice()
        {
            var session = New();
            session.Titles.Check();
            var news = new List<string>();
            session.Titles.Unlocked += list => news.AddRange(list.Select(t => t.Name));
            Level(session, "mining", 50);
            session.Titles.Check();
            Assert.IsTrue(session.Titles.IsEarned("goal.mining"));
            Assert.IsEmpty(news, "the message about the goal names it");
        }

        [Test]
        public void FightersGetGoldFromEnemiesAndDefenceHelpsEveryStyle()
        {
            var session = New();
            foreach (string id in new[] { "melee", "defence" }) Level(session, id, 60);
            Assert.AreEqual(6, session.LevelGoals.EnemyGoldFor("melee"));
            Assert.AreEqual(3, session.LevelGoals.EnemyGoldFor("magic"));
            Assert.AreEqual(0, session.ExtraYieldBonusPercent("melee"));
            Assert.AreEqual(session.Combat.ActiveSkillId == "melee" ? 6 : 3, session.Combat.GoldBonusPercent("slime"), "the monster book adds nothing yet");
        }

        [Test]
        public void AnOlderProfileGetsEverythingQuietlyInOneLine()
        {
            var session = New();
            Level(session, "mining", 60);
            Level(session, "fishing", 99);
            Level(session, "melee", 30);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.levelGoals = null; // a save from before
            data.masteryChoices = null;
            data.ownedLooks.Clear();
            var loaded = Load(data);
            Assert.AreEqual(7, loaded.LevelGoals.ReachedCount);
            Assert.IsTrue(loaded.Wardrobe.Owns("deep_sea"));
            string note = loaded.LoadNotes.Single(n => n.Contains("Mastery gives more now"));
            StringAssert.Contains("You have 7 of them", note);
            StringAssert.Contains("5 Mastery bonuses", note);
            Assert.AreEqual(session.ExtraXpBonusPercent("fishing"), loaded.ExtraXpBonusPercent("fishing"));

            var again = Load(loaded.ToSaveData(DateTime.UtcNow));
            Assert.IsFalse(again.LoadNotes.Any(n => n.Contains("Mastery gives more")), "told once");
            Assert.AreEqual(7, again.LevelGoals.ReachedCount);
            Assert.IsFalse(Load(New().ToSaveData(DateTime.UtcNow)).LoadNotes.Any(n => n.Contains("Mastery gives more")), "nothing to tell a beginner");
        }

        [Test]
        public void SavingLoadingAndSavingAgainChangesNothingAndUnknownGoalsAreLeftOut()
        {
            var session = New();
            Level(session, "cooking", 86);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find("cooking", 2), 1));
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find("cooking", 5), 2));
            Level(session, "cooking", 40); // the goals stay
            string Text(SaveData d) => string.Join(",", d.levelGoals.OrderBy(x => x)) + "|" + string.Join(",", d.masteryChoices.OrderBy(c => c.id).Select(c => c.id + c.count)) + "|" + string.Join(",", d.ownedLooks);
            var first = session.ToSaveData(DateTime.UtcNow);
            var second = Load(first).ToSaveData(DateTime.UtcNow);
            Assert.AreEqual(Text(first), Text(second));
            StringAssert.Contains("cooking.75", Text(second));
            first.levelGoals.Add("cooking.12");
            first.levelGoals.Add("nonsense");
            first.levelGoals.Add("cooking.25");
            var loaded = Load(first);
            Assert.AreEqual(3, loaded.LevelGoals.ReachedCount);
            Assert.AreEqual(4, loaded.LevelGoals.Sum("cooking", GearPerk.Xp));
        }

        [Test]
        public void GoalsReachedWhileAwayAreInTheReport()
        {
            var session = New();
            session.Skills.SetXp("mining", XpTable.XpForLevel(20) - 5);
            Assert.IsTrue(session.Runner.TryStart(database.Get("mining").Actions.Where(a => a.RequiredLevel <= 19).OrderBy(a => a.RequiredLevel).Last()));
            var left = DateTime.UtcNow.AddHours(-48);
            var data = session.ToSaveData(DateTime.UtcNow);
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = left.Ticks;
            var back = Load(data);
            var notes = new AwayNotes(back);
            var report = back.ApplyOfflineProgress(left, DateTime.UtcNow);
            notes.Finish(report);
            Assert.GreaterOrEqual(back.Skills.GetLevel("mining"), 30, "the work was long enough");
            CollectionAssert.Contains(report.GoalsReached, "mining.25");
            CollectionAssert.Contains(report.ChoicesOpened, "mining");
            Assert.IsTrue(back.LevelGoals.IsReached("mining", 30));
        }

        /// <summary>
        /// Saves from before the rewards of the work skills were spread evenly. Then they came at 25, 50, 75 and 99, and the steps of
        /// Mastery at 10, 20, 35, 55 and 75. A player who had one keeps it, also when it comes at a higher level now.
        /// </summary>
        [Test] public void NobodyLosesARewardThatComesLaterNow() => Cases.Run(this);
        [Case(26, 0, 40)]
        [Case(36, 0, 50)]
        [Case(56, 0, 70)]
        [Case(72, 1, 85)] // the dye comes sooner now
        [Case(76, 0, 99)]
        private void NobodyLosesARewardThatComesLaterNow(int level, int sooner, int next)
        {
            var session = New();
            Level(session, "weaving", level);
            var data = session.ToSaveData(DateTime.UtcNow);
            // Exactly what the older game wrote for this level.
            var goals = new[] { 25, 50, 75, 99 }.Where(l => l <= level).Select(l => "weaving." + l).ToList();
            int steps = new[] { 10, 20, 35, 55, 75 }.Count(l => l <= level);
            data.levelGoals = goals.ToList();
            data.permanentSkillUpgradeIds = Enumerable.Range(1, steps).Select(t => "upgrade.weaving." + t).ToList();
            data.masteryChoices = new[] { 2, 4, 5 }.Where(t => t <= steps).Select(t => new ItemCountEntry { id = "weaving." + t, count = 2 }).ToList();
            data.ownedLooks = level >= 75 ? new List<string> { "lilac_silk" } : new List<string>();
            data.secretRecipes = new List<string> { "secret.weavers_honey_cakes" };
            if (level >= 75) data.wornDye = "lilac_silk";

            var loaded = Load(data);
            for (int round = 0; round < 2; round++)
            {
                Assert.AreEqual(goals.Count + sooner, loaded.LevelGoals.ReachedCount);
                foreach (string id in goals) Assert.IsTrue(loaded.LevelGoals.IsReached(LevelGoalCatalog.Find(id)), id);
                for (int t = 1; t <= 5; t++) Assert.AreEqual(t <= steps, loaded.HasSkillMastery("upgrade.weaving." + t), "step " + t);
                foreach (var choice in MasteryChoiceCatalog.ForSkill("weaving")) Assert.AreEqual(choice.Tier <= steps ? 2 : 0, loaded.Choices.PickOf(choice), choice.Id);
                Assert.AreEqual(0, loaded.Choices.OpenCount);
                Assert.AreEqual(2 * steps + (level >= 70 ? 4 : 2), loaded.MasteryPercent("weaving", GearPerk.Xp) - loaded.Choices.Sum("weaving", GearPerk.Xp));
                Assert.AreEqual(level >= 70, loaded.Wardrobe.Owns("lilac_silk"));
                if (level >= 75) Assert.AreEqual("lilac_silk", loaded.Wardrobe.DyeId);
                Assert.IsTrue(loaded.Secrets.Knows("secret.weavers_honey_cakes"));
                Assert.AreEqual(next, MasteryRoad.NextFor(loaded, database, "weaving").Level);
                Assert.AreEqual(round == 0 ? sooner : 0, loaded.LoadNotes.Count(n => n.Contains("Some Mastery rewards come sooner now, so you got one at once.")));
                // Training on gives none of them a second time.
                var again = new List<string>();
                loaded.LevelGoals.Reached += g => again.Add(g.Id);
                loaded.Skills.SetXp("weaving", loaded.Skills.GetXp("weaving") + 1);
                Assert.IsEmpty(again);
                loaded = Load(loaded.ToSaveData(DateTime.UtcNow));
            }
        }

        [Test]
        public void ADyeFromAGoalIsNeverSold()
        {
            var session = New();
            session.AddTestGold(1_000_000);
            foreach (var (_, dye) in LevelGoalCatalog.Dyes) Assert.IsFalse(session.BuyLook(dye.Id), dye.Id);
            Assert.AreEqual(1_000_000, session.Gold);
            Level(session, "magic", 75);
            Assert.IsTrue(session.Wardrobe.Wear("arcane_blue"));
            Assert.AreEqual("arcane_blue", Load(session.ToSaveData(DateTime.UtcNow)).Wardrobe.DyeId);
        }
    }
}
