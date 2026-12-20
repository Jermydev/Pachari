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
    /// <summary>The short part of the welcome back window: best finds, levels and gold.</summary>
    public class WelcomeSummaryTests
    {
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private static ItemDefinition Item(string id, int value, string rarity = "")
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.EditorInit(id, id, value);
            item.EditorSetRarity(rarity);
            return item;
        }

        [Test]
        public void RareAndLegendaryFindsComeFirstAndAllOfThemShow()
        {
            var skills = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).Skills;
            var report = new OfflineReport();
            report.Produced.Add((Item("logs", 100), 5000));
            for (int i = 0; i < 5; i++) report.Produced.Add((Item("rare" + i, 1, "Rare"), 1));
            report.Produced.Add((Item("crown", 1, "Legendary"), 1));
            var summary = WelcomeSummary.For(report, skills, database.FindItem);
            Assert.AreEqual("crown", summary.Finds[0].Item.Id);
            Assert.AreEqual(6, summary.Finds.Count, "a rare find is never hidden in the long list");
            Assert.IsTrue(summary.Finds.All(f => f.Golden));

            report.Produced.RemoveAll(p => p.item.Id != "logs");
            for (int i = 0; i < 6; i++) report.Produced.Add((Item("stick" + i, 1), 10 + i));
            summary = WelcomeSummary.For(report, skills, database.FindItem);
            Assert.AreEqual(WelcomeSummary.FindsShown, summary.Finds.Count);
            Assert.AreEqual("logs", summary.Finds[0].Item.Id, "then what is worth most");
            Assert.IsFalse(summary.HasGold);
        }

        [Test]
        public void ARealNightAwayShowsItsLevelsAndItsItems()
        {
            var now = DateTime.UtcNow;
            var session = GameSession.CreateNew(0, "t", now, database);
            Assert.IsTrue(session.Runner.TryStart(database.FindAction("woodcutting.pine_logs") ?? database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1)));
            var report = session.ApplyOfflineProgress(now.AddHours(-8), now);
            var summary = WelcomeSummary.For(report, session.Skills, database.FindItem);
            Assert.Greater(summary.Finds.Count, 0);
            var gain = summary.Gains.Single();
            Assert.AreEqual(("woodcutting", report.LevelBefore, report.LevelAfter), (gain.SkillId, gain.From, gain.To));
            Assert.Greater(gain.To, gain.From);
            Assert.AreEqual(0, WelcomeSummary.For(null, session.Skills, database.FindItem).Finds.Count);
        }
    }
}
