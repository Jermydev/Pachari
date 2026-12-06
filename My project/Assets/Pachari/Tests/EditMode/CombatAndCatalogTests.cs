using System.Collections.Generic;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Checks against the real game data: the bank can name every item, and the combat
    /// panel is only redrawn when a blow lands.</summary>
    public class CombatAndCatalogTests
    {
        private const string DatabasePath = "Assets/Pachari/Data/SkillDatabase.asset";
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>(DatabasePath);
            Assert.IsNotNull(database, $"No skill database at {DatabasePath}");
            database.ClearIndex();
        }

        /// <summary>Every item the game can put in the bank: gathered, crafted, farmed, gear and loot.</summary>
        private IEnumerable<ItemDefinition> AllBankableItems()
        {
            foreach (var skill in database.Skills)
            {
                if (skill == null) continue;
                foreach (var action in skill.Actions)
                {
                    if (action == null) continue;
                    if (action.Item != null) yield return action.Item;
                    foreach (var ingredient in action.Ingredients)
                        if (ingredient.item != null) yield return ingredient.item;
                }
                foreach (var crop in skill.Crops)
                {
                    if (crop?.SeedItem != null) yield return crop.SeedItem;
                    if (crop?.ProduceItem != null) yield return crop.ProduceItem;
                }
                foreach (var gear in skill.EquipmentItems)
                    if (gear != null) yield return gear;
            }
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    foreach (var drop in enemy.Drops)
                        if (drop?.Item != null) yield return drop.Item;
            foreach (var dungeon in database.Dungeons)
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item != null) yield return drop.Item;
        }

        [Test]
        public void BankCanLookUpEveryItemByItsId()
        {
            // The bank shows an item by looking its id up. Seeds, crops, gear and combat loot have
            // no gathering action, so a lookup through actions alone showed their raw ids.
            int checkedItems = 0;
            foreach (var item in AllBankableItems())
            {
                var found = database.FindItem(item.Id);
                Assert.AreSame(item, found, $"'{item.Id}' can't be found by id, so the bank can't name it");
                Assert.IsFalse(string.IsNullOrEmpty(found.DisplayName), $"'{item.Id}' has no display name");
                checkedItems++;
            }
            Assert.Greater(checkedItems, 50);
        }

        [Test]
        public void CombatPanelIsOnlyRedrawnWhenABlowLands()
        {
            var skills = new PlayerSkills();
            var inventory = new Inventory();
            var equipment = new EquipmentLoadout();
            var combat = new CombatManager(skills, inventory, equipment, database);

            CombatAreaDefinition area = null;
            foreach (var a in database.CombatAreas)
                if (a != null && a.Enemies.Count > 0 && combat.CanEnter(a.RequiredLevel)) { area = a; break; }
            Assert.IsNotNull(area, "No combat area open at level 1");
            Assert.IsTrue(combat.StartAreaCombat(area, area.Enemies[0], "melee"));

            int redraws = 0;
            combat.Changed += () => redraws++;
            // Up to just before the first blow (melee swings every 2.1 s): nothing has happened yet.
            float firstBlow = UnityEngine.Mathf.Min(2.1f, area.Enemies[0].AttackInterval);
            int quietFrames = (int)(firstBlow * 60f) - 2;
            for (int frame = 0; frame < quietFrames; frame++) combat.Tick(1f / 60f);
            Assert.AreEqual(0, redraws, "The panel was redrawn on frames where nothing happened");

            // Four more seconds (240 frames): blows land and each redraws the panel, far fewer
            // times than once a frame.
            for (int frame = 0; frame < 240; frame++) combat.Tick(1f / 60f);
            Assert.That(redraws, Is.InRange(1, 20));
        }
    }
}
