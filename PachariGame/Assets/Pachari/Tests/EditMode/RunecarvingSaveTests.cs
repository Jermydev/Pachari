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
    /// <summary>A save from before Runecarving loses no recipe, no work and no reward, and makes no shortcut out of it.</summary>
    public class RunecarvingSaveTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static SaveData Copy(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));

        /// <summary>A save of version 35, eight hours old, with this Woodworking level and this job running.</summary>
        private static SaveData Old(SkillDatabase db, int woodworking, string job = null)
        {
            var session = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db).WithoutPetLuck();
            session.Skills.SetXp("woodworking", XpTable.XpForLevel(woodworking));
            if (job != null) foreach (var need in db.FindAction(job).Ingredients) session.Inventory.Add(need.item.Id, need.quantity * 100_000L);
            var data = session.SaveDataAsOf(DateTime.UtcNow.AddHours(-8).Ticks);
            (data.version, data.currentActionId, data.keptRecipes) = (35, job ?? "", null);
            return data;
        }

        private static List<SkillAction> StaffsAndWands(SkillDatabase db) => db.Get("runecarving").Actions.Where(a => a.Category is "Staves" or "Wands").ToList();

        [Test]
        public void WhatWoodworkingHadOpenedStaysOpenForGood([Values(1, 12, 30, 57, 99)] int level)
        {
            var db = Database();
            var session = GameSession.FromSave(0, Old(db, level), db);
            for (int start = 1; start <= 2; start++)
            {
                Assert.AreEqual(XpTable.XpForLevel(level), session.Skills.GetXp("woodworking"));
                Assert.AreEqual(1, session.Skills.GetLevel("runecarving"), "everybody begins at one");
                foreach (var recipe in StaffsAndWands(db)) Assert.AreEqual(recipe.RequiredLevel <= Math.Max(1, level), recipe.IsUnlocked(session.Skills), $"{recipe.Id} at {level}, start {start}");
                foreach (var recipe in db.Get("runecarving").Actions.Where(a => a.Item.IsRune || a.MakesSpecialGear)) Assert.AreEqual(recipe.RequiredLevel <= 1, recipe.IsUnlocked(session.Skills), recipe.Id);
                Assert.AreEqual(start == 1 && level > 1, session.LoadNotes.Contains(GameSession.RunecarvingNote), "told once");
                session = GameSession.FromSave(0, Copy(session.ToSaveData(DateTime.UtcNow)), db);
            }
        }

        [Test]
        public void ANewPlayerLearnsThemWithRunecarving()
        {
            var db = Database();
            var fresh = GameSession.CreateNew(0, "New", DateTime.UtcNow, db);
            fresh.Skills.SetXp("woodworking", XpTable.XpForLevel(80));
            var again = GameSession.FromSave(0, Copy(fresh.ToSaveData(DateTime.UtcNow)), db);
            Assert.IsEmpty(again.Skills.KeptRecipes);
            CollectionAssert.DoesNotContain(again.LoadNotes, GameSession.RunecarvingNote);
            Assert.AreEqual(1, StaffsAndWands(db).Count(a => a.IsUnlocked(again.Skills)), "the Pine Staff");
        }

        [Test]
        public void AStaffThatWasBeingCarvedGoesOnAllNight()
        {
            var db = Database();
            var data = Old(db, 40, "woodworking.yew_staff");
            var session = GameSession.FromSave(0, Copy(data), db);
            Assert.AreEqual("woodworking.yew_staff", session.Runner.Current?.Id);
            var report = session.ApplyOfflineProgress(data.LastSavedUtc, DateTime.UtcNow);
            Assert.Greater(report.Completions, 9000);
            Assert.GreaterOrEqual(session.Inventory.Count("yew_staff"), report.Completions);
            Assert.AreEqual(XpTable.XpForLevel(40), session.Skills.GetXp("woodworking"), "it is no Woodworking any more");
            Assert.Greater(session.Skills.GetXp("runecarving"), 0);
        }

        /// <summary>Woodworking 99 can carve Heartwood Staffs at once. They pay like the Pine Staff until Runecarving is there, or 170 of them would be 60 levels.</summary>
        [Test]
        public void ARecipeAboveYourLevelPaysOnlyWhatYourOwnLevelPays()
        {
            var db = Database();
            var session = GameSession.FromSave(0, Old(db, 99), db).WithoutPetLuck();
            var best = db.FindAction("woodworking.starwood_staff");
            Assert.AreEqual(db.FindAction("woodworking.pine_staff").Xp, session.Runner.ExperienceFor(best));
            foreach (int level in new[] { 1, 9, 24, 41, 70, 94, 95, 99 })
            {
                session.Skills.SetXp("runecarving", XpTable.XpForLevel(level));
                int own = StaffsAndWands(db).Where(a => a.RequiredLevel <= level).Max(a => a.Xp);
                foreach (var recipe in StaffsAndWands(db)) Assert.AreEqual(Math.Min(own, recipe.Xp), recipe.XpFor(session.Skills), $"{recipe.Id} at {level}");
            }
            // A night of the best staff without its level is no way up.
            session.Skills.SetXp("runecarving", 0);
            Assert.Less(XpTable.LevelForXp(9600 * session.Runner.ExperienceFor(best)), 40);
        }

        [Test]
        public void StopAtALevelMeansTheNewSkill()
        {
            var db = Database();
            var data = Old(db, 40, "woodworking.yew_staff");
            data.workGoals = new List<WorkGoal>
            {
                new() { id = "woodworking.yew_staff", skill = "woodworking", level = 50 },
                new() { id = "woodworking.yew_bow", skill = "woodworking", level = 50 },
                new() { id = "woodworking.oak_staff", amount = 200, done = 80 },
            };
            var session = GameSession.FromSave(0, data, db);
            var goals = session.WorkGoals.All.ToDictionary(g => g.id);
            Assert.AreEqual(("runecarving", 50), (goals["woodworking.yew_staff"].skill, goals["woodworking.yew_staff"].level));
            Assert.AreEqual(("woodworking", 50), (goals["woodworking.yew_bow"].skill, goals["woodworking.yew_bow"].level));
            Assert.AreEqual((200L, 80L), (goals["woodworking.oak_staff"].amount, goals["woodworking.oak_staff"].done));
            session.Skills.SetXp("runecarving", XpTable.XpForLevel(50));
            Assert.IsTrue(session.WorkGoals.IsMet(goals["woodworking.yew_staff"]));
        }

        [Test]
        public void FinishedSetsAreNotPaidTwiceAndTheirTitlesStay()
        {
            var db = Database();
            var data = Old(db, 99);
            data.itemSetsDone = new List<string> { "woodworking.Staves", "woodworking.Bows" };
            data.itemSetsReady = new List<string> { "woodworking.Wands" };
            data.titlesEarned = new List<string> { "set.woodworking.Staves", "skill.woodworking" };
            (data.titleShown, data.badgesShown) = ("set.woodworking.Staves", new List<string> { "set.woodworking.Staves", "skill.woodworking" });
            data.statistics.foundItemIds = data.statistics.foundItemIds.Concat(StaffsAndWands(db).Select(a => a.Item.Id)).Distinct().ToList();
            var session = GameSession.FromSave(0, data, db);
            for (int start = 1; start <= 2; start++)
            {
                session.ItemSets.Check();
                Assert.IsTrue(session.ItemSets.IsClaimed("runecarving.Staves"));
                Assert.IsTrue(session.ItemSets.IsClaimed("woodworking.Bows"));
                Assert.IsFalse(session.ItemSets.CanClaim("runecarving.Staves"));
                Assert.IsTrue(session.ItemSets.CanClaim("runecarving.Wands"), "finished before, and not claimed yet");
                Assert.AreEqual("set.runecarving.Staves", session.Titles.Chosen?.Id);
                CollectionAssert.AreEqual(new[] { "set.runecarving.Staves", "skill.woodworking" }, session.Titles.BadgeIds);
                session = GameSession.FromSave(0, Copy(session.ToSaveData(DateTime.UtcNow)), db);
            }
        }

        /// <summary>The third camp goal of the day of the update may be another craft: work for the old one does not count for it.</summary>
        [Test]
        public void OnTheDayOfTheUpdateTheCampGoalCountsItsOwnWork()
        {
            var db = Database();
            long today = CampGoalCalendar.DayOf(DateTime.UtcNow);
            for (long day = today - 6; day <= today; day++)
            {
                var data = Old(db, 40);
                data.campGoalDay = day;
                data.campGoals = Enumerable.Range(0, 3).Select(_ => new CampGoalEntry { done = 40, alone = 20 }).ToList();
                var goals = new CampGoals(DateTime.UtcNow);
                goals.Restore(data, 0);
                bool same = CampGoalCalendar.CraftBefore(day) == goals.Goals[2].SkillId;
                CollectionAssert.AreEqual(new[] { 40, 40, same ? 40 : 0 }, Enumerable.Range(0, 3).Select(goals.Own));
                data.version = SaveData.CurrentVersion;
                goals.Restore(data, 0);
                Assert.AreEqual(40, goals.Own(2));
            }
        }
    }
}
