using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Whole save files written by earlier versions of the game (folder OldSaves) still load with everything in them.</summary>
    public class OldSaveFileTests
    {
        [TestCase("version10")] // before statistics, raids, trading, town donations, achievements and companions
        [TestCase("version11")] // with statistics, before the rest
        public void NothingIsLost(string file)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            string json = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Pachari/Tests/EditMode/OldSaves/{file}.json").text;
            var old = JsonUtility.FromJson<SaveData>(json);
            var session = GameSession.FromSave(0, old, database);
            var now = session.ToSaveData(old.LastSavedUtc);

            Assert.AreEqual(old.gold, now.gold);
            CollectionAssert.AreEquivalent(old.skills.Select(e => (e.id, e.xp)), now.skills.Select(e => (e.id, e.xp)));
            CollectionAssert.AreEquivalent(old.items.Select(e => (e.id, e.count)), now.items.Select(e => (e.id, e.count)));
            CollectionAssert.AreEquivalent(old.equipment.Select(e => (e.skillId, e.slot, e.itemId)), now.equipment.Select(e => (e.skillId, e.slot, e.itemId)));
            CollectionAssert.AreEquivalent(old.town.Select(e => (e.id, e.level)), now.town.Select(e => (e.id, e.level)));
            CollectionAssert.AreEquivalent(old.quests.Select(q => (q.id, q.progress, q.accepted, q.claimed)), now.quests.Select(q => (q.id, q.progress, q.accepted, q.claimed)));
            CollectionAssert.AreEquivalent(old.combatRecords.Select(e => (e.id, e.count)), now.combatRecords.Select(e => (e.id, e.count)));
            CollectionAssert.AreEquivalent(old.farmingPlots.Select(p => (p.index, p.cropId, p.nextHarvestUtcTicks)), now.farmingPlots.Select(p => (p.index, p.cropId, p.nextHarvestUtcTicks)));
            CollectionAssert.AreEquivalent(old.permanentSkillUpgradeIds, now.permanentSkillUpgradeIds);
            Assert.AreEqual((old.fightStyle, old.fightAreaId, old.fightEnemyId), (now.fightStyle, now.fightAreaId, now.fightEnemyId), "The fight goes on");
        }
    }
}
