using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pachari.Tests
{
    public class ItemSetTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New() => GameSession.CreateNew(0, "Sets", DateTime.UtcNow, database);
        private GameSession Loaded(GameSession session) =>
            GameSession.FromSave(0, UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), database);
        private static void Find(GameSession session, ItemSet set) { foreach (string id in set.Pieces) session.Inventory.Add(id, 1); }

        [Test]
        public void SetsAreMadeFromTheGameAndEveryPieceInThemCanBeFound()
        {
            var sets = ItemSetCatalog.Build(database);
            Assert.That(sets.Count, Is.InRange(60, 150));
            CollectionAssert.AllItemsAreUnique(sets.Select(s => s.Id));
            CollectionAssert.AllItemsAreUnique(sets.Select(s => s.Name));
            // The item library files every item that has no known source under "needs review".
            var review = new HashSet<string>(ItemCatalog.Build(database).First(c => c.Key == ItemCatalog.ReviewKey).Items.Select(i => i.Id));
            foreach (var set in sets)
            {
                Assert.GreaterOrEqual(set.Pieces.Count, 2, set.Id);
                CollectionAssert.Contains(ItemSetCatalog.Groups, set.Group, set.Id);
                StringAssert.DoesNotContain("-", set.Name, "no dashes as punctuation in " + set.Id);
                if (set.Kind != SetKind.Items) continue;
                foreach (string id in set.Pieces)
                {
                    Assert.IsNotNull(database.FindItem(id), $"{set.Id}: {id} exists");
                    Assert.IsFalse(review.Contains(id), $"{set.Id}: {id} has no known source");
                }
            }
            foreach (string group in ItemSetCatalog.Groups) Assert.IsTrue(sets.Any(s => s.Group == group), group);
        }

        [Test]
        public void CompanionsStoriesRecipesAndMonstersAreSetsToo()
        {
            var session = New();
            var sets = session.ItemSets;
            Assert.AreEqual(Stories.All.Count, sets.All.Count(s => s.Kind == SetKind.Pages));
            Assert.AreEqual(CompanionCatalog.All.Count, sets.Find("companions").Pieces.Count);
            Assert.AreEqual(SecretRecipes.All.Count, sets.Find("recipes.secret").Pieces.Count);
            var story = Stories.All[0];
            foreach (var page in story.Pages) session.Stories.Find(page);
            foreach (var pet in CompanionCatalog.All) session.Companions.Add(pet);
            foreach (var recipe in SecretRecipes.All) session.Secrets.Learn(recipe.Id);
            foreach (string enemy in sets.Find("monsters").Pieces) { Assert.AreEqual(0, session.Book.Kills(enemy)); session.Combat.Records[enemy] = 1; }
            sets.Check();
            foreach (string id in new[] { "story." + story.Id, "companions", "recipes.secret", "monsters" })
            {
                Assert.IsTrue(sets.CanClaim(id), id);
                Assert.Greater(sets.Claim(id), 0, id);
            }
            Assert.IsFalse(sets.IsFinished("story." + Stories.All[1].Id));
            var back = Loaded(session);
            back.ItemSets.Check();
            Assert.AreEqual(0, back.ItemSets.ReadyCount);
        }

        [Test]
        public void ARewardIsAFewMinutesOfFightingAtItsLevelAndOnlyBigItemSetsGiveATitle()
        {
            var sets = ItemSetCatalog.Build(database);
            foreach (var set in sets)
            {
                Assert.That(set.GoldReward, Is.InRange(100, 600000), set.Id);
                Assert.AreEqual(set.Kind == SetKind.Items && set.Pieces.Count >= ItemSet.TitleSize, set.Title != null, set.Id);
            }
            double AnHour(int level) => BountyCalendar.GoldFor(level, 30) * 20.0;
            foreach (int level in new[] { 30, 60, 95 })
                Assert.That(12 * ItemSet.GoldEach(level) / AnHour(level) * 60, Is.InRange(8, 16), $"minutes at level {level}");
            double hours = sets.Sum(s => (double)s.GoldReward) / AnHour(95);
            UnityEngine.Debug.Log($"all sets: {sets.Sum(s => s.GoldReward):N0} gold, {hours:0.0} hours of fighting at level 95");
            Assert.Less(hours, 24, "all sets together");
        }

        [Test]
        public void AFinishedSetWaitsUntilItIsClaimedAndPaysOnce()
        {
            var session = New();
            var sets = session.ItemSets;
            sets.Check(); // the quiet first check
            var set = sets.Find("woodcutting.main");
            foreach (string id in set.Pieces.Take(set.Pieces.Count - 1)) session.Inventory.Add(id, 1);
            sets.Check();
            Assert.AreEqual((0, 0L), (sets.FinishedCount, sets.Claim(set.Id)), "one short");
            IReadOnlyList<ItemSet> told = null;
            sets.Finished += finished => told = finished;
            long gold = session.Gold;
            session.Inventory.Add(set.Pieces.Last(), 1);
            sets.Check();
            sets.Check();
            Assert.AreEqual(set.Id, told.Single().Id);
            Assert.AreEqual((1, gold), (sets.ReadyCount, session.Gold), "nothing comes before the claim");
            session.Titles.Check();
            Assert.IsFalse(session.Titles.IsEarned("set." + set.Id));
            Assert.AreEqual(set.GoldReward, sets.Claim(set.Id));
            Assert.AreEqual(0, sets.Claim(set.Id));
            Assert.AreEqual((0, gold + set.GoldReward), (sets.ReadyCount, session.Gold), "paid once");
            session.Titles.Check();
            Assert.IsTrue(session.Titles.IsEarned("set." + set.Id));
        }

        [Test]
        public void TheCheckEverySecondMakesNoGarbage()
        {
            var session = New();
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(60));
            foreach (var skill in database.Skills)
                foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
                    if (database.AllItems.FirstOrDefault(i => i.IsEquipment && i.Fits(skill.Id, slot) && i.RequiredSkillLevel <= 60) is { } item)
                    { session.Inventory.Set(item.Id, 1); session.Equipment.TryEquip(skill.Id, slot, item, session.Inventory, 99); }
            Assert.Greater(session.Equipment.All.Count(), 20);
            // The first piece of every other kind, so their checks go further than one look.
            session.Stories.Find(Stories.All[0].Pages[0]);
            session.Companions.Add(CompanionCatalog.All[0]);
            session.Secrets.Learn(SecretRecipes.All[0].Id);
            session.Combat.Records[session.ItemSets.Find("monsters").Pieces[0]] = 1;
            for (int i = 0; i < 2; i++) { session.ItemSets.Check(); session.Titles.Check(); }
            Assert.That(() => { session.ItemSets.Check(); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { for (int i = 0; i < 60; i++) _ = session.CampStyle; }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void AWornItemCountsAsFoundForItsSet()
        {
            var session = New();
            var item = database.AllItems.First(i => i.IsEquipment && i.Fits("melee", EquipmentSlot.Tool) && i.RequiredSkillLevel <= 1);
            Assert.IsFalse(session.Equipment.Wears(item.Id));
            session.Inventory.Set(item.Id, 1); // as from an old save: never noted as found
            Assert.IsTrue(session.Equipment.TryEquip("melee", EquipmentSlot.Tool, item, session.Inventory, 99));
            Assert.IsTrue(session.Equipment.Wears(item.Id) && session.ItemSets.HasItem(item.Id));
            Assert.IsTrue(session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory));
            Assert.IsFalse(session.Equipment.Wears(item.Id));
        }

        [Test]
        public void SetsFinishedAtTheSameTimeShareOneMessage()
        {
            var session = New();
            session.ItemSets.Check();
            int messages = 0, total = 0;
            session.ItemSets.Finished += finished => { messages++; total = finished.Count; };
            foreach (var set in session.ItemSets.All.Where(s => s.Id.StartsWith("armour.1", StringComparison.Ordinal))) Find(session, set);
            session.ItemSets.Check();
            Assert.AreEqual(1, messages);
            Assert.Greater(total, 1);
        }

        [Test]
        public void WhatAnOlderProfileOwnsWaitsToBeClaimedAndSellingItTakesNothingAway()
        {
            var old = New();
            var seeds = old.ItemSets.Find("farming.seeds");
            var gems = old.ItemSets.Find("mining.gems");
            foreach (string id in seeds.Pieces) { old.Inventory.Add(id, 1); old.Inventory.TryRemove(id, 1); } // found once, gone now
            foreach (string id in gems.Pieces) old.Inventory.Set(id, 1); // held, but never noted as found
            var save = old.ToSaveData(DateTime.UtcNow);
            Assert.IsEmpty(save.itemSetsDone, "nothing was claimed yet");

            var loaded = GameSession.FromSave(0, save, database);
            int lines = 0, waiting = 0, finished = 0;
            loaded.ItemSets.Waiting += n => { lines++; waiting = n; };
            loaded.ItemSets.Finished += _ => finished++;
            long before = loaded.Gold;
            loaded.ItemSets.Check();
            loaded.ItemSets.Check();
            Assert.AreEqual((1, 0, before), (lines, finished, loaded.Gold));
            Assert.AreEqual(loaded.ItemSets.ReadyCount, waiting);
            Assert.IsTrue(loaded.ItemSets.CanClaim(seeds.Id) && loaded.ItemSets.CanClaim(gems.Id));

            foreach (string id in gems.Pieces) loaded.Inventory.Set(id, 0);
            var again = Loaded(loaded);
            again.ItemSets.Check();
            Assert.AreEqual(gems.GoldReward, again.ItemSets.Claim(gems.Id));
        }

        /// <summary>
        /// A save of version 32 whose player had found all there was then: every set was finished, and none is taken back because trees, jewelry, maces, animals,
        /// mauls or work gear joined it. What was still missing then is missing now.
        /// </summary>
        [Test]
        public void EverySetThatWasFinishedInVersion32StaysFinished([Values(null, "oak_logs", "cooked_trout", "cobalt_bar", "thorn_lance")] string missing)
        {
            void Later(bool on) => NewTrees.IsOn = NewJewelry.IsOn = NewMaces.IsOn = NewAnimals.IsOn = NewMauls.IsOn = NewWorkGear.IsOn = on;
            var before = (NewTrees.IsOn, NewJewelry.IsOn, NewMaces.IsOn, NewAnimals.IsOn, NewMauls.IsOn, NewWorkGear.IsOn);
            try
            {
                Later(false);
                var old = New();
                var sets = old.ItemSets.All.Where(s => s.Kind == SetKind.Items).ToList();
                var then = sets.Where(s => !s.Id.StartsWith("dungeon.", StringComparison.Ordinal) && !s.Id.StartsWith("raid.", StringComparison.Ordinal)).ToList(); // the 30 weapons there have their own test
                Assert.IsTrue(missing == null || then.Concat(sets).Any(s => s.Pieces.Contains(missing)), missing);
                foreach (string id in sets.SelectMany(s => s.Pieces).Where(p => p != missing)) old.Statistics.RecordFound(id);
                if (missing != null) old.Inventory.Set(missing, 0);
                old.ItemSets.Check();
                var finished = then.Where(s => old.ItemSets.IsFinished(s.Id)).Select(s => s.Id).ToList();
                Assert.Greater(finished.Count, 50);
                var data = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(old.ToSaveData(DateTime.UtcNow)));
                (data.version, data.itemSetsReady, data.setsKnowSecondWeapons) = (32, null, false);

                Later(true);
                var now = GameSession.FromSave(0, data, database);
                now.ItemSets.Check();
                CollectionAssert.IsEmpty(finished.Where(id => !now.ItemSets.CanClaim(id)), "taken back");
                CollectionAssert.IsEmpty(now.ItemSets.All.Where(s => missing != null && s.Pieces.Contains(missing) && now.ItemSets.IsFinished(s.Id)).Select(s => s.Id), "given without " + missing);
            }
            finally { (NewTrees.IsOn, NewJewelry.IsOn, NewMaces.IsOn, NewAnimals.IsOn, NewMauls.IsOn, NewWorkGear.IsOn) = before; }
        }

        [Test]
        public void ClaimedSetsStayClaimedAndAnOldSaveGetsTheDifferenceOnce()
        {
            var session = New();
            var set = session.ItemSets.Find("mining.gems");
            Find(session, set);
            session.ItemSets.Check();
            session.ItemSets.Claim(set.Id);
            var save = session.ToSaveData(DateTime.UtcNow);
            CollectionAssert.AreEqual(new[] { set.Id }, save.itemSetsDone);
            var loaded = GameSession.FromSave(0, save, database);
            loaded.ItemSets.Check();
            Assert.IsTrue(loaded.ItemSets.IsClaimed(set.Id));
            Assert.AreEqual((session.Gold, 0L), (loaded.Gold, loaded.ItemSets.Claim(set.Id)), "not paid twice");

            // From before sets were claimed: the same list, paid by itself and with less gold.
            save.setRewardsRaised = false;
            save.version = 14;
            var old = GameSession.FromSave(0, save, database);
            long more = set.GoldReward - set.Pieces.Count * ItemSet.EarlierGoldEach(set.Level);
            Assert.Greater(more, 0);
            Assert.AreEqual(session.Gold + more, old.Gold);
            Assert.IsTrue(old.ItemSets.IsClaimed(set.Id));
            Assert.IsTrue(old.LoadNotes.Any(n => n.Contains("Finished sets pay more now")));
            var next = Loaded(old);
            Assert.AreEqual(old.Gold, next.Gold, "the difference comes once");
            Assert.IsEmpty(next.LoadNotes);

            save.itemSetsDone = null; // a file from before there were sets
            Assert.DoesNotThrow(() => GameSession.FromSave(0, save, database).ItemSets.Check());
        }

        [Test]
        public void AFinishedSetIsSomethingToDoNext()
        {
            var session = New();
            session.ItemSets.Check();
            Find(session, session.ItemSets.Find("mining.gems"));
            session.ItemSets.Check();
            var step = NextSteps.For(session, database).FirstOrDefault(s => s.Id == "set");
            Assert.AreEqual("journal.sets", step?.Link.Id);
            Assert.IsNotNull(GamePages.Find("journal.sets"));
        }
    }
}
