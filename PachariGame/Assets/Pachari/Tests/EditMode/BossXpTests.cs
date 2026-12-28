using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Gear, set, charm, companion, Mastery, town and relics add as much XP in raids, at the giant and in the tower as in the lands. Only a surge stays outside: it is one player's luck.</summary>
    public class BossXpTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private SkillDatabase database;
        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }

        private GameSession Player(string style, int level = 90)
        {
            var session = RaidSimulation.Crafted(database, level).WithoutPetLuck();
            session.Companions.Add(CompanionCatalog.All.First(c => c.SkillId == style));
            session.Combat.SetStance(style, Stance.Attack);
            return session;
        }

        /// <summary>What a win in the lands really pays more than the enemy is worth, in percent. For Defense the list of its bonuses: the lands pay it for every blow too, so a win alone does not show them.</summary>
        private (double weapon, double guard) InTheLands(string style, int level = 90)
        {
            var session = Player(style, level);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Note(dungeon.Id);
            session.Combat.Note("summit_map");
            var (area, foe) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => !x.e.IsBoss && x.e.Level <= level - 20).OrderByDescending(x => x.e.Level).First();
            Assert.IsTrue(session.Combat.StartAreaCombat(area, foe, style), session.Combat.LastMessage);
            bool won = false;
            session.Combat.EnemyDefeated += _ => won = true;
            long weapon = session.Skills.GetXp(style);
            for (int i = 0; i < 20000 && !won; i++) session.Combat.Tick(.1f);
            Assert.IsTrue(won);
            double plain = GuardRules.Shared(Stance.Attack, foe.ExperienceReward).weapon;
            int guard = session.Equipment.SkillXpBonusPercent("defence", database) + (session.Combat.SetFor(style)?.XpPercent ?? 0) + session.ExtraXpBonusPercent("defence");
            if (style != "melee") guard -= database.FindItem(session.Equipment.GetItemId("defence", EquipmentSlot.Tool))?.SkillXpBonusPercent ?? 0; // only a knight carries it
            return (100 * ((session.Skills.GetXp(style) - weapon) / plain - 1), guard);
        }

        private RaidFighter Fight(GameSession session, RaidBoss boss, string style, double seconds = 200)
        {
            var me = new RaidFighter(session, database, boss, 1, style, new System.Random(5));
            for (double t = 0; t < seconds; t += .25) me.Tick(.25f, new RaidMoment(boss.Foe(0, session.Skills.GetLevel(style)), 1, 0));
            Assert.Greater(me.DamageWith(style), 0);
            return me;
        }

        private static long Of(RaidResult result, string skill) => result.Xp.Single(x => x.skillId == skill).xp;

        [Test] public void ARaidPaysTheSameBonusAsTheLands() => Cases.Run(this);
        private void ARaidPaysTheSameBonusAsTheLands([ValueSource(nameof(Styles))] string style)
        {
            var boss = RaidCatalog.Find("nightmaw");
            var me = Fight(Player(style), boss, style);
            RaidResult Paid(Func<string, double> bonus)
            {
                var result = new RaidResult { Boss = boss, Won = true };
                RaidRewards.Roll(result, 1, 90, me.DamageWith, database, new System.Random(3), me.PartStanding, bonus);
                return result;
            }
            var (plain, paid) = (Paid(null), Paid(me.XpBonusWith));
            var (weapon, guard) = InTheLands(style);
            Assert.Greater(weapon, 10, "gear, charm and companion together");
            Assert.That(100.0 * Of(paid, style) / Of(plain, style) - 100, Is.EqualTo(weapon).Within(.2));
            Assert.That(100.0 * Of(paid, "defence") / Of(plain, "defence") - 100, Is.EqualTo(guard).Within(.2));
            Assert.AreEqual(plain.Gold, paid.Gold);
        }

        [Test] public void TheTowerPaysTheSameBonusAsTheLands() => Cases.Run(this);
        private void TheTowerPaysTheSameBonusAsTheLands([ValueSource(nameof(Styles))] string style)
        {
            var session = Player(style);
            session.Tower.Clock = new TowerSimulation.Clock();
            session.Tower.Mark = new ClockMark();
            session.Tower.UseStyle(style);
            Assert.IsTrue(session.Tower.Enter(), session.Tower.WhyNot());
            double worth = session.Tower.Floor.Health * TowerCatalog.BestArea(database, 90).xp * TowerCatalog.PayShare;
            long weapon = session.Skills.GetXp(style), guard = session.Skills.GetXp("defence");
            for (int i = 0; i < 20000 && session.Tower.IsRunning && session.Tower.Floor.Number < 2; i++) session.Tower.Tick(.25f);
            Assert.AreEqual(2, session.Tower.Floor.Number);
            var (plain, plainGuard) = GuardRules.Shared(Stance.Attack, worth);
            var lands = InTheLands(style);
            Assert.That(100 * ((session.Skills.GetXp(style) - weapon) / plain - 1), Is.EqualTo(lands.weapon).Within(.2));
            Assert.That(100 * ((session.Skills.GetXp("defence") - guard) / plainGuard - 1), Is.EqualTo(lands.guard).Within(.2));
        }

        [Test] public void TheGiantPaysTheSameBonusAsTheLands() => Cases.Run(this);
        private void TheGiantPaysTheSameBonusAsTheLands([ValueSource(nameof(Styles))] string style)
        {
            var session = Player(style);
            typeof(Raids).GetProperty(nameof(Raids.Fighter)).SetValue(session.Raids, new RaidFighter(session, database, RaidCatalog.Giant, 1, style, new System.Random(5)));
            const double damage = 200_000;
            long weapon = session.Skills.GetXp(style), guard = session.Skills.GetXp("defence");
            typeof(Raids).GetMethod("GiantHit", Hidden).Invoke(session.Raids, new object[] { damage });
            var (plain, plainGuard) = GuardRules.Shared(Stance.Attack, damage * RaidRewards.GiantXpPerDamage(database, 90));
            var lands = InTheLands(style);
            Assert.That(100 * ((session.Skills.GetXp(style) - weapon) / plain - 1), Is.EqualTo(lands.weapon).Within(.2));
            Assert.That(100 * ((session.Skills.GetXp("defence") - guard) / plainGuard - 1), Is.EqualTo(lands.guard).Within(.2));
        }

        [Test]
        public void ASurgeDoesNotCountThere()
        {
            var session = Player("melee");
            int before = session.Combat.XpBonusElsewhere("melee", "melee"), all = session.ExtraXpBonusPercent("melee");
            typeof(SkillEventManager).GetProperty(nameof(SkillEventManager.Current)).SetValue(session.SkillEvents, new ActiveSkillEvent("melee", 300, 300, 40, 40, 40));
            Assert.AreEqual(all + 40, session.ExtraXpBonusPercent("melee"), "in the lands it does");
            Assert.AreEqual(before, session.Combat.XpBonusElsewhere("melee", "melee"));
        }

        /// <summary>Gear with more XP that is put on for the last blow alone brings almost nothing: each hit counts with what was worn then.</summary>
        [Test]
        public void EachHitCountsWithTheBonusOfItsMoment()
        {
            var session = Player("melee");
            var boss = RaidCatalog.Find("nightmaw");
            var me = Fight(session, boss, "melee", 100);
            double worn = me.XpBonusWith("melee");
            Assert.That(worn, Is.EqualTo(session.Combat.XpBonusElsewhere("melee", "melee")).Within(.001));
            session.Equipment.DestroyEquipped("combat", EquipmentSlot.Charm);
            int without = session.Combat.XpBonusElsewhere("melee", "melee");
            Assert.Less(without, worn);
            for (double t = 0; t < 100; t += .25) me.Tick(.25f, new RaidMoment(boss.Foe(0, 90), 1, 0));
            Assert.That(me.XpBonusWith("melee"), Is.InRange(without + .2 * (worn - without), worn - .2 * (worn - without)));
        }

        [Test] public void TheRaidPagePromisesWhatIsPaid() => Cases.Run(this);
        private void TheRaidPagePromisesWhatIsPaid([Values(0, 1, 2, 3, 4, 5)] int index)
        {
            var boss = RaidCatalog.Bosses[index];
            var result = new RaidResult { Boss = boss, Won = true };
            RaidRewards.Roll(result, 1, boss.Level, s => s == "magic" ? 1 : 0, database, new System.Random(1), null, s => s == "defence" ? 7 : 23);
            string text = Pachari.UI.RaidView.WinText(boss, boss.Level, Stance.Attack, 23, 7);
            long weapon = Of(result, "magic"), guard = Of(result, "defence");
            if (weapon < 1_000_000) StringAssert.Contains($"{weapon:N0} combat XP", text);
            if (guard < 1_000_000) StringAssert.Contains($"{guard:N0} Defense XP", text);
            Assert.Greater(weapon, boss.Xp * 1.2);
        }
    }
}
