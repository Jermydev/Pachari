using System;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>Surges come three times as often as they did and are a third as long: what they bring in a day stays the same.</summary>
    public class SurgeRateTests
    {
        // How it was until save version 14: a chance of 1 in 540 each minute, for 10 to 25 minutes, with the same rolls for the bonuses.
        private const double OldWait = 540 * 60, OldLength = (600 + 1500) / 2.0;

        private static double Wait => SkillEventManager.RollIntervalSeconds / SkillEventManager.ChancePerRoll;
        private static double Length => (SkillEventManager.MinimumDurationSeconds + SkillEventManager.MaximumDurationSeconds) / 2.0;

        [Test]
        public void TheSameShareOfAllTrainingLiesInASurge()
        {
            Assert.AreEqual(3, Wait / 3600, .001, "about every three hours");
            Assert.AreEqual(OldLength / (OldWait + OldLength), Length / (Wait + Length), 1e-6);
            Assert.AreEqual(600 / 1500.0, SkillEventManager.MinimumDurationSeconds / (double)SkillEventManager.MaximumDurationSeconds, 1e-6, "as even as before");
            // The strength is what it was: only then is the XP of a day the same.
            Assert.AreEqual((10, 40), (SkillEventManager.MinimumSurgeXpBonusPercent, SkillEventManager.MaximumSurgeXpBonusPercent));
            Assert.AreEqual((10, 50), (SkillEventManager.MinimumIntervalReductionPercent, SkillEventManager.MaximumIntervalReductionPercent));
            Assert.AreEqual((10, 40), (SkillEventManager.MinimumDamageBonusPercent, SkillEventManager.MaximumDamageBonusPercent));
            Assert.AreEqual((1.5, 3.0), (SkillEventManager.MinimumCropGrowthRate, SkillEventManager.MaximumCropGrowthRate));
        }

        /// <summary>Plays two hundred thousand hours with the real dice and compares the extra XP with what the old surges brought.</summary>
        [Test]
        public void TheExtraXpOfADayIsWhatItWas()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            var dice = new System.Random(5);
            var events = new SkillEventManager(database, () => (float)dice.NextDouble());
            const double hours = 200_000;
            const float step = 20;
            double extra = 0;
            int surges = 0;
            events.Changed += () => { if (events.IsActive) surges++; };
            for (double t = 0; t < hours * 3600; t += step)
            {
                // XP comes 1 / (1 - r) times as often and is x percent more.
                if (events.IsActive) extra += step * (Gain(events.XpBonusFor("mining"), events.SpeedBonusFor("mining")) - 1);
                events.Tick(step, "mining");
            }
            double old = 0;
            int kinds = 0;
            for (int xp = 10; xp <= 40; xp++) for (int speed = 0; speed <= 400; speed++, kinds++) old += Gain(xp, Mathf.RoundToInt(10 + speed / 10f)) - 1;
            old = old / kinds * OldLength / (OldWait + OldLength);
            double now = extra / (hours * 3600);
            Debug.Log($"SURGES one every {hours / surges:0.00} h; +{now * 100:0.000}% XP over all training, before +{old * 100:0.000}%");
            Assert.That(now, Is.EqualTo(old).Within(old * .03));
            Assert.That(hours / surges, Is.InRange(2.9, 3.3));
        }

        private static double Gain(int xpPercent, double speedPercent) => (1 + xpPercent / 100.0) / (1 - speedPercent / 100);
    }
}
