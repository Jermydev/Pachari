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
    /// <summary>What a play-through with a new character stumbled over: quests that stood still, wrong health, a shop that jumped.</summary>
    public class NewPlayerFixTests
    {
        private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        private SkillDatabase database;
        private GameSession session;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            session = GameSession.CreateNew(0, "New player", Now, database);
        }

        private void Level(string skill, int level) => session.Skills.SetXp(skill, XpTable.XpForLevel(level));
        private GameSession Reloaded(Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(Now)));
            change?.Invoke(data);
            return GameSession.FromSave(0, data, database);
        }

        /// <summary>Every quest before this one is filed, so it begins with the next look.</summary>
        private void ComeTo(string questId)
        {
            foreach (var skill in database.Skills) Level(skill.Id, 95);
            session.Quests.Restore(session.Quests.Definitions.TakeWhile(q => q.Id != questId)
                .Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }));
            Assert.AreEqual(questId, session.Quests.TakeNext()?.Id);
        }

        // ---- Quests ----

        [Test]
        public void AQuestToMakeSomethingCountsWhatIsInTheBank()
        {
            session.Inventory.Add("iron_bar", 5);
            ComeTo("quest.smithing.first-shift");
            Assert.AreEqual(5, session.Quests.GetProgress("quest.smithing.first-shift").progress);
            session.Quests.RecordItemProduced("iron_bar", 3);
            Assert.IsTrue(session.Quests.TryClaim("quest.smithing.first-shift"));
        }

        [Test]
        public void AQuestToMakeSomethingCountsWhatIsWorn()
        {
            Level("defence", 40);
            session.Inventory.Add("iron_helmet", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Helmet, database.FindItem("iron_helmet")), session.Combat.LastMessage);
            Assert.AreEqual(0, session.Inventory.Count("iron_helmet"));
            ComeTo("quest.act2.forge-armor");
            Assert.AreEqual(1, session.Quests.GetProgress("quest.act2.forge-armor").progress);
        }

        [Test]
        public void ThePotionInItsSlotCountsOnce()
        {
            Level("defence", 40);
            session.Inventory.TryRemove("small_health_potion", session.Inventory.Count("small_health_potion"));
            session.Inventory.Add("small_health_potion", 4);
            session.Combat.TryEquipItem("melee", EquipmentSlot.Potion, database.FindItem("small_health_potion"));
            ComeTo("quest.act2.potions-for-the-watch");
            Assert.AreEqual(4, session.Quests.GetProgress("quest.act2.potions-for-the-watch").progress);
        }

        [Test]
        public void AQuestToGatherCountsFromNowOn()
        {
            session.Inventory.Add("wheat", 50);
            ComeTo("quest.farming.first-harvest");
            Assert.AreEqual(0, session.Quests.GetProgress("quest.farming.first-harvest").progress);
            foreach (var quest in session.Quests.Definitions.Where(q => q.CountsOwned)) Assert.AreEqual(QuestObjectiveKind.ItemProduced, quest.Objective, quest.Id);
        }

        [Test]
        public void ALongerWheatQuestFromAnOldSaveIsDone()
        {
            session.Quests.Restore(new[] { new QuestProgressEntry { id = "quest.farming.first-harvest", accepted = true, progress = 15 } });
            var loaded = Reloaded();
            Assert.AreEqual("quest.farming.first-harvest", loaded.Quests.GetReadyToClaim().Single().Id);
        }

        [Test]
        public void ADoneQuestIsToBeClaimedAndNotFinished()
        {
            var second = session.Quests.Definitions[1];
            session.Quests.TakeNext();
            StringAssert.StartsWith("Finish first: ", session.Quests.UnlockReason(second));
            session.Quests.RecordAction(database.Get("woodcutting").Actions[0], 20);
            StringAssert.StartsWith("Claim first: ", session.Quests.UnlockReason(second));
        }

        // ---- Health and gear ----

        [Test]
        public void HealthIsFullAfterOpeningTheGame()
        {
            Level("defence", 41);
            var loaded = Reloaded();
            Assert.AreEqual(300, loaded.Combat.PlayerMaximumHealth);
            Assert.AreEqual(300, loaded.Combat.PlayerHealth);
        }

        [Test]
        public void ALevelThatIsMissingNamesItsSkill()
        {
            session.Inventory.Add("iron_helmet", 1);
            Assert.IsFalse(session.Combat.TryEquipItem("melee", EquipmentSlot.Helmet, database.FindItem("iron_helmet")));
            StringAssert.Contains($"needs Defence level {database.FindItem("iron_helmet").RequiredSkillLevel}", session.Combat.LastMessage);
        }

        [Test]
        public void ABowInTheBankGoesOnForTheFight()
        {
            var bow = database.EquipmentFor("ranged").Where(i => i != null && i.CombatPower > 0 && i.Fits("ranged", EquipmentSlot.Tool)).OrderBy(i => i.RequiredSkillLevel).First();
            var area = database.CombatAreas.First(a => a.Id == BeginnerGuide.FirstAreaId);
            var enemy = area.Enemies.First(e => e.Id == BeginnerGuide.FirstEnemyId);
            Assert.IsFalse(session.Combat.StartAreaCombat(area, enemy, "ranged"), "no bow at all");
            session.Inventory.Add(bow.Id, 1);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "ranged"), session.Combat.LastMessage);
            Assert.AreEqual(bow.Id, session.Equipment.GetItemId("ranged", EquipmentSlot.Tool));
        }

        // ---- Shop ----

        [Test]
        public void TheShopKeepsItsOrderUntilTheNextVisit()
        {
            session.AddTestGold(1_000);
            var shelf = new ShopShelf();
            var tab = ShopTabs.All(database).First(t => t.Gear.Count(o => ShopOrder.RankOf(session, database, o) == ShopRank.Now) > 1);
            List<string> Order() => shelf.Keep("gear", ShopOrder.Offers(session, database, tab.Gear), o => o.Item.Id).Select(o => o.Item.Id).ToList();
            var before = Order();
            Assert.IsTrue(session.BuyShopOffer(before[0], 1, database));
            CollectionAssert.AreEqual(before, Order());
            shelf.Clear();
            Assert.AreNotEqual(before[0], Order()[0], "the next visit sorts anew");
        }

        [Test]
        public void TheShelfPutsNewThingsLastAndDropsWhatIsGone()
        {
            var shelf = new ShopShelf();
            shelf.Keep("a", new[] { "x", "y" }, s => s);
            CollectionAssert.AreEqual(new[] { "x", "y", "z" }, shelf.Keep("a", new[] { "z", "y", "x" }, s => s));
            CollectionAssert.AreEqual(new[] { "x", "z" }, shelf.Keep("a", new[] { "z", "x" }, s => s));
            CollectionAssert.AreEqual(new[] { "z", "x" }, shelf.Keep("b", new[] { "z", "x" }, s => s), "each list on its own");
        }

        [Test]
        public void TheShopCountsOnlyWhatIsNewForSkillsThePlayerTrains()
        {
            Assert.AreEqual(0, session.ShopNews);
            session.AddTestGold(100_000);
            int untrained = GoldUses.Ready(session, database).Count();
            Assert.Less(session.ShopNews, untrained, "not for skills never touched");
            Level("woodcutting", 5);
            Assert.Greater(session.ShopNews, 0);
            session.LookAtShop();
            Assert.AreEqual(0, session.ShopNews);
            Level("mining", 2);
            Assert.AreEqual(0, session.ShopNews, "seen on the same visit");
            Assert.AreEqual(0, Reloaded().ShopNews, "kept in the save");
            Assert.AreEqual(0, Reloaded(data => data.shopSeenKept = false).ShopNews, "an older save starts without a number");
        }

        // ---- Bounties ----

        [Test]
        public void ACraftBountyAsksForMoreWhenTheMaterialsAreThere()
        {
            Assert.AreEqual(100, DailyBounties.JobsInTime(300, 500, 3, 60), "all from the bank: the bench alone fills the time");
            Assert.AreEqual(5, DailyBounties.JobsInTime(300, 0, 3, 60), "nothing there: as before");
            Assert.AreEqual(50 + 150 / 60.0, DailyBounties.JobsInTime(300, 50, 3, 60), .001);

            Bounty Craft(bool stocked)
            {
                var player = GameSession.CreateNew(0, "Smith", Now, database);
                foreach (var skill in database.Skills) player.Skills.SetXp(skill.Id, XpTable.XpForLevel(30));
                if (stocked)
                    foreach (var item in database.Skills.SelectMany(s => s.Actions).Where(a => a != null).SelectMany(a => a.Ingredients).Where(i => i.item != null).Select(i => i.item.Id).Distinct())
                        if (player.Inventory.CanAdd(item)) player.Inventory.Add(item, 5_000);
                player.Bounties.Tick(new DateTime(2027, 3, 1, 12, 0, 0));
                return player.Bounties.Today[2];
            }
            Bounty plain = Craft(false), rich = Craft(true);
            Assert.AreEqual(plain.SkillId, rich.SkillId);
            Assert.Greater(rich.Goal, plain.Goal * 2);
            double bench = database.Get(rich.SkillId).Actions.Where(a => a != null && !a.MakesSpecialGear && a.RequiredLevel >= rich.MinLevel && a.RequiredLevel <= 30).Average(a => (double)a.Duration);
            Assert.That(rich.Goal * bench / 60, Is.InRange(17, 43), "minutes at the bench");
            Assert.AreEqual((plain.Gold, plain.RewardItemId, plain.RewardItemCount), (rich.Gold, rich.RewardItemId, rich.RewardItemCount), "the reward stays");
        }

        // ---- Words and tips ----

        [Test]
        public void ALineDoesNotNameTheSameThingTwice()
        {
            var wheat = database.FindItem("wheat");
            var place = ItemPlaces.Find(session, database, "wheat");
            Assert.AreEqual("Wheat in Farming", place.Text);
            Assert.AreEqual("Farming", place.Beside(wheat));
            Assert.AreEqual("Wheat: Farming.", NextSteps.Goal(session, database, session.Quests.Definitions.Single(q => q.TargetItemId == "wheat")).Value.text);
        }

        [Test]
        public void ThereIsAlwaysAName()
        {
            foreach (int roll in new[] { -5, 0, 7, 1_000 }) CollectionAssert.Contains(HeroNames.All, HeroNames.Pick(roll));
            CollectionAssert.DoesNotContain(HeroNames.All.Take(3), HeroNames.Pick(0, HeroNames.All.Take(3).ToList()), "nobody gets a name twice");
            CollectionAssert.Contains(HeroNames.All, HeroNames.Pick(0, HeroNames.All), "all taken");
            Assert.AreEqual(HeroNames.All.Length, HeroNames.All.Distinct().Count());
            Assert.IsTrue(HeroNames.All.All(n => n.Length <= 16));
        }

        [Test]
        public void WithoutAFreeSideATipHasNoPlaceBesideItsThing()
        {
            var thing = new Rect(600, 300, 100, 40);
            var size = new Vector2(300, 126);
            var screen = new Vector2(1920, 1080);
            var sides = new[] { GuideSide.Right };
            Assert.IsNotNull(GuidePlacement.FreeBeside(thing, size, screen, sides, new List<Rect>()));
            Assert.IsNull(GuidePlacement.FreeBeside(thing, size, screen, sides, new[] { new Rect(800, 300, 50, 50) }));
        }

        [Test]
        public void WithItsWholeColumnTakenATipGoesToTheNearestFreePlace()
        {
            var thing = new Rect(300, 10, 90, 90);
            var column = new Rect(0, 110, 500, 970);
            var box = GuidePlacement.Place(thing, new Vector2(300, 126), new Vector2(1920, 1080), new[] { GuideSide.Below }, new[] { column, new Rect(0, 0, 1920, 105) }).Box;
            Assert.IsFalse(box.Overlaps(column));
            Assert.Less(box.x - column.xMax, 30);
        }

        [Test]
        public void TheWeaponTipKnowsThatTheWeaponIsMade() =>
            Assert.AreEqual("Your weapon is in the bank. Open Melee and click Put it on.", BeginnerGuide.WeaponWaits("Melee"));
    }
}
