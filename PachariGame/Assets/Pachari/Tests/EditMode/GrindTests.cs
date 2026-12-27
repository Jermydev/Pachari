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
    /// <summary>What used to take hundreds of tries with no end in sight: maps, chest weapons, sigils and companions.</summary>
    public class GrindTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        /// <summary>A fighter in front of the enemy that drops the map of the Ashen Sanctum.</summary>
        private static GameSession AtTheTroll(SkillDatabase db, long beaten, out CombatEnemyDefinition troll)
        {
            var session = RaidSimulation.Crafted(db, 60);
            foreach (string id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id))) session.Combat.Records[id] = 1000;
            foreach (string id in new[] { "hobgoblin_camp", "sunken_mine" }) session.Combat.Records[id] = 1;
            session.Combat.Records["cave_troll"] = beaten;
            var area = db.CombatAreas.Single(a => a.Enemies.Any(e => e.Id == "cave_troll"));
            troll = area.Enemies.Single(e => e.Id == "cave_troll");
            Assert.IsTrue(session.Combat.StartAreaCombat(area, troll, "melee"), session.Combat.LastMessage);
            return session;
        }

        private static void Win(GameSession session)
        {
            long before = session.Combat.DefeatedCount("cave_troll");
            for (int i = 0; i < 4000 && session.Combat.DefeatedCount("cave_troll") == before; i++) session.Combat.Tick(.25f);
            Assert.AreEqual(before + 1, session.Combat.DefeatedCount("cave_troll"));
        }

        [Test]
        public void ADungeonMapComesForSureAfterAThousandWins()
        {
            var db = Database();
            // A seed without luck: nothing at 998, and the 1,000th win settles it.
            UnityEngine.Random.InitState(5);
            var session = AtTheTroll(db, CombatManager.MapForSure - 2, out var troll);
            StringAssert.Contains("998 done", session.Combat.MapHint(troll));
            Win(session);
            Assert.AreEqual(0, session.Combat.DefeatedCount("ashen_sanctum_map"));
            StringAssert.Contains("for sure after 1,000 wins, 999 done", session.Combat.Gate("ashen_sanctum"));
            Win(session);
            Assert.AreEqual(1, session.Combat.DefeatedCount("ashen_sanctum_map"));
            Assert.IsEmpty(session.Combat.Gate("ashen_sanctum"));
            Assert.IsEmpty(session.Combat.MapHint(troll));
            StringAssert.Contains("You found the map of the Ashen Sanctum!", session.Combat.LastMessage);
        }

        [Test]
        public void WhoeverHasBeatenManyBeforeGetsTheMapWithTheNextWinAlsoAway()
        {
            var db = Database();
            UnityEngine.Random.InitState(5);
            var session = AtTheTroll(db, 4000, out _);
            session.Combat.SimulateAway(120);
            Assert.AreEqual(1, session.Combat.DefeatedCount("ashen_sanctum_map"));
        }

        [Test]
        public void EveryDungeonChestHoldsItsWeaponsAtThreePercent()
        {
            foreach (var dungeon in Database().Dungeons)
            {
                var weapons = dungeon.ChestDrops.Where(d => d.Item.IsEquipment && d.Item.CombatPower > 0).ToList();
                Assert.IsNotEmpty(weapons, dungeon.Id);
                foreach (var weapon in weapons) Assert.AreEqual(3, weapon.ChancePercent, weapon.Item.Id);
                Assert.AreEqual(100, dungeon.ChestDrops.Sum(d => d.ChancePercent), dungeon.Id);
            }
        }

        /// <summary>A sigil is about ten chests, so nothing may ask for many.</summary>
        [Test]
        public void NothingAsksForMoreThanAHundredChestsOfSigils()
        {
            var db = Database();
            var drop = db.Dungeons.Single(d => d.Id == "hobgoblin_camp").ChestDrops.Single(d => d.Item.Id == TownNeeds.Sigil);
            double each = drop.ChancePercent / 100.0 * (drop.MinimumQuantity + drop.MaximumQuantity) / 2;
            foreach (var building in TownCatalog.Buildings)
                for (int level = 1; level <= TownCatalog.MaxLevel; level++)
                    foreach (var need in TownNeeds.For(building.Id, level).Where(n => n.ItemId == TownNeeds.Sigil))
                        Assert.Less(need.Count / each, 100, $"{building.Id} {level}");
            foreach (var cost in ToolUpgrades.All(db).SelectMany(u => u.Materials).Where(m => m.ItemId == TownNeeds.Sigil))
                Assert.Less(cost.Count / each, 11);
        }

        [Test]
        public void ACompanionComesForSureAfterTwoHundredHours()
        {
            var skills = new PlayerSkills();
            double hours = 199.9;
            var pets = new Companions(skills, () => .999999999) { WorkedHours = id => id == "mining" ? hours : 0 };
            pets.Work("mining", 3);
            Assert.AreEqual((0, 199), (pets.FoundCount, pets.HoursToward("mining")));
            hours = 200;
            pets.Work("fishing", 3);
            Assert.AreEqual(0, pets.FoundCount, "each skill by itself");
            pets.Work("mining", 3);
            Assert.IsTrue(pets.Has("pet.mining"));

            // In the game the hours come from the records of the profile, also those from before this rule.
            var session = GameSession.CreateNew(0, "Patient", DateTime.UtcNow, Database());
            session.Statistics.RecordTime("cooking", 150 * 3600, false);
            session.Statistics.RecordTime("cooking", 60 * 3600, true);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow))), Database());
            Assert.AreEqual(Companions.SureHours, loaded.Companions.HoursToward("cooking"));
            loaded.Companions.Work("cooking", 3);
            Assert.IsTrue(loaded.Companions.Has("pet.cooking"));
        }
    }
}
