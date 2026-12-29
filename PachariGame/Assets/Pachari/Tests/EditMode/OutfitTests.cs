using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// The bonus of a set of armour needs all four pieces, and a piece of a newer set counts for every older one too. So the next set can go on piece by piece,
    /// and no step on the way makes a fighter worse.
    /// </summary>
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

        private GameSession Wearing(string style, params ItemDefinition[] pieces) => Dress(Fighter(99, 95, 1), style, pieces);

        private GameSession Dress(GameSession session, string style, IReadOnlyList<ItemDefinition> pieces)
        {
            for (int i = 0; i < Armour.Length; i++)
            {
                session.Equipment.DestroyEquipped(style, Armour[i]);
                if (pieces[i] != null) Assert.IsTrue(session.Equipment.Restore(style, Armour[i], pieces[i].Id, database, XpTable.MaxLevel), pieces[i].Id);
            }
            return session;
        }

        /// <summary>How good a fighter is in what they wear, against an enemy of their level whose numbers are so big that nothing is lost by rounding: the XP they make, times the root of how little gets through to them.</summary>
        private static double Worth(GameSession session, string style)
        {
            var combat = session.Combat;
            var enemy = new CombatEnemyDefinition("judge", "", combat.StyleLevel(style), 1000000, 20000, 10, 10, CombatDamageType.Neutral, 3, 0, null, null, false);
            double xp = combat.RaidHit(enemy, style) / combat.RaidHitSeconds(style) * (100 + (combat.SetFor(style)?.XpPercent ?? 0));
            double hurt = combat.IncomingDamageFrom(enemy, style) * (1 - (combat.BlockChanceFor(style) + combat.EvasionFor(style)) / 100.0) / (1 + combat.MaximumBarrierFor(style) / (double)combat.PlayerMaximumHealth);
            return xp / Math.Sqrt(hurt) / (1 + combat.CrushingChance(enemy, style));
        }

        [Test] public void ANewerPieceGoesOnAtOnceAndTheBonusOfTheOldSetStays() => Cases.Run(this);
        private void ANewerPieceGoesOnAtOnceAndTheBonusOfTheOldSetStays([ValueSource(nameof(Styles))] string style)
        {
            var session = Fighter(99, 95, 1); // all of the set of level 90
            var old = session.Combat.SetFor(style);
            Assert.IsNotNull(old);
            var next = SetOf(style, 95);
            var set = SmithingArmourSet.ForPiece(next[0].Id);
            for (int i = 0; i < 4; i++)
            {
                double before = Worth(session, style);
                session.Inventory.Add(next[i].Id, 1);
                Assert.AreEqual(i < 3 ? $"Your {old.Name} set bonus stays." : $"You get the {set.Name} set bonus: {set.Effect}", GearLook.SetChange(session.Combat.SetFor(style), session.Combat.SetWith(next[i])));
                var swap = Better(session, style).Single();
                Assert.AreSame(next[i], swap.New);
                Assert.IsFalse(swap.Lost.Any(l => l.Contains(" set")), string.Join(" ", swap.Lost));
                Assert.AreEqual(i < 3 ? null : $"{set.Name} set: {set.Effect}", swap.Set);
                Assert.AreEqual(1, BetterGear.Wear(session, new[] { swap }));
                Assert.AreSame(i < 3 ? old : set, session.Combat.SetFor(style), $"after {i + 1} pieces");
                Assert.Greater(Worth(session, style), before, next[i].Id);
                Assert.IsEmpty(Better(session, style), "the piece that came off is not called better afterwards");
                // Back to the old piece: that is what costs the bonus of the new set.
                if (i == 3) Assert.AreEqual($"You lose your {set.Name} set: {set.Effect}", GearLook.SetChange(session.Combat.SetFor(style), session.Combat.SetWith(SetOf(style, 90)[0])));
            }
        }

        /// <summary>From one set to the next, in every order in which the four pieces can go on.</summary>
        [Test] public void NoStepToANewerSetMakesAFighterWorse() => Cases.Run(this);
        private void NoStepToANewerSetMakesAFighterWorse([ValueSource(nameof(Styles))] string style)
        {
            for (int tier = 4; tier < FightClimb.Tiers.Length; tier++) // from the set of 40 on there is a bonus to lose
                foreach (int older in new[] { 1, 2 })
                {
                    int level = FightClimb.Tiers[tier];
                    var session = Fighter(level, level, 0);
                    ItemDefinition[] now = SetOf(style, level), was = SetOf(style, FightClimb.Tiers[tier - older]);
                    var worth = new double[16];
                    for (int mix = 0; mix < 16; mix++) worth[mix] = Worth(Dress(session, style, Armour.Select((_, i) => (mix >> i & 1) == 1 ? now[i] : was[i]).ToList()), style);
                    for (int mix = 0; mix < 16; mix++)
                        for (int i = 0; i < 4; i++)
                            if ((mix >> i & 1) == 0) Assert.Greater(worth[mix | 1 << i], worth[mix], $"{style} {level}: {now[i].Id} on top of {Convert.ToString(mix, 2)}, {older} older");
                }
        }

        [Test] public void TheOldestOfFourPiecesSaysWhichSetCounts() => Cases.Run(this);
        private void TheOldestOfFourPiecesSaysWhichSetCounts([ValueSource(nameof(Styles))] string style)
        {
            ItemDefinition[] low = SetOf(style, 30), a = SetOf(style, 40), b = SetOf(style, 50), c = SetOf(style, 90);
            SmithingArmourSet A = SmithingArmourSet.ForPiece(a[0].Id), B = SmithingArmourSet.ForPiece(b[0].Id), C = SmithingArmourSet.ForPiece(c[0].Id);
            void Is(SmithingArmourSet counts, int forA, int forB, int forC, params ItemDefinition[] pieces)
            {
                var gear = Wearing(style, pieces).Equipment;
                Assert.AreSame(counts, gear.ArmourSetFor(style));
                Assert.AreEqual((forA, forB, forC), (A.CountWorn(gear), B.CountWorn(gear), C.CountWorn(gear)), string.Join(" ", pieces.Select(p => p?.Id)));
            }
            Is(A, 4, 0, 0, a[0], a[1], a[2], a[3]);
            Is(A, 4, 1, 1, c[0], a[1], a[2], a[3]);
            Is(A, 4, 3, 1, c[0], b[1], b[2], a[3]);
            Is(B, 0, 4, 2, c[0], b[1], c[2], b[3]); // the piece of the older set is gone, and so is its bonus
            Is(C, 0, 0, 4, c[0], c[1], c[2], c[3]);
            // Three pieces of the best set and one from before the sets: nothing. The same with an empty place.
            Is(null, 3, 3, 3, c[0], c[1], c[2], low[3]);
            Is(null, 3, 3, 3, c[0], c[1], c[2], null);
            // Armour of another class counts for nobody.
            Assert.IsNull(Wearing(style, a).Combat.SetWith(null));
            foreach (string other in Styles.Where(s => s != style)) Assert.AreNotSame(A, Wearing(style, a).Combat.SetFor(other));
        }

        /// <summary>What asks for a whole set of one kind, or for the level of the pieces, is not cheated by it.</summary>
        [Test] public void MixedPiecesAreNoWholeSetForAnythingElse() => Cases.Run(this);
        private void MixedPiecesAreNoWholeSetForAnythingElse([ValueSource(nameof(Styles))] string style)
        {
            ItemDefinition[] was = SetOf(style, 50), now = SetOf(style, 60);
            GameSession Fresh(params ItemDefinition[] pieces)
            {
                var session = GameSession.CreateNew(-1, "Mixed", DateTime.UtcNow, database);
                foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(99));
                return Dress(session, style, pieces);
            }
            var mixed = Fresh(was[0], was[1], now[2], now[3]);
            Assert.IsNotNull(mixed.Combat.SetFor(style));

            // The deed is four pieces of one set.
            mixed.Achievements.Check();
            Assert.IsFalse(mixed.Achievements.IsEarned("own_armor"));
            var whole = Fresh(now);
            whole.Achievements.Check();
            Assert.IsTrue(whole.Achievements.IsEarned("own_armor"));

            // The Winter King asks for the level of three pieces, not for a bonus.
            var cold = BossRules.Of("winter_king");
            Assert.IsFalse(mixed.Combat.IsReadyFor(cold, style), "two pieces of level 60");
            Assert.IsTrue(Fresh(was[0], now[1], now[2], now[3]).Combat.IsReadyFor(cold, style), "three pieces of level 60");

            // The journal counts what was found.
            mixed.ItemSets.Check();
            Assert.IsFalse(mixed.ItemSets.IsFinished("armour.50") || mixed.ItemSets.IsFinished("armour.60"));

            // In a raid the host reckons with the same set, never with a better one, and with none when a piece is above the level.
            var kit = RaidKit.Of(mixed);
            Assert.AreSame(mixed.Combat.SetFor(style), kit.Build(database).SetFor(style));
            (kit.melee, kit.ranged, kit.magic, kit.defence) = (55, 55, 55, 55);
            Assert.IsNull(kit.Build(database).SetFor(style));
            Assert.Less(Worth(mixed, style), Worth(whole, style));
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
                Assert.GreaterOrEqual(Worth(Dress(session, style, after), style), Worth(Dress(session, style, before), style), where);
                Dress(session, style, after);
                Assert.IsEmpty(Better(session, style), where);
            }
        }

        [Test] public void EveryWholeSetIsWorthMoreThanTheOneBefore() => Cases.Run(this);
        private void EveryWholeSetIsWorthMoreThanTheOneBefore([ValueSource(nameof(Styles))] string style)
        {
            var session = FightClimb.Fighter(database, 99, 99);
            double before = 0;
            foreach (int tier in FightClimb.Tiers)
            {
                double worth = Worth(Dress(session, style, SetOf(style, tier)), style);
                Assert.Greater(worth, before, $"level {tier}");
                before = worth;
            }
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
        public void APieceToMakeIsNamedWithoutAWordAboutWaiting()
        {
            var session = Fighter(99, 95, 1);
            foreach (string craft in new[] { "smithing", "leatherworking", "weaving" }) session.Skills.SetXp(craft, XpTable.XpForLevel(99));
            var helmet = GearPath.For(session, database, "melee").First(p => p.Slot == EquipmentSlot.Helmet);
            Assert.AreEqual(GearStep.Materials, helmet.Step);
            StringAssert.StartsWith("Made in Smithing from ", helmet.Text);
            StringAssert.DoesNotContain(" set", helmet.Text);
        }
    }
}
