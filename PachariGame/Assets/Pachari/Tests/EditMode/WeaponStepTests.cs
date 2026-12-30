using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Weapons from chests and crafted ones take turns: whichever comes next is the better one, so neither the workshop nor the dungeons are for nothing.</summary>
    public sealed class WeaponStepTests
    {
        private static readonly (string name, string[] crafted, Func<ItemDefinition, bool> fits)[] Kinds =
        {
            ("one hand", new[] { "sword" }, i => i.IsKnightsWeapon() && !i.IsHeavy() && !i.IsSpear()),
            ("both hands", new[] { "sword" }, i => i.IsHeavy()),
            ("spear", new[] { "spear" }, i => i.IsSpear()),
            ("bow", new[] { "bow" }, i => i.EquipmentSkillId == "ranged" && !i.IsCrossbow),
            ("crossbow", new[] { "crossbow" }, i => i.IsCrossbow),
            ("staff", new[] { "staff" }, i => i.IsStaff()),
            ("wand", new[] { "staff" }, i => i.IsWand()),
        };

        private SkillDatabase database;

        [OneTimeSetUp]
        public void Open() => database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");

        // Elite weapons are refined from a won one: for whoever has the luck and the ore, above the row.
        private List<ItemDefinition> Weapons(Func<ItemDefinition, bool> fits) => database.AllItems.Where(i => i != null && i.EquipmentSlot == EquipmentSlot.Tool && i.CombatPower > 0
            && !i.Id.StartsWith("elite_") && fits(i)).OrderBy(i => i.RequiredSkillLevel).ToList();
        private bool IsMade(ItemDefinition item) => database.FindSourceAction(item.Id) != null;
        private static bool IsFromRaid(ItemDefinition item) => RaidCatalog.ForGear(item.Id) != null;

        [Test]
        public void CraftedWeaponsAreAsTheTableSays()
        {
            int count = 0;
            foreach (var (name, crafted, fits) in Kinds)
                foreach (var weapon in Weapons(fits).Where(IsMade))
                {
                    var step = WeaponSteps.Of(crafted[0], weapon.RequiredSkillLevel);
                    Assert.AreEqual((step.level, step.power, step.speed), (weapon.RequiredSkillLevel, weapon.CombatPower, weapon.ActionSpeedBonusPercent), $"{name}: {weapon.Id}");
                    count++;
                }
            Assert.AreEqual(87, count);
        }

        [Test]
        public void TheNextWeaponIsAlwaysTheBetterOne()
        {
            foreach (var (name, _, fits) in Kinds)
            {
                var all = Weapons(fits);
                foreach (var weapon in all)
                    foreach (var before in all.Where(b => b != weapon && b.RequiredSkillLevel <= weapon.RequiredSkillLevel))
                    {
                        // A raid weapon may stay the best for a while. At the same level the won one is the better one, and two won ones may be alike.
                        if (IsFromRaid(before) && !IsFromRaid(weapon)) continue;
                        if (before.RequiredSkillLevel == weapon.RequiredSkillLevel && (IsMade(weapon) || !IsMade(before))) continue;
                        // With the same strength the quicker one is the better one.
                        Assert.Greater(weapon.CombatPower + weapon.ActionSpeedBonusPercent * .1, before.CombatPower + before.ActionSpeedBonusPercent * .1, $"{name}: {weapon.Id} ({weapon.RequiredSkillLevel}) after {before.Id} ({before.RequiredSkillLevel})");
                    }
            }
        }
    }
}
