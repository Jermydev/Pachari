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
    /// <summary>What growing companions and secret gear add together for a normal player of level 60: less than 7% XP an hour.</summary>
    public class LateBonusTests
    {
        private static void WithoutGoals(GameSession session) =>
            ((System.Collections.IDictionary)typeof(LevelGoals).GetField("sums", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session.LevelGoals)).Clear();

        // A worker of this level in the uncommon gear anybody can make or find, with the skill's companion.
        private static (double xp, double items) PerHour(SkillDatabase database, string skillId, int level, double petHours, bool secretGear, int? choices = null)
        {
            var data = new SaveData { profileName = "Worker", companionsFound = new List<string> { "pet." + skillId }, companionActive = "pet." + skillId };
            data.companionGrowth.Add(new ItemCountEntry { id = "pet." + skillId, count = (long)(petHours * 3600) });
            var session = GameSession.FromSave(0, data, database);
            foreach (var skill in database.Skills) session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level));
            foreach (var slot in new[] { EquipmentSlot.Tool, EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Accessory })
            {
                var piece = database.EquipmentFor(skillId).Where(i => i.EquipmentSlot == slot && i.GearRarity == GearRarity.Uncommon).OrderByDescending(i => i.SkillXpBonusPercent + i.ActionSpeedBonusPercent).ThenBy(i => i.Id).FirstOrDefault();
                if (secretGear && database.Skills.SelectMany(s => s.SecretActions).Select(a => a.Item).FirstOrDefault(i => i.EquipmentSkillId == skillId && i.IsEquipment && i.EquipmentSlot == slot && i.RequiredSkillLevel <= level) is { } secret) piece = secret;
                if (piece != null) session.Equipment.Restore(skillId, slot, piece.Id, database, level);
            }
            // With choices null everything is as it was before level goals and mastery choices; 0 to 3 picks one way through the two open choices.
            if (choices == null) WithoutGoals(session);
            else
            {
                int bit = 0;
                foreach (var choice in MasteryChoiceCatalog.ForSkill(skillId).Where(session.Choices.IsEarned)) Assert.IsTrue(session.Choices.Choose(choice, 1 + (choices.Value >> bit++ & 1)), choice.Id);
                Assert.AreEqual(2, bit, skillId);
            }
            var action = database.Get(skillId).Actions.Where(a => a.Item != null && a.RequiredLevel <= level && !a.IsOneOff && !a.CatchesFromTool && a.Xp > 0).OrderByDescending(a => a.Xp).First();
            double rounds = 3600 / session.Runner.DurationFor(action);
            return (session.Runner.ExperienceFor(action, 10000) / 10000.0 * rounds, rounds);
        }

        [Test]
        public void TogetherTheyStayUnderSevenPercentForALevel60Player()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            double worst = 0;
            foreach (string skill in new[] { "woodcutting", "mining", "herbalism", "hunting", "smithing", "cooking", "alchemy", "weaving", "woodworking", "leatherworking" })
            {
                var before = PerHour(database, skill, 60, 0, false);
                double pet = PerHour(database, skill, 60, 50, false).xp / before.xp * 100 - 100, all = PerHour(database, skill, 60, 50, true).xp / before.xp * 100 - 100;
                Debug.Log($"LATE level 60 {skill}: {before.xp:N0} XP an hour, grown companion +{pet:0.0}%, with secret gear +{all:0.0}%");
                worst = Math.Max(worst, all);
            }
            Assert.That(worst, Is.InRange(1, 7));
        }

        [Test]
        public void WithLevelGoalsAndMasteryChoicesTheyStayUnderFifteenPercent()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            double worst = 0;
            foreach (string skill in new[] { "woodcutting", "mining", "herbalism", "hunting", "smithing", "cooking", "alchemy", "weaving", "woodworking", "leatherworking" })
            {
                double before = PerHour(database, skill, 60, 0, false).xp;
                double goals = Enumerable.Range(0, 4).Max(c => PerHour(database, skill, 60, 0, false, c).xp) / before * 100 - 100;
                double all = Enumerable.Range(0, 4).Max(c => PerHour(database, skill, 60, 50, true, c).xp) / before * 100 - 100;
                Debug.Log($"JOINT level 60 {skill}: goals and choices +{goals:0.0}%, with grown companion and secret gear +{all:0.0}%");
                Assert.Greater(goals, 1.5, skill + ": the goals are counted");
                worst = Math.Max(worst, all);
            }
            Debug.Log($"JOINT worst +{worst:0.0}%");
            Assert.That(worst, Is.InRange(4, 15));
        }
    }
}
