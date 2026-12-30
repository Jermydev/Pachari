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
    /// <summary>Whole save files written by earlier versions of the game (folder OldSaves) still load with everything in them.</summary>
    public class OldSaveFileTests
    {
        /// <summary>A copy of an old save, once at every level of the plain curve: the quick start takes no XP and no level from anybody.</summary>
        [Test] public void TheQuickStartKeepsEveryLevelAndAllXp() => Cases.Run(this);
        private void TheQuickStartKeepsEveryLevelAndAllXp([Values("version10", "version11", "version12")] string file)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            string json = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Pachari/Tests/EditMode/OldSaves/{file}.json").text;
            var before = XpTable.PlainCurve();
            for (int level = 1; level <= XpTable.MaxLevel; level += level < 42 ? 1 : 19)
            {
                var old = JsonUtility.FromJson<SaveData>(json);
                for (int i = 0; i < old.skills.Count; i++)
                {
                    // At the level, in the middle of it and just before the next one.
                    long next = level < XpTable.MaxLevel ? before[level + 1] : before[level] + 1;
                    old.skills[i] = new SkillXpEntry { id = old.skills[i].id, xp = i % 3 == 0 ? before[level] : i % 3 == 1 ? (before[level] + next) / 2 : next - 1 };
                }
                var session = GameSession.FromSave(0, old, database);
                foreach (var entry in old.skills)
                {
                    Assert.AreEqual(System.Math.Min(entry.xp, XpTable.MaxXp), session.Skills.GetXp(entry.id), $"{entry.id} at {level}");
                    Assert.GreaterOrEqual(session.Skills.GetLevel(entry.id), level, entry.id);
                }
                // A second trip through a file changes nothing any more, and the goals of a new level are there.
                var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(old.LastSavedUtc))), database);
                foreach (var entry in old.skills) Assert.AreEqual(session.Skills.GetXp(entry.id), again.Skills.GetXp(entry.id), entry.id);
                foreach (var goal in LevelGoalCatalog.All)
                    Assert.AreEqual(session.Skills.GetLevel(goal.SkillId) >= goal.Level, session.LevelGoals.IsReached(goal), $"{goal.Id} at {level}");
                foreach (var milestone in SkillMasteryCatalog.ForSkill(database, "mining"))
                    if (session.Skills.GetLevel("mining") >= milestone.RequiredLevel) Assert.IsTrue(session.HasSkillMastery(milestone.Id), milestone.Id);
            }
        }

        [Test]
        public void ASaveThatIsNowHighEnoughGetsItsLevelGoalWithAWord()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var session = GameSession.CreateNew(0, "Old", System.DateTime.UtcNow, database);
            session.Skills.SetXp("fishing", XpTable.XpForLevel(30));
            var old = session.ToSaveData(System.DateTime.UtcNow);
            // Level 29 when it was saved, 30 today.
            old.skills.Add(new SkillXpEntry { id = "mining", xp = XpTable.PlainCurve()[30] - 1 });
            old.skills.RemoveAll(e => e.id == "mining" && e.xp < XpTable.PlainCurve()[30] - 1);
            var loaded = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(old)), database);
            Assert.GreaterOrEqual(loaded.Skills.GetLevel("mining"), 30);
            Assert.IsTrue(loaded.LevelGoals.IsReached("mining", 30));
            Assert.AreEqual(1, loaded.LoadNotes.Count(n => n.Contains("Some Mastery rewards come sooner now, so you got one at once.")));
            Assert.AreEqual(0, loaded.LoadNotes.Count(n => n.Contains("Mastery gives more now")));
        }

        [Test] public void NothingIsLost() => Cases.Run(this);
        [Case("version10")] // before statistics, raids, trading, town donations, achievements and companions
        [Case("version11")] // with statistics, before the rest
        [Case("version12")] // before contracts, bank tabs and level goals
        [Case("version13")] // before treasure maps, stories and secret recipes
        [Case("version14")] // before trophies at the camp and the companion of Act 1
        [Case("version15")] // before the story asked for goods of every skill
        [Case("version30")] // before the health of the player was saved
        private void NothingIsLost(string file)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            string json = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Pachari/Tests/EditMode/OldSaves/{file}.json").text;
            var old = JsonUtility.FromJson<SaveData>(json);
            var session = GameSession.FromSave(0, old, database);
            var now = session.ToSaveData(old.LastSavedUtc);

            var books = old.items.Where(i => RetiredItems.IsSpellBook(i.id)).ToList(); // gone from the game, and paid for
            var worn = old.equipment.Where(e => RetiredItems.IsSpellBook(e.itemId)).ToList();
            Assert.AreEqual(books.Count + worn.Count > 0, session.LoadNotes.Any(n => n.StartsWith("Spell books are gone")));
            Assert.GreaterOrEqual(now.gold, old.gold + books.Sum(b => b.count * RetiredItems.ValueOf(b.id)) + worn.Sum(e => RetiredItems.ValueOf(e.itemId))); // more, of items too: sets that pay more today, and bounties of the day before
            CollectionAssert.AreEquivalent(old.skills.Select(e => (e.id, e.xp)), now.skills.Select(e => (e.id, e.xp)));
            foreach (var item in old.items.Except(books)) Assert.GreaterOrEqual(now.items.Where(e => e.id == item.id).Sum(e => e.count), item.count, item.id);
            // Each ring is worn once today: the second of the same kind lies in the bank.
            var second = old.equipment.Where(e => ItemDefinition.IsRingSlot(e.slot)).GroupBy(e => (e.skillId, e.itemId)).SelectMany(g => g.OrderBy(e => e.slot).Skip(1)).ToList();
            CollectionAssert.AreEquivalent(old.equipment.Except(second).Except(worn).Select(e => (e.skillId, e.slot, e.itemId)), now.equipment.Select(e => (e.skillId, e.slot, e.itemId)));
            foreach (var ring in second.GroupBy(e => e.itemId))
                Assert.GreaterOrEqual(now.items.Where(e => e.id == ring.Key).Sum(e => e.count), old.items.Where(e => e.id == ring.Key).Sum(e => e.count) + ring.Count(), ring.Key);
            CollectionAssert.AreEquivalent(old.town.Select(e => (e.id, e.level)), now.town.Select(e => (e.id, e.level)));
            // A quest that asks for another number than it did is as far as before: done stays done, and else the same share.
            int Now(QuestProgressEntry q)
            {
                var quest = session.Quests.Definitions.Single(d => d.Id == q.id);
                return System.Math.Min(quest.Goal, quest.OldGoal > 0 && !q.claimed ? quest.Goal * q.progress / quest.OldGoal : q.progress);
            }
            // Act 1 ends with the Town Hall today: whoever had finished it has that quest too, done and paid, and nobody else has it.
            var expected = old.quests.Select(q => (q.id, Now(q), q.accepted, q.claimed)).ToList();
            if (old.quests.Any(q => q.id == TownHallEndsActOne.After && q.claimed) && old.quests.All(q => q.id != TownHallEndsActOne.QuestId))
                expected.Add((TownHallEndsActOne.QuestId, session.Quests.Definitions.Single(d => d.Id == TownHallEndsActOne.QuestId).Goal, true, true));
            CollectionAssert.AreEquivalent(expected, now.quests.Select(q => (q.id, q.progress, q.accepted, q.claimed)));
            CollectionAssert.IsSubsetOf(old.combatRecords.Select(e => (e.id, e.count)), now.combatRecords.Select(e => (e.id, e.count))); // the story may show a map
            CollectionAssert.AreEquivalent(old.farmingPlots.Select(p => (p.index, p.cropId, p.nextHarvestUtcTicks)), now.farmingPlots.Select(p => (p.index, p.cropId, p.nextHarvestUtcTicks)));
            CollectionAssert.IsSubsetOf(old.permanentSkillUpgradeIds, now.permanentSkillUpgradeIds);
            Assert.AreEqual((old.fightStyle, old.fightAreaId, old.fightEnemyId), (now.fightStyle ?? "", now.fightAreaId ?? "", now.fightEnemyId ?? ""), "The fight goes on");
        }

        [Test]
        public void ASaveOfVersion30BeginsWithFullHealthAndKeepsItsCompanionAtTheCamp()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var old = JsonUtility.FromJson<SaveData>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Pachari/Tests/EditMode/OldSaves/version30.json").text);
            Assert.AreEqual((30, "none"), (old.version, old.companionAtCamp));
            int hurt = old.fightHealth;
            var fighting = GameSession.FromSave(0, old, database).Combat;
            Assert.AreEqual((true, hurt), (fighting.IsActive, fighting.PlayerHealth), "the fight goes on");
            old.fightStyle = "";
            var session = GameSession.FromSave(0, old, database);
            Assert.AreEqual((session.Combat.PlayerMaximumHealth, ""), (session.Combat.PlayerHealth, session.Combat.HealthLine));
            var now = session.ToSaveData(old.LastSavedUtc);
            Assert.AreEqual((SaveData.CurrentVersion, "none", 0.0), (now.version, now.companionAtCamp, now.healthLost));
        }
    }
}
