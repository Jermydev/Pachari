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
    /// <summary>Protector, Hunter and Warder: what they are worth, and that a group without them fights exactly as before.</summary>
    public class GroupRoleTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        private static GroupBoost Of(params string[] roles) => GroupRoles.Of(roles);

        [Test]
        public void OneRoleIsWorthTenPercentAndTheSameOneAgainOnlyALittleMore()
        {
            Assert.IsTrue(Of().IsNone);
            Assert.IsTrue(Of("", null, "bard of the future").IsNone);
            Assert.AreEqual(new GroupBoost(.10, 0, 0), Of(GroupRoles.Protector));
            Assert.AreEqual(new GroupBoost(0, .13, 0), Of(GroupRoles.Hunter, GroupRoles.Hunter));
            Assert.AreEqual(new GroupBoost(0, 0, .15), Of(GroupRoles.Warder, GroupRoles.Warder, GroupRoles.Warder, GroupRoles.Warder), "never more than 15%");
            Assert.AreEqual(new GroupBoost(.10, .10, .10), Of(GroupRoles.Protector, GroupRoles.Hunter, GroupRoles.Warder), "three different ones give the most");
        }

        private static RaidFighter Fight(GroupBoost? group, string style, string boss = "cinderhorn", int phase = 0, double seconds = 1200, int seed = 7)
        {
            var db = Database();
            var foe = RaidCatalog.Find(boss);
            var me = new RaidFighter(RaidSimulation.Crafted(db, foe.Level), db, foe, 1, style, new System.Random(seed));
            if (group != null) me.Group = group.Value;
            for (double t = 0; t < seconds; t += .5) me.Tick(.5f, new RaidMoment(foe.Foe(phase, foe.Level), 1, 1));
            Assert.IsFalse(me.IsDown);
            return me;
        }

        [Test] public void WithoutRolesNothingChanges() => Cases.Run(this);
        private void WithoutRolesNothingChanges([Values("melee", "ranged", "magic")] string style)
        {
            var before = Fight(null, style);
            var none = Fight(Of("", "unknown"), style);
            Assert.AreEqual((before.Damage, before.Health, before.PotionsUsed, 0), (none.Damage, none.Health, none.PotionsUsed, none.MaximumShield));
        }

        [Test]
        public void TheHunterCountsOnlyInTheStyleTheEnemyIsWeakTo()
        {
            var hunter = Of(GroupRoles.Hunter);
            Assert.That(Fight(hunter, "melee").Damage / Fight(null, "melee").Damage, Is.InRange(1.08, 1.12), "it is weak to melee first");
            Assert.AreEqual(Fight(null, "ranged").Damage, Fight(hunter, "ranged").Damage);
        }

        [Test] public void ProtectorAndWarderSaveAboutATenthOfThePotions() => Cases.Run(this);
        private void ProtectorAndWarderSaveAboutATenthOfThePotions([Values("melee", "ranged", "magic")] string style, [Values(GroupRoles.Protector, GroupRoles.Warder)] string role)
        {
            double without = 0, with = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                without += Fight(null, style, seconds: 3000, seed: seed).PotionsUsed;
                with += Fight(Of(role), style, seconds: 3000, seed: seed).PotionsUsed;
            }
            Assert.That(with / without, Is.InRange(.7, .95), $"{with} potions instead of {without}");
        }

        [Test]
        public void TheShieldComesBackAndTakesBlowsBeforeHealth()
        {
            var db = Database();
            var foe = RaidCatalog.Find("cinderhorn");
            var me = new RaidFighter(RaidSimulation.Crafted(db, 70), db, foe, 1, "melee", new System.Random(3)) { Group = Of(GroupRoles.Warder) };
            var now = new RaidMoment(foe.Foe(0, 70), 1, 1);
            me.Tick(.25f, now);
            Assert.Greater(me.Shield, 0, "it is there from the start");
            Assert.AreEqual(me.MaximumShield, me.Shield);
            int most = me.MaximumShield, lowest = most, raised = 0;
            for (int i = 0; i < 400; i++)
            {
                int before = me.Shield;
                me.Tick(.25f, now);
                lowest = Math.Min(lowest, me.Shield);
                if (me.Shield > before) raised++;
                Assert.LessOrEqual(me.Shield, me.MaximumShield, "it does not pile up");
            }
            Assert.AreEqual(0, lowest);
            Assert.That(raised, Is.InRange(3, 5), "about every 20 seconds");
        }

        [Test]
        public void TheHostAllowsForTheHuntersPart()
        {
            RaidBattle Battle(string role)
            {
                var battle = new RaidBattle(1, RaidCatalog.Bosses[0], new[] { (1ul, "A", 30, "magic", 10.0), (2ul, "B", 30, "magic", 10.0) }, new System.Random(1));
                battle.UseRoles(id => id == 1 ? role : "");
                battle.Tick(RaidBattle.CountdownSeconds);
                battle.Tick(10);
                battle.Hear(1, new RaidReport { fight = 1, stint = 1, damage = 100000, health = 10, maximum = 10 });
                return battle;
            }
            Assert.AreEqual(1.1, Battle(GroupRoles.Hunter).Find(1).Damage / Battle("").Find(1).Damage, 1e-6);
            Assert.AreEqual(Battle("").Find(1).Damage, Battle("nobody knows it").Find(1).Damage);
        }

        [Test]
        public void RolesOnlyEverHelpInEveryRaid()
        {
            var db = Database();
            var shares = new List<double>();
            foreach (var boss in RaidCatalog.Bosses)
            {
                var without = RaidSimulation.Run(db, boss, 3, boss.Level, 30);
                var with = RaidSimulation.Run(db, boss, 3, boss.Level, 30, roles: new[] { GroupRoles.Protector, GroupRoles.Hunter, GroupRoles.Warder });
                Assert.GreaterOrEqual(with.Wins, without.Wins, boss.Name);
                // Thirty raids of one boss are off by up to 3% either way: it is measured on all of them together.
                shares.Add(with.Minutes / without.Minutes);
                Assert.That(shares[^1], Is.InRange(.93, 1.02), $"{boss.Name}: {with.Minutes:0.0} minutes instead of {without.Minutes:0.0}");
                Assert.That(with.PotionsEach / without.PotionsEach, Is.InRange(.5, .85), $"{boss.Name}: {with.PotionsEach:0} potions instead of {without.PotionsEach:0}");
            }
            Assert.That(shares.Average(), Is.InRange(.93, .99), string.Join(", ", shares.Select(s => $"{s:0.000}")));
        }

        [Test]
        public void TheRoleIsSavedAndOldOrNewerSavesDoNoHarm()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Roles", DateTime.UtcNow, db);
            Assert.AreEqual("", session.Raids.Role);
            session.Raids.UseRole(GroupRoles.Warder);
            session.Raids.UseRole("no such role");
            Assert.AreEqual("", session.Raids.Role, "an unknown one is none");
            session.Raids.UseRole(GroupRoles.Warder);
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.ToSaveData(DateTime.UtcNow)));
            Assert.AreEqual(GroupRoles.Warder, GameSession.FromSave(0, data, db).Raids.Role);
            foreach (string odd in new[] { null, "", "star singer" })
            {
                data.raidRole = odd;
                Assert.AreEqual("", GameSession.FromSave(0, data, db).Raids.Role);
            }
        }

        [Test]
        public void ThePageSaysWhatARoleDoesAndWhatTheGroupHas()
        {
            Assert.AreEqual("If you all go, each gets: 13% less damage · 10% on weakness", Pachari.UI.RaidView.RoleLine(Of(GroupRoles.Protector, GroupRoles.Hunter, GroupRoles.Protector)));
            Assert.AreEqual("If you all go, each gets: 10% shield", Pachari.UI.RaidView.RoleLine(Of(GroupRoles.Warder)));
            StringAssert.Contains("Three different roles", Pachari.UI.RaidView.RoleLine(Of()));
            foreach (var role in GroupRoles.All) { StringAssert.Contains("10%", role.Short); StringAssert.Contains("10%", role.Text); }
        }
    }
}
