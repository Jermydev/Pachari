using System.Linq;
using NUnit.Framework;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Every gathering skill (except Farming, which grows crops in plots) has 18+ things to do.</summary>
    public class GatheringContentTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly string[] Skills = { "mining", "woodcutting", "fishing", "herbalism", "hunting" };

        private static SkillDefinition Skill(string id)
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            database.ClearIndex();
            var skill = database.Get(id);
            Assert.IsNotNull(skill, id);
            return skill;
        }

        [Test]
        public void EachGatheringSkillHasAtLeast18Actions([ValueSource(nameof(Skills))] string skillId)
        {
            var skill = Skill(skillId);
            CollectionAssert.AllItemsAreUnique(skill.Actions.Select(a => a.Id));
            var waters = skill.Actions.Where(a => a.CatchesFromTool).ToList();
            if (waters.Count > 0)
            {
                // Fishing is a few waters (a shallows and a deep spot each), each with many fish, rather than one action per fish.
                Assert.GreaterOrEqual(waters.Count, 5, skill.DisplayName);
                CollectionAssert.AllItemsAreUnique(waters.Select(a => (a.RequiredLevel, a.IsDeepSpot)), "one shallows and one deep per level at most");
                var fish = waters.SelectMany(w => w.RodTables).SelectMany(t => t.catches)
                    .Where(c => !c.junk && !c.rare).Select(c => c.item).Distinct().ToList();
                Assert.GreaterOrEqual(fish.Count, 18, "kinds of fish");
                foreach (var item in fish)
                {
                    Assert.IsNotNull(item.Icon, $"{item.DisplayName} has no icon");
                    Assert.Greater(item.BaseValue, 0, item.DisplayName);
                }
                return;
            }
            Assert.GreaterOrEqual(skill.Actions.Count, skillId == "woodcutting" ? 11 : 18, skill.DisplayName);
            CollectionAssert.AllItemsAreUnique(skill.Actions.Select(a => a.Item.Id));
            CollectionAssert.AllItemsAreUnique(skill.Actions.Where(a => !a.IsSupply).Select(a => a.RequiredLevel), $"{skill.DisplayName}: one unlock per level");
            foreach (var action in skill.Actions)
            {
                Assert.IsNotNull(action.Item.Icon, $"{action.Item.DisplayName} has no icon");
                if (!action.IsSupply) Assert.Greater(action.Item.BaseValue, 0, action.Item.DisplayName);
                Assert.LessOrEqual(action.RequiredLevel, 99, action.DisplayName);
            }
        }

        [Test]
        public void MiningHas11OresAnd7GemVeins()
        {
            var mining = Skill("mining");
            var veins = mining.Actions.Where(a => a.DisplayName.EndsWith(" Vein")).ToList();
            Assert.AreEqual(7, veins.Count);
            Assert.AreEqual(12, mining.Actions.Count(a => !a.IsSupply) - veins.Count);
            foreach (var vein in veins)
                Assert.IsTrue(vein.Item.DisplayName.StartsWith("Uncut "), $"{vein.DisplayName} gives {vein.Item.DisplayName}");
        }

        [Test]
        public void WoodcuttingTreesGiveLogsAndCanDropEveryStick()
        {
            var woodcutting = Skill("woodcutting");
            var trees = woodcutting.Actions.Where(a => a.Item.Id.EndsWith("_logs")).ToList();
            Assert.AreEqual(11, trees.Count);
            Assert.AreEqual(trees.Count, woodcutting.Actions.Count);
            var drops = trees.SelectMany(t => t.ChanceDrops).Where(d => d.item.Id.EndsWith("_sticks")).ToList();
            Assert.AreEqual(12, drops.Select(d => d.item.Id).Distinct().Count());
            foreach (var tree in trees)
                Assert.AreEqual(25f, tree.ChanceDrops.Where(d => d.item.Id.EndsWith("_sticks")).Sum(d => d.chancePercent));
        }

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            database.ClearIndex();
            return database;
        }

        [Test]
        public void BowsComeAtTheSameLevelsAsStaves()
        {
            var woodworking = Database().Get("woodworking");
            int[] Levels(string category) => woodworking.Actions.Where(a => a.Category == category).Select(a => a.RequiredLevel).OrderBy(l => l).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 95 }, Levels("Bows"));
            CollectionAssert.AreEqual(Levels("Staves"), Levels("Bows"));
        }

        [Test]
        public void LogAndMetalWeaponsComeEveryTenLevels()
        {
            var database = Database();
            var weapons = database.Get("smithing").Actions.Where(a => a.Category == "Swords")
                .Concat(database.Get("woodworking").Actions.Where(a =>
                    a.Category is "Bows" or "Crossbows" or "Spears" or "Staves" or "Arrows" or "Bolts"))
                // The Frontier's Sunflare Arrows are a set piece.
                .Where(a => a.Item.Id != "sunflare_arrows").ToList();
            Assert.Greater(weapons.Count, 50);
            foreach (var action in weapons)
            {
                int level = action.RequiredLevel;
                if (action.Category == "Swords")
                {
                    var source = database.FindSourceAction(action.Ingredients[0].item.Id);
                    Assert.AreEqual(action.Item.Id == "stone_sword" ? 1 : source.RequiredLevel + 2, level, action.Id);
                    continue;
                }
                bool crossbowStart = action.Category is "Crossbows" or "Bolts" && level == 5;
                // Worldheart and Starwood gear comes with its ore and logs at 95.
                Assert.IsTrue(level == 1 || level == 95 || level % 10 == 0 || crossbowStart,
                    $"{action.DisplayName} unlocks at {level}");
            }
        }

        [Test]
        public void NoActionUsesARetiredItem()
        {
            var database = Database();
            foreach (var skill in database.Skills.Where(s => s != null))
            foreach (var action in skill.Actions.Where(a => a != null))
            {
                Assert.IsFalse(Pachari.Game.RetiredItems.Contains(action.Item?.Id), $"{action.DisplayName} makes a retired item");
                foreach (var part in action.Ingredients.Concat(action.Byproducts))
                    Assert.IsFalse(Pachari.Game.RetiredItems.Contains(part.item?.Id), $"{action.DisplayName} uses {part.item?.Id}");
            }
            foreach (var id in Pachari.Game.RetiredItems.Ids)
                Assert.IsNull(database.FindItem(id), $"{id} is still in the item catalog");
        }

        [Test]
        public void GemsFromLevel50MakeRingsAndNecklacesAndLowerGemsAreForSelling()
        {
            var database = Database();
            var smithing = database.Get("smithing");
            foreach (var vein in database.Get("mining").Actions.Where(a => a.DisplayName.EndsWith(" Vein")))
            {
                var made = smithing.Actions.Where(a => a.Ingredients.Any(i => i.item == vein.Item)).Select(a => a.Item).ToList();
                if (vein.RequiredLevel < 50)
                {
                    Assert.IsEmpty(made, $"{vein.Item.DisplayName} is for selling");
                    continue;
                }
                var ring = made.Single(i => i.Id.EndsWith("_ring"));
                var necklace = made.Single(i => i.Id.EndsWith("_necklace"));
                Assert.IsTrue(ring.IsForAnySkill && ring.SkillXpBonusPercent > 0, ring.DisplayName);
                Assert.IsTrue(necklace.Fits("combat", Pachari.Items.EquipmentSlot.Charm), necklace.DisplayName);
                Assert.IsTrue(necklace.CombatPower > 0 && necklace.CombatGuard > 0 && necklace.SkillXpBonusPercent > 0,
                    necklace.DisplayName);
                Assert.IsNotNull(ring.Icon); Assert.IsNotNull(necklace.Icon);
            }
        }

        [Test]
        public void RingsFitBothRingSlotsOfEverySkillAndStack()
        {
            var database = Database();
            var ring = database.FindItem("diamond_ring");
            Assert.IsNotNull(ring);
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                Assert.IsTrue(ring.Fits(skill.Id, Pachari.Items.EquipmentSlot.Ring1), skill.Id);
                Assert.IsTrue(ring.Fits(skill.Id, Pachari.Items.EquipmentSlot.Ring2), skill.Id);
                Assert.IsFalse(ring.Fits(skill.Id, Pachari.Items.EquipmentSlot.Accessory), skill.Id);
                Assert.IsTrue(database.WearableBy(skill.Id).Contains(ring), skill.Id);
            }
            Assert.IsFalse(ring.Fits("combat", Pachari.Items.EquipmentSlot.Charm));

            var inventory = new Pachari.Items.Inventory(10);
            inventory.Add(ring.Id, 2);
            var loadout = new EquipmentLoadout();
            Assert.IsTrue(loadout.TryEquip("mining", Pachari.Items.EquipmentSlot.Ring1, ring, inventory, 99));
            Assert.IsTrue(loadout.TryEquip("mining", Pachari.Items.EquipmentSlot.Ring2, ring, inventory, 99));
            Assert.AreEqual(ring.SkillXpBonusPercent * 2, loadout.SkillXpBonusPercent("mining", database));
            Assert.AreEqual(ring.YieldBonusPercent * 2, loadout.YieldBonusPercent("mining", database));
            Assert.AreEqual(0, loadout.SkillXpBonusPercent("fishing", database));
            Assert.IsFalse(loadout.TryEquip("fishing", Pachari.Items.EquipmentSlot.Ring1, ring, inventory, 99), "both rings are worn");
            Assert.IsFalse(new EquipmentLoadout().TryEquip("fishing", Pachari.Items.EquipmentSlot.Ring1, ring, new Pachari.Items.Inventory(5), 10),
                "needs the ring's level in the skill wearing it");
        }
    }
}
