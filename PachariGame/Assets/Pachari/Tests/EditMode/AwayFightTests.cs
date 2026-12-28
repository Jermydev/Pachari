using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// 48 hours away are a hundred thousand blows, so what is worn is kept between them and not looked up each time. Nothing may come out differently for it.
    /// </summary>
    public class AwayFightTests
    {
        private const BindingFlags Inside = BindingFlags.Instance | BindingFlags.NonPublic;

        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        private static GameSession Fighter(SkillDatabase db)
        {
            var session = RaidSimulation.Crafted(db, 99).WithoutPetLuck();
            foreach (var id in db.CombatAreas.Select(a => a.Id).Concat(db.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id)).Concat(db.Dungeons.Select(d => d.Id)))
                session.Combat.Records[id] = 1000;
            session.Combat.Note("summit_map");
            return session;
        }

        private static string Away(string style, bool strong, double hours, int seed, bool forgets)
        {
            var db = Database();
            UnityEngine.Random.InitState(seed);
            var session = Fighter(db);
            var combat = session.Combat;
            var (area, enemy) = db.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(x => x.e.IsBoss == strong)
                .OrderBy(x => strong ? -x.e.Level : x.e.Level).First();
            Assert.IsTrue(combat.StartAreaCombat(area, enemy, style), combat.LastMessage);
            if (forgets)
            {
                var forget = typeof(EquipmentLoadout).GetMethod("InvalidateBonuses", Inside);
                combat.Hit += _ => forget.Invoke(session.Equipment, null);
                combat.DefenceTrained += () => forget.Invoke(session.Equipment, null);
            }
            UnityEngine.Random.InitState(seed);
            var report = combat.SimulateAway(hours * 3600);
            string loot = string.Join(", ", report.Loot.Select(l => l.ToString()));
            string potions = string.Join(", ", report.PotionsUsed.Select(p => $"{p.quantity} {p.item.Id}"));
            return $"{report.Kills} kills, {report.Gold} gold, {report.StyleXp} and {report.DefenceXp} XP, {report.Golden} golden, {report.Stop} after {report.SecondsFought} s, " +
                   $"arrows {string.Join(", ", report.AmmoUsed.Select(a => $"{a.quantity} {a.item.Id}"))}, potions {potions}, loot {loot}, health {combat.PlayerHealth}, damage {combat.DamageTaken}, dice {UnityEngine.Random.Range(0, 1000000)}";
        }

        [Test] public void WhatIsKeptBetweenBlowsChangesNothing() => Cases.Run(this);
        private void WhatIsKeptBetweenBlowsChangesNothing(
            [Values("melee", "ranged", "magic")] string style, [Values] bool strong, [Values(1 / 6.0, 8)] double hours)
        {
            for (int seed = 1; seed <= 3; seed++)
                Assert.AreEqual(Away(style, strong, hours, seed, true), Away(style, strong, hours, seed, false), $"dice {seed}");
        }

        [Test] public void TwoDaysAwayToo() => Cases.Run(this);
        private void TwoDaysAwayToo([Values("melee", "ranged", "magic")] string style) =>
            Assert.AreEqual(Away(style, true, 48, 7, true), Away(style, true, 48, 7, false));

        /// <summary>Gear that is changed in the middle of a fight counts from the next blow.</summary>
        [Test]
        public void NewGearCountsAtOnce()
        {
            var db = Database();
            var session = Fighter(db);
            var worn = typeof(CombatManager).GetMethod("WornNow", Inside);
            var owners = new[] { "melee", "ranged", "magic", "defence", "combat", "mining", null };
            var slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
            void AllAreRight(string when)
            {
                foreach (string owner in owners)
                    foreach (var slot in slots)
                        Assert.AreSame(db.FindItem(session.Equipment.GetItemId(owner, slot)), worn.Invoke(session.Combat, new object[] { owner, slot }), $"{owner} {slot} {when}");
            }
            AllAreRight("at first");
            int changed = 0;
            foreach (string owner in owners.Where(o => o != null))
                foreach (var slot in slots)
                {
                    string before = session.Equipment.GetItemId(owner, slot);
                    if (before == null || !session.Equipment.Unequip(owner, slot, session.Inventory)) continue;
                    AllAreRight($"without {before}");
                    session.Equipment.TryEquip(owner, slot, db.FindItem(before), session.Inventory, 99);
                    AllAreRight($"with {before} again");
                    changed++;
                }
            Assert.Greater(changed, 10);
        }

        /// <summary>The quests that a win can count for are a list of their own. None may be missing in it.</summary>
        [Test]
        public void NoQuestThatCountsWinsIsLeftOut()
        {
            const BindingFlags shared = BindingFlags.Static | BindingFlags.NonPublic;
            var all = (IReadOnlyList<QuestDefinition>)typeof(QuestJournal).GetField("QuestDefinitions", shared).GetValue(null);
            var kept = (QuestDefinition[])typeof(QuestJournal).GetProperty("WinQuests", shared).GetValue(null);
            CollectionAssert.AreEqual(all.Where(q => q.Objective == QuestObjectiveKind.EnemyDefeats || q.Parts.Any(p => p.Kind == QuestPartKind.Defeat)), kept);
            CollectionAssert.IsNotEmpty(kept);
        }
    }
}
