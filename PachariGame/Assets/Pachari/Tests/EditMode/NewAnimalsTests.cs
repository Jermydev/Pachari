using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The five animals of December 2026 and what is made of their goods, which wait behind <see cref="NewAnimals"/>. The numbers stand in AnimalContent.txt.</summary>
    public class NewAnimalsTests
    {
        private static readonly Dictionary<string, string> Areas = new()
            { ["sheep"] = "Pasture", ["ibex"] = "Highlands", ["snapping_turtle"] = "Wetlands", ["badger"] = "Forest", ["salamander"] = "Caldera" };
        private const string Bolts = "woodworking.ash_bolts";

        private SkillDatabase db;
        private bool before;
        private List<ProgressionContentGenerator.AnimalRow> animals;
        private List<ProgressionContentGenerator.AnimalCraftRow> crafts;
        private IEnumerable<ProgressionContentGenerator.AnimalCraftRow> Meals => crafts.Where(c => c.Skill == "cooking");
        private IEnumerable<string> NewItems => animals.SelectMany(a => new[] { a.Good, a.Meat }).Concat(crafts.Select(c => c.Id));

        [SetUp]
        public void SetUp()
        {
            before = NewAnimals.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            (animals, crafts) = (ProgressionContentGenerator.ReadAnimals(), ProgressionContentGenerator.ReadAnimalCrafts());
            NewAnimals.IsOn = true;
        }

        [TearDown] public void TearDown() => NewAnimals.IsOn = before;

        private T Off<T>(Func<T> ask)
        {
            NewAnimals.IsOn = false;
            try { return ask(); }
            finally { NewAnimals.IsOn = true; }
        }

        // ---- The switch ----

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewAnimals.IsOn = false;
            var known = db.AllItems.Select(i => i.Id).ToHashSet();
            var made = db.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a != null).ToList();
            foreach (string id in NewItems)
            {
                Assert.IsFalse(known.Contains(id), id);
                Assert.IsNull(db.FindItem(id), id);
                Assert.IsNull(db.FindSourceAction(id), id);
                Assert.IsFalse(made.Any(a => a.Item?.Id == id || a.Ingredients.Any(i => i.item?.Id == id) || a.Byproducts.Any(b => b.item?.Id == id)), id);
                Assert.IsEmpty(GoodsUses.Of(id, db), id);
                Assert.IsFalse(BrewCatalog.All.Any(b => b.ItemId == id), id);
                Assert.IsFalse(TownNeeds.For("inn", 2).Any(n => n.ItemId == id), id);
            }
            Assert.AreEqual(25, db.Get("hunting").Actions.Count);
            Assert.AreEqual("owl_feather", db.FindAction(Bolts).Ingredients.Last().item.Id);
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = NewItems.Where(id => db.FindItem(id).Icon == null)
                .Concat(animals.Where(a => Resources.Load<Texture2D>("Pachari/Frontier/" + a.Id) == null).Select(a => "the animal " + a.Id)).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewAnimals.InThisVersion) Assert.IsEmpty(missing);
        }

        /// <summary>Whoever changes a number does it in the list and runs the generator.</summary>
        [Test]
        public void TheGoodsAreAsTheListSays()
        {
            foreach (var row in animals)
            {
                var hunt = db.FindAction(row.ActionId);
                Assert.AreEqual(("Hunt " + row.Name, row.Level, (int)row.Xp, 3f), (hunt.DisplayName, hunt.RequiredLevel, (int)hunt.Xp, (float)hunt.Duration), row.Id);
                Assert.AreEqual((row.Good, row.GoodName, row.GoodGold, row.Text), (hunt.Item.Id, hunt.Item.DisplayName, hunt.Item.BaseValue, hunt.Item.Description));
                var meat = hunt.Byproducts.Single();
                Assert.AreEqual((row.Meat, row.MeatName, row.MeatGold, 1), (meat.item.Id, meat.item.DisplayName, meat.item.BaseValue, meat.quantity));
                Assert.AreEqual(Math.Max(1, row.GoodGold / 2), row.MeatGold, "meat is worth half, as with the others");
                Assert.AreEqual(Areas[row.Id], GatherAreas.AreaOf(db, hunt), row.Id);
            }
            foreach (var row in crafts)
            {
                var recipe = db.FindAction(row.ActionId);
                Assert.AreEqual((row.Button, row.Level, row.Tab, row.Name, row.Gold, row.Text), (recipe.DisplayName, recipe.RequiredLevel, recipe.Category, recipe.Item.DisplayName, recipe.Item.BaseValue, recipe.Item.Description));
                CollectionAssert.AreEqual(row.MadeOf, recipe.Ingredients.Select(i => (i.item.Id, i.quantity)), row.Id);
                if (row.Helps != "")
                    Assert.AreEqual((row.Helps, row.Xp, row.Speed, row.Seconds), (recipe.Item.SkillBuffSkillId, recipe.Item.SkillBuffXpPercent, recipe.Item.SkillBuffActionSpeedPercent, (int)recipe.Item.SkillBuffDurationSeconds), row.Id);
                else Assert.IsFalse(recipe.Item.HasSkillBuff, row.Id);
                Assert.IsTrue(recipe.Item.Description.Length <= 100, row.Id);
            }
            CollectionAssert.AllItemsAreUnique(db.Skills.SelectMany(s => s.Actions).Where(a => a != null).Select(a => a.Id));
            foreach (string id in NewItems) Assert.AreEqual(1, db.AllItems.Count(i => i.DisplayName == db.FindItem(id).DisplayName), $"another good has the name of {id}");
            foreach (string id in NewItems) Assert.IsFalse(RetiredItems.Contains(id), $"{id} would be sold when an old save is opened");
        }

        // ---- The animals ----

        [Test]
        public void ThirtyAnimalsSixInEachAreaAndTheOldOnesAsTheyWere()
        {
            var now = db.Get("hunting").Actions.ToList();
            Assert.AreEqual(30, now.Count);
            CollectionAssert.IsOrdered(now.Select(a => a.RequiredLevel));
            CollectionAssert.AllItemsAreUnique(now.Select(a => a.RequiredLevel));
            for (int i = 1; i < now.Count; i++) Assert.Greater(now[i].Xp, now[i - 1].Xp, now[i].Id);
            foreach (string area in GatherAreas.Of("hunting")) Assert.AreEqual(6, now.Count(a => GatherAreas.AreaOf(db, a) == area), area);
            var ours = animals.Select(a => a.ActionId).ToHashSet();
            var old = Off(() => db.Get("hunting").Actions.Select(a => (a.Id, a.RequiredLevel, a.Xp, a.Item.BaseValue)).ToList());
            CollectionAssert.AreEqual(old, now.Where(a => !ours.Contains(a.Id)).Select(a => (a.Id, a.RequiredLevel, a.Xp, a.Item.BaseValue)));
        }

        /// <summary>The gold of a hunt lies between those of the animals before and after it.</summary>
        [Test]
        public void ANewAnimalIsWorthWhatItsLevelIs()
        {
            double Worth(SkillAction a) => a.Item.BaseValue + a.Byproducts.Where(b => !b.item.Id.EndsWith("_feather")).Sum(b => b.item.BaseValue * b.quantity);
            var hunts = db.Get("hunting").Actions.ToList();
            foreach (var row in animals)
            {
                int i = hunts.FindIndex(a => a.Id == row.ActionId);
                Assert.That(Worth(hunts[i]), Is.InRange(Worth(hunts[i - 1]), i + 1 < hunts.Count ? Worth(hunts[i + 1]) : double.MaxValue), row.Id);
            }
        }

        [Test]
        public void TheWayTo99IsThirtyDaysAndNoBandIsRushed()
        {
            double[] Days()
            {
                var hunts = db.Get("hunting").Actions.ToList();
                var days = new double[100];
                for (int level = 1; level < 99; level++)
                    days[level + 1] = days[level] + (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level))
                        / hunts.Where(a => a.RequiredLevel <= level).Max(a => a.Xp / (double)a.Duration) / 86400;
                return days;
            }
            var now = Days();
            var old = Off(Days);
            TestContext.WriteLine($"{old[99]:0.00} days before, {now[99]:0.00} now");
            Assert.That(now[99], Is.EqualTo(30).Within(.6));
            foreach (var (from, to, target) in new[] { (1, 40, 1.25), (40, 60, 3.75), (60, 80, 8.75), (80, 99, 16.9) })
                Assert.That(now[to] - now[from], Is.EqualTo(target).Within(target * .12), $"{from} to {to}");
        }

        // ---- What is made of them ----

        [Test]
        public void EverythingTheyGiveIsGoodForSomething()
        {
            foreach (string id in animals.SelectMany(a => new[] { a.Good, a.Meat }).Append("hawk_feather"))
            {
                var uses = db.Skills.SelectMany(s => s.Actions).Where(a => a != null && a.Ingredients.Any(i => i.item?.Id == id)).Select(a => a.DisplayName).ToList();
                TestContext.WriteLine($"{id}: {string.Join(", ", uses)}");
                Assert.IsNotEmpty(uses, id);
            }
            var bolts = db.FindAction(Bolts);
            var old = Off(() => bolts.Ingredients.ToList());
            CollectionAssert.AreEqual(old.Select(i => (i.item.Id == "owl_feather" ? "hawk_feather" : i.item.Id, i.quantity)), bolts.Ingredients.Select(i => (i.item.Id, i.quantity)));
            Assert.LessOrEqual(db.FindSourceAction("hawk_feather").RequiredLevel, bolts.RequiredLevel);
            Assert.AreEqual(1, db.Skills.SelectMany(s => s.Actions).Count(a => a != null && !a.Ingredients.SequenceEqual(Off(() => a.Ingredients))), "only the bolts take something else");
            Assert.IsTrue(db.Skills.SelectMany(s => s.Actions).Any(a => a != null && a != bolts && a.Ingredients.Any(i => i.item?.Id == "owl_feather")), "the owl keeps a use");
        }

        [Test]
        public void NothingNeedsWhatComesLater()
        {
            var early = new List<string>();
            foreach (var row in crafts)
                foreach (var (item, _) in row.MadeOf)
                {
                    int level = db.FindSourceAction(item)?.RequiredLevel ?? db.Get("farming").Crops.FirstOrDefault(c => c.ProduceItem.Id == item)?.RequiredLevel ?? 1;
                    if (level > row.Level) early.Add($"{row.Id} ({row.Level}) needs {item} ({level})");
                }
            Assert.IsEmpty(early);
        }

        [Test]
        public void EverythingHasItsPage()
        {
            var session = GameSession.CreateNew(0, "Reader", DateTime.UtcNow, db);
            var unknown = ItemCatalog.Build(db).Single(c => c.Key == ItemCatalog.ReviewKey).Items.Select(i => i.Id).ToList();
            foreach (string id in NewItems)
            {
                CollectionAssert.DoesNotContain(unknown, id);
                Assert.IsNotEmpty(ItemRoutes.Sources(session, db, db.FindItem(id)), id);
                Assert.IsNotEmpty(ItemRoutes.Uses(session, db, db.FindItem(id)), id);
            }
        }

        [Test]
        public void ThreeNewBrews()
        {
            var old = Off(() => BrewCatalog.All.Select(b => b.ItemId).ToList());
            var added = BrewCatalog.All.Skip(old.Count).ToList();
            CollectionAssert.AreEqual(old, BrewCatalog.All.Take(old.Count).Select(b => b.ItemId));
            CollectionAssert.AreEqual(crafts.Where(c => c.Skill == "alchemy").Select(c => c.Id), added.Select(b => b.ItemId));
            foreach (var brew in added)
            {
                Assert.AreEqual(brew.IsForFights ? "Fight Brews" : "Work Brews", db.FindSourceAction(brew.ItemId).Category, brew.ItemId);
                Assert.That(brew.Percent, Is.InRange(5, 8), brew.ItemId);
                var session = GameSession.CreateNew(0, "Drinker", DateTime.UtcNow, db);
                session.Inventory.Add(brew.ItemId, 1);
                Assert.IsTrue(session.DrinkBrew(brew.ItemId), brew.ItemId);
            }
            CollectionAssert.DoesNotContain(BrewCatalog.Of("masters_tonic").For.ToList(), "alchemy");
        }

        /// <summary>A meal of the same or a higher level is never beaten by one from below: not an old one by a new one, nor the other way round.</summary>
        [Test]
        public void NoMealMakesAnotherUseless()
        {
            var foods = db.Get("cooking").Actions.Concat(db.Get("cooking").SecretActions).Where(a => a?.Item != null && a.Item.HasSkillBuff).ToList();
            var ours = Meals.Select(r => r.Id).ToHashSet();
            var wrong = new List<string>();
            foreach (var low in foods)
                foreach (var high in foods.Where(h => h != low && h.RequiredLevel >= low.RequiredLevel && h.Item.SkillBuffSkillId == low.Item.SkillBuffSkillId))
                {
                    if (!ours.Contains(low.Item.Id) && !ours.Contains(high.Item.Id) || high.Category == SkillAction.SmokerCategory) continue;
                    var (l, h) = (low.Item, high.Item);
                    if (l.SkillBuffXpPercent >= h.SkillBuffXpPercent && l.SkillBuffActionSpeedPercent >= h.SkillBuffActionSpeedPercent && l.SkillBuffDurationSeconds >= h.SkillBuffDurationSeconds)
                        wrong.Add($"{h.Id} ({high.RequiredLevel}) is no better than {l.Id} ({low.RequiredLevel})");
                }
            Assert.IsEmpty(wrong);
        }

        [Test]
        public void WhatIsMadeIsWorthWhatGoesIn()
        {
            foreach (var row in crafts)
                Assert.GreaterOrEqual(row.Gold, row.MadeOf.Sum(m => db.FindItem(m.item).BaseValue * m.count), row.Id);
        }

        // ---- The way to 99 ----

        [Test]
        public void TheCraftsTakeAsLongAsBefore([Values("cooking", "leatherworking", "alchemy", "weaving", "woodworking", "smithing")] string skill)
        {
            double Days() => BalanceTests.DaysTo99(db, skill, b => b.Mastery = false);
            double now = Days(), old = Off(Days);
            TestContext.WriteLine($"{skill}: {old:0.00} days before, {now:0.00} now");
            Assert.That(now, Is.EqualTo(old).Within(old * .02));
        }

        /// <summary>Ham and Honey Bread have less on top than other dishes with a crop. On their cards that must not read like a mistake: a later meal of the new ones never shows less than an earlier one.</summary>
        [Test]
        public void ALaterMealShowsMoreXp()
        {
            var ways = Meals.Select(m => db.FindAction(m.ActionId)).Append(db.FindAction("cooking.bear_stew")).OrderBy(a => a.RequiredLevel).ToList();
            TestContext.WriteLine(string.Join(", ", ways.Select(a => $"{a.RequiredLevel} {a.Item.DisplayName} {a.Xp}")));
            for (int i = 1; i < ways.Count; i++) Assert.Greater(ways[i].Xp, ways[i - 1].Xp, ways[i].Id);
        }

        /// <summary>The star "Best XP" must not stand on a meal at all.</summary>
        [Test]
        public void TheStarForTheBestXpIsNeverOnAMeal()
        {
            var session = GameSession.CreateNew(0, "Cook", DateTime.UtcNow, db);
            foreach (var skill in db.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(99));
            foreach (var item in db.AllItems) session.Inventory.Set(item.Id, 100);
            foreach (string skill in crafts.Select(c => c.Skill).Distinct()) Assert.IsNull(BestXp.For(session, db.Get(skill)), skill);
            Assert.IsNotNull(BestXp.For(session, db.Get("hunting")));
        }

        /// <summary>With a full barn: crops for nothing, but the time to gather the rest counted.</summary>
        [Test]
        public void CookingTakesAsLongAsBeforeWithAllCropsAtHand()
        {
            double Days()
            {
                var cost = BalanceTests.SecondsPerItem(db);
                var crops = db.Get("farming").Crops.Select(c => c.ProduceItem.Id).ToHashSet();
                (double xp, double seconds) Way(SkillAction a)
                {
                    double xp = a.Xp, seconds = a.Duration;
                    foreach (var i in a.Ingredients)
                    {
                        if (!i.IsAnyFish && i.item != null && crops.Contains(i.item.Id)) continue;
                        if (!i.IsAnyFish && db.FindSourceAction(i.item.Id) is { } first && first.Skill.Id == "cooking")
                        {
                            var (x, s) = Way(first);
                            double share = i.quantity / (double)first.Quantity;
                            (xp, seconds) = (xp + x * share, seconds + s * share);
                        }
                        else seconds += i.quantity * BalanceTests.IngredientSeconds(db, cost, i);
                    }
                    return (xp, seconds);
                }
                var ways = db.Get("cooking").Actions.Where(a => a?.Item != null).Select(a => (a.RequiredLevel, way: Way(a))).Where(w => !double.IsInfinity(w.way.seconds)).ToList();
                double days = 0;
                for (int level = 1; level < 99; level++)
                    days += (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / ways.Where(w => w.RequiredLevel <= level).Max(w => w.way.xp / w.way.seconds) / 86400;
                return days;
            }
            double now = Days(), old = Off(Days);
            TestContext.WriteLine($"{old:0.00} days before, {now:0.00} now");
            Assert.That(now, Is.EqualTo(old).Within(old * .03));
        }

        // ---- The Inn ----

        [Test]
        public void TheInnTakesBlanketsAndNoLongerThanBefore()
        {
            double Hours()
            {
                var effort = new ItemEffort(db);
                return TownNeeds.For("inn", 2).Where(n => !n.IsGold).Sum(n => effort.SecondsFor(n.ItemId) * n.Count) / 3600;
            }
            double now = Hours(), old = Off(Hours);
            TestContext.WriteLine($"{old:0.00} hours before, {now:0.00} now");
            Assert.That(now, Is.EqualTo(old).Within(old * .05));
            Assert.AreEqual("wool_blanket", TownNeeds.For("inn", 2).Last().ItemId, "the new good comes last, or old gifts would count for the wrong one");
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    if ((building.Id, level) != ("inn", 2))
                        CollectionAssert.AreEqual(Off(() => TownNeeds.For(building.Id, level).Select(n => (n.ItemId, n.Count)).ToList()), TownNeeds.For(building.Id, level).Select(n => (n.ItemId, n.Count)));
        }

        /// <summary>A save from before: what was given keeps its share of the way, the blankets count as given just as far, and the level can be finished.</summary>
        [Test]
        public void GiftsFromBeforeCountForTheBlanketsToo([Values(0, 25, 50, 99)] int percent)
        {
            var data = Off(() =>
            {
                var old = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
                old.Town.SetLevel("inn", 1);
                var asked = old.Town.NextNeeds("inn");
                for (int i = 0; i < asked.Count; i++) old.Town.Give("inn", i, asked[i].Count * percent / 100);
                return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old.ToSaveData(DateTime.UtcNow)));
            });
            var town = GameSession.FromSave(0, data, db).Town;
            Assert.AreEqual(1, town.GetLevel("inn"));
            var needs = town.NextNeeds("inn");
            for (int i = 0; i < needs.Count; i++)
                Assert.That(town.Given("inn", i), Is.InRange((long)(needs[i].Count * percent / 100.0 * .8) - 1, needs[i].Count), $"{needs[i].ItemId ?? "gold"} at {percent}%");
            if (percent == 0) Assert.AreEqual(0, town.Given("inn", needs.Count - 1));
            for (int i = 0; i < needs.Count; i++) town.Give("inn", i, needs[i].Count);
            Assert.AreEqual(2, town.GetLevel("inn"));
        }

        [Test]
        public void NewGoodsAndABrewAtWorkAreSaved()
        {
            var session = GameSession.CreateNew(0, "After", DateTime.UtcNow, db);
            session.Town.SetLevel("inn", 2);
            foreach (string id in NewItems) session.Inventory.Add(id, 7);
            Assert.IsTrue(session.DrinkBrew("masters_tonic"));
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), db);
            Assert.AreEqual(2, back.Town.GetLevel("inn"));
            foreach (string id in NewItems) Assert.AreEqual(id == "masters_tonic" ? 6 : 7, back.Inventory.Count(id), id);
            Assert.AreEqual("masters_tonic", back.Brews.Work.ItemId);
        }

        /// <summary>Obsidian Bolts take Hawk Feathers now. Whoever left the game making them has some the first time, and never again.</summary>
        [Test]
        public void ABoltsJobFromBeforeGoesOnAndIsHelpedOnce([Values(0, 30)] int hawkFeathers)
        {
            var bolts = db.FindAction(Bolts);
            SaveData Saved(GameSession session, double hoursAgo)
            {
                var saved = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
                saved.lastSavedUtcTicks = saved.clockMarkUtcTicks = DateTime.UtcNow.AddHours(-hoursAgo).Ticks;
                return saved;
            }
            var data = Off(() =>
            {
                var old = GameSession.CreateNew(0, "Fletcher", DateTime.UtcNow, db);
                foreach (var skill in db.Skills) old.Skills.SetXp(skill.Id, XpTable.XpForLevel(70));
                foreach (var part in bolts.Ingredients) old.Inventory.Set(part.item.Id, part.quantity * 500);
                old.Inventory.Set("hawk_feather", hawkFeathers);
                Assert.IsTrue(old.Runner.TryStart(bolts));
                return Saved(old, 8);
            });
            data.version = 33;
            long owls = data.items.Single(i => i.id == "owl_feather").count, had = data.items.FirstOrDefault(i => i.id == bolts.Item.Id).count;
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), db);
            Assert.AreEqual(500 * 2, back.Inventory.Count("hawk_feather"), "for the 500 rounds the old recipe had the goods for, with what was there");
            Assert.AreEqual(owls, back.Inventory.Count("owl_feather"));
            back.ApplyOfflineProgress(data.LastSavedUtc, DateTime.UtcNow);
            Assert.GreaterOrEqual(back.Inventory.Count(bolts.Item.Id) - had, 500 * bolts.Quantity);
            Assert.Less(back.Inventory.Count("hawk_feather"), 100);

            // A save of this version is never helped, whatever is missing.
            data.version = NewAnimals.FirstSaveVersion;
            Assert.AreEqual(hawkFeathers, GameSession.FromSave(0, data, db).Inventory.Count("hawk_feather"));
        }

        /// <summary>A set that was finished with 25 animals is not taken away: it stays claimed, or waits to be claimed.</summary>
        [Test]
        public void AFinishedSetOfTheHuntStaysFinished([Values] bool claimed, [Values(32, 33)] int version)
        {
            var data = Off(() =>
            {
                var old = GameSession.CreateNew(0, "Before", DateTime.UtcNow, db);
                foreach (var hunt in db.Get("hunting").Actions) old.Inventory.Add(hunt.Item.Id, 1);
                old.ItemSets.Check();
                if (claimed) Assert.Greater(old.ItemSets.Claim("hunting.main"), 0);
                var saved = old.ToSaveData(DateTime.UtcNow);
                saved.version = version;
                if (version < 33) (saved.itemSetsReady, saved.setsKnowSecondWeapons) = (null, false); // finished sets were not named yet
                return JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(saved));
            });
            var back = GameSession.FromSave(0, data, db);
            back.ItemSets.Check();
            Assert.IsTrue(back.ItemSets.IsFinished("hunting.main"));
            Assert.AreEqual(!claimed, back.ItemSets.CanClaim("hunting.main"));
            Assert.IsFalse(back.ItemSets.IsFinished("hunting.bonus"), "no meat was ever found");
            Assert.IsFalse(back.ItemSets.IsFinished("woodworking.Bolts"), "the bolts are not new, only their feather is");
        }
    }
}
