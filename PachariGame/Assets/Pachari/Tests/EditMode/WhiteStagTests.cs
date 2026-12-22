using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Spiritwood Hollow: the white stag comes right before Kester. The dungeon is as long and as strong as before, and nobody has to beat anything twice.</summary>
    public class WhiteStagTests
    {
        private const string Stag = GameSession.WhiteStag, Kester = GameSession.Kester, Herd = "moon_stag", Hollow = "spiritwood_hollow";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private CombatEnemyDefinition OfTheWood(string id) => database.CombatAreas.Single(a => a.Id == "spiritwood").Enemies.SingleOrDefault(e => e.Id == id);
        private DungeonDefinition Dungeon => database.Dungeons.Single(d => d.Id == Hollow);

        [Test]
        public void TheStagStandsRightBeforeKesterWithTheStrengthOfTheWaveThatWasThere()
        {
            CollectionAssert.AreEqual(new[] { ("thorn_treant", 2), (Stag, 1), (Kester, 1) }, Dungeon.Waves.Select(w => (w.Enemy.Id, w.Count)));
            CombatEnemyDefinition stag = Dungeon.Waves[1].Enemy, herd = OfTheWood(Herd);
            Assert.AreEqual((herd.Level, herd.MaximumHealth, herd.AttackDamage, herd.Armour, herd.MagicWard, herd.AttackInterval, herd.ExperienceReward),
                (stag.Level, stag.MaximumHealth, stag.AttackDamage, stag.Armour, stag.MagicWard, stag.AttackInterval, stag.ExperienceReward));
            Assert.AreEqual((herd.AttackType, herd.Weakness, herd.Resistance, false), (stag.AttackType, stag.Weakness, stag.Resistance, stag.IsBoss));
            CollectionAssert.AreEqual(herd.Drops.Select(d => (d.Item, d.ChancePercent)), stag.Drops.Select(d => (d.Item, d.ChancePercent)));
            Assert.AreEqual("The White Stag", stag.DisplayName);
            Assert.AreEqual("antler_saint", stag.Icon.name, "his own painted picture");
            Assert.IsFalse(TowerCatalog.Pool(database).Any(e => e.Id == Stag), "he is met only in his wood");
        }

        [Test]
        public void TheHerdOfTheQuestStillLivesInTheWood()
        {
            Assert.IsNotNull(OfTheWood(Herd));
            var session = GameSession.CreateNew(0, "Stag", DateTime.UtcNow, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(90));
            var quest = session.Quests.Definitions.Single(q => q.TargetEnemyId == Herd);
            session.Combat.Records["tidal_court"] = 1;
            StringAssert.Contains("Spiritwood", NextSteps.Goal(session, database, quest)?.text);
        }

        [Test]
        public void WhoeverBeatTheOldBossHasBeatenTheStagAndNoFinishedPlaceOpensAgain()
        {
            var session = GameSession.CreateNew(0, "Stag", DateTime.UtcNow, database);
            (session.Combat.Records["thorn_treant"], session.Combat.Records[Herd], session.Combat.Records[Kester]) = (2000, 2000, 50);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            data.version = SaveData.NewStoryVersion - 1;
            var again = GameSession.FromSave(0, data, database);
            Assert.AreEqual(50, again.Combat.DefeatedCount(Stag));
            Assert.AreEqual(1, again.Book.FinishedPlaces, "Spiritwood Hollow stays finished");
            Assert.AreEqual(4050, again.Stats.Get(GameStats.Kills), "the stag is not counted as another fight");

            again.Combat.Records[Kester] = 60;
            Assert.AreEqual(50, GameSession.FromSave(0, again.ToSaveData(DateTime.UtcNow), database).Combat.DefeatedCount(Stag), "only once");
            data = GameSession.CreateNew(0, "New", DateTime.UtcNow, database).ToSaveData(DateTime.UtcNow);
            data.version = SaveData.NewStoryVersion - 1;
            Assert.IsFalse(GameSession.FromSave(0, data, database).Combat.Records.ContainsKey(Stag));
        }
    }
}
