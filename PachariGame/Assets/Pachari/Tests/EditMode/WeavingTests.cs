using System;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Weaving: ten fibre plants become thread, strings, cloth and the Mage's armour.</summary>
    public class WeavingTests
    {
        private static readonly (string plant, string fabric, int armourLevel)[] Line =
        {
            ("cotton", "cotton", 1), ("flax", "linen", 10), ("hemp", "hemp", 20), ("silk_cocoon", "silk", 30),
            ("frostlace", "frostlace", 40), ("moonreed", "moonweave", 50), ("stormvine", "stormweave", 60),
            ("spidervine", "spidersilk", 70), ("voidlotus", "voidweave", 80), ("starsilk", "starsilk", 90),
        };
        private static readonly EquipmentSlot[] Body =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void EveryPlantBecomesThreadThenStringAndCloth()
        {
            var database = Database();
            var weaving = database.Get("weaving");
            Assert.IsNotNull(weaving, "Weaving missing: run Pachari/Generate Weaving");
            Assert.AreEqual(SkillGroup.Crafting, weaving.Group);
            Assert.IsNotNull(weaving.Icon);
            Assert.AreEqual(6, weaving.EquipmentItems.Count(i => i.GearRarity == GearRarity.None), "a starter kit like every skill");
            Assert.AreEqual(85, weaving.Actions.Count(a => !a.MakesSpecialGear), "10 threads, 9 strings, 11 cloths, the wool blanket, 44 pieces of armour and 10 spell books");
            Assert.IsTrue(weaving.Actions.Any(a => a.RequiredLevel == 1), "something to make at level 1");
            SkillAction Maker(string id)
            {
                var action = weaving.Actions.SingleOrDefault(a => a.Item.Id == id);
                Assert.IsNotNull(action, $"Weaving makes {id}");
                return action;
            }
            foreach (var (plant, fabric, armourLevel) in Line)
            {
                var pick = database.Get("herbalism").Actions.SingleOrDefault(a => a.Item.Id == plant);
                Assert.IsNotNull(pick, $"Herbalism gathers {plant}");
                var spin = Maker($"{fabric}_thread");
                Assert.AreEqual(pick.Item, spin.Ingredients.Single().item);
                Assert.LessOrEqual(spin.RequiredLevel, armourLevel);
                Assert.LessOrEqual(pick.RequiredLevel, Math.Max(3, armourLevel), $"{plant} can be picked by the time it is worn");
                Assert.AreEqual(spin.Item, Maker($"{fabric}_cloth").Ingredients.Single().item);
                if (fabric != "cotton") Assert.AreEqual(spin.Item, Maker($"{fabric}_string").Ingredients.Single().item);
                foreach (string piece in new[] { "hood", "robe", "leggings", "shoes" })
                {
                    var sew = Maker($"{fabric}_cloth_{piece}");
                    int offset = piece switch { "hood" => 1, "leggings" => 2, "robe" => 3, _ => 0 };
                    Assert.AreEqual(armourLevel + offset * (armourLevel == 90 ? 1 : 2), sew.RequiredLevel, sew.DisplayName);
                    Assert.AreEqual($"{fabric}_cloth", sew.Ingredients[0].item.Id, sew.DisplayName);
                }
            }
            foreach (var item in weaving.Actions.Select(a => a.Item).Concat(weaving.EquipmentItems))
            {
                Assert.IsNotNull(item.Icon, $"{item.DisplayName} has no icon");
                Assert.AreEqual(item, database.FindItem(item.Id));
            }
        }

        [Test]
        public void EveryThreadStringAndClothIsUsed()
        {
            var database = Database();
            var used = database.Skills.SelectMany(s => s.Actions).SelectMany(a => a.Ingredients).Select(i => i.item.Id).ToHashSet();
            foreach (var building in TownCatalog.Buildings) // the wool blanket is for the Inn
                for (int level = 1; level <= TownCatalog.MaxLevel; level++) used.UnionWith(TownNeeds.For(building.Id, level).Where(n => !n.IsGold).Select(n => n.ItemId));
            foreach (var action in database.Get("weaving").Actions.Where(a => a.Category is not ("Armor" or "Spell Books") && !a.MakesSpecialGear))
                Assert.IsTrue(used.Contains(action.Item.Id), $"{action.Item.DisplayName} goes into something");
        }

        [Test]
        public void ClothIsTheMagesAndIsLighterThanLeatherButStrengthensSpells()
        {
            var database = Database();
            int guard = -1, power = -1;
            foreach (var (_, fabric, level) in Line.Append(("", "worldweave", 95)))
            {
                var set = database.Get("weaving").Actions.Where(a => a.Item.Id.StartsWith($"{fabric}_cloth_")).Select(a => a.Item).ToList();
                CollectionAssert.AreEquivalent(Body, set.Select(i => i.EquipmentSlot).ToArray());
                foreach (var piece in set)
                {
                    Assert.AreEqual("magic", piece.ArmourStyle, piece.DisplayName);
                    Assert.IsTrue(piece.Fits("magic", piece.EquipmentSlot));
                    Assert.IsFalse(piece.Fits("melee", piece.EquipmentSlot) || piece.Fits("ranged", piece.EquipmentSlot), piece.DisplayName);
                }
                int leather = database.Get("leatherworking").Actions
                    .Where(a => a.Item.RequiredSkillLevel == level && a.Item.ArmourStyle == "ranged").Sum(a => a.Item.CombatGuard);
                int setGuard = set.Sum(i => i.CombatGuard), setPower = set.Sum(i => i.CombatPower);
                Assert.LessOrEqual(setGuard, leather, $"{fabric}: no heavier than leather");
                Assert.Greater(setGuard, guard, $"{fabric} protects more than the set before");
                Assert.Greater(setPower, power, $"{fabric} strengthens spells more than the set before");
                (guard, power) = (setGuard, setPower);
            }
        }

        [Test]
        public void TheLevel95SetIsMadeOfTopThreadAndWorldheart()
        {
            var database = Database();
            var weaving = database.Get("weaving");
            SkillAction Maker(string id) => weaving.Actions.Single(a => a.Item.Id == id);
            var cloth = Maker("worldweave_cloth");
            Assert.AreEqual(95, cloth.RequiredLevel);
            CollectionAssert.AreEquivalent(new[] { "starsilk_thread", "worldheart_bar" }, cloth.Ingredients.Select(i => i.item.Id).ToArray());
            Assert.AreEqual(2, cloth.Ingredients.Single(i => i.item.Id == "starsilk_thread").quantity);
            var pieces = new[] { "hood", "shoes", "leggings", "robe" }.Select(p => Maker($"worldweave_cloth_{p}")).ToList();
            // The same steps as Thunderbird's leather: boots at 95, then 96, 97 and the body at 99.
            CollectionAssert.AreEqual(new[] { 96, 95, 97, 99 }, pieces.Select(p => p.RequiredLevel).ToArray());
            foreach (var piece in pieces)
            {
                Assert.AreEqual(95, piece.Item.RequiredSkillLevel, "Magic 95 to wear it");
                Assert.AreEqual("worldweave_cloth", piece.Ingredients[0].item.Id);
                Assert.AreEqual("defence", piece.Item.EquipmentSkillId);
                Assert.IsNotNull(piece.Item.Icon);
            }
            CollectionAssert.Contains(pieces[3].Ingredients.Select(i => i.item.Id).ToArray(), "rift_silk", "the robe is trimmed with rift silk");
            var starsilk = weaving.Actions.Where(a => a.Item.Id.StartsWith("starsilk_cloth_")).Select(a => a.Item).ToList();
            Assert.Greater(pieces.Sum(p => p.Item.CombatPower), starsilk.Sum(i => i.CombatPower));
            Assert.Greater(pieces.Sum(p => p.Item.CombatGuard), starsilk.Sum(i => i.CombatGuard));
            Assert.IsNotNull(database.FindItem("worldweave_cloth").Icon);
        }

        [Test]
        public void TheLevel95SetCanBeWornByAMageAtMagic95()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Test", DateTime.UtcNow, database);
            session.Skills.SetXp("magic", XpTable.XpForLevel(94));
            session.Skills.SetXp("defence", XpTable.XpForLevel(99));
            var robe = database.FindItem("worldweave_cloth_shoes");
            session.Inventory.Add(robe.Id, 1);
            Assert.IsFalse(session.Combat.TryEquipItem("magic", EquipmentSlot.Boots, robe), "Magic 94 is not enough, whatever the Defense");
            session.Skills.SetXp("magic", XpTable.XpForLevel(95));
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Boots, robe));
        }

        [Test]
        public void ClothAddsToSpellDamage()
        {
            var database = Database();
            var session = GameSession.CreateNew(0, "Test", DateTime.UtcNow, database);
            foreach (string skill in new[] { "magic", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(60));
            var staff = database.FindItem("pine_staff");
            session.Inventory.Add(staff.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Tool, staff));
            var area = database.CombatAreas[0];
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies[0], "magic"));
            int bare = session.Combat.PlayerDamage();
            var robe = database.FindItem("stormweave_cloth_robe");
            session.Inventory.Add(robe.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("magic", EquipmentSlot.Chest, robe));
            Assert.Greater(session.Combat.PlayerDamage(), bare);
        }

        [Test]
        public void OldSavesGetThreadForTwineAndGoldForRemovedHerbs()
        {
            var database = Database();
            foreach (string id in RetiredItems.Ids.Concat(ReplacedItems.Ids)) Assert.IsNull(database.FindItem(id), $"{id} is gone");
            foreach (string id in ReplacedItems.Ids)
            {
                Assert.IsTrue(ReplacedItems.TryGet(id, out var now));
                Assert.IsNotNull(database.FindItem(now.id), $"{id} becomes {now.id}");
            }

            var save = new SaveData { createdUtcTicks = DateTime.UtcNow.Ticks, gold = 5 };
            save.items.Add(new ItemCountEntry { id = "flax_twine", count = 7 });
            save.items.Add(new ItemCountEntry { id = "linen_thread", count = 3 });
            save.items.Add(new ItemCountEntry { id = "silkgrass", count = 11 });
            save.items.Add(new ItemCountEntry { id = "yarrow", count = 4 });
            var session = GameSession.FromSave(0, save, database);
            for (int load = 0; load < 2; load++)
            {
                Assert.AreEqual(17, session.Inventory.Count("linen_thread"), "7 twine are 14 thread, added to the 3");
                Assert.AreEqual(11, session.Inventory.Count("frostlace"));
                Assert.AreEqual(0, session.Inventory.Count("flax_twine") + session.Inventory.Count("silkgrass") + session.Inventory.Count("yarrow"));
                Assert.AreEqual(5 + 4 * RetiredItems.ValueOf("yarrow"), session.Gold);
                Assert.AreEqual(1, session.Skills.GetLevel("weaving"));
                session = GameSession.FromSave(0, session.ToSaveData(DateTime.UtcNow), database); // nothing converts twice
            }
            save.currentActionId = "herbalism.silkgrass";
            save.skills.Add(new SkillXpEntry { id = "herbalism", xp = XpTable.XpForLevel(40) });
            Assert.AreEqual("herbalism.frostlace", GameSession.FromSave(0, save, database).Runner.Current?.Id, "carries on gathering");
        }
    }
}
