using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;
using Random = UnityEngine.Random;

namespace Pachari.Tests
{
    /// <summary>
    /// The boots, legs and helmet of a set can be worn a little before its body (<see cref="ArmourSteps"/>). When a piece can be worn is one thing, how strong
    /// it is another: whoever wears the same pieces has the same fights, the same estimates and the same warnings as before.
    /// </summary>
    public class ArmourStepsTests
    {
        private static readonly EquipmentSlot[] Body = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private SkillDatabase database;

        [SetUp] public void SetUp() { database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset"); database.ClearIndex(); }
        [TearDown] public void TearDown() => ArmourSteps.IsOn = true;

        private IEnumerable<ItemDefinition> Armour => database.AllItems.Where(i => i.EquipmentSkillId == "defence" && ItemDefinition.IsBodyArmour(i.EquipmentSlot));

        [Test]
        public void ThePiecesOfASetCanBeWornOneAfterTheOther()
        {
            var sets = Armour.Where(i => i.GearLevel >= ArmourSteps.FirstSet).GroupBy(i => (i.ArmourStyle, i.GearLevel)).ToList();
            Assert.AreEqual(30, sets.Count, "ten each of metal, leather and cloth");
            foreach (var set in sets)
            {
                int body = set.Key.GearLevel;
                CollectionAssert.AreEqual(new[] { body - 3, body - 2, body - 1, body }, set.Select(i => i.RequiredSkillLevel).OrderBy(l => l), set.Key.ToString());
                Assert.AreEqual((body - 1, body, body - 2, body - 3), (From(EquipmentSlot.Helmet), From(EquipmentSlot.Chest), From(EquipmentSlot.Legs), From(EquipmentSlot.Boots)));
                int From(EquipmentSlot slot) => set.Single(i => i.EquipmentSlot == slot).RequiredSkillLevel;
            }
            var moved = sets.SelectMany(s => s).ToHashSet();
            foreach (var item in database.AllItems.Where(i => i.IsEquipment && !moved.Contains(i))) Assert.AreEqual(item.GearLevel, item.RequiredSkillLevel, item.Id);
            foreach (var item in moved) Assert.LessOrEqual(item.RequiredSkillLevel, item.GearLevel, "nothing comes later");
        }

        /// <summary>Two helmets of a class are as far apart as they were, and so are two pairs of boots.</summary>
        [Test]
        public void PiecesOfOneKindStayFarApart()
        {
            foreach (var kind in Armour.Where(i => i.GearLevel >= ArmourSteps.FirstSet).GroupBy(i => (i.ArmourStyle, i.EquipmentSlot)))
            {
                var levels = kind.Select(i => i.RequiredSkillLevel).OrderBy(l => l).ToList();
                CollectionAssert.AreEqual(new[] { 10, 10, 10, 10, 10, 10, 10, 10, 5 }, levels.Zip(levels.Skip(1), (one, next) => next - one), kind.Key.ToString());
            }
        }

        [Test]
        public void ItsOwnLevelIsEnoughAndOneLessIsNot([Values("melee", "ranged", "magic")] string style)
        {
            var session = GameSession.CreateNew(0, "Steps", DateTime.UtcNow, database).WithoutPetLuck();
            foreach (var piece in Armour.Where(i => i.ArmourStyle == style && i.GearLevel == 60))
            {
                session.Inventory.Set(piece.Id, 1);
                session.Skills.SetXp(style, XpTable.XpForLevel(piece.RequiredSkillLevel - 1));
                Assert.IsFalse(session.Combat.TryEquipItem(style, piece.EquipmentSlot, piece), piece.Id);
                StringAssert.Contains($"level {piece.RequiredSkillLevel}. You are level {piece.RequiredSkillLevel - 1}", session.Combat.LastMessage);
                session.Skills.SetXp(style, XpTable.XpForLevel(piece.RequiredSkillLevel));
                Assert.IsTrue(session.Combat.TryEquipItem(style, piece.EquipmentSlot, piece), session.Combat.LastMessage);
                StringAssert.Contains($"level {piece.RequiredSkillLevel}", ItemCatalog.Describe(piece, database));
            }
        }

        // ---- The same pieces are worth the same ----

        [Test] public void WhoeverWearsTheSameHasTheSameFightsEstimatesAndWarnings() => Cases.Run(this);
        private void WhoeverWearsTheSameHasTheSameFightsEstimatesAndWarnings([Values("melee", "ranged", "magic")] string style, [Values(15, 38, 60, 66, 95)] int level, [Values(0, 1, 3)] int olderSet)
        {
            ArmourSteps.IsOn = false; // what this player could wear before
            var pieces = Body.Select((slot, i) => Armour.Where(p => p.ArmourStyle == style && p.EquipmentSlot == slot && p.RequiredSkillLevel <= level)
                .OrderByDescending(p => p.GearLevel).Skip(olderSet == 3 ? i : olderSet).FirstOrDefault()).Where(p => p != null).ToList();
            var before = Everything(style, level, pieces);
            ArmourSteps.IsOn = true;
            var after = Everything(style, level, pieces);
            Assert.Greater(before.Count, 20);
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i], after[i], string.Join(" ", pieces.Select(p => p.Id)));
            Assert.AreEqual(before.Count, after.Count);
        }

        private static string N(double number) => number.ToString("0.######", CultureInfo.InvariantCulture);

        private List<string> Everything(string style, int level, List<ItemDefinition> pieces)
        {
            var lines = new List<string>();
            var session = GameSession.CreateNew(0, "Steps", new DateTime(2026, 1, 1), database).WithoutPetLuck();
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(level));
            var crafted = database.AllItems.Where(i => i.IsEquipment && i.GearLevel <= level && i.GearRarity == GearRarity.None && database.FindSourceAction(i.Id) is { IsOneOff: false, IsSecret: false }).ToList();
            void Wear(EquipmentSlot slot, ItemDefinition item) => Assert.IsTrue(session.Equipment.Restore(style, slot, item.Id, database, level), item.Id);
            Wear(EquipmentSlot.Tool, crafted.Where(i => i.Fits(style, EquipmentSlot.Tool) && !i.IsCrossbow && !i.IsHeavy() && !i.IsSpear() && !i.IsWand()).OrderByDescending(i => i.CombatPower).ThenBy(i => i.Id, StringComparer.Ordinal).First());
            if (style == "ranged")
            {
                var arrows = crafted.Where(i => i.IsAmmo && !i.IsBoltAmmo).OrderByDescending(i => i.AmmoDamagePercent).First();
                Wear(EquipmentSlot.Ammo, arrows);
                session.Inventory.Set(arrows.Id, 1_000_000);
            }
            foreach (var piece in pieces) Wear(piece.EquipmentSlot, piece);
            var potion = database.HealingItems.Where(i => database.FindSourceAction(i.Id) is { } made && made.Skill.Id == "alchemy" && made.RequiredLevel <= level).OrderByDescending(i => i.HealingAmount).First();
            session.Inventory.Set(potion.Id, 5000);
            Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Potion, potion), session.Combat.LastMessage);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies)) session.Combat.Records[enemy.Id] = 1000;
            foreach (var dungeon in database.Dungeons) session.Combat.Records[dungeon.Id] = 1000;

            var combat = session.Combat;
            lines.Add($"armor {N(combat.ArmourLevel(style))} defense {combat.EquippedGuardFor(style)} block {N(combat.BlockChanceFor(style))} evasion {N(combat.EvasionFor(style))} barrier {N(combat.MaximumBarrierFor(style))}");
            lines.Add($"XP {N(combat.EstimatedXpPerHour(style))} best {combat.BestHeldFight(style).enemy?.Id} tower {combat.FirstCrushingFloor(style)} {combat.NoArmourNote(style)}");
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Level <= level + 3 && e.Level > level - 30))
                lines.Add($"{enemy.Id}: hits for {combat.IncomingDamageFrom(enemy, style)}, crushing {combat.CrushingChance(enemy, style)}, falls {N(combat.FallsPerHour(potion, enemy, style))}, old {combat.IsLostByOldArmour(enemy, style)}, " +
                    $"strong enough {combat.IsStrongEnough(potion, enemy, style)}, wins {combat.WinsBeforeFall(enemy, style)}, needs {string.Join(" ", combat.SuppliesFor(enemy, null, style).Select(Words))}");
            foreach (var dungeon in database.Dungeons.Where(d => d.RecommendedLevel <= level + 3))
            {
                var need = combat.NeedOf(dungeon, style);
                lines.Add($"{dungeon.Id}: {need.CanFinish} {need.Potions} {need.CanFall}, {combat.WhatToBring(dungeon, style)}, crushing {combat.CanBeCrushed(dungeon, style)}, rules "
                    + string.Join(" ", dungeon.Waves.Select(w => w.Enemy == null ? null : BossRules.Of(w.Enemy.Id)).Where(r => r != null).Select(r => combat.IsReadyFor(r, style))));
            }
            var kit = RaidKit.Of(session);
            var sent = kit.Build(database);
            lines.Add($"for a raid: armor {N(sent.ArmourLevel(style))} defense {sent.EquippedGuardFor(style)}");
            foreach (var boss in RaidCatalog.Bosses.Where(r => r.MinimumLevel <= level).Reverse().Take(4))
                lines.Add($"{boss.Id}: falls {N(combat.FallsInGroup(potion, boss, style, 1))}, crushing {combat.CanBeCrushed(boss, style)}, most damage {N(kit.MostDamagePerSecond(database, boss))}");

            // And ten minutes of a real fight with the same luck.
            var luck = Random.state;
            Random.InitState(5);
            var (area, foe) = database.CombatAreas.SelectMany(a => a.Enemies.Select(e => (a, e))).Where(e => e.e.Level <= level && e.a.RequiredLevel <= level && combat.Gate(e.a.Id).Length == 0).OrderByDescending(e => e.e.Level).First();
            Assert.IsTrue(combat.StartAreaCombat(area, foe, style), combat.LastMessage);
            for (int i = 0; i < 2400 && combat.IsActive; i++) combat.Tick(.25f);
            Random.state = luck;
            lines.Add($"fight with {foe.Id}: health {combat.PlayerHealth}, fell {combat.IsDead}, potions {session.Inventory.Count(potion.Id)}, {style} {N(session.Skills.GetXp(style))}, Defense {N(session.Skills.GetXp("defence"))}");
            return lines;
        }

        private static string Words(Supply supply) => string.Join("/", typeof(Supply).GetFields().Select(f => f.GetValue(supply)).Concat(typeof(Supply).GetProperties().Select(p => p.GetValue(supply)))
            .Select(v => v is ItemDefinition item ? item.Id : Convert.ToString(v, CultureInfo.InvariantCulture)));

        [Test]
        public void SetsWorthAndPricesStay()
        {
            List<string> All() => ItemSetCatalog.Build(database).Select(s => $"{s.Id} {s.Name} {s.Level} {s.GoldReward} {string.Join(",", s.Pieces)}")
                .Concat(Armour.OrderBy(i => i.Id, StringComparer.Ordinal).Select(i => $"{i.Id} {N(SkillGear.Worth(i))} {N(GearPath.Worth(i))} {N(ClassDefence.BlockOf(i))} {N(ClassDefence.EvasionOf(i))} {N(ClassDefence.BarrierOf(i))} {SmithingArmourSet.ForPiece(i.Id)?.Name}")).ToList();
            var after = All();
            ArmourSteps.IsOn = false;
            CollectionAssert.AreEqual(All(), after);
            CollectionAssert.IsSubsetOf(new[] { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 }.Select(l => $"armour.{l}"), ItemSetCatalog.Build(database).Select(s => s.Id), "the names saves know them by");
        }

        /// <summary>From the set of 50 on a whole set gives a bonus that the first pieces of the next one do not make up for. The advice never breaks it, and neither do the fighters of the tests.</summary>
        [Test]
        public void NobodyIsToldToBreakASetForTheFirstPiecesOfTheNext([Values("melee", "ranged", "magic")] string style)
        {
            foreach (int body in new[] { 80, 90, 95 })
                for (int level = body - 3; level <= body; level++)
                {
                    var session = RaidSimulation.Crafted(database, level);
                    var worn = Body.Select(slot => database.FindItem(session.Equipment.GetItemId(style, slot))).ToList();
                    int set = level == body ? body : worn.Min(p => p.GearLevel);
                    Assert.IsTrue(worn.All(p => p.GearLevel == set), $"{level}: {string.Join(" ", worn.Select(p => p.Id))}");
                    if (level == body) continue;
                    foreach (var piece in Armour.Where(i => i.ArmourStyle == style && i.GearLevel == body && i.RequiredSkillLevel <= level)) session.Inventory.Set(piece.Id, 1);
                    Assert.IsFalse(GearPath.For(session, database, style).Any(p => p.Step == GearStep.Wear && ItemDefinition.IsBodyArmour(p.Slot)), $"{style} {level}");
                }
        }

        /// <summary>The rule of the Winter King names a set and no level, because the four pieces of one have four levels now.</summary>
        [Test]
        public void ARuleForArmorNamesASet()
        {
            foreach (string style in new[] { "melee", "ranged", "magic" })
                foreach (int level in new[] { 40, 50, 60, 70, 80, 90, 95 })
                {
                    var set = SmithingArmourSet.At(style, level);
                    Assert.AreEqual(style, set.Style);
                    foreach (string id in set.Pieces) Assert.AreEqual(level, database.FindItem(id).GearLevel, id);
                }
            Assert.IsNull(SmithingArmourSet.At("melee", 30));
            var rule = BossRules.Of("winter_king");
            Assert.AreEqual($"3 pieces of {SmithingArmourSet.ForPiece("bloodstone_boots").Name} armor or better", rule.Help("melee"));
            Assert.AreEqual($"3 pieces of {SmithingArmourSet.ForPiece("eagle_leather_boots").Name} armor or better", rule.Help("ranged"));
            Assert.AreEqual($"3 pieces of {SmithingArmourSet.ForPiece("stormweave_cloth_shoes").Name} armor or better", rule.Help("magic"));
        }
    }
}
