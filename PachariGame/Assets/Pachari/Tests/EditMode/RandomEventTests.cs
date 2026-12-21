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
    /// <summary>Random events: when they come, what they are worth, that nothing is ever lost, and that a save keeps them as they were.</summary>
    public class RandomEventTests
    {
        private SkillDatabase database;
        private GameSession session;
        private RandomEvents Events => session.Events;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "Tester", DateTime.UtcNow, database);
            Events.KeepsakeRoll = () => 1; // the plain ones; those with something to keep have their own tests (KeepsakeTests)
        }

        private void Train(string actionId = "mining.stone") => Assert.IsTrue(session.Runner.TryStart(database.FindAction(actionId)), actionId);

        // Only the event clock runs, so nothing but events changes what the player has.
        private void Pass(float seconds, bool held = false)
        {
            for (float t = 0; t < seconds; t += 10f) Events.Tick(10f, held);
        }

        private static GameSession Reload(GameSession from, SkillDatabase database) =>
            GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(from.ToSaveData(DateTime.UtcNow))), database);

        private static string[] WorkingSkills(SkillDatabase database) =>
            database.Skills.Where(s => s.Group != SkillGroup.Combat && s.Id != "farming").Select(s => s.Id).ToArray();

        [Test]
        public void EveryWorkingSkillHasSeveralEventsWithTwoOrThreeAnswersAndAPicture()
        {
            Assert.GreaterOrEqual(RandomEventCatalog.All.Length, 12);
            CollectionAssert.AllItemsAreUnique(RandomEventCatalog.All.Select(e => e.Id));
            foreach (string skill in WorkingSkills(database)) Assert.GreaterOrEqual(RandomEventCatalog.For(skill).Count, 4, skill);
            foreach (string skill in new[] { "melee", "ranged", "magic", "defence", "farming" }) Assert.IsEmpty(RandomEventCatalog.For(skill), skill);
            foreach (var e in RandomEventCatalog.All)
            {
                Assert.That(e.Choices.Length, Is.InRange(2, 3), e.Id);
                Assert.IsTrue(e.Choices.Any(c => !c.IsRisky), e.Id + " has a safe answer");
                foreach (var c in e.Choices)
                {
                    StringAssert.Contains("{0}", c.Done, e.Id);
                    if (c.IsRisky) StringAssert.DoesNotContain("{0}", c.Failed, e.Id);
                }
                foreach (string skill in e.Skills) Assert.IsNotNull(database.Get(skill), e.Id + " " + skill);
                Assert.IsNotNull(Resources.Load<Texture2D>("Pachari/Events/" + e.Id), e.Id + " has a picture");
            }
        }

        [Test]
        public void OneComesAfter30To60MinutesOfTrainingAndWaitsTenMinutes()
        {
            Train();
            for (int i = 0; i < 20; i++)
            {
                Assert.That(Events.NextIn, Is.InRange(RandomEvents.ShortestGap, RandomEvents.LongestGap));
                Pass(Events.NextIn - 20f);
                Assert.IsNull(Events.Waiting);
                Pass(30f);
                Assert.IsNotNull(Events.Waiting);
                string id = Events.Waiting.Id;
                Pass(RandomEvents.WaitSeconds - 30f);
                Assert.IsNotNull(Events.Waiting, "still there");
                Assert.IsNotNull(session.Runner.Current, "the work went on");
                Pass(60f);
                Assert.IsNull(Events.Waiting, "gone by itself");
                Pass(Events.NextIn + 10f);
                Assert.AreNotEqual(id, Events.Waiting.Id, "never the same one twice in a row");
                Events.Leave();
            }
        }

        [Test]
        public void NothingHappensWhileIdleFightingOrSwitchedOff()
        {
            Pass(RandomEvents.LongestGap * 2);
            Assert.IsNull(Events.Waiting, "nothing is being trained");
            Train();
            Pass(RandomEvents.LongestGap * 2, held: true);
            Assert.IsNull(Events.Waiting, "in a fight, a raid, a dungeon, the tower, or switched off");
            Pass(Events.NextIn + 10f);
            Assert.IsNotNull(Events.Waiting);
            float left = Events.SecondsLeft;
            int changes = 0;
            Events.Changed += () => changes++;
            Pass(RandomEvents.WaitSeconds * 3, held: true);
            Assert.IsTrue(Events.IsHeld);
            Assert.AreEqual(1, changes, "the card is told to hide once");
            Assert.AreEqual(left, Events.SecondsLeft, "a fight does not use up its time");
            Assert.IsNull(Events.Choose(0), "no answers while it is hidden");
            Events.Tick(0.1f, false);
            Assert.IsFalse(Events.IsHeld);
            Assert.IsNotNull(Events.Choose(0));
        }

        [Test]
        public void AnAnswerGivesWhatItsButtonSaysAndNeverTakesAnything()
        {
            var rng = new System.Random(5);
            session.Skills.SetXp("smithing", XpTable.XpForLevel(60));
            session.AddTestGold(5000);
            foreach (string id in new[] { "stone", "copper_ore", "iron_ore", "coal" }) session.Inventory.Add(id, 100);
            int wins = 0, tries = 0;
            foreach (string actionId in new[] { "mining.stone", "woodcutting.pine", "herbalism.mint", "hunting.chicken", "smithing.stone_arrowheads" })
                for (int i = 0; i < 120; i++)
                {
                    Events.Random = rng;
                    Assert.IsTrue(Events.Appear(database.FindAction(actionId)));
                    int pick = rng.Next(Events.Waiting.Choices.Length);
                    var choice = Events.Waiting.Choices[pick];
                    var prize = Events.Prize(pick);
                    long gold = session.Gold;
                    var xp = database.Skills.ToDictionary(s => s.Id, s => session.Skills.GetXp(s.Id));
                    var items = session.Inventory.All.ToDictionary(x => x.Key, x => x.Value);
                    string text = Events.Choose(pick);
                    bool won = text != choice.Failed;
                    if (choice.IsRisky) { tries++; if (won) wins++; } else Assert.IsTrue(won);
                    long amount = won ? prize.Amount : 0;
                    Assert.AreEqual(gold + (prize.Gift == EventGift.Gold ? amount : 0), session.Gold);
                    foreach (var pair in xp)
                        Assert.AreEqual(pair.Value + (prize.Gift == EventGift.Xp && prize.Skill.Id == pair.Key ? amount : 0), session.Skills.GetXp(pair.Key), pair.Key);
                    foreach (var pair in items)
                        Assert.AreEqual(pair.Value + (prize.Gift == EventGift.Items && prize.Item.Id == pair.Key ? amount : 0), session.Inventory.Count(pair.Key), pair.Key);
                    if (won) StringAssert.Contains(prize.ToString(), text);
                    Assert.IsNull(Events.Waiting);
                    Assert.IsNull(Events.Choose(pick), "only once");
                }
            Assert.That(wins * 100.0 / tries, Is.InRange(15, 35), "a risky answer comes off about one time in four");
        }

        [Test]
        public void WithAFullBankTheItemsAreSoldSoNothingIsLost()
        {
            foreach (var item in database.AllItems.Where(i => i.Id != "stone").Take(session.Inventory.Capacity)) session.Inventory.Add(item.Id, 1);
            Assert.IsFalse(session.Inventory.CanAdd("stone"));
            Assert.IsTrue(Events.Appear(database.FindAction("mining.stone"), "after_the_rain"));
            long gold = session.Gold;
            StringAssert.Contains("sold it", Events.Choose(0));
            Assert.AreEqual(gold + 20, session.Gold);
        }

        /// <summary>The promise on paper: at most about five minutes of work, and under 3% of an hour on average.</summary>
        [Test]
        public void NoAnswerIsWorthMoreThanFiveMinutesOfWorkOrThreePercentOfAnHour()
        {
            Assert.LessOrEqual(RandomEvents.RiskySeconds, 300);
            double average = (RandomEvents.ShortestGap + RandomEvents.LongestGap) / 2;
            double best = Math.Max(RandomEvents.SafeSeconds, RandomEvents.RiskySeconds * RandomEvents.RiskyPercent / 100);
            Assert.Less(best / average, 0.03);

            foreach (string skill in WorkingSkills(database))
                foreach (var action in database.Get(skill).Actions.Where(a => a != null && a.Category != "Relics" && !a.CatchesFromTool))
                    foreach (double seconds in new[] { RandomEvents.SafeSeconds, RandomEvents.RiskySeconds })
                    {
                        double rounds = seconds / action.Duration;
                        var xp = Events.PrizeFor(action, EventGift.Xp, seconds);
                        Assert.LessOrEqual(xp.Amount, Math.Max(1, rounds * action.Xp), action.Id + " XP");
                        var items = Events.PrizeFor(action, EventGift.Items, seconds);
                        if (items.Gift == EventGift.Items)
                        {
                            Assert.Greater(items.Amount, 0);
                            Assert.LessOrEqual(items.Amount * Events.SecondsToMake(items.Item), seconds + 0.01, $"{action.Id}: {items}");
                        }
                        if (action.Item == null) continue;
                        var gold = Events.PrizeFor(action, EventGift.Gold, seconds);
                        Assert.That(gold.Amount, Is.GreaterThan(0).And.LessThanOrEqualTo(Math.Max(1, rounds * action.Quantity * action.Item.BaseValue)), action.Id + " gold");
                    }
        }

        [Test]
        public void FishingPaysWithFishFromTheRodInUse()
        {
            var rod = database.EquipmentFor("fishing").Where(i => i.IsFishingRod && !i.Id.EndsWith("_kit")).OrderBy(i => i.ToolTier).First();
            session.Inventory.Add(rod.Id, 1);
            Assert.IsTrue(session.Equipment.TryEquip("fishing", EquipmentSlot.Tool, rod, session.Inventory, 1));
            var water = database.Get("fishing").Actions.First(a => a.CatchesFromTool && a.RequiredLevel <= 1);
            Assert.IsTrue(session.Runner.TryStart(water));
            var items = Events.PrizeFor(water, EventGift.Items, RandomEvents.SafeSeconds);
            Assert.AreEqual(EventGift.Items, items.Gift);
            Assert.IsTrue(session.Runner.CatchTableFor(water).Any(c => c.item == items.Item && !c.junk && !c.rare));
            double cast = CatchOdds.BiteSeconds(rod, null, water.Duration);
            Assert.That(items.Amount, Is.InRange(1, (long)(RandomEvents.SafeSeconds / cast)));
            Assert.Greater(Events.PrizeFor(water, EventGift.Xp, RandomEvents.SafeSeconds).Amount, 1);
        }

        [Test]
        public void ASaveKeepsTheWaitingEventAndHowItWillEnd()
        {
            Train();
            float next = Events.NextIn;
            Pass(600);
            Assert.AreEqual(next - 600, Reload(session, database).Events.NextIn, 0.5f);

            for (int i = 0; i < 30; i++)
            {
                Events.Appear(database.FindAction("mining.stone"), i % 2 == 0 ? "shiny_crow" : "old_master");
                Pass(60);
                GameSession again = Reload(session, database), third = Reload(again, database);
                Assert.AreEqual(Events.Waiting.Id, again.Events.Waiting.Id);
                Assert.AreEqual(Events.SecondsLeft, again.Events.SecondsLeft, 0.5f, "its time does not run while the game is closed");
                int risky = Array.FindIndex(Events.Waiting.Choices, c => c.IsRisky);
                Assert.AreEqual(Events.Prize(risky).ToString(), again.Events.Prize(risky).ToString());
                string ending = again.Events.Choose(risky);
                Assert.AreEqual(ending, third.Events.Choose(risky), "loading again does not change the luck");
                Assert.AreEqual(ending, Events.Choose(risky));
                Assert.IsNull(Reload(again, database).Events.Waiting, "an answered event does not come back");
            }
        }

        [Test]
        public void OldAndBrokenSavesStartWithAFreshWait()
        {
            var data = session.ToSaveData(DateTime.UtcNow);
            data.randomEventNextIn = 0;
            data.randomEventLast = data.randomEventId = data.randomEventAction = null;
            Assert.That(GameSession.FromSave(0, data, database).Events.NextIn, Is.InRange(RandomEvents.ShortestGap, RandomEvents.LongestGap));
            data.randomEventNextIn = 1e9f;
            data.randomEventId = "bees";
            data.randomEventAction = "no.such.action";
            data.randomEventSecondsLeft = 50;
            var loaded = GameSession.FromSave(0, data, database);
            Assert.IsNull(loaded.Events.Waiting);
            Assert.LessOrEqual(loaded.Events.NextIn, RandomEvents.LongestGap);
        }

        [Test]
        public void NothingHappensWhileAway()
        {
            Train();
            float next = Events.NextIn;
            session.ApplyOfflineProgress(DateTime.UtcNow.AddHours(-20), DateTime.UtcNow);
            Assert.IsNull(Events.Waiting);
            Assert.AreEqual(next, Events.NextIn);
        }
    }
}
