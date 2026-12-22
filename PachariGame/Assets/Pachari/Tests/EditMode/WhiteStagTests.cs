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
        private const string Stag = CombatManager.WhiteStag, Kester = "antler_saint", Herd = "moon_stag", Hollow = "spiritwood_hollow";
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

        private GameSession Strong()
        {
            var session = RaidSimulation.Crafted(database, 99);
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Records["thorn_treant"] = 25;
            return session;
        }

        [Test]
        public void AWinOverTheStagCountsOnceForTheHerd()
        {
            var session = Strong();
            var quests = session.Quests;
            var herd = quests.Definitions.Single(q => q.TargetEnemyId == Herd);
            quests.Restore(quests.Definitions.Where(q => q.Stop < herd.Stop).Select(q => new QuestProgressEntry { id = q.Id, accepted = true, claimed = true, progress = q.Goal }), 0);
            quests.TakeNext();
            var told = new List<string>();
            session.Combat.EnemyDefeated += told.Add;
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(session.Combat.StartDungeon(Dungeon, "melee"), session.Combat.LastMessage);
                for (int t = 0; t < 4000 && session.Combat.IsActive; t++) session.Combat.Tick(.25f);
            }
            int runs = (int)session.Combat.DefeatedCount(Kester);
            Assert.GreaterOrEqual(runs, 3);
            Assert.AreEqual(runs, quests.GetProgress(herd.Id).progress, "one a run for Beat 30 Moonlit Stags");
            Assert.AreEqual((long)runs, session.Combat.DefeatedCount(Herd), "and for the way to the Obsidian Citadel");
            Assert.AreEqual(session.Combat.DefeatedCount(Herd), session.Combat.DefeatedCount(Stag));
            Assert.IsFalse(session.Combat.Records.ContainsKey(Stag));
            Assert.AreEqual(runs * 4, told.Count, "nothing is told twice");
        }

        /// <summary>The place in the monster book is as far as it was with the same wins, and it pays the same.</summary>
        [Test]
        public void TheMonsterBookStandsWhereItStood()
        {
            foreach (long treants in new long[] { 0, 9, 2000 })
                foreach (long herd in new long[] { 0, 1, 50, 1999, 2000 })
                    foreach (long boss in new long[] { 0, 1, 49, 50, 300 })
                    {
                        var session = GameSession.CreateNew(0, "Stag", DateTime.UtcNow, database);
                        foreach (var (id, wins) in new[] { ("thorn_treant", treants), (Herd, herd), (Kester, boss) }) if (wins > 0) session.Combat.Records[id] = wins;
                        var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
                        data.version = SaveData.NewStoryVersion - 1;
                        var again = GameSession.FromSave(0, data, database);
                        bool finished = treants >= 2000 && herd >= 2000 && boss >= 50;
                        string what = $"{treants} {herd} {boss}";
                        Assert.AreEqual(finished, again.Book.IsFinished(again.Book.Places.Single(p => p.Id == Hollow)), what);
                        Assert.AreEqual(finished ? 1 : 0, again.Book.GoldPercent(Kester), what);
                        Assert.AreEqual(finished ? 1 : 0, again.Book.GoldPercent(Herd), what + ": the wood itself is not finished");
                        Assert.AreEqual(again.Book.GoldPercent(Herd), again.Book.GoldPercent(Stag), what);
                        Assert.AreEqual(again.Book.StepsDone(OfTheWood(Herd), herd), again.Book.StepsDone(Dungeon.Waves[1].Enemy, again.Book.Kills(Stag)), what);
                    }
        }
    }
}
