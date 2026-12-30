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
    /// <summary>Companions: one rare pet for each skill, found while training. Each helps in its own skill by itself.</summary>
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
            Assert.AreEqual(16, CompanionCatalog.All.Count);
            CollectionAssert.AllItemsAreUnique(CompanionCatalog.All.Select(c => c.Id));
            CollectionAssert.AllItemsAreUnique(CompanionCatalog.All.Select(c => c.Name));
            foreach (var skill in database.Skills.Where(s => s.Id != "defence"))
                Assert.IsNotNull(CompanionCatalog.ForSkill(skill.Id), $"{skill.Id} has a companion");
            Assert.IsNull(CompanionCatalog.ForSkill("defence"));
            foreach (string style in new[] { "melee", "ranged", "magic" }) Assert.IsNotNull(CompanionCatalog.ForSkill(style));
            Assert.AreEqual(13, CompanionCatalog.All.Count(c => database.Get(c.SkillId).Group != SkillGroup.Combat), "12 gathering and crafting skills and farming");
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

        [Test] public void ThePetComesAfterRoughly40To80HoursInTheSkill() => Cases.Run(this);
        [Case("woodcutting"), Case("mining"), Case("fishing"), Case("herbalism"), Case("hunting"),
         Case("smithing"), Case("cooking"), Case("woodworking"), Case("alchemy"), Case("leatherworking"), Case("weaving"), Case("runecarving")]
        private void ThePetComesAfterRoughly40To80HoursInTheSkill(string skillId)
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
        public void ADiceRollDecidesAndAPetIsOnlyFoundOnce()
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
            pets.Work("mining", 3);
            Assert.AreEqual(1, pets.FoundCount, "a pet is only found once");
            pets.Work("fishing", 3);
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
        public void EveryCompanionHelpsItsOwnSkillAndNoOther()
        {
            foreach (var pet in CompanionCatalog.All)
            {
                var pets = Never(new PlayerSkills());
                pets.Add(pet);
                foreach (var skill in database.Skills)
                {
                    bool own = skill.Id == pet.SkillId;
                    Assert.AreEqual(own ? Companions.XpPercent : 0, pets.XpBonusFor(skill.Id), $"{pet.Id} in {skill.Id}");
                    Assert.AreEqual(own ? Companions.SpeedPercent : 0, pets.SpeedBonusFor(skill.Id), $"{pet.Id} in {skill.Id}");
                    Assert.AreEqual(own ? pet : null, pets.HelperIn(skill.Id));
                }
            }
        }

        [Test]
        public void AllThatHaveJoinedHelpAtTheSameTimeAndDoNotAddUp()
        {
            var pets = Never(new PlayerSkills());
            foreach (var pet in CompanionCatalog.All) pets.Add(pet);
            foreach (var pet in CompanionCatalog.All) Assert.AreEqual((2, 1), (pets.XpBonusFor(pet.SkillId), pets.SpeedBonusFor(pet.SkillId)), pet.Id);
            Assert.AreEqual(0, pets.XpBonusFor("defence"));
            Assert.AreEqual(0, pets.XpBonusFor(""));
            Assert.IsNull(pets.HelperIn(null));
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
        public void TheBonusCountsInTheWorkInFightsForCropsAndWhileAway()
        {
            var plain = GameSession.CreateNew(0, "Alone", DateTime.UtcNow, database);
            var helped = GameSession.CreateNew(0, "Helped", DateTime.UtcNow, database);
            plain.Companions = Never(plain.Skills);
            helped.Companions = Never(helped.Skills);
            foreach (var pet in CompanionCatalog.All) helped.Companions.Add(pet);

            var chop = database.Get("woodcutting").Actions.First(a => a.RequiredLevel <= 1);
            Assert.AreEqual(plain.Runner.DurationFor(chop) * .99, helped.Runner.DurationFor(chop), .001, "1% faster");
            Assert.AreEqual(plain.Runner.ExperienceFor(chop, 1000) * 1.02, helped.Runner.ExperienceFor(chop, 1000), 1, "2% more XP");
            var crop = database.Get("farming").Crops.First();
            Assert.AreEqual(plain.Farming.GrowthTicks(crop) * .99, helped.Farming.GrowthTicks(crop), plain.Farming.GrowthTicks(crop) * .001, "crops grow 1% faster");
            foreach (string style in new[] { "melee", "ranged", "magic" }) Assert.AreEqual(plain.ExtraXpBonusPercent(style) + 2, helped.ExtraXpBonusPercent(style), style);

            var now = new DateTime(2030, 1, 7, 12, 0, 0, DateTimeKind.Utc);
            long Away(GameSession session)
            {
                Assert.IsTrue(session.Runner.TryStart(chop));
                Pachari.Save.OfflineProgress.Apply(session.Runner, session.Skills, session.Inventory, now, now.AddHours(1), session.Combat);
                return session.Skills.GetXp("woodcutting");
            }
            Assert.Greater(Away(helped), Away(plain));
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
            Assert.IsFalse(session.Companions.Has("pet.farming"), "not harvested yet");
            session.Farming.HarvestAll(DateTime.UtcNow.AddHours(crop.GrowthHours + 1));
            Assert.IsTrue(session.Companions.Has("pet.farming"));
        }

        [Test]
        public void CompanionsAreSavedAndAnOldSaveHasNone()
        {
            var session = GameSession.CreateNew(0, "Pets", DateTime.UtcNow, database);
            session.Companions = Always(session.Skills);
            session.Companions.Work("cooking", 1);
            session.Companions.Work("melee", 1);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            var back = GameSession.FromSave(0, data, database);
            CollectionAssert.AreEquivalent(new[] { "pet.cooking", "pet.melee" }, back.Companions.FoundIds);
            var old = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>("{\"profileName\":\"Old\",\"version\":9}"), database);
            Assert.AreEqual(0, old.Companions.FoundCount);
            data.companionsFound.Add("pet.nonsense");
            var odd = GameSession.FromSave(0, data, database);
            Assert.AreEqual(2, odd.Companions.FoundCount, "an unknown pet is dropped");
        }

        [Test] public void TheOneChosenInAnOldSaveMakesNoDifferenceAndGrowthIsKept() => Cases.Run(this);
        [Case("pet.mining"), Case("pet.fishing"), Case("pet.nonsense"), Case("")]
        private void TheOneChosenInAnOldSaveMakesNoDifferenceAndGrowthIsKept(string chosen)
        {
            string json = "{\"profileName\":\"Old\",\"version\":14,\"companionsFound\":[\"pet.mining\",\"pet.fishing\"],\"companionActive\":\"" + chosen
                + "\",\"companionGrowth\":[{\"id\":\"pet.mining\",\"count\":108000}]}";
            var session = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(json), database);
            Assert.AreEqual(108000.0, session.Companions.GrowthSeconds("pet.mining"));
            Assert.AreEqual((3, 2), (session.Companions.XpBonusFor("mining"), session.Companions.SpeedBonusFor("mining")));
            Assert.AreEqual((2, 1), (session.Companions.XpBonusFor("fishing"), session.Companions.SpeedBonusFor("fishing")));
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
