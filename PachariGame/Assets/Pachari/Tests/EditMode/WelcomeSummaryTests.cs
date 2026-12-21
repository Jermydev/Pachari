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
        public void WhatTheWorkWasForComesBeforeRarerFinds()
        {
            var skills = GameSession.CreateNew(0, "t", DateTime.UtcNow, database).Skills;
            var smelt = database.Get("smithing").Actions.First(a => a.Item?.Id == "iron_bar");
            var report = new OfflineReport { Action = smelt };
            for (int i = 0; i < 5; i++) report.Produced.Add((Item("bellows" + i, 5000, "Uncommon"), 4));
            report.Produced.Add((Item("crown", 1, "Legendary"), 1));
            report.Produced.Add((smelt.Item, 10521));
            var summary = WelcomeSummary.For(report, skills, database.FindItem);
            CollectionAssert.AreEqual(new[] { "iron_bar", "crown" }, summary.Finds.Take(2).Select(f => f.Item.Id));
            Assert.AreEqual(WelcomeSummary.FindsShown, summary.Finds.Count);
            Assert.AreEqual(10521, summary.Finds[0].Count);

            report.Produced.RemoveAll(p => p.item.Id == "crown");
            summary = WelcomeSummary.For(report, skills, database.FindItem);
            var story = WelcomeStory.For(report, summary, new WelcomeStory.Facts());
            StringAssert.Contains(smelt.Item.DisplayName, story.Headline, "the headline tells of the work, not of old bellows");

            // All of it was sold on arrival: nothing is made up.
            report.Produced.RemoveAll(p => p.item == smelt.Item);
            Assert.IsNull(WelcomeSummary.For(report, skills, database.FindItem).Product);
        }

        [Test]
        public void AFishingTripShowsTheCommonestCatchFirst()
        {
            var report = new OfflineReport { Action = database.Get("fishing").Actions.First(a => a.CatchesFromTool) };
            report.Produced.Add((Item("pearl", 900, "Rare"), 1));
            report.Produced.Add((Item("boot", 1), 20));
            report.Produced.Add((Item("trout", 3), 400));
            var summary = WelcomeSummary.For(report, null, database.FindItem);
            CollectionAssert.AreEqual(new[] { "trout", "pearl", "boot" }, summary.Finds.Select(f => f.Item.Id));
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
