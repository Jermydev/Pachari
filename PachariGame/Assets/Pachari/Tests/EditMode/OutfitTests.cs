using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Armour is judged as a whole, with the bonus a set gives when all four pieces are on.</summary>
    public class OutfitTests
    {
        private static readonly EquipmentSlot[] Armour = { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private static readonly string[] Styles = RaidFighter.Styles;
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        // The armour a crafter makes for this level, in the order of the slots.
        private ItemDefinition[] SetOf(string style, int level)
        {
            var crafted = RaidSimulation.Crafted(database, level, 0);
            return Armour.Select(slot => database.FindItem(crafted.Equipment.GetItemId(style, slot))).ToArray();
        }

        // A fighter in crafted armour with an empty bank.
        private GameSession Fighter(int level, int defence, int older)
        {
            var session = FightClimb.Fighter(database, level, defence, older);
            foreach (string id in session.Inventory.Slots.ToList()) session.Inventory.Set(id, 0);
            return session;
        }

        private List<GearSwap> Better(GameSession session, string style) => BetterGear.For(session, database, database.Get(style));

        [Test] public void ANewSetWaitsUntilItIsWorthMoreThanTheWholeOldOne() => Cases.Run(this);
        private void ANewSetWaitsUntilItIsWorthMoreThanTheWholeOldOne([ValueSource(nameof(Styles))] string style)
        {
            var session = Fighter(99, 95, 1); // all of the set of level 90
            var old = session.Combat.SetFor(style);
            Assert.IsNotNull(old);
            var next = SetOf(style, 95);
            session.Inventory.Add(next[0].Id, 1);
            Assert.IsEmpty(Better(session, style), $"one {next[0].DisplayName} breaks the {old.Name} set");
            Assert.IsFalse(GearPath.For(session, database, style).Any(p => p.Step == GearStep.Wear || p.Next == next[0]), "it is not asked for a second time");
            string UseOf(ItemDefinition item) => ItemRoutes.Uses(session, database, item).First(r => r.Text.StartsWith("Wear it")).Note;
            Assert.AreEqual($"your {old.Name} set is better until you have more pieces", UseOf(next[0]));

            for (int i = 1; i < 4; i++) session.Inventory.Add(next[i].Id, 1);
            Assert.AreEqual($"{next[0].WearStyleName} level {next[0].RequiredSkillLevel}", UseOf(next[0]));
            var swaps = Better(session, style);
            CollectionAssert.AreEqual(next, swaps.Select(s => s.New), "all four together");
            string name = SmithingArmourSet.ForPiece(next[0].Id).Name;
            foreach (var swap in swaps)
            {
                StringAssert.StartsWith($"{name} set: ", swap.Set);
                Assert.IsTrue(swap.Lost.Any(l => l.StartsWith($"your {old.Name} set")), swap.New.Id);
            }
            Assert.AreEqual(4, BetterGear.Wear(session, swaps));
            Assert.AreEqual(name, session.Combat.SetFor(style).Name);
            Assert.IsEmpty(Better(session, style), "the old one is not called better afterwards");
        }

        [Test]
        public void TheSetStandsInASentenceOfItsOwnWithOneFullStop()
        {
            var find = database.AllItems.First(i => i != null && i.GearPerks.Count > 0);
            var swap = new GearSwap { Slot = find.EquipmentSlot, New = find, Lost = new List<string>(), Set = "Heart of the Forest set: 5 of 5 worn" };
            string text = Pachari.UI.MainScreenController.ChangeText(swap);
            StringAssert.EndsWith(". Heart of the Forest set: 5 of 5 worn with all of these", text);
            StringAssert.DoesNotContain("..", text);
        }

        /// <summary>Whatever lies in the bank: what is put on never makes the fighter worse, and then nothing is better any more.</summary>
        [Test] public void PuttingOnAllBetterGearNeverMakesAFighterWorse() => Cases.Run(this);
        private void PuttingOnAllBetterGearNeverMakesAFighterWorse([ValueSource(nameof(Styles))] string style)
        {
            var dice = new System.Random(7);
            for (int round = 0; round < 60; round++)
            {
                int level = dice.Next(10, 100);
                var session = FightClimb.Fighter(database, level, level, dice.Next(0, 4));
                var pieces = database.AllItems.Where(i => i != null && i.IsEquipment && ItemDefinition.IsBodyArmour(i.EquipmentSlot) && i.Fits(style, i.EquipmentSlot) && i.RequiredSkillLevel <= level).ToList();
                foreach (var piece in pieces) if (dice.Next(3) == 0) session.Inventory.Set(piece.Id, 1);
                ItemDefinition[] Worn() => Armour.Select(slot => database.FindItem(session.Equipment.GetItemId(style, slot))).ToArray();
                var before = Worn();
                BetterGear.Wear(session, Better(session, style));
                var after = Worn();
                string where = $"level {level}: {string.Join(", ", before.Select(i => i?.Id))} to {string.Join(", ", after.Select(i => i?.Id))}";
                Assert.GreaterOrEqual(session.Combat.OutfitWorth(style, after), session.Combat.OutfitWorth(style, before), where);
                Assert.IsEmpty(Better(session, style), where);
            }
        }

        [Test] public void EveryWholeSetIsWorthMoreThanTheOneBefore() => Cases.Run(this);
        private void EveryWholeSetIsWorthMoreThanTheOneBefore([ValueSource(nameof(Styles))] string style)
        {
            var combat = FightClimb.Fighter(database, 99, 99).Combat;
            double before = 0;
            foreach (int tier in FightClimb.Tiers)
            {
                double worth = combat.OutfitWorth(style, SetOf(style, tier));
                Assert.Greater(worth, before, $"level {tier}");
                before = worth;
            }
        }

        [Test] public void ArmourThatIsFarTooOldIsLeftAlsoWhenItIsASet() => Cases.Run(this);
        private void ArmourThatIsFarTooOldIsLeftAlsoWhenItIsASet([ValueSource(nameof(Styles))] string style)
        {
            var session = Fighter(90, 90, 4); // the set of level 50
            Assert.IsNotNull(session.Combat.SetFor(style));
            session.Inventory.Add(SetOf(style, 90)[1].Id, 1);
            Assert.AreEqual(1, Better(session, style).Count, "one new piece keeps more blows off than the old set is worth");
        }

        [Test] public void NothingInTheShopBreaksASet() => Cases.Run(this);
        private void NothingInTheShopBreaksASet([ValueSource(nameof(Styles))] string style)
        {
            foreach (int tier in new[] { 40, 60, 95 })
            {
                var session = FightClimb.Fighter(database, tier, tier);
                session.AddTestGold(100000000);
                var tab = ShopTabs.All(database).First(t => t.Skill?.Id == style);
                var set = ShopSet.For(session, database, tab);
                Assert.IsFalse(set.Missing.Concat(set.Lying).Any(o => ItemDefinition.IsBodyArmour(o.Item.EquipmentSlot)), $"{style} {tier}");
            }
        }

        [Test]
        public void APieceToMakeSaysThatTheSetStaysOnUntilThereAreMore()
        {
            var session = Fighter(99, 95, 1);
            foreach (string craft in new[] { "smithing", "leatherworking", "weaving" }) session.Skills.SetXp(craft, XpTable.XpForLevel(99));
            var helmet = GearPath.For(session, database, "melee").First(p => p.Slot == EquipmentSlot.Helmet);
            Assert.AreEqual(GearStep.Materials, helmet.Step);
            StringAssert.EndsWith($"Keep your {session.Combat.SetFor("melee").Name} set on until you have more pieces.", helmet.Text);
        }
    }
}
