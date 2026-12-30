using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>The best XP comes from enemies around the own level. An enemy pays the same XP to everybody, so an old one is there for its loot: quick and
    /// safe, but its XP was made for its own level.</summary>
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
        private void TheBestXpIsNearTheOwnLevel([ValueSource(nameof(Styles))] string style, [Values("made", "chest", "raid")] string weapon)
        {
            for (int level = 10; level <= 99; level += 4)
            {
                var session = FightClimb.Fighter(database, level, level * 9 / 10);
                if (weapon != "made")
                {
                    var won = (weapon == "raid" ? RaidCatalog.Bosses.SelectMany(b => b.GearIds).Select(database.FindItem) : database.Dungeons.SelectMany(d => d.ChestDrops).Select(d => d.Item)).Where(i => i != null && i.EquipmentSkillId == style && i.EquipmentSlot == EquipmentSlot.Tool && i.RequiredSkillLevel <= level)
                        .OrderByDescending(GearPath.Worth).FirstOrDefault();
                    if (won != null && GearPath.Worth(won) > GearPath.Worth(database.FindItem(session.Equipment.GetItemId(style, EquipmentSlot.Tool)))) { session.Equipment.Unequip(style, EquipmentSlot.Tool, session.Inventory); session.Equipment.Restore(style, EquipmentSlot.Tool, won.Id, database, 99); }
                }
                var hours = Hours(session, style);
                double best = hours.Max(h => h.xp);
                double Below(int levels) => hours.Where(h => level - h.level >= levels).Select(h => h.xp).DefaultIfEmpty(0).Max() / best;
                Assert.LessOrEqual(level - hours.First(h => h.xp == best).level, weapon == "raid" || level < 20 ? 10 : 8, $"{style} {level}: the best is near");
                Assert.Less(Below(20), .97, $"{style} {level}: twenty levels below");
                Assert.Less(Below(30), .85, $"{style} {level}: thirty levels below");
            }
        }

        /// <summary>An enemy pays the same XP whatever the level of the fighter is.</summary>
        [Test]
        public void AnEnemyPaysTheSameXpAtEveryLevel()
        {
            var (area, enemy) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).First(x => x.e.Id == "echo_bat");
            foreach (string style in Styles)
                foreach (int level in new[] { 24, 60, 90 })
                {
                    var session = FightClimb.Fighter(database, level, level).WithoutPetLuck();
                    Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, style), session.Combat.LastMessage);
                    bool won = false;
                    session.Combat.EnemyDefeated += _ => won = true;
                    long before = session.Skills.GetXp(style);
                    for (int i = 0; i < 20000 && !won; i++) session.Combat.Tick(.1f);
                    Assert.IsTrue(won);
                    int plain = enemy.ExperienceReward * GuardRules.StyleXpPercent(session.Combat.StanceOf(style)) / 100;
                    Assert.AreEqual(plain * (1 + session.ExtraXpBonusPercent(style) / 100.0), session.Skills.GetXp(style) - before, .51, $"{style} {level}");
                }
        }
    }
}
