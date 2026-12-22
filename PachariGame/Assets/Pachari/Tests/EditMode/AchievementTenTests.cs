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
    /// <summary>The ten achievements of 22 December: brewing, heavy blows, armor you made, the nights and the people.</summary>
    public class AchievementTenTests
    {
        private static readonly string[] Ids =
        {
            "brew_1", "cauldrons_5", "potions_5000", "all_brews", "withstood_1", "withstood_1000", "struck_back_100", "own_armor", "nights_all", "people_all",
        };
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Ten", DateTime.UtcNow, database);
        private static void Earn(GameSession s) => s.Achievements.Check();

        [Test]
        public void TheTenAreThereAndNothingIsEarnedOnANewProfile()
        {
            Assert.AreEqual(70, AchievementCatalog.All.Count);
            var session = New();
            Earn(session);
            foreach (string id in Ids)
            {
                Assert.NotNull(AchievementCatalog.Find(id), id);
                Assert.IsFalse(session.Achievements.IsEarned(id), id);
            }
        }

        [Test]
        public void TheGoalsFollowTheCode()
        {
            var session = New();
            Assert.AreEqual(BrewCatalog.All.Count, AchievementCatalog.Find("all_brews").GoalFor(session));
            Assert.AreEqual(Cauldrons.Most, AchievementCatalog.Find("cauldrons_5").GoalFor(session));
            Assert.AreEqual(session.Fire.NightCount, AchievementCatalog.Find("nights_all").GoalFor(session));
            Assert.AreEqual(session.People.PeopleCount, AchievementCatalog.Find("people_all").GoalFor(session));
        }

        [Test]
        public void HeavyBlowsAndAnswersCountFromAnyFight()
        {
            var session = New();
            session.Combat.NoteWithstood(false);
            Earn(session);
            Assert.IsTrue(session.Achievements.IsEarned("withstood_1"));
            Assert.AreEqual(0, session.Stats.Get(GameStats.StruckBack));
            session.Combat.NoteWithstood(true);
            Assert.AreEqual(2, session.Stats.Get(GameStats.Withstood));
            Assert.AreEqual(1, session.Stats.Get(GameStats.StruckBack));
            session.Stats.Add(GameStats.Withstood, 998);
            session.Stats.Add(GameStats.StruckBack, 99);
            Earn(session);
            Assert.IsTrue(session.Achievements.IsEarned("withstood_1000"));
            Assert.IsTrue(session.Achievements.IsEarned("struck_back_100"));
        }

        [Test]
        public void PotionsAndFillingsCountAndCauldronsAreRead()
        {
            var session = New();
            session.Stats.Add(GameStats.PotionsBrewed, 4999);
            Earn(session);
            Assert.IsFalse(session.Achievements.IsEarned("potions_5000"));
            session.Stats.Add(GameStats.PotionsBrewed, 1);
            session.Stats.Add(GameStats.CauldronsEmptied, 1);
            Earn(session);
            Assert.IsTrue(session.Achievements.IsEarned("potions_5000"));
            Assert.IsTrue(session.Achievements.IsEarned("brew_1"));
            Assert.AreEqual(1, Achievements.ProgressOf(AchievementCatalog.Find("cauldrons_5"), session));
        }

        /// <summary>A filling that was taken out again at once was no brew. Only an older save, whose Alchemy has worked, is believed without the counter.</summary>
        [Test]
        public void TakingAFillingOutAgainIsNoBrew()
        {
            var session = New();
            var recipe = database.FindAction("alchemy.batch_large_health_potion") ?? database.Get(Cauldrons.SkillId).Actions[0];
            session.Skills.SetXp(Cauldrons.SkillId, XpTable.XpForLevel(99));
            foreach (var input in recipe.Ingredients) session.Inventory.Set(input.item.Id, 1000);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 10));
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            Earn(session);
            Assert.IsFalse(session.Achievements.IsEarned("brew_1"));
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            Earn(back);
            Assert.IsFalse(back.Achievements.IsEarned("brew_1"), "after a restart");

            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Fill(0, recipe, 10));
            session.Cauldrons.Tick(1e6, false);
            Assert.AreEqual(CauldronAnswer.Done, session.Cauldrons.Collect(0));
            var old = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            old.gameStats.RemoveAll(e => e.id == GameStats.CauldronsEmptied || e.id == GameStats.PotionsBrewed);
            var known = GameSession.FromSave(0, old, database);
            Earn(known);
            Assert.IsTrue(known.Achievements.IsEarned("brew_1"), "from before the counters");
        }

        [Test]
        public void EveryKindOfBrewDrunkOnceEarnsIt()
        {
            var session = New();
            foreach (var brew in BrewCatalog.All.Skip(1))
            {
                session.Stats.Add(GameStats.DrunkOf(brew.ItemId), 1);
            }
            Earn(session);
            Assert.IsFalse(session.Achievements.IsEarned("all_brews"));
            var first = BrewCatalog.All[0];
            session.Inventory.Add(first.ItemId, 1);
            Assert.IsTrue(session.DrinkBrew(first.ItemId));
            Assert.AreEqual(1, session.Stats.Get(GameStats.DrunkOf(first.ItemId)));
            Earn(session);
            Assert.IsTrue(session.Achievements.IsEarned("all_brews"));
        }

        [Test]
        public void ABrewThatWorksNowCountsForAnOlderSave()
        {
            var session = New();
            var brew = BrewCatalog.All[0];
            session.Inventory.Add(brew.ItemId, 1);
            session.DrinkBrew(brew.ItemId);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.gameStats.RemoveAll(e => e.id.StartsWith("brews.drunk."));
            var back = GameSession.FromSave(0, data, database);
            Assert.AreEqual(1, Achievements.ProgressOf(AchievementCatalog.Find("all_brews"), back));
            back.Brews.Tick(1e6f, false, false);
            Assert.IsNull(back.Brews.Running(brew.IsForFights));
            Assert.AreEqual(1, Achievements.ProgressOf(AchievementCatalog.Find("all_brews"), back), "and still when it has worn off");
        }

        [Test]
        public void AnOlderSaveKeepsWhatItAlreadyShows()
        {
            var data = new SaveData { profileName = "Old", version = 21 };
            data.gameStats.Add(new ItemCountEntry { id = GameStats.ActionsIn("alchemy"), count = 740 });
            var back = GameSession.FromSave(0, data, database);
            Assert.AreEqual(740, back.Stats.Get(GameStats.PotionsBrewed), "every round made at least one potion");
            Assert.AreEqual(0, back.Stats.Get(GameStats.Withstood), "what cannot be known starts at nothing");
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(back.ToSaveData(DateTime.UtcNow))), database);
            Assert.AreEqual(740, again.Stats.Get(GameStats.PotionsBrewed), "and is not counted twice");
        }

        [Test]
        public void AWholeCraftedSetWornEarnsItButNotThreePieces()
        {
            var session = New();
            string[] pieces = { "silver_helmet", "silver_chestplate", "silver_leggings", "silver_boots" };
            var slots = new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
            for (int i = 0; i < 4; i++)
            {
                Assert.NotNull(database.FindItem(pieces[i]), pieces[i]);
                session.Inventory.Add(pieces[i], 1);
                Assert.IsTrue(session.Equipment.TryEquip("melee", slots[i], database.FindItem(pieces[i]), session.Inventory, 99));
                Earn(session);
                Assert.AreEqual(i == 3, session.Achievements.IsEarned("own_armor"), "after piece " + (i + 1));
            }
        }

        [Test]
        public void NightsSeenCountAndOlderSavesKeepThem()
        {
            var session = New();
            Assert.AreEqual(0, session.Fire.NightsSeen);
            var nights = session.Fire.All.Where(p => p.IsNight).ToList();
            foreach (var page in session.Fire.All.Except(nights.Take(1))) session.Fire.Saw(page);
            Assert.AreEqual(nights.Count - 1, session.Fire.NightsSeen, "a page about somebody is no night");
            Earn(session);
            Assert.IsFalse(session.Achievements.IsEarned("nights_all"));
            session.Fire.Saw(nights[0]);
            Earn(session);
            Assert.IsTrue(session.Achievements.IsEarned("nights_all"));
            var back = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
            back.Achievements.Check();
            Assert.IsTrue(back.Achievements.IsEarned("nights_all"));
        }

        [Test]
        public void APersonCountsWhenEveryPieceOfThePageWasRead()
        {
            var session = New();
            var pages = new (string id, string name, string portrait, int afterAct, string text)[]
            {
                ("ann", "Ann", "none", 0, "one"), ("ann", "Ann", "none", 12, "two"), ("bo", "Bo", "none", 0, "three"),
            };
            var book = new PeopleBook(session.Quests, pages);
            Assert.AreEqual(2, book.PeopleCount);
            foreach (var person in book.Met) book.Read(person);
            Assert.AreEqual(1, book.FullyReadCount, "the late piece of Ann is not open yet");
            var data = new SaveData();
            book.Save(data);
            var back = new PeopleBook(session.Quests, pages);
            back.Restore(data);
            Assert.AreEqual(1, back.FullyReadCount, "after a restart");
        }

        /// <summary>The achievements ask every second. This one question was the largest single piece of garbage on the fight page.</summary>
        [Test]
        public void AskingHowManyPeopleWereReadMakesNoGarbage()
        {
            var people = New().People;
            foreach (var person in people.Met) people.Read(person);
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            int asked = people.FullyReadCount + people.PeopleCount;
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            for (int i = 0; i < 1000; i++) asked += people.FullyReadCount + people.PeopleCount;
            recorder.enabled = false;
            int made = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            Assert.Greater(asked, 0);
            Assert.Less(made, 100, "a thousand questions");
        }

        [Test]
        public void EveryPieceOfTheJournalOpensWithAnActOfTheStory()
        {
            var session = New();
            int last = session.Quests.Definitions.Max(q => q.ActNumber);
            foreach (var page in PeoplePages.All) Assert.That(page.afterAct, Is.InRange(0, last), page.id);
            foreach (var page in session.Fire.All.Where(p => !p.IsAtBeginning)) Assert.NotNull(session.Quests.Definitions.FirstOrDefault(q => q.Id == page.AfterQuestId), page.Title);
        }
    }
}
