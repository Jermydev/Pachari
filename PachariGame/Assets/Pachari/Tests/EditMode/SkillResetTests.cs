using System;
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
    /// <summary>The debug tools' reset of a skill takes back everything its level gave, and nothing else.</summary>
    public class SkillResetTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        private GameSession New() => GameSession.CreateNew(0, "Reset", DateTime.UtcNow, database).WithoutPetLuck();
        private GameSession Loaded(GameSession session) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
        private static void Max(GameSession session, string skill) => session.Skills.AddXp(skill, XpTable.MaxXp);

        private GameSession MaxedMining()
        {
            var session = New();
            Max(session, "mining");
            Max(session, "fishing");
            session.AddTestGold(1_000_000);
            foreach (var choice in MasteryChoiceCatalog.ForSkill("mining").Concat(MasteryChoiceCatalog.ForSkill("fishing"))) Assert.IsTrue(session.Choices.Choose(choice, 1));
            session.Secrets.Check();
            session.Titles.Check();
            Assert.IsTrue(session.Wardrobe.Wear("cobalt"));
            return session;
        }

        private static void AssertNothingLeft(GameSession session)
        {
            Assert.AreEqual(1, session.Skills.GetLevel("mining"));
            foreach (int tier in Enumerable.Range(1, 5)) Assert.IsFalse(session.HasSkillMastery($"upgrade.mining.{tier}"), "step " + tier);
            foreach (var choice in MasteryChoiceCatalog.ForSkill("mining")) Assert.AreEqual(0, session.Choices.PickOf(choice), choice.Id);
            foreach (int level in LevelGoalCatalog.LevelsOf("mining")) Assert.IsFalse(session.LevelGoals.IsReached("mining", level), "goal " + level);
            foreach (GearPerk perk in Enum.GetValues(typeof(GearPerk)))
            {
                Assert.AreEqual(0, session.LevelGoals.Sum("mining", perk), perk.ToString());
                Assert.AreEqual(0, session.Choices.Sum("mining", perk), perk.ToString());
            }
            Assert.IsFalse(session.Wardrobe.Owns("cobalt"));
            Assert.AreEqual("", session.Wardrobe.DyeId);
            Assert.IsFalse(session.Secrets.Knows("secret.ash_drake_gloves"));
            Assert.IsNull(session.Maxed.Of("mining"));
        }

        [Test]
        public void EverythingTheLevelGaveIsGoneAtOnceAndAfterSaving()
        {
            var session = MaxedMining();
            var fresh = New();
            long gold = session.Gold;
            int items = session.Inventory.All.Count();
            session.ResetSkill("mining");
            AssertNothingLeft(session);
            Assert.AreEqual(fresh.ExtraXpBonusPercent("mining") - RelicOf(fresh), session.ExtraXpBonusPercent("mining") - RelicOf(session));
            Assert.AreEqual(fresh.ExtraActionSpeedBonusPercent("mining"), session.ExtraActionSpeedBonusPercent("mining"));
            Assert.AreEqual(fresh.ExtraYieldBonusPercent("mining"), session.ExtraYieldBonusPercent("mining"));
            Assert.AreEqual(gold, session.Gold);
            Assert.AreEqual(items, session.Inventory.All.Count());
            var again = Loaded(session);
            AssertNothingLeft(again);
            again.Secrets.Check();
            Assert.IsFalse(again.Secrets.Knows("secret.ash_drake_gloves"));
        }

        private static int RelicOf(GameSession session) => session.XpBonusSources("mining").Where(s => s.source == "Pachari").Sum(s => s.percent);

        [Test]
        public void OtherSkillsTitlesAndAchievementsStay()
        {
            var session = MaxedMining();
            session.ResetSkill("mining");
            var again = Loaded(session);
            Assert.AreEqual(99, again.Skills.GetLevel("fishing"));
            Assert.IsTrue(again.HasSkillMastery("upgrade.fishing.5"));
            foreach (var choice in MasteryChoiceCatalog.ForSkill("fishing")) Assert.AreEqual(1, again.Choices.PickOf(choice), choice.Id);
            Assert.IsTrue(again.LevelGoals.IsReached("fishing", 99));
            Assert.IsTrue(again.Wardrobe.Owns("deep_sea"));
            Assert.IsNotNull(again.Maxed.Of("fishing"));
            Assert.IsTrue(again.Titles.IsEarned("skill.mining"));
            Assert.IsTrue(again.Titles.IsEarned("goal.mining"));
        }

        [Test]
        public void TheLevelsEarnItAllAgain()
        {
            var session = MaxedMining();
            session.ResetSkill("mining");
            Max(session, "mining");
            session.Secrets.Check();
            Assert.IsTrue(session.HasSkillMastery("upgrade.mining.5"));
            Assert.IsTrue(session.LevelGoals.IsReached("mining", 99));
            Assert.IsTrue(session.Wardrobe.Owns("cobalt"));
            Assert.IsTrue(session.Secrets.Knows("secret.ash_drake_gloves"));
            Assert.IsNotNull(session.Maxed.Of("mining"));
            foreach (var choice in MasteryChoiceCatalog.ForSkill("mining")) Assert.IsTrue(session.Choices.IsOpen(choice), choice.Id);
        }

        [Test]
        public void ALevelLostWithoutAResetTakesNothingAway()
        {
            var session = MaxedMining();
            session.Skills.SetXp("mining", 0); // as a fall does, only further
            var again = Loaded(session);
            Assert.IsTrue(again.HasSkillMastery("upgrade.mining.5"));
            Assert.IsTrue(again.LevelGoals.IsReached("mining", 99));
            Assert.IsTrue(again.Wardrobe.Owns("cobalt"));
        }
    }
}
