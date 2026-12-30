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

        [Test] public void ArmourPickerAndEquipUseTheSameClass() => Cases.Run(this);
        [Case("melee", "melee_helmet_kit", "magic_helmet_kit", "ranged_helmet_kit")]
        [Case("ranged", "ranged_helmet_kit", "melee_helmet_kit", "magic_helmet_kit")]
        [Case("magic", "magic_helmet_kit", "ranged_helmet_kit", "melee_helmet_kit")]
        private void ArmourPickerAndEquipUseTheSameClass(string style, string allowed, string wrong, string other)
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
        public void FullSetsAreIndependentAndRequireAllFourMatchingPieces()
        {
            var session = GameSession.CreateNew(-1, "Sets", System.DateTime.UtcNow, database);
            var gear = session.Equipment;
            var pieces = database.AllItems.Where(i => i.ArmourStyle != null).ToList();
            Assert.IsFalse(pieces.Any(i => i.RequiredSkillLevel < 40 && SmithingArmourSet.ForPiece(i.Id) != null));
            var groups = pieces.GroupBy(i => SmithingArmourSet.ForPiece(i.Id)).Where(g => g.Key != null).ToArray();
            Assert.AreEqual(21, groups.Length);
            foreach (var group in groups)
            {
                var set = group.Key;
                Assert.AreEqual(4, group.Count(), set.Name);
                int worn = 0;
                foreach (var item in group) gear.DestroyEquipped(set.Style, item.EquipmentSlot); // from nothing: newer pieces would count for the older set
                foreach (var item in group)
                {
                    Assert.AreEqual(item.ArmourStyle, set.Style);
                    session.Inventory.Add(item.Id, 1);
                    Assert.IsTrue(gear.TryEquip(set.Style, item.EquipmentSlot, item, session.Inventory, 99), item.Id);
                    Assert.AreEqual(++worn, set.CountWorn(gear));
                    Assert.AreEqual(worn == 4 ? set : null, session.Combat.SetFor(set.Style));
                }
                Assert.IsTrue(gear.Unequip(set.Style, EquipmentSlot.Legs, session.Inventory));
                Assert.IsNull(session.Combat.SetFor(set.Style));
                Assert.IsTrue(gear.TryEquip(set.Style, EquipmentSlot.Legs, group.Single(i => i.EquipmentSlot == EquipmentSlot.Legs), session.Inventory, 99));
            }
            foreach (var style in new[] { "melee", "magic", "ranged" })
                Assert.AreEqual(style, session.Combat.SetFor(style).Style);
        }

        [Test]
        public void RelicsConsumeOnlyBankedCopiesAndRemainSkillSpecific()
        {
            var recipes = database.Get("smithing").Actions.Where(a => a.Category == "Relics").ToList();
            Assert.AreEqual(10, recipes.Count);
            var enemies = database.CombatAreas.SelectMany(a => a.Enemies).ToList();
            foreach (var recipe in recipes)
            {
                var ingredient = recipe.Ingredients.Single();
                var original = ingredient.item;
                var elite = recipe.Item;
                Assert.AreEqual(100, ingredient.quantity);
                Assert.IsNotNull(original.Icon);
                Assert.IsNotNull(elite.Icon);
                Assert.AreNotEqual(original.Icon, elite.Icon);
                Assert.IsTrue(elite.Fits(original.EquipmentSkillId, original.EquipmentSlot));
                Assert.Greater(elite.SkillXpBonusPercent, original.SkillXpBonusPercent);
                Assert.AreEqual(1, enemies.SelectMany(e => e.Drops).Count(d => d.Item == original));
                Assert.IsFalse(enemies.SelectMany(e => e.Drops).Any(d => d.Item == elite));
                var session = GameSession.CreateNew(-1, "Forge", System.DateTime.UtcNow, database);
                session.Skills.SetXp("smithing", XpTable.MaxXp);
                session.Inventory.Add(original.Id, 100);
                Assert.IsTrue(session.Equipment.TryEquip(original.EquipmentSkillId, original.EquipmentSlot, original, session.Inventory, 99));
                Assert.IsFalse(session.Runner.TryStart(recipe));
                session.Inventory.Add(original.Id, 1);
                Assert.IsTrue(session.Runner.TryStart(recipe));
                session.Runner.Tick(10);
                Assert.AreEqual(1, session.Inventory.Count(elite.Id));
                Assert.AreEqual(0, session.Inventory.Count(original.Id));
                Assert.AreEqual(original.Id, session.Equipment.GetItemId(original.EquipmentSkillId, original.EquipmentSlot));
            }
        }

        [Test]
        public void PeddlerRollsNearEachSkillAndNeverSellsHuntPrizes()
        {
            var session = GameSession.CreateNew(-1, "Peddler", System.DateTime.UtcNow, database);
            var restricted = database.CombatAreas.SelectMany(a => a.Enemies).SelectMany(e => e.Drops)
                .Concat(database.Dungeons.SelectMany(d => d.ChestDrops)).Where(d => d.Item.IsEquipment).Select(d => d.Item).ToHashSet();
            var previous = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(613);
                foreach (int level in new[] { 1, 15, 30, 50, 75, 95, 99, 0 })
                {
                    foreach (var skill in database.Skills)
                        session.Skills.SetXp(skill.Id, XpTable.XpForLevel(level == 0 ? (skill.Id == "mining" ? 95 : 1) : level));
                    var seen = new HashSet<string>();
                    for (int roll = 0; roll < 25; roll++)
                    {
                        session.Merchant.ForceAppear();
                        var offers = session.Merchant.Offers.Where(o => o.Item.GearRarity == GearRarity.None).ToList(); // a special piece comes on top (GearFindTests)
                        Assert.AreEqual(3, offers.Select(o => o.Item.Id).Distinct().Count());
                        foreach (var offer in offers)
                        {
                            var item = offer.Item;
                            seen.Add(item.Id);
                            Assert.IsFalse(restricted.Contains(item) || item.Id.StartsWith("elite_"));
                            if (item.IsEquipment)
                            {
                                int current = item.EquipmentSkillId == "combat" ? session.Combat.CombatLevel : session.Skills.GetLevel(item.EquipmentSkillId);
                                if (item.Id != "gloamward_charm") Assert.LessOrEqual(System.Math.Abs(current - item.RequiredSkillLevel), 5, item.Id); // his own charm waits for later players too
                            }
                            else Assert.IsTrue(database.Skills.Any(s => s.Actions.Any(a => a.Item == item &&
                                System.Math.Abs(session.Skills.GetLevel(s.Id) - a.RequiredLevel) <= 5)), item.Id);
                        }
                    }
                    Assert.Greater(seen.Count, 3);
                }
            }
            finally { UnityEngine.Random.state = previous; }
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
        public void AreaGatePersistsAcrossSaveAndEnforcesBothConditions()
        {
            var data = new SaveData();
            var area = database.CombatAreas.First(a => a.Id == "bandit_trail");
            var s = GameSession.FromSave(-1, data, database);
            s.Skills.SetXp("melee", XpTable.XpForLevel(10));
            Assert.IsFalse(s.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            data = s.ToSaveData(System.DateTime.UtcNow);
            data.combatRecords.Add(new ItemCountEntry { id = "goblin_scout", count = 5 });
            var loaded = GameSession.FromSave(-1, data, database);
            Assert.IsTrue(loaded.Combat.StartAreaCombat(area, area.Enemies[0], "melee"));
            Assert.IsTrue(loaded.ToSaveData(System.DateTime.UtcNow).combatRecords.Any(x => x.id == "goblin_scout" && x.count == 5));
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
                Assert.IsTrue(dungeon.TryOpen(bank, out var found), "The last chest frees its own slot");
                Assert.AreEqual(found.quantity, bank.Count(found.item.Id), "The finds shown are the ones put in the bank");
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
                if (a != null && a.Enemies.Count > 0 && combat.CanEnter(a.RequiredLevel, "melee")) { area = a; break; }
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
            typeof(CombatManager).GetField("isResting", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(combat, false); // as in a fight
            var autoHeal = typeof(CombatManager).GetMethod("AutoDrinkPotions", BindingFlags.Instance | BindingFlags.NonPublic);

            autoHeal.Invoke(combat, new object[] { 0d });
            Assert.AreEqual(9, combat.PlayerHealth, "Banked potions must not auto-heal until this potion type is equipped.");
            Assert.AreEqual(5, inventory.Count(potion.Id));

            Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Potion, potion));
            Assert.AreEqual(5, inventory.Count(potion.Id), "Selecting a potion type should leave the stack in the bank.");
            autoHeal.Invoke(combat, new object[] { 0d });
            Assert.AreEqual(combat.PlayerMaximumHealth, combat.PlayerHealth);
            Assert.AreEqual(4, inventory.Count(potion.Id));
        }

        [Test]
        public void DefeatedEnemyStaysAtZeroUntilItsRespawnDelayPasses()
        {
            var combat = new CombatManager(new PlayerSkills(), new Inventory(), new EquipmentLoadout(), database);
            CombatAreaDefinition area = null;
            foreach (var candidate in database.CombatAreas)
                if (candidate != null && candidate.Enemies.Count > 0 && combat.CanEnter(candidate.RequiredLevel, "melee"))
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

        [Test] public void ArmourRequiresItsStyleOnEquipAndReload() => Cases.Run(this);
        [Case("melee")]
        [Case("magic")]
        [Case("ranged")]
        private void ArmourRequiresItsStyleOnEquipAndReload(string style)
        {
            var item = database.AllItems.Where(i => i.ArmourStyle == style && i.RequiredSkillLevel > 1)
                .OrderByDescending(i => i.EquipmentSkillId == style).First();
            var save = new SaveData { createdUtcTicks = System.DateTime.UtcNow.Ticks };
            // Defence once decided, so a save may wear it with either: with neither it goes into the bank.
            save.skills.Add(new SkillXpEntry { id = style, xp = XpTable.XpForLevel(item.RequiredSkillLevel - 1) });
            save.skills.Add(new SkillXpEntry { id = "defence", xp = XpTable.XpForLevel(item.RequiredSkillLevel - 1) });
            save.equipment.Add(new EquipmentEntry { skillId = style, slot = item.EquipmentSlot, itemId = item.Id });
            var session = GameSession.FromSave(0, save, database);
            Assert.IsNull(session.Equipment.GetItemId(style, item.EquipmentSlot));
            Assert.AreEqual(1, session.Inventory.Count(item.Id));
            Assert.IsFalse(session.Combat.TryEquipItem(style, item.EquipmentSlot, item));
            session.Skills.SetXp("defence", 0);
            session.Skills.SetXp(style, XpTable.XpForLevel(item.RequiredSkillLevel));
            Assert.IsTrue(session.Combat.TryEquipItem(style, item.EquipmentSlot, item));
            var loaded = GameSession.FromSave(0, session.ToSaveData(System.DateTime.UtcNow), database);
            Assert.AreEqual(item.Id, loaded.Equipment.GetItemId(style, item.EquipmentSlot));
        }

        [Test]
        public void FreshUnarmedPlayersAverageAboutSevenScoutsWithoutPotions()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            var scout = area.Enemies.First(e => e.Id == "goblin_scout");
            var state = UnityEngine.Random.state;
            try
            {
                int kills = 0;
                const int runs = 32;
                for (int seed = 0; seed < runs; seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    var combat = new CombatManager(new PlayerSkills(), new Inventory(), new EquipmentLoadout(), database);
                    combat.EnemyDefeated += id => kills++;
                    Assert.IsTrue(combat.StartAreaCombat(area, scout, "melee"));
                    for (int tick = 0; tick < 12000 && combat.IsActive; tick++) combat.Tick(.1f);
                    Assert.IsTrue(combat.IsDead, $"Seed {seed}");
                }
                Assert.That((float)kills / runs, Is.InRange(5.5f, 8.5f));
            }
            finally { UnityEngine.Random.state = state; }
        }

        [TestCase("melee")]
        [TestCase("magic")]
        public void DefensiveStanceGivesMoreDefenceXpForTheSameAttack(string style)
        {
            long Earned(bool guarded)
            {
                var skills = new PlayerSkills();
                var bank = new Inventory();
                var combat = new CombatManager(skills, bank, new EquipmentLoadout(), database);
                if (style == "magic")
                {
                    bank.Add("pine_staff", 1);
                    Assert.IsTrue(combat.TryEquipItem(style, EquipmentSlot.Tool, database.FindItem("pine_staff")));
                }
                if (guarded) combat.ToggleStance(style);
                StartTrainingFight(combat, style);
                combat.Tick(1.01f);
                return skills.GetXp("defence");
            }

            var state = UnityEngine.Random.state;
            try
            {
                long normal = Earned(false);
                UnityEngine.Random.state = state;
                Assert.Greater(Earned(true), normal);
            }
            finally { UnityEngine.Random.state = state; }
        }

        private static void StartTrainingFight(CombatManager combat, string style, int attack = 30)
        {
            var foe = new CombatEnemyDefinition("dummy", "Dummy", 1, 100000, attack, 0, 0, default, 1f, 1, null);
            var area = new CombatAreaDefinition("practice", "Practice", 1, "", new[] { foe });
            Assert.IsTrue(combat.StartAreaCombat(area, foe, style));
        }

        [Test]
        public void HigherGuardReducesHealthLostAtEqualDefence()
        {
            int Damage(ItemDefinition chest)
            {
                var skills = new PlayerSkills();
                skills.SetXp("defence", XpTable.XpForLevel(99));
                skills.SetXp("melee", XpTable.XpForLevel(99));
                var bank = new Inventory();
                var combat = new CombatManager(skills, bank, new EquipmentLoadout(), database);
                bank.Add(chest.Id, 1);
                Assert.IsTrue(combat.TryEquipItem("melee", EquipmentSlot.Chest, chest));
                StartTrainingFight(combat, "melee", 3000); // hard enough to hurt through Defence 99
                for (int i = 0; i < 32 && combat.PlayerHealth == combat.PlayerMaximumHealth; i++)
                    combat.Tick(1f);
                Assert.Less(combat.PlayerHealth, combat.PlayerMaximumHealth);
                return combat.PlayerMaximumHealth - combat.PlayerHealth;
            }

            var armour = database.AllItems.Where(i => i.ArmourStyle == "melee" && i.EquipmentSlot == EquipmentSlot.Chest)
                .OrderBy(i => i.CombatGuard).ToList();
            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(42);
                Assert.Less(Damage(armour.Last()), Damage(armour.First()));
            }
            finally { UnityEngine.Random.state = state; }
        }

        [TestCase("oak_bow", "oak_crossbow")]
        [TestCase("elderwood_bow", "elderwood_crossbow")]
        public void CrossbowsShootSlowerAndHitHarderThanBows(string bowId, string crossbowId)
        {
            // Seconds to the first shot and the health it takes off on average, against a foe that survives it.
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
                var range = new CombatAreaDefinition("test_range", "Range", 1, "", new[] { enemy });
                Assert.IsTrue(combat.StartAreaCombat(range, enemy, "ranged"));
                float time = 0;
                while (combat.EnemyHealth == enemy.MaximumHealth && time < 10f) { combat.Tick(.01f); time += .01f; }
                int hit = combat.PlayerDamage();
                Assert.That(enemy.MaximumHealth - combat.EnemyHealth, Is.InRange(hit * .8 - 1, hit * 1.2 + 1));
                return (time, hit);
            }

            var bow = FirstShot(bowId);
            var crossbow = FirstShot(crossbowId);
            Assert.Greater(crossbow.seconds, bow.seconds * 1.3f);
            Assert.Greater(crossbow.damage, bow.damage * 1.3f);
            // Slower shots are paid back: about the same damage over time as the bow, within 8%.
            Assert.That(crossbow.damage / crossbow.seconds / (bow.damage / bow.seconds), Is.InRange(.92f, 1.08f));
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
            var merchantItems = new HashSet<ItemDefinition>();
            var state = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(215);
                session.Skills.SetXp("melee", XpTable.XpForLevel(30));
                for (int roll = 0; roll < 100; roll++)
                {
                    session.Merchant.ForceAppear();
                    merchantItems.UnionWith(session.Merchant.Offers.Select(o => o.Item));
                }
            }
            finally { UnityEngine.Random.state = state; }
            var enemies = database.CombatAreas.SelectMany(a => a.Enemies)
                .Concat(database.Dungeons.SelectMany(d => d.Waves.Select(w => w.Enemy)));
            var crops = database.Skills.SelectMany(s => s.Crops);
            var found = new System.Collections.Generic.HashSet<ItemDefinition>(
                database.Skills.SelectMany(s => s.Actions).SelectMany(a => session.Runner.OutputsOf(a))
                .Concat(crops.SelectMany(c => new[] { c.SeedItem, c.ProduceItem }))
                .Concat(enemies.SelectMany(e => e.Drops).Select(d => d.Item))
                .Concat(database.Dungeons.SelectMany(d => d.ChestDrops.Select(x => x.Item).Append(d.Chest)))
                .Concat(ShopCatalog.GetOffers(database).Select(o => o.Item))
                .Concat(merchantItems)
                .Concat(RaidCatalog.RewardItems(database))
                .Concat(Contracts.Goods.Where(g => g.ItemId.Length > 0).Select(g => database.FindItem(g.ItemId)))
                .Concat(session.Quests.Definitions.SelectMany(q => session.Quests.GetResolvedRewards(q)).Select(r => r.item))
                .Concat(session.Inventory.All.Select(i => database.FindItem(i.Key))));
            found.UnionWith(SecretRecipes.All.Select(r => database.FindAction(r.Id)?.Item).Where(i => i != null)); // SecretRecipeTests checks that each of them can be found
            found.UnionWith(database.AllItems.Where(GearFinds.IsFound)); // GearTests checks that each of them has a place
            foreach (var chest in found.ToList()) found.UnionWith(chest.ChestLoot.Select(l => l.item));
            // The better runes can't be made before it is decided where in Alchemy (RuneGenerator.MakeRecipes, RuneTests.NoRecipeMakesRunesYet).
            CollectionAssert.IsEmpty(database.AllItems.Where(i => !found.Contains(i) && !(i.IsRune && i.AmmoDamagePercent > 0)).Select(i => i.Id));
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
            session.Skills.SetXp("melee", XpTable.XpForLevel(30));
            var prior = UnityEngine.Random.state;
            UnityEngine.Random.InitState(215);
            try
            {
                for (int roll = 0; roll < 200; roll++)
                {
                    session.Merchant.ForceAppear();
                    if (session.Merchant.Offers.Any(o => o.Item == charm)) break;
                }
            }
            finally { UnityEngine.Random.state = prior; }

            Assert.IsTrue(session.Merchant.TryPurchase(charm.Id, session));
            Assert.AreEqual(625_000, session.Gold);
            Assert.AreEqual(1, session.Inventory.Count(charm.Id));
            Assert.IsFalse(session.Merchant.TryPurchase(charm.Id, session), "One-of-a-kind stock must not be sold twice.");
            Assert.AreEqual(0, System.Linq.Enumerable.First(session.Merchant.Offers, offer => offer.Item.Id == charm.Id).StockRemaining);
        }
    }
}
