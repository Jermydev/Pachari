using System.Linq;
using NUnit.Framework;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// Fibre plants (Herbalism) spin into twine (Leatherworking); twine strings bows, crossbows and
    /// fishing rods (Woodworking); a rod in Fishing's Tool slot decides which fish can be caught.
    /// </summary>
    public class FishingRodTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private static readonly string[] Fibres = { "flax", "hemp", "silkgrass", "moonreed", "spidervine", "starsilk" };

        private static SkillDatabase Database()
        {
            var database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, "SkillDatabase asset missing");
            database.ClearIndex();
            return database;
        }

        [Test]
        public void HerbalismPicksSixFibrePlantsThatLeatherworkingSpinsIntoTwine()
        {
            var database = Database();
            var herbalism = database.Get("herbalism");
            var leatherworking = database.Get("leatherworking");
            Assert.AreEqual(25, herbalism.Actions.Count);
            foreach (string fibre in Fibres)
            {
                var pick = herbalism.Actions.SingleOrDefault(a => a.Item.Id == fibre);
                Assert.IsNotNull(pick, $"Herbalism gathers {fibre}");
                var spin = leatherworking.Actions.SingleOrDefault(a => a.Item != null && a.Item.Id == $"{fibre}_twine");
                Assert.IsNotNull(spin, $"Leatherworking spins {fibre} twine");
                Assert.AreEqual(pick.RequiredLevel, spin.RequiredLevel, spin.DisplayName);
                Assert.IsTrue(spin.Ingredients.Any(i => i.item == pick.Item), spin.DisplayName);
                Assert.IsNotNull(spin.Item.Icon, $"{spin.Item.DisplayName} has no icon");
            }
            foreach (string gone in new[] { "clover", "dandelion", "marigold", "mandrake", "frostleaf", "sunfire_lily" })
                Assert.IsNull(database.FindItem(gone), $"{gone} was replaced by a fibre plant");
        }

        [Test]
        public void BowsAndCrossbowsFromFlaxLevelUpNeedTwine()
        {
            var woodworking = Database().Get("woodworking");
            var strung = woodworking.Actions.Where(a => a.Category == "Bows" || a.Category == "Crossbows").ToList();
            Assert.Greater(strung.Count, 20);
            foreach (var action in strung)
            {
                bool twine = action.Ingredients.Any(i => i.item != null && i.item.Id.EndsWith("_twine"));
                Assert.AreEqual(action.RequiredLevel >= 8, twine, $"{action.DisplayName} (level {action.RequiredLevel})");
            }
        }

        [Test]
        public void EveryFishNeedsARodAndEachRodUnlocksTheNextFish()
        {
            var database = Database();
            var rods = database.EquipmentFor("fishing")
                .Where(i => i.EquipmentSlot == EquipmentSlot.Tool && i.Id.EndsWith("_rod") && i.ToolTier > 0)
                .OrderBy(i => i.ToolTier).ToList();
            Assert.AreEqual(7, rods.Count);
            Assert.AreEqual("wooden_rod", rods[0].Id);
            Assert.AreEqual(1, rods[0].RequiredSkillLevel);
            foreach (var rod in rods)
            {
                Assert.AreEqual(0, rod.SkillXpBonusPercent + rod.ActionSpeedBonusPercent + rod.YieldBonusPercent, $"{rod.DisplayName}: unlock only");
                Assert.IsNotNull(rod.Icon, $"{rod.DisplayName} has no icon");
                var made = database.FindSourceAction(rod.Id);
                Assert.IsNotNull(made, $"{rod.DisplayName} is crafted");
                Assert.AreEqual("woodworking", made.Skill.Id);
                Assert.AreEqual(rod.ToolTier > 1, made.Ingredients.Any(i => i.item.Id.EndsWith("_twine")), made.DisplayName);
            }

            var fishing = database.Get("fishing");
            foreach (var fish in fishing.Actions)
            {
                Assert.GreaterOrEqual(fish.RequiredToolTier, 1, $"{fish.DisplayName} needs a rod");
                var rod = database.ToolForTier("fishing", fish.RequiredToolTier);
                Assert.IsNotNull(rod, fish.DisplayName);
                Assert.LessOrEqual(rod.RequiredSkillLevel, fish.RequiredLevel, $"{fish.DisplayName}: its rod is wearable by then");
            }
            Assert.AreEqual(7, fishing.Actions.Max(a => a.RequiredToolTier));
        }

        [Test]
        public void RunnerCatchesOnlyWithAGoodEnoughRod()
        {
            var database = Database();
            var fishing = database.Get("fishing");
            var minnow = fishing.Actions.OrderBy(a => a.RequiredLevel).First();
            var hard = fishing.Actions.First(a => a.RequiredToolTier == 2);
            var skills = new PlayerSkills();
            skills.AddXp("fishing", XpTable.XpForLevel(hard.RequiredLevel));
            var inventory = new Inventory(50);
            var loadout = new EquipmentLoadout();
            var runner = new ActionRunner(skills, inventory, loadout, database);

            Assert.IsFalse(runner.TryStart(minnow), "no rod, no fishing");
            inventory.Add("wooden_rod", 1);
            Assert.IsTrue(loadout.TryEquip("fishing", EquipmentSlot.Tool, database.FindItem("wooden_rod"), inventory, 99));
            Assert.IsTrue(runner.TryStart(minnow));
            Assert.IsFalse(runner.TryStart(hard), "a Wooden Rod can't catch tier 2 fish");

            runner.TryStart(minnow);
            loadout.Unequip("fishing", EquipmentSlot.Tool, inventory);
            bool stopped = false;
            runner.ToolMissing += _ => stopped = true;
            Assert.AreEqual(0, runner.Tick(minnow.Duration * 2));
            Assert.IsTrue(stopped);
            Assert.IsNull(runner.Current);
        }
    }
}
