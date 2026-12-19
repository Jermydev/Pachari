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
    /// <summary>Companions: one rare pet for each skill, found while training, one chosen at a time.</summary>
    public class CompanionTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private static Companions Always(PlayerSkills skills) => new(skills, () => 0.0);
        private static Companions Never(PlayerSkills skills) => new(skills, () => 1.0);

        [Test]
        public void OneForEachGatheringCraftingAndFarmingSkillAndThreeForFighting()
        {
            Assert.AreEqual(15, CompanionCatalog.All.Count);
            CollectionAssert.AllItemsAreUnique(CompanionCatalog.All.Select(c => c.Id));
            CollectionAssert.AllItemsAreUnique(CompanionCatalog.All.Select(c => c.Name));
            foreach (var skill in database.Skills.Where(s => s.Id != "defence"))
                Assert.IsNotNull(CompanionCatalog.ForSkill(skill.Id), $"{skill.Id} has a companion");
            Assert.IsNull(CompanionCatalog.ForSkill("defence"));
            foreach (string style in new[] { "melee", "ranged", "magic" }) Assert.IsNotNull(CompanionCatalog.ForSkill(style));
            Assert.AreEqual(12, CompanionCatalog.All.Count(c => database.Get(c.SkillId).Group != SkillGroup.Combat), "11 gathering and crafting skills and farming");
        }

        // Hours of play in a skill, trained from level 1 with the best action unlocked, before the pet turns up.
        private double ExpectedHours(string skillId)
        {
            var skill = database.Get(skillId);
            double Rate(int level)
            {
                double best = 0;
                foreach (var a in skill.Actions)
                {
                    if (a == null || a.RequiredLevel > level || (a.Item != null && a.Item.IsBait)) continue;
                    if (!a.CatchesFromTool) { best = Math.Max(best, a.Xp / (double)a.Duration); continue; }
                    foreach (var rod in skill.EquipmentItems.Where(i => i != null && i.IsFishingRod && !i.Id.EndsWith("_kit") && i.RequiredSkillLevel <= level && i.ToolTier >= a.RequiredToolTier))
                        best = Math.Max(best, CatchOdds.ExpectedXp(a.CatchTableFor(rod.ToolTier), null) / rod.BiteSeconds);
                }
                return best;
            }
            double survival = 1, expected = 0;
            for (int level = 1; level < 99; level++)
            {
                double hours = (XpTable.XpForLevel(level + 1) - XpTable.XpForLevel(level)) / Rate(level) / 3600.0;
                double hazard = Companions.ChancePerHour(level);
                expected += survival * (1 - Math.Exp(-hazard * hours)) / hazard;
                survival *= Math.Exp(-hazard * hours);
            }
            return expected + survival / Companions.ChancePerHour(99);
        }

        [TestCase("woodcutting"), TestCase("mining"), TestCase("fishing"), TestCase("herbalism"), TestCase("hunting"),
         TestCase("smithing"), TestCase("cooking"), TestCase("woodworking"), TestCase("alchemy"), TestCase("leatherworking"), TestCase("weaving")]
        public void ThePetComesAfterRoughly40To80HoursInTheSkill(string skillId)
        {
            double hours = ExpectedHours(skillId);
            Assert.That(hours, Is.InRange(40, 80), $"{skillId}: {hours:0.0} hours on average");
        }

        [Test]
        public void TheChanceRisesWithTheLevelAndWithTheTimeWorked()
        {
            double last = 0;
            foreach (int level in new[] { 1, 20, 40, 80, 99 })
            {
                Assert.Greater(Companions.ChancePerHour(level), last);
                last = Companions.ChancePerHour(level);
            }
            Assert.Greater(Companions.ChanceFor(1, 7200), Companions.ChanceFor(1, 3600));
            Assert.AreEqual(Companions.ChancePerHour(1), Companions.ChanceFor(1, 3600), Companions.ChancePerHour(1) * .01, "an hour is the hourly chance");
            Assert.AreEqual(0, Companions.ChanceFor(50, 0));
        }

        [Test]
        public void ADiceRollDecidesAndTheFirstPetJoinsAtOnce()
        {
            var skills = new PlayerSkills();
            var never = Never(skills);
            never.Work("mining", 100000);
            Assert.AreEqual(0, never.FoundCount);
            var pets = Always(skills);
            Companion joined = null;
            pets.Found += c => joined = c;
            pets.Work("mining", 3);
            Assert.AreEqual("pet.mining", joined?.Id);
            Assert.AreEqual("pet.mining", pets.ActiveId, "the first one is chosen straight away");
            pets.Work("mining", 3);
            Assert.AreEqual(1, pets.FoundCount, "a pet is only found once");
            pets.Work("fishing", 3);
            Assert.AreEqual("pet.mining", pets.ActiveId, "later ones wait to be chosen");
            pets.Work("not_a_skill", 3);
            pets.Work("defence", 3);
            Assert.AreEqual(2, pets.FoundCount);
        }

        [Test]
        public void FightingFindsItsPetPerDefeatInTheStyleFought()
        {
            var pets = Always(new PlayerSkills());
            pets.Defeat("ranged");
            Assert.IsTrue(pets.Has("pet.ranged"));
            Assert.IsFalse(pets.Has("pet.melee"));
        }

        [Test]
        public void OneCompanionAtATimeGivesItsOwnSkillAFewPercent()
        {
            var pets = Always(new PlayerSkills());
            pets.Work("mining", 1);
            pets.Work("fishing", 1);
            Assert.AreEqual(2, pets.XpBonusFor("mining"));
            Assert.AreEqual(1, pets.SpeedBonusFor("mining"));
            Assert.AreEqual(0, pets.XpBonusFor("fishing"));
            Assert.IsTrue(pets.TryChoose("pet.fishing"));
            Assert.AreEqual(0, pets.XpBonusFor("mining"));
            Assert.AreEqual(2, pets.XpBonusFor("fishing"));
            Assert.IsFalse(pets.TryChoose("pet.fishing"), "already chosen");
            Assert.IsFalse(pets.TryChoose("pet.melee"), "not found yet");
            pets.Dismiss();
            Assert.AreEqual(0, pets.XpBonusFor("fishing"));
            Assert.AreEqual("", pets.ActiveId);
        }

        [Test]
        public void TheBonusReachesXpAndSpeedInTheGame()
        {
            var session = GameSession.CreateNew(0, "Pets", DateTime.UtcNow, database);
            Assert.AreEqual(0, session.ExtraXpBonusPercent("mining"));
            session.Companions = Always(session.Skills);
            session.Companions.Work("mining", 1);
            Assert.AreEqual(2, session.ExtraXpBonusPercent("mining"));
            Assert.AreEqual(1, session.ExtraActionSpeedBonusPercent("mining"));
            CollectionAssert.Contains(session.SpeedBonusSources("mining"), "companion");
            Assert.IsTrue(session.XpBonusSources("mining").Any(s => s.source == "Companion" && s.percent == 2));
            Assert.AreEqual(0, session.ExtraXpBonusPercent("fishing"));
        }

        [Test]
        public void WorkInTheGameRollsForThePetAlsoWhileAway()
        {
            var session = GameSession.CreateNew(0, "Pets", DateTime.UtcNow, database);
            session.Companions = Always(session.Skills);
            var action = database.Get("woodcutting").Actions.First(a => a.RequiredLevel <= 1);
            Assert.IsTrue(session.Runner.TryStart(action));
            var now = DateTime.UtcNow;
            Pachari.Save.OfflineProgress.Apply(session.Runner, session.Skills, session.Inventory, now, now.AddHours(1), session.Combat);
            Assert.IsTrue(session.Companions.Has("pet.woodcutting"));
        }

        [Test]
        public void CropsLeftGrowingCountAsFarmingWork()
        {
            var session = GameSession.CreateNew(0, "Pets", DateTime.UtcNow, database);
            session.Companions = Always(session.Skills);
            var crop = session.Farming.Crops.First();
            session.Inventory.Add(crop.SeedItem.Id, 5);
            Assert.IsTrue(session.Farming.TryPlant(0, crop.Id, DateTime.UtcNow));
            session.Farming.Tick(DateTime.UtcNow.AddHours(crop.GrowthHours + 1));
            Assert.IsTrue(session.Companions.Has("pet.farming"));
        }

        [Test]
        public void CompanionsAreSavedAndAnOldSaveHasNone()
        {
            var session = GameSession.CreateNew(0, "Pets", DateTime.UtcNow, database);
            session.Companions = Always(session.Skills);
            session.Companions.Work("cooking", 1);
            session.Companions.Work("melee", 1);
            session.Companions.TryChoose("pet.melee");
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            CollectionAssert.AreEquivalent(new[] { "pet.cooking", "pet.melee" }, back.Companions.FoundIds);
            Assert.AreEqual("pet.melee", back.Companions.ActiveId);
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":9}"), database);
            Assert.AreEqual(0, old.Companions.FoundCount);
            data.companionsFound.Add("pet.nonsense");
            data.companionActive = "pet.nonsense";
            var odd = GameSession.FromSave(0, data, database);
            Assert.AreEqual(2, odd.Companions.FoundCount, "an unknown pet is dropped");
            Assert.AreEqual("", odd.Companions.ActiveId);
        }

        [Test]
        public void ALongRunFollowsTheLevelAsItRoseInsteadOfUsingTheLastOne()
        {
            double flat = Companions.ChanceForRun(30, 30, 48 * 3600);
            Assert.AreEqual(Companions.ChanceFor(30, 48 * 3600), flat, 1e-9, "no change of level is the plain chance");
            double rising = Companions.ChanceForRun(1, 60, 48 * 3600);
            Assert.Less(rising, Companions.ChanceFor(60, 48 * 3600), "not as if all of it were at the final level");
            Assert.Greater(rising, Companions.ChanceFor(1, 48 * 3600), "more than at the first level");
        }
    }
}
