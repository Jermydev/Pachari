using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The best XP comes from enemies around the own level. An old enemy is there for its loot: quick, safe, with all of its gold, but with little XP.</summary>
    public sealed class BestEnemyTests
    {
        private static readonly string[] Styles = { "melee", "ranged", "magic" };
        private SkillDatabase database;

        [OneTimeSetUp]
        public void Open() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        /// <summary>The XP an hour of every enemy of the lands that this fighter can hold all night, with the arrows or runes that are right for it.</summary>
        private List<(int level, double xp)> Hours(GameSession session, string style)
        {
            var best = new Dictionary<string, (int level, double xp)>();
            foreach (var type in style == "melee" ? new[] { default(CombatDamageType) } : DamageTypes.Of(style).ToArray())
            {
                if (style != "melee") session.Combat.TakeType(type);
                foreach (var hour in FightClimb.Fights(database, session, style, true, 99))
                    if (!best.TryGetValue(hour.Name, out var had) || had.xp < hour.Xp) best[hour.Name] = (hour.EnemyLevel, hour.Xp);
            }
            return best.Values.ToList();
        }

        [Test] public void TheBestXpIsNearTheOwnLevel() => Cases.Run(this);
        private void TheBestXpIsNearTheOwnLevel([ValueSource(nameof(Styles))] string style, [Values("made", "chest")] string weapon)
        {
            for (int level = 10; level <= 99; level += 4)
            {
                var session = FightClimb.Fighter(database, level, level * 9 / 10);
                if (weapon == "chest")
                {
                    var won = database.Dungeons.SelectMany(d => d.ChestDrops).Select(d => d.Item).Where(i => i != null && i.EquipmentSkillId == style && i.EquipmentSlot == EquipmentSlot.Tool && i.RequiredSkillLevel <= level)
                        .OrderByDescending(GearPath.Worth).FirstOrDefault();
                    if (won != null && GearPath.Worth(won) > GearPath.Worth(database.FindItem(session.Equipment.GetItemId(style, EquipmentSlot.Tool)))) { session.Equipment.Unequip(style, EquipmentSlot.Tool, session.Inventory); session.Equipment.Restore(style, EquipmentSlot.Tool, won.Id, database, 99); }
                }
                var hours = Hours(session, style);
                double best = hours.Max(h => h.xp);
                double Below(int levels) => hours.Where(h => level - h.level >= levels).Select(h => h.xp).DefaultIfEmpty(0).Max() / best;
                Assert.LessOrEqual(level - hours.First(h => h.xp == best).level, 7, $"{style} {level}: the best is near");
                Assert.Less(Below(10), .8, $"{style} {level}: ten levels below");
                Assert.Less(Below(20), .2, $"{style} {level}: twenty levels below");
            }
        }

        [Test]
        public void OnlyTheXpFallsWithTheLevel()
        {
            Assert.AreEqual(1, FightPay.XpLeft(50, 60));
            Assert.AreEqual(1, FightPay.XpLeft(50, 45), "five levels below: all of it");
            Assert.AreEqual(.65, FightPay.XpLeft(50, 40), 1e-9);
            Assert.AreEqual(.1, FightPay.XpLeft(50, 30), 1e-9);
            Assert.AreEqual(FightPay.LeastXp, FightPay.XpLeft(99, 1), 1e-9, "never nothing");
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(x => x.e.Id == "echo_bat");
            (double xp, double defence, double gold) Win(int level)
            {
                var session = FightClimb.Fighter(database, level, level).WithoutPetLuck();
                Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
                bool won = false;
                session.Combat.EnemyDefeated += _ => won = true;
                (long xp, long defence, long gold) before = (session.Skills.GetXp("melee"), session.Skills.GetXp("defence"), session.Gold);
                for (int i = 0; i < 20000 && !won; i++) session.Combat.Tick(.1f);
                Assert.IsTrue(won);
                return (session.Skills.GetXp("melee") - before.xp, session.Skills.GetXp("defence") - before.defence, session.Gold - before.gold);
            }
            var near = Win(24);
            var far = Win(60);
            Assert.AreEqual(near.xp * .1, far.xp, near.xp * .03 + 1);
            Assert.Less(far.defence, near.defence * .3);
            Assert.GreaterOrEqual(far.gold, near.gold, "the gold stays");
        }

        [Test]
        public void ADungeonCountsAsAWholeAndRaidsPayAll()
        {
            var session = FightClimb.Fighter(database, 90, 90);
            var dungeon = database.Dungeons.First(d => d.Id == "void_citadel"); // for level 75, with enemies from 68 to 85
            foreach (var wave in dungeon.Waves) Assert.AreEqual(FightPay.XpLeft(90, 75), session.Combat.XpLeft(wave.Enemy, "melee"), 1e-9, wave.Enemy.Id);
            foreach (var boss in RaidCatalog.Bosses) Assert.AreEqual(1, session.Combat.XpLeft(boss.Foe(0, 90), "melee"), boss.Id);
        }
    }
}
