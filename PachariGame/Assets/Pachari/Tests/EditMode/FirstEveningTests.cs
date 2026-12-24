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
    /// <summary>
    /// The first evening: nobody stands beside a field, a fight comes in between, and what goods are made from is asked for in time. Who
    /// had begun a quest before something was added to it has no more to do than before.
    /// </summary>
    public class FirstEveningTests
    {
        private const string Wheat = "quest.farming.first-harvest", Supper = "quest.cooking.first-supper", Hoods = "quest.act1.scout-hoods", Copper = "quest.smithing.first-shift";

        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Evening", DateTime.UtcNow, database).WithoutPetLuck();
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);
        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private static QuestProgressEntry Claimed(QuestDefinition quest) => new() { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal };

        private void ComeTo(int stop, params string[] doneAsWell)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop || doneAsWell.Contains(q.Id)).Select(Claimed), 0);
            Quests.TakeNext();
        }

        private void Reload(Action<SaveData> change)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change(data);
            session = GameSession.FromSave(0, data, database);
        }

        // ---- The field ----

        [Test]
        public void TheWheatGrowsBesideTwoStopsOfOtherWork()
        {
            Level("cooking", 5);
            ComeTo(5);
            CollectionAssert.AreEquivalent(new[] { Wheat, Supper, Hoods }, Quests.GetActiveOrAvailable().Select(q => q.Id));
            Reload(_ => { }); // the line tells the news first, and a journal that was only loaded has none
            Assert.AreEqual("What comes next opens when these are done. No Thorns on the Sack has time.", QuestBoardWords.Status(Quests, QuestJournalView.Active));
            ComeTo(5, Supper, Hoods);
            Assert.AreEqual(6, Quests.CurrentStop, "the story goes on while it grows");
            Assert.IsTrue(Quests.GetProgress(Wheat).accepted);
            Assert.IsFalse(Quests.IsLeftBehind(Quest(Wheat)), "it still belongs to the story");
            CollectionAssert.Contains(Quests.GetActiveOrAvailable().Select(q => q.Id), Wheat);
            // Before the first dungeon it has to be done.
            ComeTo(7, "quest.combat.goblins-at-the-gate", "quest.act1.three-ways");
            Assert.AreEqual(7, Quests.CurrentStop);
            StringAssert.Contains("Finish first: No Thorns on the Sack", Quests.UnlockReason(Quest("quest.act1.last-stand")));
        }

        [Test]
        public void ThereIsMoreWorkBesideTheWheatThanItNeedsToGrow()
        {
            var crop = database.Get("farming").Crops.Single(c => c.Id == "wheat");
            int harvests = (Quest(Wheat).Parts[0].Count + crop.HarvestQuantity - 1) / crop.HarvestQuantity;
            Assert.LessOrEqual(harvests * crop.GrowthHours, 1, "played, the two stops take about an hour and a half");
            Assert.AreEqual((5, 7), (Quest(Wheat).Opens, Quest(Wheat).Stop));
            foreach (var other in Quests.Definitions.Where(q => q.Id != Wheat)) Assert.AreEqual(other.Opens, other.Stop, other.Id);
        }

        [Test]
        public void AnOlderSaveThatStandsBehindTheWheatIsNotHeldUpByIt()
        {
            foreach (int from in new[] { 6, 7 })
            {
                Quests.Restore(Quests.Definitions.Where(q => q.Opens < from && q.Id != Wheat).Select(Claimed).Append(new QuestProgressEntry { id = Wheat, accepted = true }), from, 6);
                Assert.AreEqual(from, Quests.CurrentStop);
                Assert.IsTrue(Quests.IsLeftBehind(Quest(Wheat)), "it still pays, but nothing waits for it");
            }
        }

        // ---- The fights ----

        [Test]
        public void NoStopBetweenTheFirstFightAndTheFirstDungeonIsWithoutAFightForLong()
        {
            var fights = Quests.Definitions.Where(q => q.ActNumber == 1 && (q.Objective == QuestObjectiveKind.EnemyDefeats || q.Parts.Any(p => p.Kind == QuestPartKind.Defeat))).Select(q => q.Opens).Distinct().ToList();
            CollectionAssert.AreEqual(new[] { 2, 5, 6, 7, 8 }, fights);
        }

        [Test]
        public void TheTwoShortFightsAreWonWithThePotionsOfTheStoryAndNoArmourAtAll([Values("melee", "ranged", "magic")] string style)
        {
            UnityEngine.Random.InitState(5);
            if (style != "melee") Assert.IsTrue(session.Inventory.Add(style == "ranged" ? "rough_bow" : "pine_staff", 1) && session.Combat.TryEquipItem(style, EquipmentSlot.Tool, database.FindItem(style == "ranged" ? "rough_bow" : "pine_staff")), session.Combat.LastMessage);
            session.Skills.AddXp(style, 500); // the reward of the first fight, which gave its potions, too
            session.Inventory.Add("tiny_health_potion", 10);
            foreach (string id in new[] { Hoods, Copper })
            {
                var part = Quest(id).Parts.Single(p => p.Kind == QuestPartKind.Defeat);
                var (area, enemy) = NextSteps.EnemyOf(database, part.TargetId);
                Assert.AreEqual("goblin_forest", area.Id);
                Assert.IsTrue(session.Combat.IsStrongEnough(session.Combat.NextPotion, enemy, style), $"the page of the area says so: {enemy.Id}");
                long before = session.Combat.DefeatedCount(enemy.Id);
                session.Combat.StartAreaCombat(area, enemy, style);
                Assert.IsTrue(session.Combat.IsActive, session.Combat.LastMessage);
                double seconds = 0;
                for (; session.Combat.DefeatedCount(enemy.Id) < before + part.Count && seconds < 600; seconds += .1) session.Combat.Tick(.1f);
                Assert.IsFalse(session.Combat.IsDead, $"{enemy.Id} with {style}");
                Assert.That(seconds / 60, Is.InRange(.5, 3.2), $"{part.Count} {enemy.Id} with {style}: short");
                Assert.Greater(session.Inventory.Count("tiny_health_potion"), 0, $"{enemy.Id} with {style}: some potions are left");
                session.Combat.Stop();
            }
        }

        [Test]
        public void TheLineOfAFightNamesTheEnemyAndTheWayThere()
        {
            Level("cooking", 5);
            ComeTo(5);
            var part = Quest(Hoods).Parts.Single(p => p.Kind == QuestPartKind.Defeat);
            Assert.AreEqual("Wins against Duskcap", NextSteps.PartName(database, part));
            var way = NextSteps.PartGoal(session, database, part);
            Assert.AreEqual(("Fight Duskcap in Goblin Forest.", SearchGroup.Areas, "goblin_forest", "duskcap"), (way.Value.text, way.Value.link.Group, way.Value.link.Id, way.Value.link.Extra));
            Quests.RecordEnemyDefeat("goblin_scout", "melee");
            Assert.AreEqual(0, Quests.DoneOf(Quest(Hoods), part), "only this one counts");
            for (int i = 0; i < 8; i++) Quests.RecordEnemyDefeat("duskcap", i % 2 == 0 ? "magic" : "ranged");
            Assert.AreEqual(0, Quests.LeftOf(Quest(Hoods), part), "in any style");
        }

        // ---- Levels behind the goods ----

        [Test]
        public void ALevelBehindTheGoodsIsNeverMoreThanEightAboveWhatWasAskedBefore()
        {
            // Not even in the first hour. The levels of the goods themselves stand on the card and have their own test (NoSkillHasToJump).
            var asked = new Dictionary<string, int>();
            var springs = new List<string>();
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Opens))
            {
                var now = new List<(string skill, int level)>();
                var own = new Dictionary<string, int>(); // what a line of this stop asks for openly
                foreach (var part in stop.SelectMany(q => q.Parts))
                    if (part.Kind == QuestPartKind.Level) now.Add((part.TargetId, part.Count));
                    else if (part.Kind == QuestPartKind.Bring && QuestGoods.MakerOf(database, part.TargetId) is { } maker) own[maker.skill.Id] = Math.Max(own.GetValueOrDefault(maker.skill.Id), maker.level);
                foreach (var part in stop.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring))
                    foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId))
                    {
                        now.Add((skill, level));
                        if (level > own.GetValueOrDefault(skill) && level > asked.GetValueOrDefault(skill, 1) + 8) springs.Add($"stop {stop.Key}: {part.TargetId} needs {skill} {level}, asked for before: {asked.GetValueOrDefault(skill)}");
                    }
                foreach (var (skill, level) in now) asked[skill] = Math.Max(asked.GetValueOrDefault(skill), level);
            }
            // Farming has nothing between 70 and 80 that a quest could ask for.
            CollectionAssert.AreEqual(new[] { "stop 51: wyvern_supper needs farming 80, asked for before: 70" }, springs);
        }

        [Test]
        public void ALevelThatIsAskedForAloneClimbsAtMostEight()
        {
            var asked = new Dictionary<string, int>();
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Opens))
            {
                foreach (var part in stop.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Level && p.Since > 0))
                    Assert.LessOrEqual(part.Count, asked.GetValueOrDefault(part.TargetId, 1) + 8, $"stop {stop.Key}: {part.TargetId} {part.Count}, before {asked.GetValueOrDefault(part.TargetId)}");
                foreach (var part in stop.SelectMany(q => q.Parts))
                    if (part.Kind == QuestPartKind.Level) asked[part.TargetId] = Math.Max(asked.GetValueOrDefault(part.TargetId), part.Count);
                    else if (part.Kind == QuestPartKind.Bring) foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId)) asked[skill] = Math.Max(asked.GetValueOrDefault(skill), level);
            }
        }

        [Test]
        public void TheCardAndTheRecipeNameTheMaterialThatNeedsALevel()
        {
            foreach (var skill in database.Skills) Level(skill.Id, 60);
            Level("smithing", 46);
            Assert.AreEqual("Large Empty Bottle needs Smithing 52", QuestBoardWords.Also(session, database, "superior_health_potion", 100));
            var bottle = database.FindSourceAction("superior_health_potion").Ingredients.Single(i => i.item.Id == "large_empty_bottle");
            Assert.AreEqual(("large_empty_bottle", "smithing", 52), QuestGoods.MissingFor(session, database, bottle).Select(m => (m.item.Id, m.skill.Id, m.level)).Single());
            session.Inventory.Add("large_empty_bottle", 1);
            Assert.IsEmpty(QuestGoods.MissingFor(session, database, bottle), "enough for one: the recipe can begin");
            Assert.IsNotNull(QuestBoardWords.Also(session, database, "superior_health_potion", 100), "but not for the quest");
            session.Inventory.Add("superior_health_potion", 100);
            Assert.IsNull(QuestBoardWords.Also(session, database, "superior_health_potion", 0));

            foreach (var skill in database.Skills) Level(skill.Id, 5);
            Assert.AreEqual("Coal needs Mining 10", QuestBoardWords.Also(session, database, "copper_bar", 1));
            Assert.AreEqual("Pine Logs need Woodcutting 7", QuestBoardWords.Needs(database.FindItem("pine_logs"), database.Get("woodcutting"), 7));
        }

        // ---- Saves ----

        [Test]
        public void WhoHadBegunAQuestHasNothingMoreToDoThanBefore()
        {
            var grown = Quests.Definitions.Where(q => q.Parts.Any(p => p.Since > 0)).ToList();
            Assert.AreEqual(14, grown.Count);
            foreach (var (plan, version) in new[] { (6, 21), (7, 24) })
            foreach (var quest in grown)
                foreach (double share in new[] { 0, .5, 1 })
                {
                    var old = quest.Parts.Where(p => p.Since <= plan).ToList();
                    var gave = old.Select(p => new QuestPartEntry { key = p.Key, count = (int)(p.Count * share) }).Where(p => p.count > 0).ToList();
                    int finished = old.Count(p => (int)(p.Count * share) >= p.Count);
                    Reload(data => (data.version, data.storyPlan, data.storyFrom, data.quests) = (version, plan, 0, Quests.Definitions.Where(q => q.Stop < quest.Opens).Select(Claimed)
                        .Append(new QuestProgressEntry { id = quest.Id, accepted = true, progress = old.Count == 1 ? (int)(old[0].Count * share) : finished, parts = gave }).ToList()));
                    foreach (var part in quest.Parts)
                        Assert.AreEqual(part.Since > plan ? 0 : part.Count - (int)(part.Count * share), Quests.LeftOf(quest, part), $"{quest.Id} from plan {plan}, {share:0%} given: {part.Key}");
                    Assert.AreEqual(share == 1, Quests.GetReadyToClaim().Any(q => q.Id == quest.Id), $"{quest.Id}: all was given, so it is done");
                    var kept = quest.Parts.Select(p => Quests.DoneOf(quest, p)).ToList();
                    Reload(_ => { });
                    CollectionAssert.AreEqual(kept, quest.Parts.Select(p => Quests.DoneOf(quest, p)), $"{quest.Id}: the same after the next start");
                }
        }

        [Test]
        public void ASaveFromTheNewPlanKeepsWhatIsStillToDo()
        {
            Level("cooking", 5);
            ComeTo(5);
            Quests.RecordEnemyDefeat("duskcap", "melee");
            Reload(_ => { });
            Assert.AreEqual(5, Quests.LeftOf(Quest(Hoods), Quest(Hoods).Parts.Single(p => p.Kind == QuestPartKind.Defeat)));
            Assert.AreEqual(6, Quests.LeftOf(Quest(Wheat), Quest(Wheat).Parts.Single(p => p.Kind == QuestPartKind.Level)), "Mining 1 of 7");
        }
    }
}
