using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Pachari.Tests
{
    /// <summary>The numbers over a fight: how big, what they say, and that they tell exactly what happened.</summary>
    public class FightEffectsTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>(
            AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:SkillDatabase").Single()));

        [Test]
        public void StrongHitsAreShownBigger()
        {
            Assert.AreEqual(0, FightEffects.SizeOf(5, 100));
            Assert.AreEqual(1, FightEffects.SizeOf(8, 100));
            Assert.AreEqual(2, FightEffects.SizeOf(25, 100));
            Assert.AreEqual(2, FightEffects.SizeOf(500, 100));
            Assert.AreEqual(0, FightEffects.SizeOf(5, 0), "no health known");
            Assert.AreEqual("12", FightEffects.TextOf(FightNumber.Hit, 12));
            Assert.AreEqual("-12", FightEffects.TextOf(FightNumber.Blow, 12));
            Assert.AreEqual("+12", FightEffects.TextOf(FightNumber.Heal, 12));
            Assert.AreEqual("Blocked", FightEffects.TextOf(FightNumber.Blocked, 0));
        }

        [Test]
        public void TheNumbersOfARaidAddUpToWhatHappened()
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, 20, 30);
            var boss = RaidCatalog.Bosses[0];
            var me = new RaidFighter(session, db, boss, 1, "melee", new Random(3));
            double hits = 0;
            int health = me.Health, blocked = 0, healed = 0;
            me.Struck += (strike, amount) =>
            {
                if (strike is RaidStrike.Hit or RaidStrike.Special or RaidStrike.Wound) hits += amount;
                else if (strike == RaidStrike.Move) return;
                else if (strike is RaidStrike.Blow or RaidStrike.Cloud) health = Math.Max(0, health - amount);
                else if (strike == RaidStrike.Healed) { health += amount; healed++; }
                else blocked++;
            };
            for (int i = 0; i < 600 && !me.IsDown; i++) me.Tick(1, new RaidMoment(boss.Foe(0, 20), 1, .5));
            Assert.Greater(hits, 0);
            Assert.AreEqual(me.Damage, hits);
            Assert.AreEqual(me.Health, health);
            Assert.AreEqual(me.PotionsUsed, healed);
            Assert.Greater(healed, 0);
            Assert.Greater(blocked, 0);
        }

        [Test] public void AHeavyBlowIsToldOnlyWhenItGetsThrough() => Cases.Run(this);
        private void AHeavyBlowIsToldOnlyWhenItGetsThrough([Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var boss = RaidCatalog.Find("galeshriek");
            var me = new RaidFighter(RaidSimulation.Crafted(db, 60, 100000), db, boss, 1, style, new Random(3));
            var told = new List<BossMove>();
            BossMove now = null;
            bool through = false;
            int landed = 0, avoided = 0;
            me.HeavyBlowHit += told.Add;
            me.Struck += (strike, amount) =>
            {
                if (strike == RaidStrike.Move) now = me.LastMove;
                else if (strike is RaidStrike.Blow or RaidStrike.Barrier) through = true;
            };
            for (int i = 0; i < 4 * 1800 && !me.IsDown; i++)
            {
                now = null; through = false; told.Clear();
                me.Tick(.25f, new RaidMoment(boss.Foe(0, 60), 1, 1));
                if (now == null) { Assert.IsEmpty(told, "a normal blow"); continue; }
                Assert.AreEqual(through ? 1 : 0, told.Count, now.Name);
                if (through) { Assert.AreEqual(now, told[0]); landed++; } else avoided++;
            }
            Assert.Greater(landed, 5);
            if (style != "magic") Assert.Greater(avoided, 0);
        }

        [Test]
        public void NothingIsShownWhereNobodyCanSeeIt()
        {
            var scene = new VisualElement();
            var effects = new FightEffects(scene, scene);
            for (int i = 0; i < 50; i++) { effects.Say(FightNumber.Hit, i); effects.Blow(i, 100, true); }
            Assert.AreEqual(0, effects.Shown, "not on a screen");
            Assert.AreEqual(1, scene.childCount);
            Assert.AreEqual(FightEffects.MostNumbers, scene[0].childCount, "the same few labels are used again");
            Assert.AreEqual(PickingMode.Ignore, scene[0].pickingMode);
        }
    }
}
