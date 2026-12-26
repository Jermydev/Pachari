using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The town is one of the big goals of the game: tons of goods and gold, the Town Hall the dearest, and still nothing that takes for ever.</summary>
    public class TownCostTests
    {
        private static SkillDatabase Db() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static IEnumerable<TownNeed> Goods(string building, int level) => TownNeeds.For(building, level).Where(n => !n.IsGold);
        private const string Hall = TownConditions.Hall;

        private static double Hours(ItemEffort effort, string building, int level) => Goods(building, level).Sum(n => effort.SecondsFor(n.ItemId) * n.Count) / 3600;

        /// <summary>From nothing and without gear; a crop, a fish or a piece of loot counts as ten seconds.</summary>
        [Test]
        public void EachStepIsARealGoalAndTheHallIsTheDearest()
        {
            var effort = new ItemEffort(Db());
            var house = new[] { (.2, .45), (2.4, 4), (6.5, 9), (13, 22), (16, 41) }; // the lower ones ask for one kind of fish, which really takes two or three times ten seconds
            var hall = new[] { (.02, .1), (7, 9), (18, 22), (44, 52), (80, 100) };
            double all = 0;
            for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                foreach (var building in TownCatalog.Buildings)
                {
                    double hours = Hours(effort, building.Id, level);
                    var (least, most) = (building.Id == Hall ? hall : house)[level - 1];
                    TestContext.WriteLine($"{level} {building.Id}: {hours:0.0} hours, {TownNeeds.GoldFor(building.Id, level):N0} gold: {string.Join(", ", Goods(building.Id, level).Select(n => $"{n.Count:N0} {n.ItemId}"))}");
                    Assert.That(hours, Is.InRange(least, most), $"{building.Id} {level}");
                    if (building.StartLevel < level) all += hours;
                    if (building.Id == Hall || level == 1) continue;
                    Assert.Greater(Hours(effort, Hall, level), hours * 1.9, $"{building.Id} {level}");
                    Assert.Greater(TownNeeds.GoldFor(Hall, level), TownNeeds.GoldFor(building.Id, level) * 2);
                }
            TestContext.WriteLine($"all: {all / 24:0} days");
            Assert.That(all / 24, Is.InRange(25, 40), "about as long as one gathering skill to 99");
        }

        /// <summary>A bare building has a use for its goods at the time the story opens its level.</summary>
        [Test]
        public void NoStepAsksForWhatAPlayerOfThatPartOfTheGameCannotMake()
        {
            var db = Db();
            var levels = new Dictionary<string, int>();
            void Note(string id, int level) { if (id != null && (!levels.TryGetValue(id, out int known) || level < known)) levels[id] = level; }
            foreach (var skill in db.Skills.Where(s => s.Group != SkillGroup.Combat))
            {
                foreach (var action in skill.Actions.Where(a => a != null))
                {
                    if (!action.CatchesFromTool) Note(action.Item?.Id, action.RequiredLevel);
                    foreach (var part in action.Byproducts) Note(part.item?.Id, action.RequiredLevel);
                    foreach (var drop in action.ChanceDrops) Note(drop.item?.Id, action.RequiredLevel);
                    foreach (var fish in action.RodTables.SelectMany(t => t.catches)) Note(fish.item?.Id, action.RequiredLevel);
                }
                foreach (var crop in skill.Crops.Where(c => c != null)) Note(crop.ProduceItem?.Id, crop.RequiredLevel);
            }
            var most = new[] { 10, 30, 50, 81, 95 }; // the Watchtower wants Ironwood Bows, one level after the staff of that wood
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    foreach (var need in Goods(building.Id, level))
                        Assert.LessOrEqual(levels.TryGetValue(need.ItemId, out int at) ? at : 1, most[level - 1], $"{building.Id} {level}: {need.ItemId}");
        }

        /// <summary>The farm works by itself, but its few plots must not be the only thing a level waits for: its crops, also those in the meals, grow in four days at most.</summary>
        [Test]
        public void TheFarmNeedsDaysAndNotWeeks()
        {
            var db = Db();
            var crops = db.Skills.SelectMany(s => s.Crops).Where(c => c != null).GroupBy(c => c.ProduceItem.Id).ToDictionary(g => g.Key, g => g.First());
            var makers = db.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null && a.Ingredients.Count > 0).GroupBy(a => a.Item.Id).ToDictionary(g => g.Key, g => g.First());
            var plots = new[] { 3, 4, 5, 6, 6 };
            double PlotHours(string item, double count, int depth = 0)
            {
                if (crops.TryGetValue(item, out var crop)) return crop.GrowthHours * count / crop.HarvestQuantity;
                if (depth > 3 || !makers.TryGetValue(item, out var maker)) return 0;
                return maker.Ingredients.Where(i => i.item != null).Sum(i => PlotHours(i.item.Id, count * i.quantity / Math.Max(1, maker.Quantity), depth + 1));
            }
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                {
                    double hours = Goods(building.Id, level).Sum(n => PlotHours(n.ItemId, n.Count)) / plots[level - 1];
                    if (hours > 0) TestContext.WriteLine($"{level} {building.Id}: {hours:0} hours on the farm");
                    Assert.Less(hours, 24 * 4.5, $"{building.Id} {level}");
                }
        }

        // ---- Alone, and never against the story ----

        /// <summary>The fighting level at which the story opens each level of the hall: skill 10 for the first one, then the last fights of acts 3, 5, 7 and 10.</summary>
        private static int[] StoryLevels()
        {
            int Boss(int act) => StoryQuests.Build().Last(q => q.ActNumber == act && q.IsActFinal).RequiredSkillLevel;
            return new[] { 10, Boss(3), Boss(5), Boss(7), Boss(10) };
        }

        /// <summary>
        /// A player alone gets everything: by a recipe everybody knows, all the way down, or from an enemy they can fight when the level
        /// opens, in a place that the story does not keep closed. Only levels in a skill may still be missing then, never more than the
        /// player reaches before the hall can go up again.
        /// </summary>
        [Test]
        public void EverythingCanBeMadeOrFoundAloneWhenTheStoryOpensTheLevel()
        {
            var db = Db();
            var opens = StoryLevels();
            TestContext.WriteLine("opens at " + string.Join(", ", opens));
            var secret = db.Skills.SelectMany(s => s.SecretActions).Where(a => a?.Item != null).Select(a => a.Item.Id).ToHashSet();
            var open = GameSession.CreateNew(0, "Alone", DateTime.UtcNow, db);
            var found = new Dictionary<string, (int level, string where)>();
            void Found(IEnumerable<CombatDropDefinition> drops, int level, string where)
            {
                foreach (var drop in drops.Where(d => d?.Item != null && d.ChancePercent > 0))
                    if (!found.TryGetValue(drop.Item.Id, out var known) || level < known.level) found[drop.Item.Id] = (level, where);
            }
            foreach (var area in db.CombatAreas.Where(a => !IsClosedByTheStory(open, a.Id)))
                foreach (var enemy in area.Enemies) Found(enemy.Drops, Math.Max(area.RequiredLevel, enemy.Level), $"{area.Id}/{enemy.Id}");
            foreach (var dungeon in db.Dungeons.Where(d => !IsClosedByTheStory(open, d.Id)))
                Found(dungeon.ChestDrops.Concat(dungeon.Waves.SelectMany(w => w.Enemy.Drops)), dungeon.Waves.Max(w => w.Enemy.Level), dungeon.Id);
            // What lies beside other work, like the sticks under a tree.
            foreach (var action in db.Skills.SelectMany(s => s.Actions).Where(a => a != null))
                foreach (var drop in action.ChanceDrops.Where(d => d.item != null))
                    if (!found.TryGetValue(drop.item.Id, out var known) || action.RequiredLevel < known.level) found[drop.item.Id] = (action.RequiredLevel, action.Id);
            var bad = new List<string>();
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    foreach (var need in Goods(building.Id, level))
                    {
                        string name = $"{building.Id} {level}: {need.ItemId}";
                        if (secret.Contains(need.ItemId)) bad.Add(name + " is a secret recipe");
                        if (QuestGoods.MakerOf(db, need.ItemId) != null)
                        {
                            int reached = level < TownCatalog.MaxLevel ? opens[level] : XpTable.MaxLevel;
                            foreach (var (skill, at) in QuestGoods.LevelsBehind(db, need.ItemId)) if (at > reached) bad.Add($"{name} needs {skill} {at}");
                        }
                        else if (!found.TryGetValue(need.ItemId, out var source)) bad.Add(name + " comes from nowhere");
                        else
                        {
                            TestContext.WriteLine($"{name}: {source.where}, level {source.level}");
                            if (source.level > opens[level - 1]) bad.Add($"{name} comes from {source.where}, level {source.level}");
                        }
                    }
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.IsTrue(IsClosedByTheStory(open, "hollow_throne"));
        }

        private static bool IsClosedByTheStory(GameSession session, string place) => session.Combat.Gate(place).Contains("story");

        /// <summary>What only monsters drop goes to the town without a second thought: no quest of the story asks for it.</summary>
        [Test]
        public void TheStoryNeverAsksForTheRareDropsTheTownWants()
        {
            var db = Db();
            var beside = db.Skills.SelectMany(s => s.Actions).Where(a => a != null).SelectMany(a => a.ChanceDrops).Where(d => d.item != null).Select(d => d.item.Id).ToHashSet();
            var rare = TownCatalog.Buildings.SelectMany(b => Enumerable.Range(1, TownCatalog.MaxLevel).SelectMany(l => Goods(b.Id, l))).Select(n => n.ItemId)
                .Where(id => QuestGoods.MakerOf(db, id) == null && !beside.Contains(id)).ToHashSet();
            Assert.GreaterOrEqual(rare.Count, 7, string.Join(", ", rare));
            var brings = StoryQuests.Build().SelectMany(q => q.Parts.Where(p => p.Kind == QuestPartKind.Bring).Select(p => (q, item: p.TargetId))).ToList();
            Assert.Greater(brings.Count, 20);
            Assert.IsEmpty(brings.Where(b => rare.Contains(b.item)).Select(b => $"act {b.q.ActNumber} {b.q.Id}: {b.item}"));
            // Nor for something that is made from them.
            Assert.IsEmpty(brings.Where(b => QuestGoods.MadeFrom(db, b.item, 1).Any(m => rare.Contains(m.item.Id))).Select(b => $"act {b.q.ActNumber} {b.q.Id}: {b.item}"));
        }

        // ---- Nothing given or built is ever lost ----

        /// <summary>A save of this month notes what each need asked for, but not how many goods there were.</summary>
        [Test]
        public void GiftsForTheOldCostsKeepTheirPartOfTheWay()
        {
            foreach (var building in TownCatalog.Buildings)
                for (int level = Math.Max(1, building.StartLevel + 1); level <= TownCatalog.MaxLevel; level++)
                {
                    var data = GameSession.CreateNew(0, "Old", DateTime.UtcNow, Db()).ToSaveData(DateTime.UtcNow);
                    data.town = data.town.Select(t => t.id == building.Id ? new TownBuildingEntry { id = t.id, level = level - 1 } : t).ToList();
                    int goods = TownNeeds.GoodsCountThen(building.Id, level);
                    // Half of everything, and all of the first good.
                    data.townDonations = Enumerable.Range(0, goods + 1).Select(i => new TownDonationEntry { building = building.Id, need = i, amount = i == 1 ? 200 : 100, of = 200 }).ToList();
                    var town = GameSession.FromSave(0, data, Db()).Town;
                    Assert.AreEqual(level - 1, town.GetLevel(building.Id));
                    var needs = town.NextNeeds(building.Id);
                    Assert.AreEqual(needs[1].Count, town.Given(building.Id, 1));
                    for (int i = 0; i < needs.Count; i++) if (needs[i].ItemId != TownNeeds.Sigil) Assert.GreaterOrEqual(town.Given(building.Id, i) * 2, needs[i].Count, $"{building.Id} {level} {i}: a new good counts like the others");
                    // Written by this version and read again it stays the same.
                    var saved = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { townDonations = town.Donations.ToList() })).townDonations;
                    var again = new TownState();
                    again.SetLevel(building.Id, level - 1);
                    again.RestoreDonations(saved);
                    for (int i = 0; i < needs.Count; i++) Assert.AreEqual(town.Given(building.Id, i), again.Given(building.Id, i), $"{building.Id} {level} {i}");
                    Assert.IsFalse(again.GiftsConverted);
                }
        }

        [Test]
        public void LevelsOfAnOldSaveStay()
        {
            var data = GameSession.CreateNew(0, "Old", DateTime.UtcNow, Db()).ToSaveData(DateTime.UtcNow);
            data.town = TownCatalog.Buildings.Select((b, i) => new TownBuildingEntry { id = b.Id, level = i % 6 }).ToList();
            var town = GameSession.FromSave(0, data, Db()).Town;
            for (int i = 0; i < TownCatalog.Buildings.Count; i++) Assert.AreEqual(i % 6, town.GetLevel(TownCatalog.Buildings[i].Id));
        }
    }
}
