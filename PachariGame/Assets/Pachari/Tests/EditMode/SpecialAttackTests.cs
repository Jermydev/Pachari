using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The two special attacks of each style: which are open, what they add, and that they survive saving and time away.</summary>
    public class SpecialAttackTests
    {
        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static GameSession Player(int level)
        {
            var db = Database();
            var session = RaidSimulation.Crafted(db, level);
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            return session;
        }

        [Test]
        public void EveryStyleHasSixWithAPictureANameAndASentence()
        {
            foreach (string style in RaidFighter.Styles)
            {
                var own = SpecialAttacks.Of(style);
                CollectionAssert.AreEqual(new[] { 5, 20, 35, 50, 70, 90 }, own.Select(a => a.Level), style);
                Assert.GreaterOrEqual(own.Select(a => a.Kind).Distinct().Count(), 6, "each has a job of its own");
                foreach (var attack in own)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>(attack.Picture), attack.Picture);
                    Assert.That(attack.ChargeSeconds, Is.InRange(10, 40), attack.Id);
                    StringAssert.EndsWith(".", attack.Text);
                    StringAssert.DoesNotContain("–", attack.Name + attack.Text);
                }
            }
            CollectionAssert.AllItemsAreUnique(SpecialAttacks.All.Select(a => a.Id));
            CollectionAssert.AllItemsAreUnique(SpecialAttacks.All.Select(a => a.Name));
        }

        [Test]
        public void TheGamePicksTheNewestUntilThePlayerChooses()
        {
            var session = Player(4);
            var loadout = session.Combat.Specials;
            Assert.AreEqual(default((SpecialAttack, SpecialAttack)), loadout.For("melee", false), "none is open before level 5");
            session.Skills.SetXp("melee", XpTable.XpForLevel(20));
            Assert.AreEqual((SpecialAttacks.Find("heavy_blow"), SpecialAttacks.Find("deep_cut")), Sorted(loadout.For("melee", false)));
            Assert.IsFalse(loadout.Choose("melee", false, 0, SpecialAttacks.Find("flurry")), "not open yet");
            Assert.IsFalse(loadout.Choose("melee", false, 0, SpecialAttacks.Find("aimed_shot")), "of another style");
            Assert.IsTrue(loadout.Choose("melee", false, 0, SpecialAttacks.Find("deep_cut")));
            var pair = loadout.For("melee", true);
            Assert.AreEqual("deep_cut", pair.first.Id);
            Assert.AreNotEqual(pair.first, pair.second, "never the same twice");
            Assert.IsTrue(loadout.IsChosen("melee", false));
            loadout.UseUsual("melee", false);
            Assert.IsFalse(loadout.IsChosen("melee", false));

            static (SpecialAttack, SpecialAttack) Sorted((SpecialAttack first, SpecialAttack second) p) => p.first.Level < p.second.Level ? p : (p.second, p.first);
        }

        [Test]
        public void ChoicesAreSavedAndOldSavesGetTheUsualOnes()
        {
            var session = Player(60);
            session.Combat.Specials.Choose("ranged", false, 0, SpecialAttacks.Find("smoke_step"));
            session.Combat.Specials.Choose("ranged", false, 1, null);
            var first = session.ToSaveData(DateTime.UtcNow);
            var again = GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(first)), Database());
            Assert.AreEqual("smoke_step", again.Combat.Specials.For("ranged", true).first.Id);
            Assert.IsNull(again.Combat.Specials.For("ranged", true).second);
            CollectionAssert.AreEqual(first.specialPicks, again.ToSaveData(DateTime.UtcNow).specialPicks);

            first.specialPicks = null;
            var old = GameSession.FromSave(0, first, Database());
            Assert.IsFalse(old.Combat.Specials.IsChosen("ranged", false));
            first.specialPicks = new() { "", "ranged", "ranged:aimed_shot,aimed_shot", "nonsense:a,b", "melee:aimed_shot,gone" };
            var odd = GameSession.FromSave(0, first, Database()).Combat.Specials;
            Assert.IsNull(odd.For("ranged", false).second);
            Assert.IsNull(odd.For("melee", false).first);
        }

        [Test]
        public void ASecondSetIsOnlyForDungeonsRaidsAndTheTower()
        {
            var loadout = Player(90).Combat.Specials;
            loadout.Choose("magic", false, 0, SpecialAttacks.Find("firebrand"));
            loadout.HasSecondSet = true;
            Assert.IsFalse(loadout.IsChosen("magic", true));
            loadout.Choose("magic", true, 0, SpecialAttacks.Find("banishing_light"));
            Assert.AreEqual("firebrand", loadout.For("magic", false).first.Id);
            Assert.AreEqual("banishing_light", loadout.For("magic", true).first.Id);
        }

        /// <summary>The pair the game picks adds 8 to 18 percent to the enemies beaten, in real play, at every level.</summary>
        [Test] public void TheyAddAboutATenthToTheDamage() => Cases.Run(this);
        private void TheyAddAboutATenthToTheDamage([Values("melee", "ranged", "magic")] string style, [Values(8, 40, 75, 99)] int level)
        {
            var db = Database();
            double Damage(bool with)
            {
                UnityEngine.Random.InitState(3);
                var session = Player(level);
                if (!with) { session.Combat.Specials.Choose(style, false, 0, null); session.Combat.Specials.Choose(style, false, 1, null); }
                var boss = RaidCatalog.Bosses[0];
                var me = new RaidFighter(session, db, boss, 1, style, new System.Random(5));
                var foe = boss.Foe(0, level);
                for (double t = 0; t < 7200; t += .25) me.Tick(.25f, new RaidMoment(foe, 1, .1));
                return me.Damage;
            }
            Assert.That(Damage(true) / Damage(false), Is.InRange(1.08, 1.18));
        }

        [Test]
        public void TheHostAllowsForThem()
        {
            foreach (string style in RaidFighter.Styles)
                foreach (var a in SpecialAttacks.Of(style))
                    foreach (var b in SpecialAttacks.Of(style))
                        if (a != b) Assert.LessOrEqual(1 + a.Share(true) + b.Share(true), CombatManager.MostWithSpecials + 1e-9);
            Assert.LessOrEqual(CombatManager.MostWithSpecials, 1.25, "no pair is far better than the others");
        }

        /// <summary>Every attack, fought with live and while the game is closed: the same enemies, the same health lost.</summary>
        [Test] public void EveryAttackWorksTheSameWhileAway() => Cases.Run(this);
        private void EveryAttackWorksTheSameWhileAway([Values("melee", "ranged", "magic")] string style)
        {
            var db = Database();
            var own = SpecialAttacks.Of(style);
            for (int i = 0; i < own.Count; i += 2)
            {
                (double kills, double hurt) Play(bool away)
                {
                    UnityEngine.Random.InitState(i);
                    var session = Player(92);
                    session.Combat.Specials.Choose(style, false, 0, own[i]);
                    session.Combat.Specials.Choose(style, false, 1, own[i + 1]);
                    var (area, enemy) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && x.e.Level <= 80).OrderByDescending(x => x.e.Level).First();
                    Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
                    int kills = 0;
                    session.Combat.EnemyDefeated += _ => kills++;
                    long before = session.Combat.DamageTaken;
                    for (int t = 0; t < 4 * 3600; t += 600)
                    {
                        if (away) session.Combat.SimulateAway(600);
                        else for (double s = 0; s < 600; s += .25) session.Combat.Tick(.25f);
                        foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(92));
                    }
                    return (kills, session.Combat.DamageTaken - before);
                }
                var live = Play(false);
                var gone = Play(true);
                Assert.That(gone.kills, Is.EqualTo(live.kills).Within(3).Percent, $"{own[i].Id} and {own[i + 1].Id}");
                Assert.That(gone.hurt, Is.EqualTo(live.hurt).Within(Math.Max(8 * live.kills / 100, live.hurt * .08)), $"{own[i].Id} and {own[i + 1].Id}");
            }
        }
    }
}
