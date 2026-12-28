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
    /// <summary>A bonus that a card promises counts wherever that work is done: at the cauldron, on the farm, behind a shield and while the game is closed.</summary>
    public class BonusCountsTests
    {
        private static readonly DateTime T0 = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession New(string skill, int level)
        {
            var session = GameSession.CreateNew(0, "Tester", T0, database).WithoutPetLuck();
            session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            return session;
        }

        private GameSession Reopened(GameSession session)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(T0)));
            data.lastSavedUtcTicks = data.clockMarkUtcTicks = T0.Ticks;
            return GameSession.FromSave(0, data, database).WithoutPetLuck();
        }

        private void Choose(GameSession session, string skill, int tier, int option)
        {
            session.AddTestGold(10_000_000);
            Assert.IsTrue(session.Choices.Choose(MasteryChoiceCatalog.Find(skill, tier), option), $"{skill} {tier}");
        }

        // ---- the farm ----

        private long Growth(GameSession session) => session.Farming.GetPlot(0).growthDurationTicks;

        [Test]
        public void ACropThatPlantsItselfAgainTakesTheSpeedOfNow()
        {
            var session = New("farming", 9);
            Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
            long slow = Growth(session);
            session.Skills.SetXp("farming", XpTable.XpForLevel(90)); // four steps of Mastery make crops faster
            long fast = session.Farming.GrowthTicks(session.Farming.GetCrop("wheat"));
            Assert.Less(fast, slow);
            Assert.AreEqual(slow, Growth(session), "what grows already keeps its time");
            long ripe = session.Farming.GetPlot(0).nextHarvestUtcTicks;
            session.Farming.Tick(new DateTime(ripe, DateTimeKind.Utc));
            Assert.AreEqual((fast, ripe + fast), (Growth(session), session.Farming.GetPlot(0).nextHarvestUtcTicks));
        }

        [Test]
        public void TheFarmBringsAsMuchAwayAsWithTheGameOpen()
        {
            (long xp, long next) After(bool open)
            {
                var session = New("farming", 9);
                Assert.IsTrue(session.Farming.TryPlant(0, "wheat", T0));
                session.Skills.SetXp("farming", XpTable.XpForLevel(90));
                long before = session.Skills.GetXp("farming");
                if (open) for (int minute = 1; minute <= 600; minute++) session.Farming.Tick(T0.AddMinutes(minute));
                else session.Farming.Tick(T0.AddMinutes(600));
                return (session.Skills.GetXp("farming") - before, session.Farming.GetPlot(0).nextHarvestUtcTicks);
            }
            Assert.AreEqual(After(true).next, After(false).next);
            Assert.AreEqual(After(true).xp, After(false).xp, 25, "each harvest is rounded for itself");
        }
    }
}
