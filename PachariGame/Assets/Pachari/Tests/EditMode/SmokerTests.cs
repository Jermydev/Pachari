using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Row = Pachari.Editor.ProgressionContentGenerator.SmokerRow;

namespace Pachari.Tests
{
    /// <summary>The Smoker and the new meals of December 2026, which wait behind <see cref="NewTrees"/> like the wood they are made with.</summary>
    public class SmokerTests
    {
        private SkillDatabase db;
        private List<Row> rows;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewTrees.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            rows = ProgressionContentGenerator.ReadSmoker();
            NewTrees.IsOn = true;
        }

        [TearDown] public void TearDown() => NewTrees.IsOn = before;

        private T Off<T>(Func<T> ask)
        {
            NewTrees.IsOn = false;
            try { return ask(); }
            finally { NewTrees.IsOn = true; }
        }

        private IEnumerable<Row> Smoked => rows.Where(r => r.Tab == SkillAction.SmokerCategory);
        private IEnumerable<Row> Meals => rows.Where(r => r.Tab != SkillAction.SmokerCategory);
        private SkillAction Recipe(Row row) => db.FindAction(row.ActionId);

        // ---- The switch ----

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewTrees.IsOn = false;
            var known = db.AllItems.Select(i => i.Id).ToHashSet();
            var made = db.Skills.SelectMany(s => s.Actions.Concat(s.SecretActions)).Where(a => a != null).ToList();
            foreach (var row in rows)
            {
                Assert.IsFalse(known.Contains(row.Id), row.Id);
                Assert.IsNull(db.FindItem(row.Id), row.Id);
                Assert.IsNull(db.FindAction(row.ActionId), row.Id);
                Assert.IsNull(db.FindSourceAction(row.Id), row.Id);
                Assert.IsFalse(made.Any(a => a.Item?.Id == row.Id || a.Ingredients.Any(i => i.item?.Id == row.Id)), row.Id);
            }
            var cooking = db.Get("cooking").Actions.Except(db.Get("cooking").LaterAnimals).ToList(); // those have their own switch
            Assert.AreEqual(60, cooking.Count, "the recipes of today");
            CollectionAssert.AreEquivalent(new[] { "Bait", "Hearth Meals", "Hearty Recipes", "Mythic Feasts", "Simple Meals", "Wild Game" }, cooking.Select(a => a.Category).Distinct());
            Assert.IsFalse(made.SelectMany(a => a.Ingredients).Any(i => i.burns), "nothing burns");
            // Nor does the page of an old good speak of it.
            var session = GameSession.CreateNew(0, "Off", DateTime.UtcNow, db);
            foreach (string id in rows.SelectMany(r => r.MadeOf).Select(m => m.item).Distinct())
                if (db.FindItem(id) is { } old)
                    foreach (var use in ItemRoutes.Uses(session, db, old))
                        Assert.IsFalse(rows.Any(r => use.Text == r.ActionName), $"{id}: {use.Text}");
        }

        [Test]
        public void TheOldMealsReadAsBefore()
        {
            var session = GameSession.CreateNew(0, "Eater", DateTime.UtcNow, db);
            session.Inventory.Add("bear_supper", 1);
            Assert.IsTrue(session.ConsumeFood("bear_supper", db));
            StringAssert.StartsWith("Active meal: +6% Herbalism XP · 2% faster · ", session.FoodBuffSummary(db));
            session.Inventory.Add("smoked_salmon", 1);
            Assert.IsTrue(session.ConsumeFood("smoked_salmon", db));
            Assert.AreEqual("Active meal: +3% Smithing XP · 05:00 left", session.FoodBuffSummary(db), "a snack makes nothing faster and does not speak of it");
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = rows.Where(r => db.FindItem(r.Id).Icon == null).Select(r => r.Id).ToList();
            if (Resources.Load<Texture2D>(MainScreenController.SmokerPicture) == null) missing.Add("the sign of the Smoker tab");
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewTrees.InThisVersion) Assert.IsEmpty(missing);
        }

        // ---- The list ----

        /// <summary>All numbers stand in one list. Whoever changes it has to run the generator too.</summary>
        [Test]
        public void TheListAndTheGoodsSayTheSame()
        {
            Assert.AreEqual((12, 16), (Smoked.Count(), Meals.Count()));
            foreach (var row in rows)
            {
                var food = db.FindItem(row.Id);
                var recipe = Recipe(row);
                Assert.AreEqual((row.Name, row.Gold, row.Helps, row.Xp, row.Speed, row.Seconds, row.Text),
                    (food.DisplayName, food.BaseValue, food.SkillBuffSkillId, food.SkillBuffXpPercent, food.SkillBuffActionSpeedPercent, food.SkillBuffDurationSeconds, food.Description), row.Id);
                Assert.AreEqual((row.ActionName, row.Level, row.Tab, 1, 3f), (recipe.DisplayName, recipe.RequiredLevel, recipe.Category, recipe.Quantity, recipe.Duration), row.Id);
                CollectionAssert.AreEqual(row.MadeOf, recipe.Ingredients.Select(i => (i.item.Id, i.quantity, i.burns)), row.Id);
                Assert.AreSame(food, recipe.Item);
                Assert.AreEqual("cooking", recipe.Skill.Id);
                var written = new SerializedObject(recipe);
                Assert.AreEqual((row.OwnXp, row.XpOnTop), (written.FindProperty("xp").intValue, written.FindProperty("xpBonusPercent").intValue), row.Id);
                Assert.IsFalse(RetiredItems.Contains(row.Id), $"{row.Id} would be sold when an old save is opened");
                Assert.That(row.Text.Length, Is.InRange(15, 140), row.Id);
                foreach (string wrong in new[] { "—", "–", " - ", "  " }) StringAssert.DoesNotContain(wrong, row.Text, row.Id);
            }
            CollectionAssert.AllItemsAreUnique(db.AllItems.Select(i => i.Id));
            CollectionAssert.AllItemsAreUnique(db.AllItems.Where(i => i.HasSkillBuff).Select(i => i.DisplayName), "no two foods have the same name");
        }

        /// <summary>"Smoked Boar Ribs" is an old meal without smoke. Beside the new Smoked Boar it has another name, and it stays the same meal.</summary>
        [Test]
        public void TheOldRibsAreHoneyedOnceTheSmokerIsThere()
        {
            (string, string, string) Names() => (db.FindItem("boar_supper").DisplayName, db.FindAction("cooking.boar_supper").DisplayName,
                db.FindAction("cooking.boar_supper").Item.Id);
            Assert.AreEqual(("Honeyed Boar Ribs", "Honeyed Boar Ribs", "boar_supper"), Names());
            Assert.AreEqual(("Smoked Boar Ribs", "Smoked Boar Ribs", "boar_supper"), Off(Names));

            string Told() => NewTrees.TextNow(StoryTexts.Quests["quest.act5.short-days"].text);
            StringAssert.Contains("twenty-five honeyed boar ribs", Told());
            StringAssert.Contains("twenty-five smoked boar ribs", Off(Told));
            foreach (var (id, quest) in StoryTexts.Quests.Select(q => (q.Key, NewTrees.TextNow(q.Value.text)))) StringAssert.DoesNotContain("smoked boar", quest.ToLowerInvariant(), id);
            Assert.IsFalse(db.AllItems.Any(i => i.DisplayName == NewTrees.RibsBefore) || db.Skills.SelectMany(s => s.Actions).Any(a => a != null && a.DisplayName == NewTrees.RibsBefore));

            var session = GameSession.CreateNew(0, "Ribs", DateTime.UtcNow, db);
            Off(() => { session.Inventory.Set("boar_supper", 25); return 0; });
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), db);
            Assert.AreEqual(25, back.Inventory.Count("boar_supper"), "nobody loses one");
        }

        // ---- What goes in ----

        [Test]
        public void EveryWoodSmokesOneFoodAndNobodyEatsIt()
        {
            foreach (var row in Smoked)
            {
                Assert.AreEqual(2, row.MadeOf.Count, row.Id);
                Assert.IsTrue(row.MadeOf[0].item.StartsWith("raw_") && !row.MadeOf[0].burns && row.MadeOf[0].count == 1, row.Id);
                Assert.IsTrue(row.MadeOf[1].item.EndsWith("_logs") && row.MadeOf[1].burns && row.MadeOf[1].count == 2, row.Id);
                Assert.AreEqual(row.MadeOf[0].item.EndsWith("_meat") || row.Id == "smoked_turkey" ? "weaving" : "smithing", row.Helps, "fish for Smithing, meat for Weaving");
            }
            var woods = Smoked.Select(r => r.MadeOf[1].item).ToList();
            CollectionAssert.AllItemsAreUnique(woods);
            var none = db.Get("woodcutting").Actions.Select(a => a.Item.Id).Except(woods).ToList();
            CollectionAssert.AreEquivalent(new[] { "pine_logs", "birch_logs", "yew_logs", "redwood_logs", "cedar_logs" }, none, "resin, poison, or gone too fast");
            Assert.IsFalse(Meals.SelectMany(r => r.MadeOf).Any(m => m.burns || m.item.EndsWith("_logs")));
        }

        /// <summary>Who can cook it can have what goes in: wood, meat, fish, herbs and crops of about the same level.</summary>
        [Test]
        public void WhatGoesInIsThereAtThatLevel()
        {
            int LevelOf(string id)
            {
                var levels = db.Skills.SelectMany(s => s.Actions).Where(a => a != null && (a.Item?.Id == id || a.Byproducts.Any(b => b.item?.Id == id)
                    || a.RodTables.Any(t => t.catches.Any(c => c.item?.Id == id)))).Select(a => a.RequiredLevel)
                    .Concat(db.Get("farming").Crops.Where(c => c.ProduceItem?.Id == id).Select(c => c.RequiredLevel)).ToList();
                Assert.IsNotEmpty(levels, $"nothing gives {id}");
                return levels.Min();
            }
            var early = new List<string>();
            foreach (var row in rows)
                foreach (var (item, _, _) in row.MadeOf)
                {
                    int level = LevelOf(item);
                    if (level > row.Level) early.Add($"{row.Id} ({row.Level}) needs {item} ({level})");
                }
            Assert.IsEmpty(early);
        }

        [Test]
        public void EverySmokedFoodGoesIntoAMealAndEverythingHasAPage()
        {
            foreach (var row in Smoked) Assert.IsTrue(Meals.Any(m => m.MadeOf.Any(i => i.item == row.Id)), row.Id);
            var session = GameSession.CreateNew(0, "Reader", DateTime.UtcNow, db);
            var unknown = ItemCatalog.Build(db).Single(c => c.Key == ItemCatalog.ReviewKey).Items.Select(i => i.Id).ToList();
            foreach (var row in rows)
            {
                var food = db.FindItem(row.Id);
                CollectionAssert.DoesNotContain(unknown, row.Id);
                Assert.IsTrue(ItemRoutes.Sources(session, db, food).Any(r => r.Text == row.ActionName && r.Note == $"Cooking level {row.Level}"), $"{row.Id}: where it comes from");
                var uses = ItemRoutes.Uses(session, db, food).Select(r => r.Text).ToList();
                CollectionAssert.Contains(uses, "Eat it for a bonus", row.Id);
                foreach (var meal in Meals.Where(m => m.MadeOf.Any(i => i.item == row.Id))) CollectionAssert.Contains(uses, meal.ActionName, row.Id);
                foreach (var (item, _, _) in row.MadeOf)
                    CollectionAssert.Contains(ItemRoutes.Uses(session, db, db.FindItem(item)).Select(r => r.Text).ToList(), row.ActionName, $"the page of {item}");
            }
        }

        // ---- How good they are ----

        /// <summary>A meal of the same or a higher level is never beaten by one from below: not an old one by a new one, nor the other way round.</summary>
        [Test]
        public void NoMealMakesAnotherUseless()
        {
            var foods = db.Get("cooking").Actions.Concat(db.Get("cooking").SecretActions).Where(a => a?.Item != null && a.Item.HasSkillBuff).ToList();
            var ours = rows.Select(r => r.Id).ToHashSet();
            var wrong = new List<string>();
            foreach (var low in foods)
                foreach (var high in foods.Where(h => h != low && h.RequiredLevel >= low.RequiredLevel && h.Item.SkillBuffSkillId == low.Item.SkillBuffSkillId))
                {
                    // A snack is no meal: it is there for the bigger ones.
                    if (!ours.Contains(low.Item.Id) && !ours.Contains(high.Item.Id) || high.Category == SkillAction.SmokerCategory) continue;
                    var (l, h) = (low.Item, high.Item);
                    if (l.SkillBuffXpPercent >= h.SkillBuffXpPercent && l.SkillBuffActionSpeedPercent >= h.SkillBuffActionSpeedPercent && l.SkillBuffDurationSeconds >= h.SkillBuffDurationSeconds)
                        wrong.Add($"{h.Id} ({high.RequiredLevel}) is no better than {l.Id} ({low.RequiredLevel})");
                }
            Assert.IsEmpty(wrong);
            foreach (var row in Smoked) Assert.IsTrue(row.Speed == 0 && row.Seconds == 300, row.Id);
            foreach (string skill in new[] { "smithing", "weaving", "alchemy", "farming" })
                TestContext.WriteLine($"{skill}: {string.Join(", ", foods.Where(f => f.Item.SkillBuffSkillId == skill && f.Category != SkillAction.SmokerCategory).OrderBy(f => f.RequiredLevel).Select(f => $"{f.RequiredLevel} {f.Item.DisplayName}"))}");
        }

        [Test]
        public void AFoodIsWorthWhatGoesIn()
        {
            foreach (var row in rows)
            {
                int parts = row.MadeOf.Sum(m => db.FindItem(m.item).BaseValue * m.count);
                Assert.GreaterOrEqual(row.Gold, parts, row.Id);
                if (parts > 100) Assert.LessOrEqual(row.Gold, parts * 1.3, row.Id);
            }
        }

        // ---- The way to 99 ----

        /// <summary>Counted as the other crafts are: with the time to gather everything. Crops are left out there.</summary>
        [Test]
        public void CookingTakesAsLongAsBefore()
        {
            double Days() => BalanceTests.DaysTo99(db, "cooking", b => b.Mastery = false);
            double now = Days(), old = Off(Days);
            TestContext.WriteLine($"{old:0.00} days before, {now:0.00} now");
            Assert.That(now, Is.EqualTo(old).Within(old * .001));
        }

        /// <summary>And with a full barn: crops for nothing, what is cooked first counted as cooking. At no level does a new recipe pay more than the best old one.</summary>
        [Test]
        public void NoNewRecipeIsAQuickerWayUpEvenWithAllCropsAtHand([Values(false, true)] bool withGathering)
        {
            double[] Best()
            {
                var cost = BalanceTests.SecondsPerItem(db);
                var crops = db.Get("farming").Crops.Select(c => c.ProduceItem.Id).ToHashSet();
                (double xp, double cook, double gather) Way(SkillAction a)
                {
                    double xp = a.Xp, cook = a.Duration, gather = 0;
                    foreach (var i in a.Ingredients)
                    {
                        if (crops.Contains(i.item.Id)) continue;
                        if (!i.IsAnyFish && db.FindSourceAction(i.item.Id) is { } first && first.Skill.Id == "cooking")
                        {
                            var (x, c, g) = Way(first);
                            double share = i.quantity / (double)first.Quantity;
                            (xp, cook, gather) = (xp + x * share, cook + c * share, gather + g * share);
                        }
                        else gather += i.quantity * BalanceTests.IngredientSeconds(db, cost, i);
                    }
                    return (xp, cook, withGathering ? gather : 0);
                }
                var best = new double[99];
                foreach (var a in db.Get("cooking").Actions)
                {
                    var (xp, cook, gather) = Way(a);
                    if (double.IsInfinity(gather)) continue;
                    for (int level = a.RequiredLevel; level < 99; level++) best[level] = Math.Max(best[level], xp / (cook + gather));
                }
                return best;
            }
            var now = Best();
            var old = Off(Best);
            var faster = Enumerable.Range(1, 98).Where(l => now[l] > old[l] * 1.0001).Select(l => $"level {l}: {old[l]:0.0} XP a second before, {now[l]:0.0} now").ToList();
            Assert.IsEmpty(faster);
        }

        // ---- At work ----

        private (PlayerSkills skills, Inventory bank, ActionRunner runner) Cook(int level)
        {
            var skills = new PlayerSkills();
            skills.AddXp("cooking", XpTable.XpForLevel(level));
            var bank = new Inventory();
            return (skills, bank, new ActionRunner(skills, bank, null, db));
        }

        [Test]
        public void SmokingBurnsTheWoodAndStopsWithoutIt()
        {
            var (skills, bank, runner) = Cook(42);
            var smoke = db.FindAction("cooking.smoked_salmon");
            bank.Add("raw_salmon", 10);
            Assert.IsFalse(runner.TryStart(smoke), "no wood");
            bank.Add("pine_logs", 50);
            Assert.IsFalse(runner.TryStart(smoke), "the wrong wood");
            bank.Add("cherry_logs", 7);
            Assert.IsTrue(runner.TryStart(smoke));
            long xp = skills.GetXp("cooking");
            for (int i = 0; i < 20; i++) runner.Tick(1);
            Assert.AreEqual((3, 7, 1, 50), ((int)bank.Count("smoked_salmon"), (int)bank.Count("raw_salmon"), (int)bank.Count("cherry_logs"), (int)bank.Count("pine_logs")));
            Assert.AreEqual(3 * smoke.Xp, skills.GetXp("cooking") - xp);
            Assert.IsNull(runner.Current, "one log is not enough");
        }

        [Test]
        public void SmokingGoesOnWhileTheGameIsClosed()
        {
            var (skills, bank, runner) = Cook(6);
            bank.Add("raw_perch", 40);
            bank.Add("alder_logs", 60);
            Assert.IsTrue(runner.TryStart(db.FindAction("cooking.smoked_perch")));
            var from = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            var report = OfflineProgress.Apply(runner, skills, bank, from, from.AddHours(1));
            Assert.AreEqual(30, report.Completions);
            Assert.AreEqual((30, 10, 0), ((int)bank.Count("smoked_perch"), (int)bank.Count("raw_perch"), (int)bank.Count("alder_logs")));
        }

        /// <summary>The wood is no work of the cook: only the food counts for the XP.</summary>
        [Test]
        public void TheWoodEarnsNoXp()
        {
            foreach (var row in Smoked.Where(r => r.Level > 30))
            {
                var best = Off(() => db.Get("cooking").Actions.Where(a => a.RequiredLevel <= row.Level).Max(a => a.Xp));
                Assert.Less(Recipe(row).Xp, best * .75, row.Id);
            }
        }

        [Test]
        public void TheNewFoodIsSaved()
        {
            var session = GameSession.CreateNew(0, "After", DateTime.UtcNow, db);
            foreach (var row in rows) session.Inventory.Set(row.Id, 7);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, db);
            foreach (var row in rows) Assert.AreEqual(7, back.Inventory.Count(row.Id), row.Id);
        }
    }

    /// <summary>The Smoker on the real page.</summary>
    public class SmokerPageTests : PageTests
    {
        private bool before, everything;
        [SetUp] public void Keep() { (before, everything) = (NewTrees.IsOn, GameSettings.ShowEverything); GameSettings.ShowEverything = false; }
        [TearDown] public void PutBack() => (NewTrees.IsOn, GameSettings.ShowEverything) = (before, everything);

        private List<Button> Tabs => root.Q("station-tabs").Children().OfType<Button>().ToList();
        private static string NameOf(Button tab) => tab.Q<Label>(className: "station-tab__name").text;
        private IEnumerable<string> Texts(VisualElement part) => part.Query<Label>().ToList().Select(l => l.text);

        private GameSession OpenCooking(bool on, int width = 1920, int height = 1080)
        {
            NewTrees.IsOn = on;
            var session = Play(99, true);
            Call("Select", database.Get("cooking"));
            root.style.position = Position.Absolute;
            (root.style.width, root.style.height) = (width, height);
            root.Q("main-screen").style.display = DisplayStyle.Flex;
            root.Q("profile-screen").style.display = DisplayStyle.None;
            for (int i = 0; i < 3; i++) Picture(300);
            return session;
        }

        [Test]
        public void TheTabIsOnlyThereWithTheSwitch()
        {
            OpenCooking(false);
            CollectionAssert.DoesNotContain(Tabs.Select(NameOf), "Smoker");
            int old = Tabs.Count;
            OpenCooking(true);
            CollectionAssert.AreEqual(new[] { "Smoker" }, Tabs.Skip(old).Select(NameOf), "one more, after the others");
            Assert.AreEqual(1, Tabs.Select(t => Mathf.Round(t.worldBound.y)).Distinct().Count(), "all in one row");
        }

        /// <summary>Also with large text and on a small screen: one row, and no name cut.</summary>
        [Test]
        public void TheTabsStayInOneRow()
        {
            var wrong = new List<string>();
            foreach (var (width, height, text) in new[] { (1920, 1080, 100), (1920, 1080, 140), (1516, 947, 125) })
            {
                TextAt(text);
                OpenCooking(true, width, height);
                if (Tabs.Select(t => Mathf.Round(t.worldBound.y)).Distinct().Count() > 1) wrong.Add($"{width} at {text}%: {string.Join(", ", Tabs.Select(t => $"{NameOf(t)} {t.worldBound.x:0}+{t.worldBound.width:0} y {t.worldBound.y:0}"))}, row {root.Q("station-tabs").worldBound.width:0}");
                foreach (var name in Tabs.Select(t => t.Q<Label>(className: "station-tab__name")))
                    if (name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > name.contentRect.width + 1.5f) wrong.Add($"{width} at {text}%: {name.text} is cut");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void TheCardSaysWhichWoodBurns()
        {
            var session = OpenCooking(true);
            session.Inventory.Set("cherry_logs", 30);
            var smoke = database.FindAction("cooking.smoked_salmon");
            using (var press = NavigationSubmitEvent.GetPooled()) { var tab = Tabs.Single(t => NameOf(t) == "Smoker"); press.target = tab; tab.SendEvent(press); }
            Call("SelectCraftingRecipe", smoke);
            Picture(100);
            Assert.AreEqual("Smoked Salmon", root.Q<Label>("crafting-selected-name").text);
            var inputs = root.Q("crafting-inputs").Query(className: "crafting-item-row").ToList();
            CollectionAssert.AreEqual(new[] { "Raw Salmon", "Needs 1 · You have 500" }, Texts(inputs[0]));
            CollectionAssert.AreEqual(new[] { "Burns: 2 Cherry Logs", "You have 30" }, Texts(inputs[1]));
            foreach (var label in inputs[1].Query<Label>().ToList())
                Assert.LessOrEqual(label.worldBound.xMax, inputs[1].worldBound.xMax + 1f, label.text);

            var square = root.Q("action-list").Query(className: "action-card").ToList().Single(c => c.Q<Label>(className: "action-card__name")?.text == "Smoked Salmon");
            var notes = ((IEnumerable<(string name, string value)>)Call("WorkNotesFor", square)).ToDictionary(n => n.name, n => n.value);
            Assert.AreEqual("1 × Raw Salmon (you have 500)", notes["Uses"]);
            Assert.AreEqual("2 Cherry Logs (you have 30)", notes["Burns"]);
            Assert.AreEqual("+3% Smithing XP · 5 min", notes["Meal bonus"]);

            session.Inventory.Set("cherry_logs", 1);
            Call("RefreshCraftingPanels");
            StringAssert.Contains("Cherry Logs", root.Q<Label>("crafting-selected-status").text, "it says what is missing");
        }
    }
}
