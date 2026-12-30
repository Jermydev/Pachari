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

        // The stops of the four acts that a save of version 16 knows.
        private static readonly string[][] FourActs =
        {
            new[] { "quest.woodcutting.first-chips" },
            new[] { "quest.mining.first-vein" },
            new[] { "quest.fishing.cast-and-catch" },
            new[] { "quest.herbalism.first-bundle" },
            new[] { "quest.farming.first-harvest", "quest.cooking.first-supper", "quest.act1.scout-hoods" },
            new[] { "quest.smithing.first-shift", "quest.act1.bows-for-the-wall", "quest.act1.medics-shelf" },
            new[] { "quest.combat.goblins-at-the-gate", "quest.act1.three-ways" },
            new[] { "quest.act1.last-stand" },
            new[] { "quest.act2.deep-veins", "quest.act2.fertile-ground", "quest.act2.palisade" },
            new[] { "quest.act2.forge-armor", "quest.act2.winter-coats" },
            new[] { "quest.act2.potions-for-the-watch", "quest.act2.hot-meal" },
            new[] { "quest.act2.clear-the-highway", "quest.act2.watch-bows", "quest.act2.ridge-watch" },
            new[] { "quest.act2.steel-and-silk", "quest.act2.before-the-mine" },
            new[] { "quest.act2.stormglass-finale" },
            new[] { "quest.act3.kiln_king", "quest.act3.ash-cloaks", "quest.act3.water-through-fire" },
            new[] { "quest.act3.drowned_crown", "quest.act3.tidal-boat", "quest.act3.deep-provisions" },
            new[] { "quest.act3.antler_saint", "quest.act3.hollow-lanterns", "quest.act3.winter-store" },
            new[] { "quest.act3.eclipse_queen", "quest.act3.eclipse-glass", "quest.act3.three-weapons" },
            new[] { "quest.act3.clock_king", "quest.act3.springs-and-oil" },
            new[] { "quest.act3.winter_king", "quest.act3.lowland-winter" },
            new[] { "quest.act3.above-the-clouds", "quest.act3.summit-ropes" },
            new[] { "quest.act3.astral_hydra" },
            new[] { "quest.act4.cold-stars", "quest.act4.ridge-packs", "quest.act4.ridge-fires" },
            new[] { "quest.act4.deep-ore", "quest.act4.ward-cloth" },
            new[] { "quest.act4.ward-bars", "quest.act4.sentinel-ledger", "quest.act4.every-weapon" },
            new[] { "quest.act4.long-dark", "quest.act4.last-supper" },
            new[] { "quest.act4.hollow-throne" },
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

        private void ComeTo(string id)
        {
            Quests.Restore(Quests.Definitions.TakeWhile(q => q.Id != id).Select(Claimed), 0);
            Quests.TakeNext();
        }

        private void Reload(Action<SaveData> change = null, int plan = QuestJournal.StoryPlan)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.storyPlan = plan;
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

        // The skills that some acts have something for.
        private Dictionary<string, int> Touched(int firstAct, int lastAct)
        {
            var touched = new Dictionary<string, int>();
            foreach (var quest in Quests.Definitions.Where(q => q.ActNumber >= firstAct && q.ActNumber <= lastAct))
            {
                if (quest.SkillId != null) touched[quest.SkillId] = 1;
                if (quest.Objective == QuestObjectiveKind.EnemyDefeats) touched["melee"] = 1; // any style will do
                foreach (var part in quest.Parts)
                    if (part.Kind == QuestPartKind.Bring) SkillsOf(database.FindItem(part.TargetId), touched);
                    else if (part.Kind == QuestPartKind.Level) touched[part.TargetId] = 1;
                    else if (part.Kind == QuestPartKind.Defeat) touched[part.Style] = 1;
            }
            return touched;
        }

        [Test] public void EveryPartOfTheStoryAsksForEverySkillAndEveryActForMost() => Cases.Run(this);
        private void EveryPartOfTheStoryAsksForEverySkillAndEveryActForMost([Values(1, 5, 9)] int first)
        {
            Assert.AreEqual(17, database.Skills.Count(s => s != null));
            CollectionAssert.IsSubsetOf(database.Skills.Select(s => s.Id), Touched(first, first + 3).Keys);
            for (int act = first; act < first + 4; act++) Assert.GreaterOrEqual(Touched(act, act).Count, 11, $"act {act}");
        }

        [Test]
        public void TheLevelsRiseLikeStairs()
        {
            int highest = 5;
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                var levels = stop.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring).Select(p => (p.TargetId, QuestGoods.MakerOf(database, p.TargetId).Value.level)).ToList();
                foreach (var (id, level) in levels) Assert.LessOrEqual(level, highest + 5, $"stop {stop.Key}: {id}");
                highest = levels.Select(l => l.level).Append(highest).Max();
            }
            Assert.AreEqual(85, highest);
        }

        [Test]
        public void TwelveActsEachEndWithABossAndABiggerOneAfterFour()
        {
            var finales = Quests.Definitions.Where(q => q.IsActFinal).ToList();
            CollectionAssert.AreEqual(Enumerable.Range(1, 12), finales.Select(q => q.ActNumber));
            Assert.AreEqual("hobgoblin_chief", Quests.Definitions[Quests.Definitions.ToList().IndexOf(finales[0]) - 1].TargetEnemyId, "act 1 ends with the Town Hall, right after its boss");
            CollectionAssert.AreEqual(new[] { null, "geode_warden", "kiln_king", "drowned_crown", "clock_king", "antler_saint", "winter_king", "eclipse_queen", null, "sun_queen", "astral_hydra", "hollow_sovereign" }, finales.Select(q => q.TargetEnemyId));
            Assert.That(finales.Select(q => q.RequiredSkillLevel), Is.Ordered);
        }

        [Test]
        public void EveryActAndQuestHasItsWords()
        {
            foreach (var quest in Quests.Definitions)
            {
                foreach (string words in new[] { quest.Title, quest.Description, quest.ActTitle, quest.ActOpening }) Assert.IsNotEmpty(words, quest.Id);
                if (quest.IsActFinal) StringAssert.StartsWith($"{quest.ActTitle} complete! ", quest.ActEnding);
            }
            Assert.AreEqual(Quests.Definitions.Count, StoryTexts.Quests.Count, "no text without a quest");
        }

        [Test]
        public void TheStoryOpensEveryPlaceBeforeItSendsThePlayerThere()
        {
            foreach (var skill in database.Skills) Level(skill.Id, 95);
            session.Combat.Records.Clear();
            foreach (var quest in Quests.Definitions.Where(q => !string.IsNullOrEmpty(q.TargetEnemyId)))
            {
                ComeTo(quest.Id);
                session.TickContent(1.1f); // gives the maps
                var dungeon = database.Dungeons.FirstOrDefault(d => d.Waves.Last().Enemy.Id == quest.TargetEnemyId);
                string place = dungeon?.Id ?? database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == quest.TargetEnemyId)).Id;
                Assert.IsEmpty(session.Combat.Gate(place), quest.Id);
                session.Combat.Records[quest.TargetEnemyId] = session.Combat.DefeatedCount(quest.TargetEnemyId) + quest.Goal;
                if (dungeon != null) session.Combat.Records[dungeon.Id] = 1;
            }
        }

        [Test]
        public void TheFirstFightComesWithTheSecondStopAndIsEasy()
        {
            var fight = Quest("quest.act1.first-fight");
            Assert.AreEqual((2, "goblin_scout", 5), (fight.Stop, fight.TargetEnemyId, fight.Goal));
            Assert.AreEqual(1, database.CombatAreas.SelectMany(a => a.Enemies).First(e => e.Id == fight.TargetEnemyId).Level);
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
                    Assert.LessOrEqual(quest.Parts.Count, quest.Parts.LastOrDefault()?.Kind == QuestPartKind.Level ? 5 : 4, $"{quest.Id}: a fifth line is a level");
                    Assert.AreEqual(quest.Parts.Count, quest.Parts.Select(p => p.Key).Distinct().Count(), quest.Id);
                    foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring))
                    {
                        var item = database.FindItem(part.TargetId);
                        Assert.IsNotNull(item, $"{quest.Id}: {part.TargetId}");
                        Assert.IsNotNull(item.Icon, part.TargetId);
                        Assert.AreNotEqual(GearRarity.Legendary, item.GearRarity, part.TargetId);
                        Assert.IsNotNull(QuestGoods.MakerOf(database, item.Id), $"{quest.Id}: nothing makes {part.TargetId}");
                        int level = QuestGoods.MakerOf(database, item.Id).Value.level;
                        Assert.LessOrEqual(level, Math.Max(10, combat + 6), $"{quest.Id}: {part.TargetId} needs {level}");
                    }
                }
            }
        }

        [Test]
        public void EveryRewardExistsAndThePayRisesThroughTheStops()
        {
            foreach (var quest in Quests.Definitions)
            {
                foreach (var reward in quest.ItemRewards.Concat(quest.ActItemRewards)) // each item, for every style
                    Assert.IsTrue(reward.ItemIds.All(id => database.FindItem(id) != null), $"{quest.Id}: {string.Join(", ", reward.ItemIds)}");
                Assert.AreEqual(quest.ItemRewards.Count + quest.ActItemRewards.Count == 0, Quests.GetResolvedRewards(quest).Count == 0, quest.Id);
                Assert.Greater(quest.GoldReward, 0, quest.Id);
                Assert.Greater(quest.XpReward, 0, quest.Id);
                Assert.IsTrue(quest.XpSkillId == QuestDefinition.AnyStyle || database.Get(quest.XpSkillId) != null, quest.Id);
                StringAssert.DoesNotContain(" - ", quest.Description);
            }
            for (int level = 2; level <= 99; level++)
            {
                Assert.GreaterOrEqual(QuestPay.Gold(level, 1), QuestPay.Gold(level - 1, 1), $"gold {level}");
                Assert.GreaterOrEqual(QuestPay.Xp(level, 1), QuestPay.Xp(level - 1, 1), $"xp {level}");
                Assert.GreaterOrEqual(QuestPay.FightXp(level, 1), QuestPay.FightXp(level - 1, 1), $"fight {level}");
            }
        }

        // ---- The stop ----

        [Test]
        public void TheNextQuestOpensWhenTheOneBeforeIsClaimed()
        {
            foreach (string skill in new[] { "melee", "defence", "cooking" }) Level(skill, 40);
            ComeTo(Supper);
            CollectionAssert.AreEqual(new[] { Supper }, Quests.GetActiveOrAvailable().Select(q => q.Id));
            Assert.AreEqual((1, Hoods), (Quests.ActiveCount, Quests.GetNextLocked().Id));
            WinAgainstDuskcaps();
            Quests.RecordAction(database.Get("cooking").Actions.First(a => a.RequiredLevel == 1), 17);
            Assert.AreEqual("Finish first: Eighteen Bowls", Quests.UnlockReason(Quest(Hoods)));
            Quests.RecordAction(database.Get("cooking").Actions.First(a => a.RequiredLevel == 1), 1);
            Assert.AreEqual("Claim first: Eighteen Bowls", Quests.UnlockReason(Quest(Hoods)));
            Assert.IsNull(Quests.TakeNext());
            Assert.IsTrue(Quests.TryClaim(Supper));
            Assert.AreEqual(Hoods, Quests.Current.Id);
            Assert.AreEqual((true, 0), (Quests.GetProgress(Hoods).accepted, Quests.GetProgress(Hoods).progress), "what was done before it began does not count");
            StringAssert.EndsWith("New quest: The Old Man With the Lamp.", Quests.LastMessage);
        }

        private void WinAgainstDuskcaps() { for (int i = 0; i < 6; i++) Quests.RecordEnemyDefeat("duskcap"); }

        [Test]
        public void AQuestThatWaitsForALevelBeginsWithIt()
        {
            ComeTo(Supper);
            Assert.AreEqual((0, Supper, Supper), (Quests.ActiveCount, Quests.WaitingForLevel?.Id, Quests.Current.Id));
            session.Skills.AddXp("cooking", XpTable.XpForLevel(5));
            Assert.IsTrue(Quests.GetProgress(Supper)?.accepted, "it began with the level");
        }

        // ---- Handing over ----

        [Test]
        public void APartOfTheGoodsCanBeGivenAndIsKeptInTheSave()
        {
            ComeTo(Hoods);
            Assert.IsFalse(Quests.HandOver(Hoods), "nothing there");
            session.Inventory.Add("chicken_leather_hood", 1);
            session.Inventory.Add("chicken_feather", 100);
            session.Inventory.Add("cotton_cloth", 15);
            Assert.IsTrue(Quests.HasGoodsFor(Quest(Hoods)), "all the feathers");
            Assert.IsTrue(Quests.HandOver(Hoods));
            StringAssert.Contains("Handed over: 1 × ", Quests.LastMessage);
            Assert.AreEqual((0L, 60L), (session.Inventory.Count("chicken_leather_hood"), session.Inventory.Count("chicken_feather")));
            Assert.AreEqual((1, 40, 1), (Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_leather_hood")), Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_feather")), Quests.GetProgress(Hoods).progress - 1)); // the cloth is given, too

            Reload();
            Assert.AreEqual(1, Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_leather_hood")));
            Assert.IsFalse(Quests.HandOver(Hoods), "feathers are given already");
            session.Inventory.Add("chicken_leather_hood", 5);
            Assert.IsTrue(Quests.HandOver(Hoods));
            Assert.AreEqual(2, session.Inventory.Count("chicken_leather_hood"));
            Assert.IsFalse(Quests.HandOver(Hoods), "done");
            WinAgainstDuskcaps();
            Assert.IsTrue(Quests.TryClaim(Hoods));
        }

        [Test]
        public void LockedGoodsTheLastPieceOfAGearSetAndLegendariesStay()
        {
            Level("defence", 10); Level("melee", 10); Level("ranged", 10);
            ComeTo(Hoods);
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
            ComeTo(Hoods);
            session.Inventory.Marks.SetAutoSell("chicken_feather", true);
            Assert.IsFalse(session.ShouldSellOnArrival("chicken_feather"));
            var use = ItemRoutes.Uses(session, database, database.FindItem("chicken_feather")).Single(r => r.Text == "Quest: The Old Man With the Lamp");
            Assert.AreEqual(("needs 40", true), (use.Note, use.Open));
            var usedIn = ItemCatalog.GetVisualProvenance(database.FindItem("chicken_feather"), database).Single(g => g.Title == "Used in");
            Assert.IsTrue(usedIn.Entries.Any(i => i.Name == "Quest" && i.Details.Contains("The Old Man With the Lamp needs 40")));
            session.Inventory.Add("chicken_feather", 40);
            Quests.HandOver(Hoods);
            Assert.IsTrue(session.ShouldSellOnArrival("chicken_feather"));
            Assert.IsFalse(ItemRoutes.Uses(session, database, database.FindItem("chicken_feather")).Any(r => r.Text == "Quest: The Old Man With the Lamp"));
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
            Level("defence", 1); Level("runecarving", 1);
            ComeTo(ridge);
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
            ComeTo(clouds);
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
                (data.storyFrom, data.storyPlan) = (-1, 0);
                data.quests = OldStory.Take(index).Select(id => new QuestProgressEntry { id = id, accepted = true, claimed = true, progress = OldGoal(id) }).ToList();
                if (begun) data.quests.Add(new QuestProgressEntry { id = OldStory[index], accepted = true, progress = progress });
            });
        }

        private int OldGoal(string id) => Quest(id).OldGoal > 0 ? Quest(id).OldGoal : Quest(id).Goal;

        private int Boss(IEnumerable<string> done) => done.Select(Quest).Where(q => q.IsActFinal).Select(q => q.Stop).DefaultIfEmpty(0).Max();

        [Test] public void AnOldSaveGoesOnAfterItsLastBoss() => Cases.Run(this);
        private void AnOldSaveGoesOnAfterItsLastBoss([NUnit.Framework.Range(0, 25)] int index)
        {
            OldSaveAt(index, OldGoal(OldStory[index]) / 2, true);
            int boss = Boss(OldStory.Take(index));
            Assert.Greater(Quests.CurrentStop, boss, "nobody is thrown back");
            int hall = OldStory.Take(index).Contains(TownHallEndsActOne.After) ? 1 : 0; // who had finished act 1 has done the Town Hall as well
            Assert.AreEqual(index + hall, Quests.GetCompleted().Count(), "what is done stays done");
            Assert.IsNotNull(Quests.GetProgress(OldStory[index]), "what runs still runs");
            Quests.TakeNext();
            foreach (var other in Quests.Definitions.Where(q => q.Stop <= boss && Quests.GetProgress(q.Id)?.claimed != true))
            {
                Assert.IsTrue(Quests.IsLeftBehind(other), other.Id);
                Assert.IsTrue(Quests.IsUnlocked(other), $"{other.Id} can still be done");
            }
            NothingHoldsTheStoryUp();
        }

        [Test] public void ASaveOfTheFourActsGoesOnAfterItsLastBoss() => Cases.Run(this);
        private void ASaveOfTheFourActsGoesOnAfterItsLastBoss([NUnit.Framework.Range(0, 26)] int index)
        {
            foreach (var skill in database.Skills) Level(skill.Id, 95);
            var done = FourActs.Take(index).SelectMany(s => s).ToList();
            Reload(data =>
            {
                (data.version, data.storyFrom, data.storyPlan) = (16, 0, 0);
                data.quests = done.Select(id => new QuestProgressEntry { id = id, accepted = true, claimed = true, progress = 1 }).Concat(FourActs[index].Select(Half)).ToList();
            });
            CollectionAssert.AreEquivalent(done.Contains(TownHallEndsActOne.After) ? done.Append(TownHallEndsActOne.QuestId) : done, Quests.GetCompleted().Select(q => q.Id));
            Assert.Greater(Quests.CurrentStop, Boss(done));
            int stop = Quests.CurrentStop;
            Quests.TakeNext();
            foreach (string id in FourActs[index])
                foreach (var part in Quest(id).Parts)
                    Assert.GreaterOrEqual(Quests.DoneOf(Quest(id), part), part.Count * .45 - 1, $"{id}: half was given ({part.Key})");
            Reload();
            Assert.AreEqual(stop, Quests.CurrentStop, "also after the next start");
            Assert.IsFalse(Quests.GetNextLocked() is { } next && Quests.GetProgress(next.Id)?.claimed == true, "what comes next is not done yet");
            NothingHoldsTheStoryUp();
        }

        // Half of all it asked for in the four acts.
        private QuestProgressEntry Half(string id)
        {
            var entry = new QuestProgressEntry { id = id, accepted = true };
            if (StoryBefore.Parts.TryGetValue(id, out var before)) entry.parts.AddRange(before.Select(b => new QuestPartEntry { key = b.key, count = (b.count + 1) / 2 }));
            else if (Quest(id).Parts.Count > 0) entry.progress = OldGoal(id) / 2; // it only counted jobs then
            return entry;
        }

        // Every stop from here on opens when the one before is done, up to the end.
        private void NothingHoldsTheStoryUp()
        {
            while (Quests.GetNextLocked() != null)
            {
                int stop = Quests.CurrentStop;
                Quests.Restore(Quests.AllProgress.Where(p => Quest(p.id).Stop != stop).Concat(Quests.Definitions.Where(q => q.Stop == stop).Select(Claimed)).ToList(), Math.Max(1, Quests.StoryFrom));
                Assert.Greater(Quests.CurrentStop, stop);
            }
        }

        [Test]
        public void AnOlderPlayerHearsOnceThatTheStoryIsLonger()
        {
            int Told() => session.LoadNotes.Count(n => n.StartsWith("The main story is longer now"));
            Reload(null, 0);
            Assert.AreEqual(0, Told(), "nothing to tell a new player");
            Quests.Restore(Quests.Definitions.Where(q => q.ActNumber == 1).Select(Claimed));
            Reload(data => data.actNews = 4, 0);
            Assert.AreEqual((1, 0), (Told(), Quests.ActNews));
            Reload();
            Assert.AreEqual(0, Told());
            Assert.AreEqual((2, 11, 12), (QuestJournal.ActNow(2), QuestJournal.ActNow(3), QuestJournal.ActNow(4)));
        }

        [Test]
        public void GoodsThatWereGivenCountForWhatTheQuestWantsNow()
        {
            const string glass = "quest.act3.eclipse-glass", supper = "quest.act4.last-supper";
            Reload(data => data.quests = new List<QuestProgressEntry>
            {
                new() { id = Hoods, accepted = true, parts = { new QuestPartEntry { key = "bring:chicken_feather", count = 30 } } },
                new() { id = glass, accepted = true, parts = StoryBefore.Parts[glass].Select(b => new QuestPartEntry { key = b.key, count = b.count }).ToList() },
                new() { id = supper, accepted = true, parts = { new QuestPartEntry { key = "bring:raw_swordfish", count = 200 } } },
            }, 0);
            Assert.AreEqual(30, Quests.DoneOf(Quest(Hoods), Part(Hoods, "chicken_feather")));
            Assert.AreEqual(Quest(glass).Goal, Quests.GetProgress(glass).progress, "all was given, so it is done");
            Assert.AreEqual(150, Quests.DoneOf(Quest(supper), Part(supper, "raw_swordfish")), "200 were given and 150 are asked for");
        }

        [Test] public void AQuestThatWasDoneInAnOldSaveIsStillDone() => Cases.Run(this);
        private void AQuestThatWasDoneInAnOldSaveIsStillDone([NUnit.Framework.Range(0, 25)] int index)
        {
            OldSaveAt(index, OldGoal(OldStory[index]), true);
            var quest = Quest(OldStory[index]);
            if (Quests.IsAhead(quest)) WaitsForItsTurn(quest);
            Assert.AreEqual(quest.Id, Quests.GetReadyToClaim().Single().Id);
            Assert.IsTrue(Quests.TryClaim(quest.Id), Quests.LastMessage);
        }

        // A quest that is done but lies ahead ends no act before its turn; when the story gets there, its reward is ready.
        private void WaitsForItsTurn(QuestDefinition quest)
        {
            long gold = session.Gold;
            Assert.IsEmpty(Quests.GetReadyToClaim());
            Assert.IsFalse(Quests.TryClaim(quest.Id));
            Assert.AreEqual((gold, false), (session.Gold, Quests.IsActFinished(quest.ActNumber)));
            var kept = Quests.GetProgress(quest.Id);
            Quests.Restore(Quests.Definitions.TakeWhile(q => q != quest).Select(Claimed).Append(kept).ToList(), 0);
            Assert.AreEqual(quest.Stop, Quests.CurrentStop);
        }

        [Test]
        public void ABossOfALaterActBeatenEarlyWaitsForItsAct()
        {
            // The four acts: the boss of the wood is beaten and the quest of the citadel runs. In the twelve acts it stands one act further on.
            const string veyra = "quest.act3.eclipse_queen";
            foreach (var skill in database.Skills) Level(skill.Id, 95);
            int hart = Enumerable.Range(0, FourActs.Length).Single(i => FourActs[i].Contains("quest.act3.antler_saint"));
            Reload(data =>
            {
                (data.version, data.storyFrom, data.storyPlan) = (16, 0, 0);
                data.quests = FourActs.Take(hart + 1).SelectMany(s => s).Select(id => new QuestProgressEntry { id = id, accepted = true, claimed = true, progress = 1 })
                    .Append(new QuestProgressEntry { id = veyra, accepted = true }).ToList();
            });
            Assert.IsTrue(Quests.IsAhead(Quest(veyra)));
            Quests.Restore(Quests.AllProgress.Select(p => p.id == veyra ? Finished(veyra) : p).ToList(), Quests.StoryFrom);
            WaitsForItsTurn(Quest(veyra));
            Assert.IsTrue(Quests.TryClaim(veyra), Quests.LastMessage);
            Assert.IsTrue(Quests.IsActFinished(8));
        }

        private QuestProgressEntry Finished(string id) => new() { id = id, accepted = true, progress = Quest(id).Goal };

        [Test]
        public void LaterQuestsStayHiddenUntilTheOnesOfNowAreDone()
        {
            for (int stop = 1; stop <= Quests.Definitions[^1].Stop; stop++)
            {
                Quests.Restore(Quests.Definitions.Where(q => q.Stop < stop).Select(Claimed).ToList(), 0);
                CollectionAssert.AreEqual(Quests.Definitions.Where(q => q.Stop < stop).Append(Quests.Definitions.First(q => q.Stop == stop)), Quests.Shown);
                if (stop % 10 != 1) continue; // the search reads the whole game
                var found = new EverythingSearch(session, database).All.Where(e => e.Group == SearchGroup.Quests && e.Extra != EverythingSearch.FireKey).Select(e => e.Id).ToList(); // the nights at the fire have their own test
                CollectionAssert.AreEquivalent(Quests.Shown.Select(q => q.Id), found);
            }
        }

        [Test]
        public void AnItemNamesNoQuestThatIsStillHidden()
        {
            var obsidian = database.FindItem("obsidian");
            string Said() => string.Join("\n", ItemCatalog.GetVisualProvenance(obsidian, database, Quests).SelectMany(g => g.Entries).SelectMany(e => e.Details))
                + string.Join("\n", ItemRoutes.Uses(session, database, obsidian).Select(r => r.Text));
            const string glass = "quest.act3.eclipse-glass";
            StringAssert.Contains("The main story asks for it later.", Said());
            StringAssert.DoesNotContain(Quest(glass).Title, Said());
            ComeTo(glass);
            StringAssert.Contains(Quest(glass).Title, Said());
        }

        [Test]
        public void WhoHasFinishedTheStoryFindsTheNewQuestsAndIsNotHeldUp()
        {
            OldSaveAt(26, 0, false);
            Assert.IsTrue(Quests.CurrentActComplete);
            Assert.IsFalse(Quests.IsAllDone);
            Assert.IsNull(Quests.GetNextLocked());
            Quests.TakeNext();
            Assert.AreEqual(Quests.Definitions.Count - OldStory.Length - 1, Quests.ActiveCount, "all but the Town Hall, which counts as done");
            Assert.IsTrue(Quests.GetActiveOrAvailable().All(Quests.IsLeftBehind));
            StringAssert.EndsWith("optional quests from earlier wait below.", Quests.LastMessage, "a dozen names would fill the board");
        }
    }
}
