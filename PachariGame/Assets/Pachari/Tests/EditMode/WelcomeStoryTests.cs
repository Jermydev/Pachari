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
    /// <summary>The story at the top of the welcome back window: what it says when nothing, one thing or a lot happened.</summary>
    public class WelcomeStoryTests
    {
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "t", DateTime.UtcNow, database);
        }

        private static ItemDefinition Item(string name, string rarity = "", int value = 1)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.EditorInit(name.ToLowerInvariant().Replace(' ', '_'), name, value);
            item.EditorSetRarity(rarity);
            return item;
        }

        private WelcomeStory Tell(OfflineReport report, bool noPotions = false, bool mapWhole = false) =>
            WelcomeStory.For(report, WelcomeSummary.For(report, session.Skills, database.FindItem), new WelcomeStory.Facts
            {
                SkillName = id => database.Get(id).DisplayName, GoalText = _ => "50 × Goblin Scout beaten", ToolNeeded = "a fishing rod",
                NoPotions = noPotions, MapWhole = mapWhole,
            });

        private static void Reads(WelcomeStory story, string headline, params string[] sentences)
        {
            Assert.AreEqual(headline, story.Headline);
            CollectionAssert.AreEqual(sentences, story.Sentences);
        }

        private static OfflineReport Away(double hours) => new() { TimeAway = TimeSpan.FromHours(hours), TimeApplied = TimeSpan.FromHours(Math.Min(48, hours)), WasCapped = hours > 48 };

        private OfflineReport Work(double hours, OfflineStopReason stop = OfflineStopReason.StillRunning, double ran = 0, int done = 100)
        {
            var report = Away(hours);
            report.Action = database.Get("woodcutting").Actions.First(a => a.RequiredLevel == 1);
            report.StopReason = stop;
            report.TimeActive = TimeSpan.FromHours(ran > 0 ? ran : hours);
            report.Completions = done;
            return report;
        }

        private static OfflineReport Fight(double hours, CombatAwayStop stop, int kills, double fought = 0)
        {
            var report = Away(hours);
            report.Fight = new CombatAwayReport { Style = "melee", Location = "Goblin Forest", EnemyName = "Goblin Chief", Kills = kills, Stop = stop, SecondsFought = 3600 * (fought > 0 ? fought : hours), MaximumHealth = 200 };
            return report;
        }

        [Test]
        public void NothingHappened()
        {
            var story = Tell(Away(8));
            Reads(story, "All was quiet", "You were away for 8 hours. No work was running, so nothing was made.");
            Assert.IsNull(story.Item);
            Assert.IsNull(story.SkillId);
        }

        [Test]
        public void OnlyTheCropsGrew()
        {
            var report = Away(1);
            report.Harvests.Add(("wheat", 40));
            string wheat = database.FindItem("wheat").DisplayName;
            Reads(Tell(report), $"40 × {wheat}", "You were away for 1 hour. No work was running, but your crops kept growing.", $"The best of what you got: 40 × {wheat}.");
        }

        [Test]
        public void RipeCropsAreTold()
        {
            var report = Away(1);
            report.RipePlots = 3;
            Reads(Tell(report), "Your crops are ripe", "You were away for 1 hour. No work was running, but your crops kept growing.", "3 crops are ripe and wait for you.");
            report.RipePlots = 1;
            Reads(Tell(report), "A crop is ripe", "You were away for 1 hour. No work was running, but your crops kept growing.", "1 crop is ripe and waits for you.");
        }

        [Test]
        public void WorkThatWentOnWithoutNews()
        {
            var report = Work(8.5);
            report.Produced.Add((Item("Pine Logs"), 5000));
            Reads(Tell(report), "5,000 × Pine Logs", "You were away for 8 hours and 30 minutes, and your Woodcutting went on the whole time.", "The best of what you got: 5,000 × Pine Logs.");
        }

        [Test]
        public void OneNewLevel()
        {
            session.Skills.SetXp("woodcutting", XpTable.XpForLevel(41));
            var report = Work(8);
            report.XpGained = XpTable.XpForLevel(41) - XpTable.XpForLevel(40);
            var story = Tell(report);
            Reads(story, "Woodcutting 40 to 41", "You were away for 8 hours, and your Woodcutting went on the whole time.", "Woodcutting went up from level 40 to 41.");
            Assert.AreEqual(("A new level", "woodcutting"), (story.Above, story.SkillId));
        }

        [Test] public void WorkThatStoppedSaysWhy() => Cases.Run(this);
        [Case(OfflineStopReason.OutOfMaterials, "It stopped when you ran out of Iron Bar.")]
        [Case(OfflineStopReason.BankFull, "It stopped when your bank was full.")]
        [Case(OfflineStopReason.GoalReached, "It stopped at your goal: 50 × Goblin Scout beaten.")]
        private void WorkThatStoppedSaysWhy(OfflineStopReason stop, string why)
        {
            var report = Work(8, stop, ran: 3);
            report.MissingItem = Item("Iron Bar");
            if (stop == OfflineStopReason.GoalReached) report.Goal = new WorkGoal { skill = "woodcutting" };
            var story = Tell(report);
            Assert.AreEqual("You were away for 8 hours. Your Woodcutting went on for 3 hours.", story.Sentences[0]);
            Assert.AreEqual(why, story.Sentences.Last());
            Assert.AreEqual(2, story.Sentences.Count);
        }

        [Test] public void WorkThatNeverStarted() => Cases.Run(this);
        [Case(OfflineStopReason.OutOfMaterials, "You had no Iron Bar for it.")]
        [Case(OfflineStopReason.BankFull, "Your bank was full.")]
        [Case(OfflineStopReason.ToolMissing, "It needs a fishing rod.")]
        private void WorkThatNeverStarted(OfflineStopReason stop, string why)
        {
            var report = Work(8, stop, done: 0);
            report.MissingItem = Item("Iron Bar");
            Reads(Tell(report), "Woodcutting never started", "You were away for 8 hours, but your Woodcutting never started.", why);
        }

        [Test]
        public void MoreThanTwoDaysAway()
        {
            Assert.AreEqual("You were away for 3 days and 2 hours. Your Woodcutting went on for the 48 hours that count, and it still does.", Tell(Work(74)).Sentences[0]);
            Assert.AreEqual("You were away for 3 days and 2 hours. You fought in Goblin Forest for the 48 hours that count, and you still do: 1,204 enemies fell.", Tell(Fight(74, CombatAwayStop.StillFighting, 1204)).Sentences[0]);
        }

        [Test]
        public void AFightThatStillGoesOn()
        {
            Reads(Tell(Fight(8, CombatAwayStop.StillFighting, 1204)), "1,204 enemies beaten", "You were away for 8 hours and fought in Goblin Forest the whole time: 1,204 enemies fell.");
            Assert.AreEqual("You were away for 8 hours and fought in Goblin Forest the whole time: 1 enemy fell.", Tell(Fight(8, CombatAwayStop.StillFighting, 1)).Sentences[0]);
        }

        [Test]
        public void AFallNamesTheEnemyAndTheEmptyPotionSlot()
        {
            var report = Fight(8, CombatAwayStop.Defeated, 120, fought: 2);
            Reads(Tell(report, noPotions: true), "Goblin Chief beat you", "You were away for 8 hours. You fought in Goblin Forest for 2 hours, and 120 enemies fell.",
                "Then Goblin Chief beat you: you have no health potions left. You lost nothing.");
            Assert.AreEqual("Then Goblin Chief beat you. You lost nothing.", Tell(report).Sentences.Last());
        }

        [Test] public void AFightThatStoppedSaysWhy() => Cases.Run(this);
        [Case(CombatAwayStop.BankFull, "Then your bank was full, so the fight stopped.")]
        [Case(CombatAwayStop.DungeonCleared, "Then Goblin Forest was cleared. Turn on Run again in the fight, and it goes on by itself.")]
        [Case(CombatAwayStop.GoalReached, "The fight stopped at your goal: 50 × Goblin Scout beaten.")]
        [Case(CombatAwayStop.Stopped, "Then the fight stopped. Look at your weapon in Combat.")]
        private void AFightThatStoppedSaysWhy(CombatAwayStop stop, string why)
        {
            var report = Fight(8, stop, 5, fought: 1);
            if (stop == CombatAwayStop.GoalReached) report.Fight.Goal = new WorkGoal { skill = "melee" };
            Assert.AreEqual(why, Tell(report).Sentences.Last());
        }

        [Test]
        public void RunsThatCouldNeverEndSayWhyTheyStopped()
        {
            var report = Fight(8, CombatAwayStop.TooWeakToWin, 5, fought: 1);
            report.Fight.Goal = new WorkGoal { id = WorkGoals.DungeonId("ashen_sanctum"), skill = "melee", why = "Your hits are too weak for another run." };
            Assert.AreEqual("Your hits are too weak for another run.", Tell(report).Sentences.Last());
        }

        [Test]
        public void GoldenEnemiesACloseFightAndACompanion()
        {
            var report = Fight(8, CombatAwayStop.StillFighting, 900);
            report.Fight.Golden = 1;
            report.Fight.ClosestHealth = 12;
            var story = Tell(report);
            Reads(story, "A golden enemy beaten", "You were away for 8 hours and fought in Goblin Forest the whole time: 900 enemies fell.",
                "One of the enemies was golden and paid 10 times the gold.", "It was close once: an enemy fell when you had only 12 health left.");

            report.Fight.Golden = 3;
            Assert.AreEqual("3 of the enemies were golden and paid 10 times the gold.", Tell(report).Sentences[1]);
            report.Fight.ClosestHealth = 100;
            Assert.AreEqual(2, Tell(report).Sentences.Count, "half of the health is not close");

            var pet = CompanionCatalog.All[0];
            report.PetsFound.Add(pet.Id);
            story = Tell(report);
            Assert.AreEqual((pet.Id, $"{pet.Name} the {pet.Kind}"), (story.PetId, story.Headline));
            Assert.AreEqual($"{pet.Name} the {pet.Kind} joined you.", story.Sentences[1]);
        }

        [Test]
        public void ManyThingsTellTheBestTwoAndNeverMoreThanFourSentences()
        {
            session.Skills.SetXp("melee", XpTable.XpForLevel(60));
            session.Skills.SetXp("defence", XpTable.XpForLevel(41));
            var report = Fight(20, CombatAwayStop.Defeated, 4000, fought: 11);
            report.Fight.StyleXp = XpTable.XpForLevel(60) - XpTable.XpForLevel(58);
            report.Fight.DefenceXp = XpTable.XpForLevel(41) - XpTable.XpForLevel(40);
            report.Fight.Golden = 2;
            report.Fight.AddLoot(Item("Goblin Token"), 7000);
            report.MapPieces = 5;
            report.StoryPages.Add("any");
            Assert.AreEqual("Knight 58 to 60", Tell(report).Headline);
            Assert.AreEqual("Knight went up from level 58 to 60, and Defense from 40 to 41.", Tell(report).Sentences[1]);

            report.Fight.AddLoot(Item("Wolf Crown", "Rare"), 1);
            report.Fight.AddLoot(Item("Night Blade", "Legendary"), 1);
            report.Fight.AddLoot(Item("Moon Ring", "Legendary"), 1);
            var story = Tell(report);
            Assert.AreEqual("Legendary find", story.Above);
            Assert.AreEqual(4, story.Sentences.Count);
            StringAssert.StartsWith("You found something legendary: ", story.Sentences[1]);
            StringAssert.EndsWith(" and 1 more.", story.Sentences[1]);
            Assert.AreEqual("You found something rare: Wolf Crown.", story.Sentences[2]);
            StringAssert.StartsWith("Then Goblin Chief beat you", story.Sentences[3]);
        }

        [Test]
        public void Level99IsToldOnce()
        {
            session.Skills.SetXp("woodcutting", XpTable.XpForLevel(99));
            var report = Work(8);
            report.XpGained = 1000;
            report.MaxedSkills.Add("woodcutting");
            Reads(Tell(report), "Woodcutting is level 99", "You were away for 8 hours, and your Woodcutting went on the whole time.", "Woodcutting reached level 99!");
        }

        [Test]
        public void MapPiecesAndStoryPages()
        {
            var report = Work(8);
            report.MapPieces = 1;
            report.StoryPages.Add("any");
            Reads(Tell(report), "You found a map piece", "You were away for 8 hours, and your Woodcutting went on the whole time.", "You found a piece of a treasure map.", "You found a page of an old story.");
            Assert.AreEqual("A treasure map is whole", Tell(report, mapWhole: true).Headline);
            Assert.AreEqual("You found a piece of a treasure map, and one map is whole now.", Tell(report, mapWhole: true).Sentences[1]);
        }

        [Test]
        public void TimeInWords()
        {
            Assert.AreEqual("less than a minute", WelcomeStory.Duration(TimeSpan.FromSeconds(30)));
            Assert.AreEqual("1 minute", WelcomeStory.Duration(TimeSpan.FromSeconds(90)));
            Assert.AreEqual("2 hours and 1 minute", WelcomeStory.Duration(TimeSpan.FromMinutes(121)));
            Assert.AreEqual("1 day", WelcomeStory.Duration(TimeSpan.FromMinutes(24 * 60 + 5)));
        }

        [Test]
        public void ARealFightAwayRemembersItsClosestMoment()
        {
            var now = DateTime.UtcNow;
            var area = database.CombatAreas.OrderBy(a => a.RequiredLevel).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            var report = session.ApplyOfflineProgress(now.AddHours(-1), now);
            Assert.Greater(report.Fight.Kills, 0);
            Assert.That(report.Fight.ClosestHealth, Is.InRange(1, report.Fight.MaximumHealth));
            Assert.That(Tell(report).Sentences.Count, Is.InRange(1, 4));
        }
    }
}
