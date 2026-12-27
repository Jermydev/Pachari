using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Editor;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.UI;
using UnityEditor;
using UnityEngine;

namespace Pachari.Tests
{
    /// <summary>The five mauls, the heavy blunt weapons of a knight for both hands, which wait behind <see cref="NewMauls"/>.</summary>
    public class NewMaulsTests
    {
        // Where each is found, and the greatsword of its strength or the next below.
        private static readonly (string id, string place, string greatsword)[] Mauls =
        {
            ("karns_forge_maul", "ashen_sanctum", "mirejaw_greatsword"), ("tidemother_maul", "tidemother", "minute_hand_greatsword"),
            ("icebreaker_maul", "frostbound_crypt", "long_winter_greatsword"), ("gatekeepers_maul", "void_citadel", "cinderhorn_greatsword"),
            ("last_word_maul", "hollow_throne", "high_table_greatsword"),
        };
        private static IEnumerable<string> Ids => Mauls.Select(m => m.id);

        private SkillDatabase db;
        private bool before;

        [SetUp]
        public void SetUp()
        {
            before = NewMauls.IsOn;
            db = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            NewMauls.IsOn = true;
        }

        [TearDown] public void TearDown() => NewMauls.IsOn = before;

        private static IEnumerable<string> Texts() => HelpBook.Pages.SelectMany(p => p.Cards).Select(c => c.Text);

        [Test]
        public void WhileTheSwitchIsOffNobodyMeetsAnyOfIt()
        {
            NewMauls.IsOn = false;
            Assert.IsEmpty(Ids.Where(id => db.FindItem(id) != null));
            Assert.IsEmpty(db.AllItems.Where(i => i.IsMaul()));
            Assert.IsEmpty(db.Dungeons.SelectMany(d => d.ChestDrops).Where(d => d.Item.IsMaul()));
            Assert.IsEmpty(RaidCatalog.Bosses.SelectMany(b => b.GearIds).Where(id => id.Contains("maul")));
            Assert.IsEmpty(ItemSetCatalog.Build(db).SelectMany(s => s.Pieces).Where(id => id.EndsWith("_maul")));
            Assert.IsEmpty(Texts().Where(t => t.Contains("maul")));
            Assert.AreEqual(7.5, RaidCatalog.Find("tidemother").GearDropPercent);
            foreach (var dungeon in db.Dungeons) Assert.AreEqual(100, dungeon.ChestDrops.Sum(d => d.ChancePercent), dungeon.Id);
        }

        /// <summary>The chance of a maul comes out of the most common line of its chest, and on top of the others in its raid.</summary>
        [Test]
        public void EachHasOnePlaceAndNothingElseGetsRarer()
        {
            NewMauls.IsOn = false;
            var old = db.Dungeons.ToDictionary(d => d.Id, d => d.ChestDrops.ToList());
            NewMauls.IsOn = true;
            foreach (var dungeon in db.Dungeons)
            {
                var table = dungeon.ChestDrops;
                var mine = Mauls.Where(m => m.place == dungeon.Id).Select(m => m.id).ToList();
                CollectionAssert.AreEqual(mine, table.Where(d => d.Item.IsMaul()).Select(d => d.Item.Id), dungeon.Id);
                Assert.IsTrue(table.Where(d => d.Item.IsMaul()).All(d => d.ChancePercent == ChestWeaponsGenerator.Percent), dungeon.Id);
                Assert.AreEqual(100, table.Sum(d => d.ChancePercent), dungeon.Id);
                Assert.AreEqual(old[dungeon.Id][0].ChancePercent - 3 * mine.Count, table[0].ChancePercent, dungeon.Id);
                Assert.IsTrue(table.Skip(1).All(d => d.ChancePercent <= table[0].ChancePercent), dungeon.Id + ": the first line stays the most common one");
                CollectionAssert.AreEqual(old[dungeon.Id].Skip(1).Select(d => (d.Item, d.ChancePercent)), table.Skip(1).Where(d => !d.Item.IsMaul()).Select(d => (d.Item, d.ChancePercent)), dungeon.Id);
            }
            var boss = RaidCatalog.ForGear("tidemother_maul");
            Assert.AreEqual(("tidemother", 1.25), (boss.Id, boss.GearDropPercent / boss.GearIds.Count));
            Assert.AreEqual(1, RaidCatalog.Bosses.SelectMany(b => b.GearIds).Count(id => id.Contains("maul")));
        }

        [Test]
        public void EachIsAsTheTablesSayAndFightsLikeAGreatswordButBlunt()
        {
            var tables = ChestWeaponsGenerator.Mauls.Select(m => (m.id, m.name, m.level, m.power)).Concat(RaidContentGenerator.Gear.Where(g => g.id.EndsWith("_maul")).Select(g => (g.id, g.name, g.level, g.power))).ToDictionary(m => m.id);
            CollectionAssert.AreEquivalent(Ids, tables.Keys);
            foreach (var (id, _, sword) in Mauls)
            {
                ItemDefinition maul = db.FindItem(id), great = db.FindItem(sword);
                Assert.AreEqual(tables[id], (maul.Id, maul.DisplayName, maul.RequiredSkillLevel, maul.CombatPower), "run Pachari > Refresh New Weapons");
                Assert.AreEqual((CombatDamageType.Blunt, CombatDamageType.Slashing), (maul.HitType(), great.HitType()), id);
                Assert.IsTrue(maul.IsMaul() && maul.IsHeavy() && maul.IsTwoHanded() && !maul.IsGreatsword() && !maul.IsMace() && !maul.IsSpear(), id);
                Assert.IsTrue(great.IsHeavy() && !great.IsMaul(), sword);
                Assert.GreaterOrEqual(maul.CombatPower, great.CombatPower, id);
                StringAssert.StartsWith("Maul: both hands.", MageWeapons.LongText(maul));
                Assert.AreEqual("both hands, slow hard blows", MageWeapons.ShortText(maul));
                Assert.AreEqual(ItemTexts.Read().Single(t => t.Id == id).Text, maul.Description, id + ": run Pachari > Refresh New Weapons");
            }
            Assert.AreEqual(2, Texts().Count(t => t.Contains("mauls")), "what is blunt, and what needs both hands");
        }

        [Test]
        public void TheSwitchStaysOffUntilEveryPictureIsThere()
        {
            var missing = Ids.Where(id => db.FindItem(id).Icon == null).ToList();
            TestContext.WriteLine($"{missing.Count} pictures missing: {string.Join(", ", missing)}");
            if (NewMauls.InThisVersion) Assert.IsEmpty(missing);
        }

        [Test]
        public void EachHasItsGripAndItsLight()
        {
            foreach (string id in Ids)
            {
                Assert.AreEqual(WeaponKind.Maul, WeaponGrips.All["item_" + id].Kind, id);
                Assert.AreEqual(db.FindItem(id).RequiredSkillLevel >= 65, GearEffects.For(db.FindItem(id))?.IsBig, id + ": two quiet ones and three big ones");
            }
        }

        [Test]
        public void AMaulPutsTheShieldAwayAndTheWayBackIsOneClick()
        {
            var session = GameSession.CreateNew(0, "Hands", System.DateTime.UtcNow, db);
            session.Skills.SetXp("melee", XpTable.XpForLevel(75));
            session.Skills.SetXp("defence", XpTable.XpForLevel(75));
            foreach (string id in new[] { "gatekeepers_maul", "cobalt_mace", "cobalt_shield", "cobalt_greatsword" }) session.Inventory.Add(id, 1);
            bool Wear(string id, string owner = "melee") => session.Combat.TryEquipItem(owner, EquipmentSlot.Tool, db.FindItem(id));
            string Shield() => session.Equipment.GetItemId("defence", EquipmentSlot.Tool);
            Assert.IsTrue(Wear("cobalt_mace") && Wear("cobalt_shield", "defence"));
            Assert.IsTrue(Wear("gatekeepers_maul"));
            Assert.IsTrue(string.IsNullOrEmpty(Shield()) && session.Combat.BothHandsTaken("melee"));
            Assert.IsFalse(Wear("cobalt_shield", "defence"));
            StringAssert.Contains("A maul needs both hands. Put on a sword first", session.Combat.LastMessage);
            Assert.IsTrue(Wear("cobalt_greatsword") && Wear("gatekeepers_maul"), "from one to the other");
            Assert.IsTrue(Wear("cobalt_mace"));
            Assert.AreEqual("cobalt_shield", Shield());
            Assert.AreEqual("", GearLook.HandsChange(db.FindItem("cobalt_greatsword"), db.FindItem("gatekeepers_maul")), "the same hands");
            StringAssert.Contains("no shield", GearLook.HandsChange(db.FindItem("cobalt_mace"), db.FindItem("gatekeepers_maul")));
        }

        /// <summary>
        /// The rule for every new piece of gear, today's and later ones: a finished set stays finished. The save names it, so nothing has to be noted for the next pieces.
        /// The mauls are the example: the sets are finished while nobody has heard of them, and then they come. Saves of versions 32 and 33.
        /// </summary>
        [Test]
        public void WhatWasFinishedBeforeStaysFinishedAndWhatWasNotAsksForThem([Values(32, 33)] int version)
        {
            GameSession Load(SaveData data) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), db);
            NewMauls.IsOn = false;
            var session = GameSession.CreateNew(0, "Reader", System.DateTime.UtcNow, db);
            var sets = Mauls.Select(m => (m.place == "tidemother" ? "raid." : "dungeon.") + m.place).ToList();
            foreach (string id in sets.Skip(1)) foreach (string piece in session.ItemSets.Find(id).Pieces) if (version == 33 || FirstTreasure.Contains(piece) || !db.FindItem(piece).IsEquipment) session.Statistics.RecordFound(piece);
            session.ItemSets.Check();
            var old = session.ToSaveData(System.DateTime.UtcNow);
            old.version = version;
            if (version < 33) (old.itemSetsReady, old.setsKnowSecondWeapons) = (null, false);

            NewMauls.IsOn = true;
            session = Load(old);
            session.ItemSets.Check();
            foreach (string id in sets.Skip(1)) Assert.IsTrue(session.ItemSets.CanClaim(id), id);
            Assert.IsFalse(session.ItemSets.IsFinished(sets[0]), "this one was open before");
            foreach (string id in Ids) Assert.IsFalse(session.ItemSets.HasItem(id), "nothing is found by it");
            session = Load(session.ToSaveData(System.DateTime.UtcNow));
            session.ItemSets.Check();
            foreach (string id in sets.Skip(1)) Assert.Greater(session.ItemSets.Claim(id), 0, "and once more");

            // Whoever finishes it from now on needs the maul as well.
            var pieces = session.ItemSets.Find(sets[0]).Pieces;
            Assert.Contains(Mauls[0].id, pieces.ToList());
            foreach (string piece in pieces.Where(p => p != Mauls[0].id)) session.Statistics.RecordFound(piece);
            session.ItemSets.Check();
            Assert.IsFalse(session.ItemSets.IsFinished(sets[0]));
            session.Statistics.RecordFound(Mauls[0].id);
            session.ItemSets.Check();
            Assert.IsTrue(session.ItemSets.CanClaim(sets[0]));
        }
    }
}
