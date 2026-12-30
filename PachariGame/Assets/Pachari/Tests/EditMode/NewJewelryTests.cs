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
    /// <summary>The rings and necklaces of Tourmaline (its ids say jade), Amethyst and Topaz, which wait behind <see cref="NewJewelry"/>.</summary>
    public class NewJewelryTests
    {
        private static readonly string[] Gems = { "jade", "amethyst", "topaz" };
        private static IEnumerable<string> Pieces => Gems.SelectMany(g => new[] { g + "_ring", g + "_necklace" });

        private SkillDatabase db;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewJewelry.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            NewJewelry.IsOn = true;
        }

        [TearDown] public void TearDown() => NewJewelry.IsOn = before;

        private T Off<T>(Func<T> ask)
        {
            NewJewelry.IsOn = false;
            try { return ask(); }
            finally { NewJewelry.IsOn = true; }
        }

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewJewelry.IsOn = false;
            foreach (string id in Pieces)
            {
                Assert.IsNull(db.FindItem(id), id);
                Assert.IsNull(db.FindSourceAction(id), id);
                Assert.IsFalse(db.Get("smithing").Actions.Any(a => a.Item?.Id == id), id);
            }
            foreach (string gem in Gems) Assert.IsNotNull(db.FindItem($"uncut_{gem}"), "the gems are in the game");
        }

        /// <summary>The two switches of the later lists do not touch each other.</summary>
        [Test]
        public void TheTreesAndTheJewelryComeApart()
        {
            bool trees = NewTrees.IsOn;
            try
            {
                NewTrees.IsOn = true;
                Assert.IsNotNull(db.FindItem("alder_logs")); Assert.IsNotNull(db.FindItem("jade_ring"));
                NewJewelry.IsOn = false;
                Assert.IsNotNull(db.FindItem("alder_logs")); Assert.IsNull(db.FindItem("jade_ring"));
                (NewTrees.IsOn, NewJewelry.IsOn) = (false, true);
                Assert.IsNull(db.FindItem("alder_logs")); Assert.IsNotNull(db.FindItem("jade_ring"));
            }
            finally { NewTrees.IsOn = trees; }
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = Pieces.Where(id => db.FindItem(id).Icon == null).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewJewelry.InThisVersion) Assert.IsEmpty(missing);
        }

        [Test]
        public void TheWayTo99StaysAsLong()
        {
            double Days() => BalanceTests.DaysTo99(db, "smithing", b => b.Mastery = false);
            double now = Days(), old = Off(Days);
            TestContext.WriteLine($"smithing: {old:0.00} days without the jewelry, {now:0.00} with it");
            Assert.That(now, Is.EqualTo(old).Within(old * .02));
        }

        [Test]
        public void TheSmallGemsMakeJewelryForFightsBelowTheSapphire()
        {
            var ring = db.FindItem("sapphire_ring");
            var necklace = db.FindItem("sapphire_necklace");
            ItemDefinition lastRing = null, lastNecklace = null;
            foreach (string gem in Gems)
            {
                var r = db.FindItem(gem + "_ring");
                var n = db.FindItem(gem + "_necklace");
                foreach (var piece in new[] { r, n })
                {
                    var recipe = db.FindSourceAction(piece.Id);
                    Assert.AreEqual("smithing", recipe.Skill.Id);
                    Assert.That(recipe.RequiredLevel - piece.RequiredSkillLevel, Is.InRange(1, 5), $"{piece.Id}: worn as soon as it is made");
                    Assert.AreEqual(GearRarity.None, piece.GearRarity);
                    Assert.IsFalse(recipe.IsOneOff, piece.Id);
                    Assert.IsNotEmpty(piece.Description);
                    Assert.GreaterOrEqual(piece.BaseValue, recipe.Ingredients.Sum(i => i.item.BaseValue * i.quantity), piece.Id);
                    foreach (var skill in db.Skills.Where(s => s.Group != SkillGroup.Combat)) Assert.IsFalse(piece.Fits(skill.Id, piece.EquipmentSlot), $"{piece.Id} is no work gear, but fits {skill.Id}");
                }
                Assert.IsTrue(n.Fits("combat", necklace.EquipmentSlot), n.Id);
                foreach (string style in new[] { "melee", "ranged", "magic" })
                    Assert.IsTrue(r.Fits(style, EquipmentSlot.Ring1) && r.Fits(style, r.EquipmentSlot), $"{r.Id}, {style}");
                Assert.Less(r.BaseValue, ring.BaseValue);
                Assert.Less(n.BaseValue, necklace.BaseValue);
                Assert.Less(n.CombatPower, necklace.CombatPower);
                if (lastRing != null) Assert.Greater(r.BaseValue, lastRing.BaseValue);
                if (lastNecklace != null) Assert.IsTrue(n.BaseValue > lastNecklace.BaseValue && BetterGear.NecklaceWorth(n) > BetterGear.NecklaceWorth(lastNecklace), n.Id);
                (lastRing, lastNecklace) = (r, n);
            }
            Assert.AreEqual(new[] { (0, 0, 1), (0, 0, 2), (11, 11, 0) }, Gems.Select(g => db.FindItem(g + "_necklace"))
                .Select(n => (n.CombatPower, n.CombatGuard, (int)GearPerks.Of(n).Where(p => p.perk == GearPerk.EnemyGold).Sum(p => p.amount))).ToArray(), "power, defense and gold from enemies");
        }

        /// <summary>A necklace that only finds gold is better than none, power is better than gold, and the window names it once for all fights.</summary>
        [Test]
        public void BetterGearNamesTheNecklacesInTheBank()
        {
            var session = GameSession.CreateNew(0, "Necklaces", DateTime.UtcNow, db);
            foreach (string id in CombatSkills.Ids) session.Skills.SetXp(id, XpTable.XpForLevel(60));
            List<GearSwap> Named() => BetterGear.ForAll(session, db).Where(s => s.Slot == EquipmentSlot.Charm).ToList();
            Assert.IsEmpty(Named());
            foreach (string gem in Gems)
            {
                session.Inventory.Add(gem + "_necklace", 1);
                var swap = Named().Single();
                Assert.AreEqual(gem + "_necklace", swap.New.Id);
                Assert.AreEqual(1, BetterGear.Wear(session, Named()));
                Assert.AreEqual(gem + "_necklace", session.Equipment.GetItemId("combat", EquipmentSlot.Charm));
                Assert.IsEmpty(Named(), "the older ones in the bank are no better");
            }
            session.Equipment.Unequip("combat", EquipmentSlot.Charm, session.Inventory);
            Assert.IsEmpty(Off(Named), "as before while the switch is off");
        }
    }
}
