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
    /// No quest springs a level on the player: its line names what is behind the goods too, and no skill has to jump. And who gave goods for a
    /// quest that asks for others now loses nothing.
    /// </summary>
    public class StoryStepTests
    {
        // The first levels of a skill are an hour's work, so nobody has to be led to them.
        private const int FirstLevels = 12, Step = 8;

        private SkillDatabase database;
        private GameSession session;
        private QuestJournal Quests => session.Quests;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Steps", DateTime.UtcNow, database);
        }

        private QuestDefinition Quest(string id) => Quests.Definitions.Single(q => q.Id == id);
        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private string Also(string item, long count = 10) => QuestBoardWords.Also(session, database, item, count);

        // ---- The steps ----

        // The levels at which a skill has something new.
        // The story was written before the new trees and asks for none of their goods, so they are no steps of it.
        private Dictionary<string, List<int>> LevelsWithSomethingNew() => database.AllItems.Except(database.Skills.SelectMany(s => s.LaterActions.Concat(s.LaterJewelry).Concat(s.LaterMaces)).Select(a => a.Item)).Where(i => i != null)
            .Select(i => QuestGoods.MakerOf(database, i.Id)).Where(m => m != null).GroupBy(m => m.Value.skill.Id)
            .ToDictionary(g => g.Key, g => g.Select(m => m.Value.level).Distinct().ToList());

        [Test]
        public void NoSkillHasToJump()
        {
            var news = LevelsWithSomethingNew();
            var asked = new Dictionary<string, int>();
            var jumps = new List<string>();
            // It may be the next level with something new, however far that is. A deep spot opens a few levels after its rod (WaterLevels): it is no step of its
            // own on the way to the next rod, and its fish may ask for as many levels more.
            bool Deep(string skill, int level) => skill == "fishing" && database.Get(skill).Actions.Any(a => a != null && a.IsDeepSpot && a.RequiredLevel == level);
            bool Jumps(string skill, int before, int level) => level > Math.Max(FirstLevels, before) + Step + (Deep(skill, level) ? WaterLevels.Later : 0)
                && news.TryGetValue(skill, out var levels) && levels.Any(l => l > before && l < level && !Deep(skill, l));
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                var now = new List<(string skill, int level)>();
                foreach (var quest in stop)
                {
                    if (quest.RequiredSkillId != null && database.Get(quest.RequiredSkillId) != null) now.Add((quest.RequiredSkillId, quest.RequiredSkillLevel));
                    foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring))
                    {
                        foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId))
                        {
                            now.Add((skill, level)); // the line names these, too
                            int before = asked.GetValueOrDefault(skill);
                            if (Jumps(skill, before, level)) jumps.Add($"stop {stop.Key} {quest.Id}: {part.TargetId} needs {skill} {level}, asked for before: {before}");
                        }
                    }
                }
                foreach (var (skill, level) in now) asked[skill] = Math.Max(asked.GetValueOrDefault(skill), level);
                // A level asked for alone comes after the goods of its stop, which already raise the skill.
                foreach (var part in stop.SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Level))
                {
                    int before = asked.GetValueOrDefault(part.TargetId);
                    if (Jumps(part.TargetId, before, part.Count)) jumps.Add($"stop {stop.Key}: {part.TargetId} {part.Count} alone, asked for before: {before}");
                    asked[part.TargetId] = Math.Max(before, part.Count);
                }
            }
            Assert.IsEmpty(jumps, string.Join("\n", jumps));
        }

        /// <summary>Alchemy has something every few levels, so it needs no excuse: with the brews between the potions no step is higher than eight.</summary>
        [Test]
        public void AlchemyClimbsInEvenStepsUpToTheLastPotion()
        {
            const string alchemy = Cauldrons.SkillId;
            int asked = 0, royal = QuestGoods.MakerOf(database, "royal_health_potion").Value.level;
            var steps = new List<int>();
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                int now = stop.SelectMany(q => q.Parts).Select(p => p.Kind == QuestPartKind.Level && p.TargetId == alchemy ? p.Count
                    : p.Kind == QuestPartKind.Bring ? QuestGoods.LevelsBehind(database, p.TargetId).GetValueOrDefault(alchemy) : 0).DefaultIfEmpty(0).Max();
                if (now <= asked) continue;
                Assert.LessOrEqual(now, asked + Step, $"stop {stop.Key}: Alchemy from {asked} to {now}");
                steps.Add(asked = now);
            }
            Assert.AreEqual(royal, asked, "the last boss is fought with Royal Health Potions");
            CollectionAssert.AreEqual(new[] { 8, 15, 22, 25, 33, 35, 38, 45, 48, 55, 58, 64, 66, 69, 74, 77 }, steps);
        }

        /// <summary>A brewer needs bottles. The first two kinds can be blown with the Smithing that the story has asked for before the potions that go into them.</summary>
        [Test]
        public void TheFirstBottlesComeBeforeThePotionsInThem()
        {
            foreach (var (bottle, potion) in new[] { ("small_empty_vial", "minor_health_potion"), ("small_empty_bottle", "small_health_potion") })
            {
                int stop = Quests.Definitions.First(q => q.Parts.Any(p => p.TargetId == potion)).Stop, needed = QuestGoods.MakerOf(database, bottle).Value.level;
                int asked = Quests.Definitions.Where(q => q.Stop < stop).SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring)
                    .Select(p => QuestGoods.LevelsBehind(database, p.TargetId).GetValueOrDefault("smithing")).Append(1).Max();
                Assert.LessOrEqual(needed, asked, bottle);
            }
        }

        [Test]
        public void TheFirstCauldronIsFilledForTheWatch()
        {
            const string watch = "quest.act2.potions-for-the-watch";
            var part = Quest(watch).Parts.Single(p => p.Kind == QuestPartKind.Cauldron);
            void ComeToTheWatch() { Quests.Restore(Quests.Definitions.TakeWhile(q => q.Id != watch).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0); Quests.TakeNext(); }
            Level(Cauldrons.SkillId, 15);
            var recipe = database.Get(Cauldrons.SkillId).Actions.Single(a => a.Id == "alchemy.tiny_health_potion");
            foreach (var input in recipe.Ingredients) session.Inventory.Add(input.item.Id, 10);
            ComeToTheWatch();
            Assert.AreEqual(1, Quests.LeftOf(Quest(watch), part));
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 5));
            Assert.AreEqual(0, Quests.LeftOf(Quest(watch), part), "it counts at once");
            session.Cauldrons.Collect(0);
            Quests.TakeNext();
            Assert.AreEqual(0, Quests.LeftOf(Quest(watch), part), "and stays done");
            // One that brews already when the quest begins counts as well.
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 5));
            ComeToTheWatch();
            Assert.AreEqual(0, Quests.LeftOf(Quest(watch), part));
            Assert.AreEqual(("Fill a cauldron", SearchGroup.Skills, Cauldrons.SkillId), (NextSteps.PartName(database, part), NextSteps.PartGoal(session, database, part).Value.link.Group, NextSteps.PartGoal(session, database, part).Value.link.Id));
        }

        [Test]
        public void InTheLastActsNoCraftClimbsMoreThanSevenLevelsAtOneStop()
        {
            // Stops 45, 46 and 50 once stood still for a week each: alchemy from 55 to 66, woodworking from 61 to 68, leatherworking from 70 to 76.
            // Seven since the Cobalt Boots are forged at 66 (stop 44, from 59).
            var asked = new Dictionary<string, int>();
            var climbs = new List<string>();
            foreach (var stop in Quests.Definitions.GroupBy(q => q.Stop))
            {
                var now = new Dictionary<string, int>();
                void Want(string skill, int level) { if (database.Get(skill).Group == SkillGroup.Crafting) now[skill] = Math.Max(now.GetValueOrDefault(skill), level); }
                foreach (var part in stop.SelectMany(q => q.Parts))
                    if (part.Kind == QuestPartKind.Level) Want(part.TargetId, part.Count);
                    else if (part.Kind == QuestPartKind.Bring) foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId)) Want(skill, level);
                foreach (var (skill, level) in now)
                {
                    if (stop.Key > 42 && level > asked.GetValueOrDefault(skill) + 7) climbs.Add($"stop {stop.Key}: {skill} from {asked.GetValueOrDefault(skill)} to {level}");
                    asked[skill] = Math.Max(asked.GetValueOrDefault(skill), level);
                }
            }
            Assert.IsEmpty(climbs, string.Join("\n", climbs));
        }

        [Test]
        public void TheKingsServantDoesNotAskForFourCraftsAtOnce()
        {
            // Stop 38 once stood still for eleven days: weaving, leatherworking, cooking and smithing all had to rise to 56 and more.
            var asked = new Dictionary<string, int>();
            var pell = Quest("quest.act9.pell");
            foreach (var part in Quests.Definitions.Where(q => q.Stop < pell.Stop).SelectMany(q => q.Parts).Where(p => p.Kind == QuestPartKind.Bring))
                foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId)) asked[skill] = Math.Max(asked.GetValueOrDefault(skill), level);
            foreach (var part in pell.Parts)
                foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId))
                    Assert.LessOrEqual(level - asked.GetValueOrDefault(skill), 4, $"{part.TargetId}: {skill} {level}");
        }

        // ---- What the line says ----

        [Test]
        public void TheLineNamesEveryLevelBehindTheGoodsThatIsMissing()
        {
            foreach (var quest in Quests.Definitions)
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring))
                {
                    foreach (var skill in database.Skills) Level(skill.Id, 1);
                    string said = Also(part.TargetId, part.Count) ?? "", own = QuestGoods.MakerOf(database, part.TargetId).Value.skill.Id;
                    foreach (var (skill, level) in QuestGoods.LevelsBehind(database, part.TargetId).Where(l => l.Key != own && l.Value > 1))
                    {
                        // What the shop sells needs no level, so only the levels that are said must be right ones.
                        if (said.Contains(database.Get(skill).DisplayName)) StringAssert.IsMatch($@"{database.Get(skill).DisplayName} \d+", said);
                        Level(skill, level);
                    }
                    StringAssert.DoesNotMatch(@"\d", Also(part.TargetId, part.Count) ?? "", $"{part.TargetId}: with all levels behind it no level is missing");
                }
        }

        [Test]
        public void AStewSaysThatItNeedsTheFishAndTheRod()
        {
            const string stew = "wayfarers_stew";
            Level("cooking", 70); Level("fishing", 39); Level("woodworking", 61); Level("weaving", 60); Level("herbalism", 60); Level("woodcutting", 60); Level("farming", 60);
            Assert.AreEqual("Raw Tuna needs Fishing 61  ·  also needs a Redwood Rod", Also(stew));
            session.Inventory.Add("redwood_rod", 1);
            Assert.AreEqual("Raw Tuna needs Fishing 61", Also(stew));
            session.Inventory.Add("raw_tuna", 1000);
            Assert.IsNull(Also(stew), "the fish lies in the bank already");
            Assert.IsNull(Also(stew, 0), "nothing is left to make");
        }

        [Test]
        public void AnyFishOfTheKindInTheBankIsEnoughForAFillet()
        {
            session = GameSession.CreateNew(0, "Fish", DateTime.UtcNow, database);
            StringAssert.Contains(" needs Fishing ", Also("fine_fillet", 5));
            string easiest = database.Get("cooking").Actions.Single(a => a.Item?.Id == "fine_fillet").Ingredients.Single().item.Id;
            foreach (var fish in database.AllItems.Where(i => i != null && i.FilletTier == 2))
            {
                session.Inventory.Add(fish.Id, 20);
                Assert.IsNull(Also("fine_fillet", 5), $"{fish.Id} (the picture shows {easiest})");
                session.Inventory.Marks.SetLocked(fish.Id, true);
                Assert.IsNotNull(Also("fine_fillet", 5), $"{fish.Id} is locked, so the kitchen leaves it");
                session.Inventory.Marks.SetLocked(fish.Id, false);
                session.Inventory.TryRemove(fish.Id, 20);
            }
        }

        [Test]
        public void AnyFishOfAKindMeansTheEasiestOne()
        {
            // The card of the fillet shows a sardine (level 38), but a cutthroat trout (31) will do.
            Assert.AreEqual(31, QuestGoods.LevelsBehind(database, "fine_fillet")["fishing"]);
        }

        [Test]
        public void StonesAreDugAndNotFishedFor()
        {
            foreach (var (stone, level) in new[] { ("uncut_topaz", 46), ("uncut_sapphire", 53), ("uncut_emerald", 68), ("uncut_ruby", 76) })
            {
                var maker = QuestGoods.MakerOf(database, stone).Value;
                Assert.AreEqual(("mining", level), (maker.skill.Id, maker.level), stone);
            }
            Assert.AreEqual("fishing", QuestGoods.MakerOf(database, "raw_tuna").Value.skill.Id);
        }

        // ---- Saves from before the goods changed ----

        private void ReloadFromTheFirstTwelveActs(IEnumerable<QuestProgressEntry> quests) => ReloadFromPlan(QuestJournal.TwelveActs, quests);

        private void ReloadFromPlan(int plan, IEnumerable<QuestProgressEntry> quests)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            (data.storyPlan, data.storyFrom, data.quests) = (plan, 0, quests.ToList());
            session = GameSession.FromSave(0, data, database);
        }

        private static List<QuestPartEntry> Given(string id, double share) =>
            StoryBefore.TwelveActs[id].Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();

        [Test]
        public void WhatWasGivenForOtherGoodsCountsForTheNewOnes()
        {
            foreach (string id in StoryBefore.TwelveActs.Keys)
            {
                var quest = Quest(id);
                ReloadFromTheFirstTwelveActs(new[] { new QuestProgressEntry { id = id, accepted = true, parts = Given(id, .5) } });
                foreach (var part in quest.Parts.Where(p => p.Kind != QuestPartKind.Level)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), (int)(part.Count * .5), $"{id}: half was given ({part.Key})");
                ReloadFromTheFirstTwelveActs(new[] { new QuestProgressEntry { id = id, accepted = true, progress = quest.Goal, parts = Given(id, 1) } });
                Assert.AreEqual(quest.Goal, Quests.GetProgress(id).progress, $"{id}: all was given, so it is done");
            }
        }

        // Plan 4 still handed out some of the armour.
        [Test]
        public void WhatWasGivenBeforeThePlayerCraftedAllArmourCounts()
        {
            foreach (var (id, before) in StoryBefore.Gifts)
            {
                var quest = Quest(id);
                List<QuestPartEntry> Gave(double share) => before.Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();
                ReloadFromPlan(StoryBefore.EveryStyle, new[] { new QuestProgressEntry { id = id, accepted = true, parts = Gave(.5) } });
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), (int)(part.Count * .5), $"{id}: half was given ({part.Key})");
                ReloadFromPlan(StoryBefore.EveryStyle, new[] { new QuestProgressEntry { id = id, accepted = true, progress = quest.Goal, parts = Gave(1) } });
                Assert.AreEqual(quest.Goal, Quests.GetProgress(id).progress, $"{id}: all was given, so it is done");
            }
        }

        // Plan 5 left Alchemy to climb from one health potion to the next.
        [Test]
        public void WhatWasGivenBeforeAlchemyRoseInEvenStepsCounts()
        {
            foreach (var (id, before) in StoryBefore.FewBrews)
            {
                var quest = Quest(id);
                foreach (int plan in new[] { 5, StoryBefore.EveryStyle, 3, QuestJournal.TwelveActs })
                {
                    if (StoryBefore.Of(id, plan) != before) continue; // it asked for other goods then
                    List<QuestPartEntry> Gave(double share) => before.Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();
                    ReloadFromPlan(plan, new[] { new QuestProgressEntry { id = id, accepted = true, parts = Gave(.5) } });
                    foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), (int)(part.Count * .5), $"{id}: half was given ({part.Key})");
                    ReloadFromPlan(plan, new[] { new QuestProgressEntry { id = id, accepted = true, progress = before.Length == 1 ? before[0].count : before.Length, parts = Gave(1) } });
                    Assert.AreEqual(quest.Goal, Quests.GetProgress(id).progress, $"{id}: all was given, so it is done");
                }
            }
            Assert.AreSame(StoryBefore.Gifts["quest.act11.many-heads"], StoryBefore.Of("quest.act11.many-heads", StoryBefore.EveryStyle));
            Assert.IsNull(StoryBefore.Of("quest.act11.many-heads", QuestJournal.StoryPlan));
        }

        // Plan 7 had three stops of nine to twelve days in the last acts, with light ones between them.
        [Test]
        public void WhatWasGivenBeforeTheLateActsWereSpreadCounts()
        {
            Assert.AreEqual(6, StoryBefore.HighWalls.Count);
            foreach (var (id, before) in StoryBefore.HighWalls)
            {
                var quest = Quest(id);
                List<QuestPartEntry> Gave(double share) => before.Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();
                ReloadFromPlan(7, new[] { new QuestProgressEntry { id = id, accepted = true, parts = Gave(.5) } });
                foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), (int)(part.Count * .5), $"{id}: half was given ({part.Key})");
                ReloadFromPlan(7, new[] { new QuestProgressEntry { id = id, accepted = true, progress = before.Length, parts = Gave(1) } });
                Assert.AreEqual(quest.Goal, Quests.GetProgress(id).progress, $"{id}: all was given, so it is done");
                Assert.IsNull(StoryBefore.Of(id, QuestJournal.StoryPlan));
            }
            // An older plan that asked for other things again still counts as it was.
            Assert.AreSame(StoryBefore.FewBrews["quest.act4.long-dark"], StoryBefore.Of("quest.act4.long-dark", 5));
            Assert.AreSame(StoryBefore.HighWalls["quest.act12.ruby-road"], StoryBefore.Of("quest.act12.ruby-road", 5));
        }

        // In plan 8 Marla wanted fifteen chaps, and now she wants fifteen hoods.
        [Test]
        public void ChapsThatMarlaWasGivenLoseNothing()
        {
            const string hammer = "quest.act4.deep-ore";
            var quest = Quest(hammer);
            var ore = quest.Parts.Single(p => p.TargetId == "cobalt_ore");
            var hoods = quest.Parts.Single(p => p.TargetId == "eagle_leather_hood");
            List<QuestPartEntry> Gave(double share) => StoryBefore.Chaps[hammer].Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();
            ReloadFromPlan(8, new[] { new QuestProgressEntry { id = hammer, accepted = true, progress = 4, parts = Gave(1) } });
            Assert.AreEqual(quest.Goal, Quests.GetProgress(hammer).progress, "all was given, so it is done");
            ReloadFromPlan(8, new[] { new QuestProgressEntry { id = hammer, accepted = true, parts = Gave(.5) } });
            Assert.AreEqual((1000, 8), (Quests.DoneOf(quest, ore), Quests.DoneOf(quest, hoods)), "half was given");
            // Only the chaps: all of them count as hoods.
            ReloadFromPlan(8, new[] { new QuestProgressEntry { id = hammer, accepted = true, progress = 1, parts = { new QuestPartEntry { key = "bring:eagle_leather_chaps", count = 15 } } } });
            Assert.AreEqual(0, Quests.LeftOf(quest, hoods), "every chap that was given counts for a hood");
            Assert.IsNull(StoryBefore.Of(hammer, QuestJournal.StoryPlan));
            Assert.AreSame(StoryBefore.HighWalls[hammer], StoryBefore.Of(hammer, 7));
        }

        // Plan 3 asked one style more than the others for what its boss needs.
        [Test]
        public void WhatWasGivenBeforeEveryStyleWasPreparedCounts()
        {
            Assert.AreEqual(21, StoryBefore.OneStyle.Count);
            foreach (var (id, before) in StoryBefore.OneStyle)
            {
                var quest = Quest(id);
                List<QuestPartEntry> Gave(double share, int kinds = 4) => before.Take(kinds).Select(b => new QuestPartEntry { key = b.key, count = (int)Math.Ceiling(b.count * share) }).ToList();
                foreach (int plan in new[] { 3, QuestJournal.TwelveActs }.Where(p => p == 3 || !StoryBefore.TwelveActs.ContainsKey(id)))
                {
                    ReloadFromPlan(plan, new[] { new QuestProgressEntry { id = id, accepted = true, parts = Gave(.5) } });
                    foreach (var part in quest.Parts.Where(p => p.Kind == QuestPartKind.Bring)) Assert.GreaterOrEqual(Quests.DoneOf(quest, part), (int)(part.Count * .5), $"{id}: half was given ({part.Key})");
                    ReloadFromPlan(plan, new[] { new QuestProgressEntry { id = id, accepted = true, progress = quest.Goal, parts = Gave(1) } });
                    Assert.AreEqual(quest.Goal, Quests.GetProgress(id).progress, $"{id}: all was given, so it is done");
                }
                // One kind in full: it still counts in full where the quest wants it.
                ReloadFromPlan(3, new[] { new QuestProgressEntry { id = id, accepted = true, progress = 1, parts = Gave(1, 1) } });
                if (quest.Parts.FirstOrDefault(p => p.Key == before[0].key) is { } same) Assert.AreEqual(0, Quests.LeftOf(quest, same), $"{id}: {same.Key}");
            }
        }

        [Test]
        public void ALevelInThePlaceOfGoodsThatWereGivenIsReached()
        {
            const string heads = "quest.act11.many-heads"; // it wanted raw tuna and wants Alchemy 74 now
            var level = Quest(heads).Parts.Single(p => p.Kind == QuestPartKind.Level);
            Level("alchemy", 40);
            ReloadFromPlan(5, new[] { new QuestProgressEntry { id = heads, accepted = true, progress = 1, parts = { new QuestPartEntry { key = "bring:raw_tuna", count = 60 } } } });
            Assert.AreEqual(0, Quests.LeftOf(Quest(heads), level), "all of the tuna was given");
            ReloadFromPlan(5, Quests.Definitions.TakeWhile(q => q.Id != heads).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal })
                .Append(new QuestProgressEntry { id = heads, accepted = true, parts = { new QuestPartEntry { key = "bring:raw_tuna", count = 10 } } }));
            Quests.TakeNext();
            Assert.AreEqual(40, Quests.DoneOf(Quest(heads), level), "else the level of the player counts");
        }

        [Test]
        public void ALevelInAnOldSaveIsShownAsItIs()
        {
            // The quest once wanted Defence 75 and wants 90 now. A fighter with 60 stood at 72 of 90.
            const string id = "quest.act4.every-weapon";
            var quest = Quest(id);
            var defence = quest.Parts.Single(p => p.Kind == QuestPartKind.Level);
            QuestProgressEntry With(int level) => new() { id = id, accepted = true, parts = new List<QuestPartEntry> { new() { key = defence.Key, count = level }, new() { key = "defeat::melee", count = 50 } } };
            ReloadFromTheFirstTwelveActs(new[] { With(60) });
            Assert.AreEqual(60, Quests.DoneOf(quest, defence));
            Assert.AreEqual(50, Quests.DoneOf(quest, quest.Parts.Single(p => p.Key == "defeat::melee")), "wins are kept as they were");
            ReloadFromTheFirstTwelveActs(new[] { With(75) });
            Assert.AreEqual(0, Quests.LeftOf(quest, defence), "who had done it has done it");
        }

        [Test]
        public void ASaveOfTheTwelveActsKeepsItsPlaceAndHearsNothingOfIt()
        {
            var done = Quests.Definitions.Where(q => q.Stop < 38).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }).ToList();
            ReloadFromTheFirstTwelveActs(done);
            Assert.AreEqual(38, Quests.CurrentStop);
            Assert.AreEqual(done.Count, Quests.GetCompleted().Count());
            Assert.IsFalse(session.LoadNotes.Any(n => n.StartsWith("The main story is longer now")));
            Assert.AreEqual(QuestJournal.StoryPlan, session.ToSaveData(DateTime.UtcNow).storyPlan);
        }
    }
}
