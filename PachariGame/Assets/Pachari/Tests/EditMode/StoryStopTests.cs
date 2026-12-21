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
    /// <summary>The main story asks for every skill, stops until all quests of a stop are done, takes goods fairly, and older saves keep their place.</summary>
    public class StoryStopTests
    {
        private const string Hoods = "quest.act1.scout-hoods", Wheat = "quest.farming.first-harvest", Supper = "quest.cooking.first-supper";

        // The story before it had stops, in its order.
        private static readonly string[] OldStory =
        {
            "quest.woodcutting.first-chips", "quest.mining.first-vein", "quest.fishing.cast-and-catch", "quest.herbalism.first-bundle", Wheat, Supper,
            "quest.smithing.first-shift", "quest.combat.goblins-at-the-gate", "quest.act1.last-stand",
            "quest.act2.deep-veins", "quest.act2.fertile-ground", "quest.act2.forge-armor", "quest.act2.potions-for-the-watch", "quest.act2.clear-the-highway", "quest.act2.stormglass-finale",
            "quest.act3.kiln_king", "quest.act3.drowned_crown", "quest.act3.antler_saint", "quest.act3.eclipse_queen", "quest.act3.astral_hydra",
            "quest.act4.cold-stars", "quest.act4.deep-ore", "quest.act4.ward-bars", "quest.act4.sentinel-ledger", "quest.act4.long-dark", "quest.act4.hollow-throne",
        };

        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Story", DateTime.UtcNow, database);
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);
        private QuestPart Part(string id, string target) => Quest(id).Parts.Single(p => p.TargetId == target);
        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private static QuestProgressEntry Claimed(QuestDefinition quest) => new() { id = quest.Id, accepted = true, claimed = true, progress = quest.Goal };

        private void ComeToStopOf(string id)
        {
            Quests.Restore(Quests.Definitions.Where(q => q.Stop < Quest(id).Stop).Select(Claimed), 0);
            Quests.TakeNext();
        }

        private void Reload(Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            change?.Invoke(data);
            session = GameSession.FromSave(0, data, database);
        }

        // ---- What it asks for ----

        // The skills behind an item and the levels they need: its own work and that of everything it is made from.
        private void SkillsOf(ItemDefinition item, Dictionary<string, int> skills)
        {
            if (item == null || QuestGoods.MakerOf(database, item.Id) is not { } maker) return;
            skills[maker.skill.Id] = Math.Max(skills.GetValueOrDefault(maker.skill.Id, 1), maker.level);
            if (database.FindSourceAction(item.Id) is { } recipe) foreach (var need in recipe.Ingredients) SkillsOf(need.item, skills);
        }

        [Test]
        public void EveryActHasSomethingToDoForEverySkill([Values(1, 2, 3, 4)] int act)
        {
            var touched = new Dictionary<string, int>();
            foreach (var quest in Quests.Definitions.Where(q => q.ActNumber == act))
            {
                if (quest.SkillId != null) touched[quest.SkillId] = 1;
                if (quest.Objective == QuestObjectiveKind.EnemyDefeats) touched["melee"] = 1; // any style will do
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Bring) SkillsOf(database.FindItem(part.TargetId), touched);
                    else if (part.Kind == QuestPartKind.Level) touched[part.TargetId] = 1;
                    else if (part.Kind == QuestPartKind.Defeat) touched[part.Style] = 1;
            }
            CollectionAssert.IsSubsetOf(database.Skills.Select(s => s.Id), touched.Keys);
            Assert.AreEqual(16, database.Skills.Count(s => s != null));
        }

        [Test]
        public void GoodsCanBeMadeAndRiseInStepWithTheFights()
        {
            int combat = 1;
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                Assert.LessOrEqual(stop.Count(), 3, $"stop {stop.Key}");
                if (stop.Any(q => q.IsActFinal)) Assert.AreEqual(1, stop.Count(), "a finale stands alone");
                combat = Math.Max(combat, stop.Where(q => q.RequiredSkillId == "combat").Select(q => q.RequiredSkillLevel).DefaultIfEmpty(1).Max());
                foreach (var quest in stop)
                {
                    Assert.LessOrEqual(quest.Parts.Count, 4, quest.Id);
                    Assert.AreEqual(quest.Parts.Count, quest.Parts.Select(p => p.Key).Distinct().Count(), quest.Id);
                    foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring))
                    {
                        var item = database.FindItem(part.TargetId);
                        Assert.IsNotNull(item, $"{quest.Id}: {part.TargetId}");
                        Assert.IsNotNull(item.Icon, part.TargetId);
                        Assert.AreNotEqual(GearRarity.Legendary, item.GearRarity, part.TargetId);
                        Assert.IsNotNull(QuestGoods.MakerOf(database, item.Id), $"{quest.Id}: nothing makes {part.TargetId}");
                        int level = QuestGoods.MakerOf(database, item.Id).Value.level;
                        Assert.LessOrEqual(level, quest.ActNumber < 3 ? 30 : combat + 6, $"{quest.Id}: {part.TargetId} needs {level}");
                    }
                }
            }
        }

        [Test]
        public void NoSkillHasToJumpFurtherThanItsTrainingGoes()
        {
            var last = new Dictionary<string, int>();
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                var now = new Dictionary<string, int>(last);
                foreach (var part in stop.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring))
                    SkillsOf(database.FindItem(part.TargetId), now);
                foreach (var pair in now)
                    if (stop.Key > 9 && last.TryGetValue(pair.Key, out int before))
                        Assert.LessOrEqual(pair.Value - before, pair.Key is "mining" or "alchemy" or "fishing" ? 25 : stop.Key < 15 ? 20 : 18, $"stop {stop.Key}: {pair.Key} from {before} to {pair.Value}");
                last = now;
            }
        }

        [Test]
        public void EveryRewardExistsAndThePayRisesThroughTheStops()
        {
            foreach (var quest in Quests.Definitions)
            {
                Assert.AreEqual(quest.ItemRewards.Count + quest.ActItemRewards.Count, Quests.GetResolvedRewards(quest).Count, quest.Id);
                Assert.Greater(quest.GoldReward, 0, quest.Id);
                Assert.Greater(quest.XpReward, 0, quest.Id);
                Assert.IsTrue(quest.XpSkillId == QuestDefinition.AnyStyle || database.Get(quest.XpSkillId) != null, quest.Id);
                StringAssert.DoesNotContain(" - ", quest.Description);
            }
            var goods = Quests.Definitions.Where(q => q.ActNumber > 1 && q.Parts.Any(p => p.Kind == QuestPartKind.Bring) && q.OldGoal == 0).GroupBy(q => q.Stop).Select(s => s.Max(q => q.XpReward)).ToList();
            for (int i = 1; i < goods.Count; i++) Assert.GreaterOrEqual(goods[i], goods[i - 1] * .9, $"goods stop {i}");
            for (int level = 2; level <= 99; level++)
            {
                Assert.GreaterOrEqual(QuestPay.Gold(level, 1), QuestPay.Gold(level - 1, 1), $"gold {level}");
                Assert.GreaterOrEqual(QuestPay.Xp(level, 1), QuestPay.Xp(level - 1, 1), $"xp {level}");
                Assert.GreaterOrEqual(QuestPay.FightXp(level, 1), QuestPay.FightXp(level - 1, 1), $"fight {level}");
            }
        }

        [Test]
        public void ThreeQuestsWithFightsStandBetweenCombat75And90()
        {
            var between = Quests.Definitions.Where(q => q.RequiredSkillId == "combat" && q.RequiredSkillLevel is > 75 and < 90).ToList();
            CollectionAssert.AreEqual(new[] { "clock_king", "winter_king", null }, between.Select(q => q.TargetEnemyId));
            Assert.AreEqual(20, between[2].Parts.Single(p => p.Kind == QuestPartKind.TowerFloor).Count);
            Assert.GreaterOrEqual(TowerCatalog.FairFloor(between[2].RequiredSkillLevel), 20, "a prepared player of that level cannot fall there");
            foreach (var quest in between.Take(2)) Assert.IsTrue(database.Dungeons.Any(d => d.Waves.Last().Enemy.Id == quest.TargetEnemyId));
        }

        // ---- The stop ----

        [Test]
        public void TheStoryStopsUntilEveryQuestOfTheStopIsClaimed()
        {
            foreach (string skill in new[] { "melee", "defence", "cooking" }) Level(skill, 40);
            ComeToStopOf(Wheat);
            CollectionAssert.AreEquivalent(new[] { Wheat, Supper, Hoods }, Quests.GetActiveOrAvailable().Select(q => q.Id));
            Assert.AreEqual(3, Quests.ActiveCount, "they began side by side");
            var next = Quests.GetNextLocked();
            StringAssert.Contains("Finish first: A Plot Worth Keeping, Supper for the Scouts and Hoods for the Scouts", Quests.UnlockReason(next));

            session.Inventory.Add("wheat", 10);
            session.Inventory.Add("chicken_leather_hood", 4);
            session.Inventory.Add("chicken_feather", 40);
            Assert.IsTrue(Quests.HandOver(Wheat) && Quests.TryClaim(Wheat));
            Assert.IsTrue(Quests.HandOver(Hoods) && Quests.TryClaim(Hoods));
            Assert.IsFalse(Quests.IsUnlocked(next), "one is still open");
            StringAssert.Contains("Finish first: Supper for the Scouts", Quests.UnlockReason(next));
            Assert.IsNull(Quests.TakeNext());

            Quests.RecordAction(database.Get("cooking").Actions.First(a => a.RequiredLevel == 1), 18);
            Assert.IsTrue(Quests.TryClaim(Supper));
            Assert.IsTrue(Quests.GetProgress(next.Id)?.accepted, "now the next ones began");
            StringAssert.Contains("New quests: ", Quests.LastMessage);
        }

        [Test]
        public void AQuestOfTheStopThatWaitsForALevelHoldsOnlyItselfUp()
        {
            ComeToStopOf(Wheat);
            Assert.AreEqual(2, Quests.ActiveCount);
            Assert.AreEqual(Supper, Quests.WaitingForLevel?.Id);
            session.Skills.AddXp("cooking", XpTable.XpForLevel(5));
            Assert.IsTrue(Quests.GetProgress(Supper)?.accepted, "it began with the level");
        }

        // ---- Handing over ----

        [Test]
        public void APartOfTheGoodsCanBeGivenAndIsKeptInTheSave()
        {
            ComeToStopOf(Hoods);
            Assert.IsFalse(Quests.HandOver(Hoods), "nothing there");
            session.Inventory.Add("chicken_leather_hood", 1);
            session.Inventory.Add("chicken_feather", 100);
            Assert.IsTrue(Quests.HasGoodsFor(Quest(Hoods)), "all the feathers");
            Assert.IsTrue(Quests.HandOver(Hoods));
            StringAssert.Contains("Handed over: 1 × ", Quests.LastMessage);
            Assert.AreEqual((0L, 60L), (session.Inventory.Count("chicken_leather_hood"), session.Inventory.Count("chicken_feather")));
            Assert.AreEqual((1, 40, 1), (Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_leather_hood")), Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_feather")), Quests.GetProgress(Hoods).progress));

            Reload();
            Assert.AreEqual(1, Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_leather_hood")));
            Assert.IsFalse(Quests.HandOver(Hoods), "feathers are given already");
            session.Inventory.Add("chicken_leather_hood", 5);
            Assert.IsTrue(Quests.HandOver(Hoods));
            Assert.AreEqual(2, session.Inventory.Count("chicken_leather_hood"));
            Assert.IsFalse(Quests.HandOver(Hoods), "done");
            Assert.IsTrue(Quests.TryClaim(Hoods));
        }

        [Test]
        public void LockedGoodsTheLastPieceOfAGearSetAndLegendariesStay()
        {
            Level("defence", 10); Level("melee", 10); Level("ranged", 10);
            ComeToStopOf(Hoods);
            var part = Part(Hoods, "chicken_leather_hood");
            var hood = database.FindItem("chicken_leather_hood");
            session.Inventory.Add(hood.Id, 2);
            session.Inventory.Marks.SetLocked(hood.Id, true);
            Assert.AreEqual(0, Quests.CanGive(Quest(Hoods), part), "locked");
            session.Inventory.Marks.SetLocked(hood.Id, false);
            Assert.AreEqual(2, Quests.CanGive(Quest(Hoods), part));

            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Helmet, hood), session.Combat.LastMessage);
            Assert.IsNotNull(session.GearSets.SaveNew("ranged"));
            Assert.AreEqual(1, Quests.CanGive(Quest(Hoods), part), "the worn one is not in the bank, the other is spare");
            foreach (var worn in session.Equipment.All.Where(e => e.itemId == hood.Id).ToList()) session.Equipment.Unequip(worn.skillId, worn.slot, session.Inventory);
            Assert.AreEqual(2, session.Inventory.Count(hood.Id));
            Assert.AreEqual(1, Quests.CanGive(Quest(Hoods), part), "the saved set needs one");

            var legend = database.AllItems.First(i => i != null && i.GearRarity == GearRarity.Legendary);
            session.Inventory.Add(legend.Id, 1);
            Assert.AreEqual(0, Quests.Spare(legend.Id));
        }

        [Test]
        public void TheBankKeepsWhatAQuestStillNeedsAndTheItemSaysSo()
        {
            ComeToStopOf(Hoods);
            session.Inventory.Marks.SetAutoSell("chicken_feather", true);
            Assert.IsFalse(session.ShouldSellOnArrival("chicken_feather"));
            var use = ItemRoutes.Uses(session, database, database.FindItem("chicken_feather")).Single(r => r.Text == "Quest: Hoods for the Scouts");
            Assert.AreEqual(("needs 40", true), (use.Note, use.Open));
            var usedIn = ItemCatalog.GetVisualProvenance(database.FindItem("chicken_feather"), database).Single(g => g.Title == "Used in");
            Assert.IsTrue(usedIn.Entries.Any(i => i.Name == "Quest" && i.Details.Contains("Hoods for the Scouts needs 40")));
            session.Inventory.Add("chicken_feather", 40);
            Quests.HandOver(Hoods);
            Assert.IsTrue(session.ShouldSellOnArrival("chicken_feather"));
            Assert.IsFalse(ItemRoutes.Uses(session, database, database.FindItem("chicken_feather")).Any(r => r.Text == "Quest: Hoods for the Scouts"));
        }

        [Test]
        public void EveryPartKnowsAWayThere()
        {
            foreach (var quest in Quests.Definitions)
                foreach (var part in quest.Parts)
                {
                    var way = NextSteps.PartGoal(session, database, part);
                    Assert.IsNotNull(way?.link, $"{quest.Id}: {part.Key}");
                    Assert.IsNotEmpty(way.Value.text);
                    StringAssert.DoesNotContain("_", NextSteps.PartName(database, part));
                }
        }

        // ---- Wins, levels and floors ----

        [Test]
        public void WinsCountForTheStyleAndOnlyAgainstStrongEnemies()
        {
            const string ridge = "quest.act2.ridge-watch";
            foreach (var skill in database.Skills) Level(skill.Id, 15);
            Level("defence", 1);
            ComeToStopOf(ridge);
            int Done(string style) => Quests.DoneOf(Quest(ridge), Quest(ridge).Parts.Single(p => p.Style == style));
            Quests.RecordEnemyDefeat("goblin_scout", "ranged"); // level 1
            Quests.RecordEnemyDefeat("iron_hound", "melee");
            Assert.AreEqual((0, 0), (Done("ranged"), Done("magic")));
            for (int i = 0; i < 30; i++) Quests.RecordEnemyDefeat("iron_hound", "ranged"); // level 8
            Quests.RecordEnemyDefeat("ember_wisp", "magic");
            Assert.AreEqual((25, 1), (Done("ranged"), Done("magic")));
            Assert.AreEqual(1, Quests.GetProgress(ridge).progress, "one of three parts");
            session.Skills.AddXp("defence", XpTable.XpForLevel(20));
            Assert.AreEqual(2, Quests.GetProgress(ridge).progress, "the level counts by itself");
            session.Skills.SetXp("defence", XpTable.XpForLevel(18)); // a fall took some of it
            Quests.TakeNext();
            Assert.AreEqual(2, Quests.GetProgress(ridge).progress, "what was reached stays reached");
        }

        [Test]
        public void TheTowerQuestLooksAtTheBestFloor()
        {
            const string clouds = "quest.act3.above-the-clouds";
            foreach (var skill in database.Skills) Level(skill.Id, 90);
            ComeToStopOf(clouds);
            Assert.AreEqual(0, Quests.GetProgress(clouds).progress);
            Quests.TowerFloor = () => 19;
            Quests.TakeNext();
            Assert.AreEqual((19, 20), (Quests.GetProgress(clouds).progress, Quest(clouds).Goal));
            Quests.TowerFloor = () => 23;
            Quests.TakeNext();
            long melee = session.Skills.GetXp("magic");
            Level("magic", 92);
            melee = session.Skills.GetXp("magic");
            Assert.IsTrue(Quests.TryClaim(clouds));
            Assert.AreEqual(Quest(clouds).XpReward, session.Skills.GetXp("magic") - melee, "to the best style");
        }

        // ---- Older saves ----

        private void OldSaveAt(int index, int progress, bool begun)
        {
            foreach (var skill in database.Skills) Level(skill.Id, 95);
            Reload(data =>
            {
                data.version = 15;
                data.storyFrom = -1;
                data.quests = OldStory.Take(index).Select(id => new QuestProgressEntry { id = id, accepted = true, claimed = true, progress = OldGoal(id) }).ToList();
                if (begun) data.quests.Add(new QuestProgressEntry { id = OldStory[index], accepted = true, progress = progress });
            });
        }

        private int OldGoal(string id) => Quest(id).OldGoal > 0 ? Quest(id).OldGoal : Quest(id).Goal;

        [Test]
        public void TheOldStoryKeepsItsOrder()
        {
            CollectionAssert.AreEqual(OldStory, Quests.Definitions.Where(q => OldStory.Contains(q.Id)).Select(q => q.Id));
        }

        [Test]
        public void AnOldSaveGoesOnWhereItIs([NUnit.Framework.Range(0, 25)] int index)
        {
            int half = OldGoal(OldStory[index]) / 2;
            OldSaveAt(index, half, true);
            var quest = Quest(OldStory[index]);
            Assert.AreEqual(quest.Stop, Quests.CurrentStop, "nobody is thrown back");
            Assert.AreEqual(index, Quests.GetCompleted().Count());
            Assert.AreEqual(half * quest.Goal / OldGoal(quest.Id), Quests.GetProgress(quest.Id).progress, "the same share is done");
            Quests.TakeNext();
            foreach (var other in Quests.Definitions.Where(q => q.Stop < quest.Stop && !OldStory.Contains(q.Id)))
            {
                Assert.IsTrue(Quests.IsLeftBehind(other), other.Id);
                Assert.IsTrue(Quests.IsUnlocked(other), $"{other.Id} can still be done");
            }

            // With this stop done the story goes on, whatever was left behind.
            var data = Quests.AllProgress.Where(p => Quest(p.id).Stop < quest.Stop).Concat(Quests.Definitions.Where(q => q.Stop == quest.Stop).Select(Claimed)).ToList();
            Quests.Restore(data, Quests.StoryFrom);
            Assert.AreEqual(quest.Stop + 1, Quests.CurrentStop);
            var before = Quests.CurrentStop;
            Reload();
            Assert.AreEqual(before, Quests.CurrentStop, "also after the next start");
        }

        [Test]
        public void AnOldSaveBetweenTwoQuestsGoesOnRightAfterTheLast([NUnit.Framework.Range(1, 25)] int index)
        {
            OldSaveAt(index, 0, false);
            Assert.AreEqual(Quest(OldStory[index - 1]).Stop + 1, Quests.CurrentStop);
            Reload();
            Assert.AreEqual(Quest(OldStory[index - 1]).Stop + 1, Quests.CurrentStop, "the place is saved");
        }

        [Test]
        public void AQuestThatWasDoneInAnOldSaveIsStillDone([NUnit.Framework.Range(0, 25)] int index)
        {
            OldSaveAt(index, OldGoal(OldStory[index]), true);
            Assert.AreEqual(OldStory[index], Quests.GetReadyToClaim().Single().Id);
            Assert.IsTrue(Quests.TryClaim(OldStory[index]), Quests.LastMessage);
        }

        [Test]
        public void WhoHasFinishedTheStoryFindsTheNewQuestsAndIsNotHeldUp()
        {
            OldSaveAt(26, 0, false);
            Assert.IsTrue(Quests.CurrentActComplete);
            Assert.IsFalse(Quests.IsAllDone);
            Assert.IsNull(Quests.GetNextLocked());
            Quests.TakeNext();
            Assert.AreEqual(Quests.Definitions.Count - OldStory.Length, Quests.ActiveCount);
            Assert.IsTrue(Quests.GetActiveOrAvailable().All(Quests.IsLeftBehind));
            StringAssert.EndsWith("new quests from earlier wait below the others.", Quests.LastMessage, "a dozen names would fill the board");
        }
    }
}
