using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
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

        [TestCase("melee", "melee_helmet_kit", "magic_helmet_kit", "ranged_helmet_kit")]
        [TestCase("ranged", "ranged_helmet_kit", "melee_helmet_kit", "magic_helmet_kit")]
        [TestCase("magic", "magic_helmet_kit", "ranged_helmet_kit", "melee_helmet_kit")]
        public void ArmourPickerAndEquipUseTheSameClass(string style, string allowed, string wrong, string other)
        {
            var bank = new Inventory();
            var rack = new EquipmentLoadout();
            var combat = new CombatManager(new PlayerSkills(), bank, rack, database);
            var helmets = database.WearableBy(style).Where(i => i.Fits(style, EquipmentSlot.Helmet)).ToList();
            foreach (string id in new[] { allowed, wrong, other })
            {
                var item = database.FindItem(id);
                Assert.IsTrue(bank.Add(id, 1));
                Assert.AreEqual(id == allowed, helmets.Contains(item), id);
                Assert.AreEqual(id == allowed, combat.TryEquipItem(style, EquipmentSlot.Helmet, item), id);
                Assert.AreEqual(id == allowed ? 0 : 1, bank.Count(id));
            }
            Assert.AreEqual(allowed, rack.GetItemId(style, EquipmentSlot.Helmet));
            var offers = ShopCatalog.GetOffers(database).Where(o => o.Category == ItemDefinition.ClassName(style)).ToList();
            CollectionAssert.AreEquivalent(new[] { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots },
                offers.Select(o => o.Item.EquipmentSlot).ToArray());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OldSharedLeatherAndRangerHoodBothSurviveReload(bool reverse)
        {
            var save = new SaveData { createdUtcTicks = System.DateTime.UtcNow.Ticks };
            save.skills.Add(new SkillXpEntry { id = "defence", xp = XpTable.XpForLevel(10) });
            save.equipment.Add(new EquipmentEntry { skillId = "defence", slot = EquipmentSlot.Helmet, itemId = "chicken_leather_hood" });
            save.equipment.Add(new EquipmentEntry { skillId = "ranged", slot = EquipmentSlot.Helmet, itemId = "ranged_helmet_kit" });
            if (reverse) save.equipment.Reverse();
            var session = GameSession.FromSave(0, save, database);
            session = GameSession.FromSave(0, session.ToSaveData(System.DateTime.UtcNow), database);
            Assert.IsNull(session.Equipment.GetItemId("melee", EquipmentSlot.Helmet));
            foreach (string id in new[] { "chicken_leather_hood", "ranged_helmet_kit" })
                Assert.AreEqual(1, session.Inventory.Count(id) + session.Equipment.All.Count(e => e.itemId == id), id);
            Assert.IsNotNull(session.Equipment.GetItemId("ranged", EquipmentSlot.Helmet));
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
        public void AreasHaveDistinctIllustratedEnemies()
        {
            var enemies = database.CombatAreas.SelectMany(area => area.Enemies).ToList();
            Assert.GreaterOrEqual(enemies.Count, 40);
            foreach (var area in database.CombatAreas)
                Assert.That(area.Enemies.Count, Is.InRange(5, 6), area.DisplayName);
            Assert.IsTrue(enemies.All(enemy => enemy.Icon != null));
            Assert.AreEqual(enemies.Count, enemies.Select(enemy => enemy.Icon).Distinct().Count());
        }

        [Test]
        public void EliteChestsMatchEveryDisplayedPercentageAndAwardOneStack()
        {
            Assert.IsNotEmpty(database.Dungeons);
            foreach (var dungeon in database.Dungeons)
            {
                Assert.IsTrue(dungeon.Waves.Last().Enemy.IsBoss, dungeon.Id);
                Assert.IsNotNull(dungeon.Chest, dungeon.Id);
                Assert.AreSame(dungeon, database.DungeonForChest(dungeon.Chest.Id));
                Assert.AreSame(dungeon.Chest, database.FindItem(dungeon.Chest.Id));
                var tickets = Enumerable.Range(0, 100).Select(dungeon.RewardAt).ToArray();
                Assert.IsFalse(tickets.Contains(null), dungeon.Id);
                int previous = 100;
                foreach (var drop in dungeon.ChestDrops)
                {
                    Assert.IsNotNull(drop.Item.Icon, drop.Item.Id);
                    Assert.LessOrEqual(drop.ChancePercent, previous);
                    Assert.AreEqual(drop.ChancePercent, tickets.Count(t => t == drop), drop.Item.Id);
                    previous = drop.ChancePercent;
                }
                var bank = new Inventory(1);
                bank.Add(dungeon.Chest.Id, 2);
                Assert.IsFalse(dungeon.TryOpen(bank), "No free slot for a new stack");
                Assert.AreEqual(2, bank.Count(dungeon.Chest.Id));
                bank.TryRemove(dungeon.Chest.Id, 1);
                Assert.IsTrue(dungeon.TryOpen(bank), "The last chest frees its own slot");
                Assert.AreEqual(0, bank.Count(dungeon.Chest.Id));
                Assert.AreEqual(1, bank.UsedSlots);
                Assert.IsTrue(dungeon.ChestDrops.Any(d => bank.Count(d.Item.Id) >= d.MinimumQuantity &&
                    bank.Count(d.Item.Id) <= d.MaximumQuantity));
                Assert.IsFalse(dungeon.TryOpen(bank));
            }
        }

        [Test]
        public void FullBankHoldsAnEliteChestAcrossSavesAndDeliversOnlyOnce()
        {
            var now = System.DateTime.UtcNow;
            var session = GameSession.CreateNew(-1, "Chest test", now, database);
            string chestId = database.Dungeons.First().Chest.Id;
            foreach (var item in database.AllItems)
            {
                if (session.Inventory.IsFull) break;
                if (item.Id != chestId) session.Inventory.Set(item.Id, 1);
            }
            Assert.IsTrue(session.Inventory.IsFull);
            var save = session.ToSaveData(now);
            save.pendingCombatLoot.Add(new ItemCountEntry { id = chestId, count = 1 });
            var full = GameSession.FromSave(-1, save, database);
            full.Combat.Tick(1f);
            Assert.AreEqual(0, full.Inventory.Count(chestId));
            Assert.AreEqual(1, full.Combat.PendingLoot.Count);
            var reloaded = GameSession.FromSave(-1, full.ToSaveData(now), database);
            reloaded.Inventory.Set(reloaded.Inventory.Slots[0], 0);
            reloaded.Combat.Tick(1f);
            reloaded.Combat.Tick(1f);
            Assert.AreEqual(1, reloaded.Inventory.Count(chestId));
            Assert.AreEqual(0, reloaded.Combat.PendingLoot.Count);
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

        [Test]
        public void AutoHealOnlyConsumesTheSelectedPotionFromTheBank()
        {
            var skills = new PlayerSkills();
            var inventory = new Inventory();
            var equipment = new EquipmentLoadout();
            var combat = new CombatManager(skills, inventory, equipment, database);
            var potion = database.FindItem("grand_health_potion");
            Assert.IsNotNull(potion);
            Assert.Greater(potion.HealingAmount, 0);
            inventory.Add(potion.Id, 5);
            typeof(CombatManager).GetField("playerHealth", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(combat, 9);
            var autoHeal = typeof(CombatManager).GetMethod("AutoDrinkPotions", BindingFlags.Instance | BindingFlags.NonPublic);

            autoHeal.Invoke(combat, null);
            Assert.AreEqual(9, combat.PlayerHealth, "Banked potions must not auto-heal until this potion type is equipped.");
            Assert.AreEqual(5, inventory.Count(potion.Id));

            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Potion, potion));
            Assert.AreEqual(5, inventory.Count(potion.Id), "Selecting a potion type should leave the stack in the bank.");
            autoHeal.Invoke(combat, null);
            Assert.AreEqual(combat.PlayerMaximumHealth, combat.PlayerHealth);
            Assert.AreEqual(4, inventory.Count(potion.Id));
        }

        [Test]
        public void DefeatedEnemyStaysAtZeroUntilItsRespawnDelayPasses()
        {
            var combat = new CombatManager(new PlayerSkills(), new Inventory(), new EquipmentLoadout(), database);
            CombatAreaDefinition area = null;
            foreach (var candidate in database.CombatAreas)
                if (candidate != null && candidate.Enemies.Count > 0 && combat.CanEnter(candidate.RequiredLevel))
                { area = candidate; break; }
            Assert.IsNotNull(area);
            var enemy = area.Enemies[0];
            Assert.IsTrue(combat.StartAreaCombat(area, enemy, "melee"));

            int guard = 0;
            while (!combat.IsEnemyDefeated && combat.IsActive && guard++ < 2400) combat.Tick(.05f);
            Assert.IsTrue(combat.IsEnemyDefeated, "The test enemy should be defeated before the timeout.");
            Assert.AreEqual(0, combat.EnemyHealth);
            Assert.IsTrue(combat.IsEnemyRespawning);

            combat.Tick(1f);
            Assert.AreEqual(0, combat.EnemyHealth, "The enemy should remain visibly defeated during the delay.");
            combat.Tick(CombatManager.EnemyRespawnDelaySeconds);
            Assert.IsFalse(combat.IsEnemyDefeated);
            Assert.Greater(combat.EnemyHealth, 0);
        }

        [TestCase("oak_bow", "oak_crossbow")]
        [TestCase("elderwood_bow", "elderwood_crossbow")]
        public void CrossbowsShootSlowerAndHitHarderThanBows(string bowId, string crossbowId)
        {
            // Seconds to the first shot and the health it takes off, against a foe that survives it.
            (float seconds, int damage) FirstShot(string weaponId)
            {
                var skills = new PlayerSkills();
                skills.SetXp("ranged", Pachari.Skills.XpTable.XpForLevel(99));
                skills.SetXp("defence", Pachari.Skills.XpTable.XpForLevel(99));
                var inventory = new Inventory();
                var equipment = new EquipmentLoadout();
                var combat = new CombatManager(skills, inventory, equipment, database);
                var weapon = database.FindItem(weaponId);
                Assert.IsTrue(inventory.Add(weaponId, 1));
                Assert.IsTrue(combat.TryEquipItem("ranged", EquipmentSlot.Tool, weapon), weaponId);
                var area = database.CombatAreas.OrderByDescending(a => a.Enemies.Max(e => e.MaximumHealth)).First();
                var enemy = area.Enemies.OrderByDescending(e => e.MaximumHealth).First();
                Assert.IsTrue(combat.StartAreaCombat(area, enemy, "ranged"));
                float time = 0;
                while (combat.EnemyHealth == enemy.MaximumHealth && time < 10f) { combat.Tick(.01f); time += .01f; }
                return (time, enemy.MaximumHealth - combat.EnemyHealth);
            }

            var bow = FirstShot(bowId);
            var crossbow = FirstShot(crossbowId);
            Assert.Greater(crossbow.seconds, bow.seconds * 1.3f);
            Assert.Greater(crossbow.damage, bow.damage * 1.4f);
            // Slower shots are paid back: a little more damage over time, not a lot.
            Assert.That(crossbow.damage / crossbow.seconds / (bow.damage / bow.seconds), Is.InRange(1f, 1.2f));
        }
        [Test]
        public void RetiredItemsInAnOldSaveAreSoldOnLoad()
        {
            var save = new SaveData { profileName = "Retired Test", createdUtcTicks = System.DateTime.UtcNow.Ticks, gold = 100 };
            save.items.Add(new ItemCountEntry { id = "lead_ore", count = 728 });
            save.items.Add(new ItemCountEntry { id = "gold_bar", count = 2 });
            save.items.Add(new ItemCountEntry { id = "copper_ore", count = 5 });
            save.equipment.Add(new EquipmentEntry { skillId = "ranged", slot = EquipmentSlot.Tool, itemId = "willow_bow" });
            var session = GameSession.FromSave(0, save, database);
            long expected = 100 + 728 * RetiredItems.ValueOf("lead_ore") + 2 * RetiredItems.ValueOf("gold_bar")
                + RetiredItems.ValueOf("willow_bow");
            Assert.AreEqual(expected, session.Gold);
            Assert.AreEqual(0, session.Inventory.Count("lead_ore"));
            Assert.AreEqual(0, session.Inventory.Count("gold_bar"));
            Assert.AreEqual(5, session.Inventory.Count("copper_ore"), "kept items stay in the bank");
            Assert.IsFalse(session.Equipment.All.Any(e => e.itemId == "willow_bow"));
            // The converted save no longer mentions them.
            var resaved = session.ToSaveData(System.DateTime.UtcNow);
            Assert.IsFalse(resaved.items.Any(e => RetiredItems.Contains(e.id)));
        }

        [Test]
        public void EveryItemCanBeObtained()
        {
            var session = GameSession.CreateNew(-1, "Sources", System.DateTime.UtcNow, database);
            session.Merchant.ForceAppear();
            var enemies = database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)));
            var crops = database.Skills.SelectMany(s => s.Crops);
            var found = new System.Collections.Generic.HashSet<ItemDefinition>(
                database.Skills.SelectMany(s => s.Actions).SelectMany(a => session.Runner.OutputsOf(a))
                .Concat(crops.SelectMany(c => new[] { c.SeedItem, c.ProduceItem }))
                .Concat(enemies.SelectMany(e => e.Drops).Select(d => d.Item))
                .Concat(database.Dungeons.SelectMany(d => d.ChestDrops.Select(x => x.Item).Append(d.Chest)))
                .Concat(ShopCatalog.GetOffers(database).Select(o => o.Item))
                .Concat(session.Merchant.Offers.Select(o => o.Item))
                .Concat(session.Quests.Definitions.SelectMany(q => session.Quests.GetResolvedRewards(q)).Select(r => r.item))
                .Concat(session.Inventory.All.Select(i => database.FindItem(i.Key))));
            foreach (var chest in found.ToList()) found.UnionWith(chest.ChestLoot.Select(l => l.item));
            CollectionAssert.IsEmpty(database.AllItems.Where(i => !found.Contains(i)).Select(i => i.Id));
        }

        [Test]
        public void MerchantCharmHasLimitedStockAndChargesItsListedGoldPrice()
        {
            var save = new SaveData
            {
                profileName = "Merchant Test",
                createdUtcTicks = System.DateTime.UtcNow.Ticks,
                gold = 1_000_000
            };
            var session = GameSession.FromSave(0, save, database);
            var charm = database.FindItem("gloamward_charm");
            Assert.IsNotNull(charm, "The merchant-only charm must be in the item catalog.");
            Assert.IsTrue(charm.Fits("combat", EquipmentSlot.Charm));
            session.Merchant.ForceAppear();

            Assert.IsTrue(session.Merchant.TryPurchase(charm.Id, session));
            Assert.AreEqual(625_000, session.Gold);
            Assert.AreEqual(1, session.Inventory.Count(charm.Id));
            Assert.IsFalse(session.Merchant.TryPurchase(charm.Id, session), "One-of-a-kind stock must not be sold twice.");
            Assert.AreEqual(0, System.Linq.Enumerable.First(session.Merchant.Offers, offer => offer.Item.Id == charm.Id).StockRemaining);
        }
    }
}
