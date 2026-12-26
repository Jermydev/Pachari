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
    /// <summary>The eleven maces of Smithing, the blunt weapon of a knight, which wait behind <see cref="NewMaces"/>.</summary>
    public class NewMacesTests
    {
        private static readonly string[] Metals = { "stone", "copper", "iron", "steel", "silver", "obsidian", "bloodstone", "cobalt", "starmetal", "aetherite", "worldheart" };

        private SkillDatabase db;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewMaces.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            db.ClearIndex();
            NewMaces.IsOn = true;
        }

        [TearDown] public void TearDown() => NewMaces.IsOn = before;

        private ItemDefinition Mace(string metal) => db.FindItem(metal + "_mace");
        private static int Written(SkillAction action) => new SerializedObject(action).FindProperty("xp").intValue;

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewMaces.IsOn = false;
            foreach (string metal in Metals)
            {
                Assert.IsNull(Mace(metal), metal);
                Assert.IsNull(db.FindAction($"smithing.{metal}_mace"), metal);
            }
            Assert.IsFalse(db.Get("smithing").Actions.Any(a => a.Category == "Maces"));
            Assert.IsFalse(ItemSetCatalog.Build(db).Any(s => s.Id == "smithing.Maces"));
            Assert.IsEmpty(TextsWithMace(), "no text speaks of them");
            StringAssert.Contains("a sword or a spear.", WeaponPlaces.Needed(db, "melee"));
        }

        private static List<string> TextsWithMace() => HelpBook.Pages.SelectMany(p => p.Cards).Select(c => c.Text).Append(BossRules.Of("drowned_crown").Text)
            .Where(t => t.Contains("mace")).ToList();

        [Test]
        public void TheTextsNameThemOnceTheyAreThere()
        {
            Assert.AreEqual(3, TextsWithMace().Count, "two cards of the help and the rule of the Drowned Crown");
            StringAssert.Contains("a sword, a spear or a mace.", WeaponPlaces.Needed(db, "melee"));
            foreach (string metal in Metals)
                Assert.AreEqual("Mace: one hand, as quick as a sword. It is blunt: good against shells, stone and metal.", MageWeapons.LongText(Mace(metal)), metal);
            Assert.AreEqual("", MageWeapons.LongText(db.FindItem("iron_sword")));
        }

        /// <summary>The switches of the later lists do not touch each other.</summary>
        [Test]
        public void TheOtherSwitchesDoNotBringThem()
        {
            bool trees = NewTrees.IsOn, jewelry = NewJewelry.IsOn;
            try
            {
                foreach (bool others in new[] { false, true })
                    foreach (bool maces in new[] { false, true })
                    {
                        (NewTrees.IsOn, NewJewelry.IsOn, NewMaces.IsOn) = (others, others, maces);
                        Assert.AreEqual((others, others, maces), (db.FindItem("alder_logs") != null, db.FindItem("jade_ring") != null, Mace("iron") != null));
                    }
            }
            finally { (NewTrees.IsOn, NewJewelry.IsOn) = (trees, jewelry); }
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = Metals.Where(m => Mace(m).Icon == null).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewMaces.InThisVersion) Assert.IsEmpty(missing);
        }

        [Test]
        public void EachIsTheSwordOfItsMetalButBlunt()
        {
            CollectionAssert.AreEquivalent(Metals.Select(m => m + "_mace"), db.Get("smithing").Actions.Where(a => a.Category == "Maces").Select(a => a.Item.Id));
            foreach (string metal in Metals)
            {
                SkillAction forge = db.FindAction($"smithing.{metal}_mace"), other = db.FindAction($"smithing.{metal}_sword");
                ItemDefinition mace = forge.Item, sword = other.Item;
                Assert.AreEqual((sword.RequiredSkillLevel, sword.CombatPower, sword.CombatGuard, sword.BaseValue), (mace.RequiredSkillLevel, mace.CombatPower, mace.CombatGuard, mace.BaseValue), metal);
                Assert.AreEqual((sword.SkillXpBonusPercent, sword.ActionSpeedBonusPercent, sword.YieldBonusPercent), (mace.SkillXpBonusPercent, mace.ActionSpeedBonusPercent, mace.YieldBonusPercent), metal);
                Assert.AreEqual((other.Duration, Written(other)), (forge.Duration, Written(forge)), metal);
                CollectionAssert.AreEqual(other.Ingredients.Select(i => (i.item, i.quantity)), forge.Ingredients.Select(i => (i.item, i.quantity)), metal);
                Assert.That(forge.RequiredLevel - other.RequiredLevel, Is.InRange(1, 13), $"{metal}: after its sword");
                Assert.AreEqual(sword.DisplayName.Replace("Sword", "Mace"), mace.DisplayName);
                Assert.AreEqual((CombatDamageType.Blunt, CombatDamageType.Slashing), (mace.HitType(), sword.HitType()), metal);
                Assert.IsTrue(mace.IsMace() && !mace.IsTwoHanded() && !sword.IsMace(), metal);
                Assert.AreEqual(sword.Description, mace.Description, "neither has a text of its own");
            }
        }

        [Test]
        public void TheyAreASetOfTheirOwnSoNoFinishedSetOpensAgain()
        {
            var sets = ItemSetCatalog.Build(db);
            CollectionAssert.AreEquivalent(Metals.Select(m => m + "_mace"), sets.Single(s => s.Id == "smithing.Maces").Pieces);
            NewMaces.IsOn = false;
            var old = ItemSetCatalog.Build(db);
            CollectionAssert.AreEqual(old.Select(s => s.Id), sets.Where(s => s.Id != "smithing.Maces").Select(s => s.Id));
            foreach (var set in old) CollectionAssert.AreEqual(set.Pieces, sets.Single(s => s.Id == set.Id).Pieces, set.Id);
        }

        [Test]
        public void TheWayTo99StaysAsLong()
        {
            double Days() => BalanceTests.DaysTo99(db, "smithing", b => b.Mastery = false);
            double now = Days();
            NewMaces.IsOn = false;
            double old = Days();
            TestContext.WriteLine($"smithing: {old:0.00} days without the maces, {now:0.00} with them");
            Assert.That(now, Is.EqualTo(old).Within(old * .02));
        }

        private GameSession Knight(int level)
        {
            var session = RaidSimulation.Crafted(db, level);
            Assert.IsFalse(Held(session).IsMace(), "the tests of today go on with a sword");
            Assert.IsNotNull(db.FindItem(Shield(session)));
            return session;
        }
        private ItemDefinition Held(GameSession session) => db.FindItem(session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
        private static string Shield(GameSession session) => session.Equipment.GetItemId("defence", EquipmentSlot.Tool);

        [Test]
        public void TakeMyBestFindsTheMaceAndTheShieldStays()
        {
            var session = Knight(60);
            string shield = Shield(session);
            session.Inventory.Add("bloodstone_mace", 1);
            var enemies = db.CombatAreas.SelectMany(a => a.Enemies).ToList();
            var stony = enemies.First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Blunt) > 0 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Slashing) == 0);
            var best = BestWeapon.For(session, db, "melee", stony);
            Assert.AreEqual(("bloodstone_mace", CombatDamageType.Blunt), (best.Weapon.Id, best.Type), stony.Id);
            Assert.AreEqual("You take your Bloodstone Mace. It does the most damage here.", best.Take(session, "melee"));
            Assert.AreEqual(("bloodstone_mace", shield), (Held(session).Id, Shield(session)));
            Assert.AreEqual(CombatDamageType.Blunt, session.Combat.DamageTypeOf("melee"));
            var skin = enemies.First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Slashing) == 30 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Blunt) == 0);
            Assert.AreEqual(CombatDamageType.Slashing, BestWeapon.For(session, db, "melee", skin).Type, "and the way back");
            Assert.IsTrue(session.Combat.HasWeaponsOf(CombatDamageType.Blunt));
        }

        [Test]
        public void AMaceHitsAsHardAndAsOftenAsItsSword()
        {
            var session = Knight(60);
            var plain = db.CombatAreas.SelectMany(a => a.Enemies).First(e => DamageTypes.Bonus(e.WeakTo, CombatDamageType.Blunt) == 0 && DamageTypes.Bonus(e.WeakTo, CombatDamageType.Slashing) == 0);
            (double, double) Blow() => (session.Combat.RaidHit(plain, "melee"), session.Combat.RaidHitSeconds("melee"));
            var sword = Blow();
            session.Inventory.Add("bloodstone_mace", 1);
            Assert.AreEqual("bloodstone_sword", Held(session).Id);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, Mace("bloodstone")), session.Combat.LastMessage);
            Assert.AreEqual(sword, Blow());
            Assert.IsFalse(CombatManager.IsLongWeapon(Mace("bloodstone"), "melee"), "no reach at the Drowned Crown");
        }

        [Test]
        public void TheAdviceStaysWithTheKindThatIsWorn()
        {
            foreach (var (worn, next) in new[] { ("silver_mace", "obsidian_mace"), ("silver_sword", "obsidian_sword") })
            {
                var session = Knight(50);
                session.Skills.SetXp("smithing", XpTable.XpForLevel(56));
                session.Equipment.Unequip("melee", EquipmentSlot.Tool, session.Inventory);
                foreach (string metal in Metals) foreach (string kind in new[] { "_sword", "_mace" }) session.Inventory.Set(metal + kind, 0);
                Assert.IsTrue(session.Equipment.Restore("melee", EquipmentSlot.Tool, worn, db, 50));
                GearPiece Weapon() => GearPath.For(session, db, "melee").Single(p => p.Slot == EquipmentSlot.Tool);
                Assert.AreEqual(next, Weapon().Next?.Id, "to make");
                foreach (string id in new[] { "obsidian_sword", "obsidian_mace" }) session.Inventory.Add(id, 1);
                Assert.AreEqual((next, GearStep.Wear), (Weapon().Next?.Id, Weapon().Step), "in the bank");
            }
        }
    }
}
