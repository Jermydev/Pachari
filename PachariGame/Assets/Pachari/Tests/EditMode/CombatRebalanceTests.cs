using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>Checks the combat rebalance against the real game data: style levels, the first fight,
    /// weapon strength, ammo and dungeon drops.</summary>
    public class CombatRebalanceTests
    {
        /// <summary>A new character with every region and dungeon already unlocked, so a test can fight anywhere its level allows.</summary>
        private GameSession Unlocked(string name)
        {
            var data = GameSession.CreateNew(0, name, System.DateTime.UtcNow, database).ToSaveData(System.DateTime.UtcNow);
            foreach (var id in database.CombatAreas.SelectMany(a => a.Enemies).Select(e => e.Id).Concat(database.Dungeons.Select(d => d.Id)).Append("summit_map").Distinct())
                data.combatRecords.Add(new ItemCountEntry { id = id, count = 99 });
            return GameSession.FromSave(0, data, database).WithoutPetLuck();
        }

        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
            Random.InitState(1234);
        }

        private static string StarterWeapon(string style) => style == "melee" ? "stone_sword" : style == "ranged" ? "rough_bow" : "pine_staff";

        private GameSession NewCharacter(string style, bool potions)
        {
            var session = Unlocked("Rebalance");
            if (!potions)
            {
                session.Combat.TryUnequipItem("combat", EquipmentSlot.Potion);
                session.Inventory.TryRemove(GameSession.StarterPotionId, GameSession.StarterPotionCount);
            }
            var weapon = database.FindItem(StarterWeapon(style));
            Assert.IsNotNull(weapon, StarterWeapon(style));
            session.Inventory.Add(weapon.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, weapon));
            return session;
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) Scout()
        {
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (enemy.Id == "goblin_scout") return (area, enemy);
            Assert.Fail("No goblin scout");
            return (null, null);
        }

        [Test]
        public void AreasCheckTheLevelOfTheStyleBeingUsed()
        {
            var session = Unlocked("Levels");
            session.Skills.SetXp("melee", XpTable.XpForLevel(40));
            session.Skills.SetXp("ranged", XpTable.XpForLevel(3));
            Assert.IsTrue(session.Combat.CanEnter(30, "melee"));
            Assert.IsFalse(session.Combat.CanEnter(30, "ranged"));
            Assert.IsFalse(session.Combat.CanEnter(30, "magic"));
            // Charm and quests still use the combat level, which follows the best style.
            Assert.GreaterOrEqual(session.Combat.CombatLevel, 40);

            var area = database.CombatAreas.First(a => a.RequiredLevel >= 20);
            var enemy = area.Enemies.OrderBy(e => e.Level).First();
            Assert.IsFalse(session.Combat.StartAreaCombat(area, enemy, "ranged"));
            StringAssert.Contains("Ranger level", session.Combat.LastMessage);
        }

        [Test] public void ANewCharacterBeatsEightScoutsWithoutPotions() => Cases.Run(this);
        [Case("melee")]
        [Case("ranged")]
        [Case("magic")]
        private void ANewCharacterBeatsEightScoutsWithoutPotions(string style)
        {
            var (area, scout) = Scout();
            int total = 0;
            const int runs = 6;
            for (int run = 0; run < runs; run++)
            {
                var session = NewCharacter(style, false);
                int kills = 0;
                bool died = false;
                session.Combat.EnemyDefeated += _ => kills++;
                session.Combat.Died += (a, b) => died = true;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style));
                long xp = session.Skills.GetXp(style);
                // Hold the level at 1 so the test measures the very first fight, not levelling.
                for (float t = 0; t < 1800f && !died; t += .5f)
                {
                    session.Skills.SetXp(style, xp);
                    session.Skills.SetXp("defence", 0);
                    session.Combat.Tick(.5f);
                }
                total += kills;
            }
            Assert.GreaterOrEqual(total / (float)runs, 8f, $"{style} average scouts beaten");
        }

        [Test] public void ANewCharacterWithStarterPotionsLastsFifteenMinutes() => Cases.Run(this);
        [Case("melee")]
        [Case("ranged")]
        [Case("magic")]
        private void ANewCharacterWithStarterPotionsLastsFifteenMinutes(string style)
        {
            var (area, scout) = Scout();
            var luck = Random.state;
            for (int seed = 0; seed < 40; seed++)
            {
                Random.InitState(seed);
                var session = NewCharacter(style, true);
                Assert.AreEqual(GameSession.StarterPotionCount, session.Inventory.Count(GameSession.StarterPotionId));
                Assert.AreEqual(GameSession.StarterPotionId, session.Equipment.GetItemId("combat", EquipmentSlot.Potion));
                bool died = false;
                session.Combat.Died += (a, b) => died = true;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style));
                float t = 0;
                for (; t < 900f && !died; t += .5f) session.Combat.Tick(.5f); // the levels go up, as in the game
                Assert.IsFalse(died, $"{style}, luck {seed}, died after {t / 60f:F1} minutes");
            }
            Random.state = luck;
        }

        // Who hits harder wins faster and also drinks faster: what counts is how far a potion goes. Held at level 1, over the first 20 potions, as before there were
        // kinds of damage. Only a mage has it harder: nobody gives him runes. With the first fire runes he comes to 4, and played for three hours, with the levels that come, he drinks 3 potions.
        [Test] public void AStarterPotionIsWorthAsManyWinsAsBefore() => Cases.Run(this);
        [Case("melee", 3.8)]
        [Case("ranged", 4.45)]
        [Case("magic", 1.7)]
        private void AStarterPotionIsWorthAsManyWinsAsBefore(string style, double before)
        {
            const int fighters = 40, potions = 20;
            var (area, scout) = Scout();
            var luck = Random.state;
            int wins = 0;
            for (int seed = 0; seed < fighters; seed++)
            {
                Random.InitState(seed);
                var session = NewCharacter(style, true);
                session.Combat.EnemyDefeated += _ => wins++;
                Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, style));
                long xp = session.Skills.GetXp(style);
                // Who needs hardly any potion is as good as this test can ask for.
                for (int i = 0; i < 40000 && session.Inventory.Count(GameSession.StarterPotionId) > GameSession.StarterPotionCount - potions; i++)
                {
                    Assert.IsTrue(session.Combat.IsActive, $"{style}, luck {seed}, fell with potions left");
                    session.Skills.SetXp(style, xp);
                    session.Skills.SetXp("defence", 0);
                    session.Combat.Tick(.25f);
                }
            }
            Random.state = luck;
            Assert.GreaterOrEqual(wins / (double)(fighters * potions), before * .98, style);
        }

        [Test]
        public void EarlyEnemiesAreGentlerAndMatchTodayByLevelFifteen()
        {
            var (_, scout) = Scout();
            Assert.Less(scout.MaximumHealth, 40);
            foreach (var enemy in database.CombatAreas.SelectMany(a => a.Enemies).Where(e => e.Level >= CombatEnemyDefinition.EaseUntilLevel))
                Assert.AreEqual(1f, enemy.Maturity, .001f, enemy.Id);
        }

        [Test]
        public void WornGearSurvivesDeathBelowLevelFifteen()
        {
            var (area, scout) = Scout();
            var session = NewCharacter("melee", false);
            var tool = session.Equipment.GetItemId("melee", EquipmentSlot.Tool);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, scout, "melee"));
            int died = 0;
            session.Combat.Died += (a, b) => died++;
            for (int i = 0; i < 400 && died < 3; i++)
            {
                session.Skills.SetXp("melee", 0);
                session.Combat.Tick(1f);
                if (!session.Combat.IsActive) session.Combat.StartAreaCombat(area, scout, "melee");
            }
            Assert.AreEqual(tool, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
        }

        [Test]
        public void BigWeaponsBeatSmallOnesAtTheSameLevel()
        {
            float stone = CombatManager.BaseDamage(99, 5, 0), best = CombatManager.BaseDamage(99, 41, 0);
            Assert.Less(stone, best * .5f, "a stone weapon at level 99 does less than half of the best one");
            // Every step of weapon power is worth at least 3 percent.
            for (int power = 2; power < 44; power += 2)
                Assert.Greater(CombatManager.BaseDamage(60, power + 2, 0), CombatManager.BaseDamage(60, power, 0) * 1.03f, $"power {power}");
        }

        [Test]
        public void StarwoodSpearAndWorldheartSwordAreClose()
        {
            float sword = database.FindItem("worldheart_sword").CombatPower, spear = database.FindItem("starwood_spear").CombatPower;
            Assert.LessOrEqual(sword - spear, 3f);
        }

        // ---- Ammo ----

        private int Damage(GameSession session)
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Level >= 20));
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.OrderBy(e => e.Level).First(e => e.Level >= 20), "ranged"));
            return session.Combat.PlayerDamage();
        }

        private GameSession Ranger(string weaponId, string ammoId, int ammoCount)
        {
            var session = Unlocked("Ranger");
            session.Skills.SetXp("ranged", XpTable.XpForLevel(99));
            session.Skills.SetXp("defence", XpTable.XpForLevel(99));
            var weapon = database.FindItem(weaponId);
            session.Inventory.Add(weaponId, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Tool, weapon));
            session.Inventory.Set(weapon.IsCrossbow ? "pine_bolts" : "wood_arrow", 0); // the ones that come with the first bow
            if (ammoId != null)
            {
                session.Inventory.Add(ammoId, ammoCount);
                Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, database.FindItem(ammoId)), ammoId);
            }
            return session;
        }

        [Test]
        public void OnlyRealArrowsAndBoltsAreAmmo()
        {
            foreach (var id in new[] { "wood_arrow", "yew_arrows", "worldheart_arrows", "pine_bolts", "yew_bolts", "worldheart_bolts" })
                Assert.IsTrue(database.FindItem(id).IsAmmo, id);
            foreach (var id in new[] { "stone_arrowheads", "copper_arrowheads", "copper_bolt_heads", "iron_bolt_heads", "hazel_sticks" })
            {
                var part = database.FindItem(id);
                if (part != null) Assert.IsFalse(part.IsAmmo, id);
            }
            var ranger = Unlocked("Parts");
            var head = database.FindItem("copper_bolt_heads");
            if (head == null) return;
            ranger.Inventory.Add(head.Id, 10);
            Assert.IsFalse(ranger.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, head));
        }

        [Test]
        public void ABowWithoutArrowsDoesHalfAndEveryShotTakesOne()
        {
            var makeshift = Damage(Ranger("elderwood_bow", null, 0));
            int stone = Damage(Ranger("elderwood_bow", "wood_arrow", 3));
            Assert.AreEqual(stone / 2f, makeshift, 1f, "half of what stone arrows do");
            var session = Ranger("elderwood_bow", "elderwood_arrows", 30);
            Assert.AreEqual(1.18f, Damage(session) / (float)stone, .01f, "the ninth kind after stone");

            // Bolts do nothing for a bow, arrows nothing for a crossbow.
            Assert.AreEqual(makeshift, Damage(Ranger("elderwood_bow", "elderwood_bolts", 3)));
            Assert.AreEqual(Damage(Ranger("elderwood_crossbow", null, 0)),
                Damage(Ranger("elderwood_crossbow", "elderwood_arrows", 3)));

            // Without armour a crushing blow would end it. Three pieces: no set bonus.
            foreach (var (slot, piece) in new[] { (EquipmentSlot.Helmet, "hood"), (EquipmentSlot.Chest, "body"), (EquipmentSlot.Legs, "chaps") })
                session.Equipment.Restore("ranged", slot, "thunderbird_leather_" + piece, database, 99);
            int shots = 0;
            void Shot() { if (session.Inventory.Count("elderwood_arrows") > 0) shots++; }
            session.Combat.Hit += mine => { if (mine) Shot(); };
            session.Combat.Missed += Shot; // one that is dodged takes its arrow too
            for (int i = 0; i < 400 && session.Inventory.Count("elderwood_arrows") > 0; i++) session.Combat.Tick(.5f);
            Assert.AreEqual((0L, 30), (session.Inventory.Count("elderwood_arrows"), shots), "thirty arrows are thirty shots");
            // The slot keeps the choice, and with the stack gone the arrows are makeshift.
            Assert.AreEqual("elderwood_arrows", session.Equipment.GetItemId("ranged", EquipmentSlot.Ammo));
            Assert.AreEqual(makeshift, session.Combat.PlayerDamage());
        }

        [Test]
        public void AmmoNeedsASuitableRangedLevel()
        {
            var session = Unlocked("Low");
            session.Skills.SetXp("ranged", XpTable.XpForLevel(10));
            session.Inventory.Add("worldheart_arrows", 5);
            Assert.IsFalse(session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, database.FindItem("worldheart_arrows")));
        }

        [Test]
        public void TheAmmoSlotIsKeptInTheSave()
        {
            var session = Ranger("oak_bow", "oak_arrows", 40);
            var restored = GameSession.FromSave(0, session.ToSaveData(System.DateTime.UtcNow), database);
            Assert.AreEqual("oak_arrows", restored.Equipment.GetItemId("ranged", EquipmentSlot.Ammo));
            Assert.AreEqual(40, restored.Inventory.Count("oak_arrows"));
        }

        // Dungeon, progression record, required count, area enemy carrying its map.
        private static readonly object[][] MapGates =
        {
            new object[] { "ashen_sanctum", "crystal_golem", 15, "cave_troll" },
            new object[] { "tidal_court", "ashen_sanctum", 1, "veil_jelly" },
            new object[] { "clockwork_cellar", "bell_crab", 20, "reef_marauder" },
            new object[] { "spiritwood_hollow", "thorn_treant", 25, "frost_owl" },
            new object[] { "frostbound_crypt", "obsidian_golem", 30, "basalt_gargoyle" },
            new object[] { "buried_sun", "veil_magus", 45, "night_drake" },
            new object[] { "void_citadel", "blackguard", 35, "dusk_wraith" },
            new object[] { "starfall_raid", "night_drake", 50, "void_weaver" }
        };

        [Test] public void DungeonNeedsBothProgressAndMapUnlessPreviouslyCleared() => Cases.Run(this);
        [CaseSource(nameof(MapGates))]
        private void DungeonNeedsBothProgressAndMapUnlessPreviouslyCleared(string id, string progress, int goal, string source)
        {
            var dungeon = database.Dungeons.Single(d => d.Id == id);
            var enemy = database.CombatAreas.SelectMany(a => a.Enemies).Single(e => e.Id == source);
            void Check(int count, bool map, bool cleared, bool allowed)
            {
                var data = GameSession.CreateNew(0, "Gate", System.DateTime.UtcNow, database).ToSaveData(System.DateTime.UtcNow);
                data.combatRecords.Add(new ItemCountEntry { id = progress, count = count });
                if (map) data.combatRecords.Add(new ItemCountEntry { id = id + "_map", count = 1 });
                if (cleared) data.combatRecords.Add(new ItemCountEntry { id = id, count = 1 });
                var session = GameSession.FromSave(0, data, database);
                session.Skills.SetXp("melee", XpTable.XpForLevel(99));
                var back = Reloaded(session);
                var saved = back.ToSaveData(System.DateTime.UtcNow).combatRecords;
                foreach (var record in data.combatRecords.Where(r => r.count > 0))
                    Assert.AreEqual(record.count, saved.Single(r => r.id == record.id).count, record.id);
                string gate = back.Combat.Gate(id);
                string hint = back.Combat.MapHint(enemy);
                if (map || cleared) Assert.IsEmpty(hint);
                else
                {
                    StringAssert.Contains(dungeon.DisplayName, hint);
                    StringAssert.Contains("0.1%", hint);
                    StringAssert.Contains(enemy.DisplayName, gate);
                    StringAssert.Contains("0.1%", gate);
                    StringAssert.Contains($"for sure after 1,000 wins, {back.Combat.DefeatedCount(source):N0} done", gate);
                    StringAssert.Contains($"{back.Combat.DefeatedCount(source):N0} done", hint);
                }
                Assert.AreEqual(allowed, string.IsNullOrEmpty(gate), $"{id} progress={count} map={map} cleared={cleared}: {gate}");
                Assert.AreEqual(allowed, back.Combat.StartDungeon(dungeon, "melee"), back.Combat.LastMessage);
            }

            Check(goal - 1, true, false, false);
            Check(goal, false, false, false);
            Check(goal, true, false, true);
            Check(0, false, true, true);
        }

        [Test]
        public void EveryRegionAndDungeonCanUnlockFromAFreshSave()
        {
            var data = GameSession.CreateNew(0, "Routes", System.DateTime.UtcNow, database).ToSaveData(System.DateTime.UtcNow);
            var remaining = database.CombatAreas.Select(a => a.Id).Concat(database.Dungeons.Select(d => d.Id)).ToList();
            var earned = new System.Collections.Generic.HashSet<string>();
            while (remaining.Count > 0)
            {
                var combat = GameSession.FromSave(0, data, database).Combat;
                var open = remaining.Where(id => string.IsNullOrEmpty(combat.Gate(id))).ToList();
                Assert.IsNotEmpty(open, "Unreachable gates: " + string.Join(", ", remaining.Select(id => id + " " + combat.Gate(id))));
                // Only credit repeatable kills and clears from places already reachable.
                foreach (var area in database.CombatAreas.Where(a => open.Contains(a.Id)))
                    foreach (var enemy in area.Enemies)
                    {
                        earned.Add(enemy.Id);
                        foreach (var gate in MapGates)
                            if ((string)gate[3] == enemy.Id) earned.Add((string)gate[0] + "_map");
                    }
                foreach (var dungeon in database.Dungeons.Where(d => open.Contains(d.Id)))
                {
                    earned.Add(dungeon.Id);
                    foreach (var wave in dungeon.Waves) earned.Add(wave.Enemy.Id);
                    if (dungeon.Id == "void_citadel") earned.Add("summit_map");
                    // Act 4 opens its dungeon by contract: Act 3 has been finished once the Astral Hydra's vault is cleared.
                    if (dungeon.Id == "starfall_raid") earned.Add(LastAct.DungeonOpenRecord);
                }
                data.combatRecords = earned.Select(id => new ItemCountEntry { id = id, count = 999 }).ToList();
                remaining.RemoveAll(open.Contains);
            }
        }

        [Test]
        public void DungeonEnemiesDropWhatTheirCardListsAsInTheAreas()
        {
            var camp = database.Dungeons.First(d => d.Id == "hobgoblin_camp");
            var session = Unlocked("Dungeon");
            foreach (var skill in new[] { "melee", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(99));
            session.Inventory.Add("worldheart_sword", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, database.FindItem("worldheart_sword")));
            // Goblin tokens come only from the camp's scouts and mind-mage, never from the chest.
            Assert.IsFalse(camp.ChestDrops.Any(d => d.Item.Id == "goblin_token"));
            for (int run = 0; run < 15; run++)
            {
                Assert.IsTrue(session.EnterOnce(camp, "melee"), session.Combat.LastMessage);
                for (int i = 0; i < 400 && session.Combat.IsActive; i++) session.Combat.Tick(1f);
            }
            Assert.Greater(session.Inventory.Count("goblin_token"), 0);
        }

        // ---- Fighting while away ----

        private GameSession Fighter(string style, int level, string weaponId, string potionId, int potions, string areaId, string enemyId)
        {
            var session = Unlocked("Away");
            session.Combat.TryUnequipItem("combat", EquipmentSlot.Potion);
            session.Inventory.TryRemove(GameSession.StarterPotionId, GameSession.StarterPotionCount);
            foreach (var skill in new[] { style, "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(level));
            session.Inventory.Add(weaponId, 1);
            Assert.IsTrue(session.Combat.TryEquipItem(style, EquipmentSlot.Tool, database.FindItem(weaponId)));
            if (potions > 0)
            {
                session.Inventory.Add(potionId, potions);
                Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, database.FindItem(potionId)));
            }
            var area = database.CombatAreas.First(a => a.Id == areaId);
            Assert.IsTrue(session.Combat.StartAreaCombat(area, area.Enemies.First(e => e.Id == enemyId), style), session.Combat.LastMessage);
            return session;
        }

        private GameSession Reloaded(GameSession session) =>
            GameSession.FromSave(0, session.ToSaveData(System.DateTime.UtcNow), database).WithoutPetLuck();

        [Test]
        public void AFightIsSavedWithItsStanceAndComesBackOnLoad()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Level >= 20 && e.Level <= 30));
            var enemy = area.Enemies.First(e => e.Level >= 20 && e.Level <= 30);
            var session = Fighter("melee", 40, "steel_sword", "medium_health_potion", 10, area.Id, enemy.Id);
            session.Combat.ToggleStance("melee");
            var back = Reloaded(session).Combat;
            Assert.IsTrue(back.IsActive);
            Assert.AreEqual(enemy, back.CurrentEnemy);
            Assert.AreEqual("melee", back.ActiveSkillId);
            Assert.IsTrue(back.IsGuarded("melee"));
        }

        [Test]
        public void AnOldSaveWithoutAFightLoadsWithNoFight()
        {
            var save = new Pachari.Save.SaveData { profileName = "Old", createdUtcTicks = System.DateTime.UtcNow.Ticks, gold = 5 };
            var session = GameSession.FromSave(0, save, database);
            Assert.IsFalse(session.Combat.IsActive);
        }

        [Test]
        public void TimeAwayRunsTheRealFightAndUsesPotionsAndAmmo()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            var session = Fighter("ranged", 30, "yew_bow", "small_health_potion", 500, area.Id, "goblin_scout");
            session.Inventory.Add("yew_arrows", 100000);
            Assert.IsTrue(session.Combat.TryEquipItem("ranged", EquipmentSlot.Ammo, database.FindItem("yew_arrows")));
            var back = Reloaded(session);
            int quest = 0;
            back.Combat.EnemyDefeated += _ => quest++;
            long xpBefore = back.Skills.GetXp("ranged"), goldBefore = back.Gold;
            var report = Pachari.Save.OfflineProgress.Apply(back.Runner, back.Skills, back.Inventory,
                System.DateTime.UtcNow.AddHours(-1), System.DateTime.UtcNow, back.Combat);
            var fight = report.Fight;
            Assert.IsNotNull(fight);
            Assert.Greater(fight.Kills, 100);
            Assert.AreEqual(fight.Kills, quest, "quests hear every kill");
            Assert.AreEqual(back.Skills.GetXp("ranged") - xpBefore, fight.StyleXp);
            Assert.Greater(back.Gold, goldBefore);
            var used = fight.AmmoUsed.Single();
            Assert.AreEqual("yew_arrows", used.item.Id);
            Assert.Greater(used.quantity, 500, "an hour of shooting, one for each shot");
            Assert.AreEqual(100000 - used.quantity, back.Inventory.Count("yew_arrows"));
            Assert.AreEqual(fight.SecondsFought, 3600, 3);
            Assert.AreEqual(Pachari.Save.CombatAwayStop.StillFighting, fight.Stop);
            Assert.IsTrue(back.Combat.IsActive, "a fight that can go on resumes");
        }

        [Test]
        public void FallingWhileAwayEndsTheFightWithoutLosses()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Level >= 40));
            var enemy = area.Enemies.OrderByDescending(e => e.Level).First();
            var session = Fighter("melee", enemy.Level, "stone_sword", null, 0, area.Id, enemy.Id);
            var tool = session.Equipment.GetItemId("melee", EquipmentSlot.Tool);
            var back = Reloaded(session);
            long xpBefore = back.Skills.GetXp("melee");
            var report = Pachari.Save.OfflineProgress.Apply(back.Runner, back.Skills, back.Inventory,
                System.DateTime.UtcNow.AddHours(-20), System.DateTime.UtcNow, back.Combat);
            Assert.AreEqual(Pachari.Save.CombatAwayStop.Defeated, report.Fight.Stop);
            Assert.Less(report.Fight.SecondsFought, 20 * 3600);
            Assert.IsFalse(back.Combat.IsActive);
            Assert.IsFalse(back.Combat.IsDead);
            Assert.GreaterOrEqual(back.Skills.GetXp("melee"), xpBefore, "no XP is lost");
            Assert.AreEqual(tool, back.Equipment.GetItemId("melee", EquipmentSlot.Tool), "no gear is lost");
            Assert.Less(back.Combat.PlayerHealth, back.Combat.PlayerMaximumHealth + 1);
            back.Combat.FightAgain();
            Assert.IsTrue(back.Combat.IsActive, "the same fight can be started again");
        }

        [Test]
        public void ADungeonEndsOnceAndIsNotRepeatedWhileAway()
        {
            var camp = database.Dungeons.First(d => d.Id == "hobgoblin_camp");
            var session = Unlocked("Dungeon away");
            foreach (var skill in new[] { "melee", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(60));
            session.Inventory.Add("bloodstone_sword", 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, database.FindItem("bloodstone_sword")));
            Assert.IsTrue(session.EnterOnce(camp, "melee"));
            var back = Reloaded(session);
            long chests = back.Inventory.Count(camp.Chest.Id);
            var report = Pachari.Save.OfflineProgress.Apply(back.Runner, back.Skills, back.Inventory,
                System.DateTime.UtcNow.AddHours(-10), System.DateTime.UtcNow, back.Combat);
            Assert.AreEqual(Pachari.Save.CombatAwayStop.GoalReached, report.Fight.Stop);
            Assert.AreEqual(5, report.Fight.Kills);
            Assert.AreEqual(chests + 1, back.Inventory.Count(camp.Chest.Id));
            Assert.IsFalse(back.Combat.IsActive);
        }

        [Test]
        public void AFullBankStopsTheFightAndKeepsTheLoot()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            var session = Fighter("melee", 30, "steel_sword", null, 0, area.Id, "goblin_scout");
            var back = Reloaded(session);
            // Fill every free bank slot with junk so no drop fits.
            int n = 0;
            foreach (var item in database.Skills.SelectMany(s => s.Actions).Where(a => a?.Item != null).Select(a => a.Item).Distinct())
            {
                if (item.Id == "goblin_token" || item.Id == "iron_ore") continue;
                if (!back.Inventory.CanAdd(item.Id)) break;
                back.Inventory.Add(item.Id, 1);
                if (++n > 5000) break;
            }
            var report = Pachari.Save.OfflineProgress.Apply(back.Runner, back.Skills, back.Inventory,
                System.DateTime.UtcNow.AddHours(-5), System.DateTime.UtcNow, back.Combat);
            Assert.AreEqual(Pachari.Save.CombatAwayStop.BankFull, report.Fight.Stop);
            Assert.Greater(back.Combat.PendingLoot.Count, 0);
        }

        [Test]
        public void FortyEightHoursAwayIsPlayedOutInUnderTwoSeconds()
        {
            var area = database.CombatAreas.First(a => a.Enemies.Any(e => e.Id == "goblin_scout"));
            var back = Reloaded(Fighter("ranged", 60, "redwood_bow", "superior_health_potion", 3000, area.Id, "goblin_scout"));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var report = Pachari.Save.OfflineProgress.Apply(back.Runner, back.Skills, back.Inventory,
                System.DateTime.UtcNow.AddDays(-5), System.DateTime.UtcNow, back.Combat);
            watch.Stop();
            Assert.IsTrue(report.WasCapped);
            Assert.AreEqual(48 * 3600, report.Fight.SecondsFought, 3);
            Assert.Less(watch.ElapsedMilliseconds, 2000);
        }

        // ---- Potions and the honest estimate ----

        /// <summary>A level 60 knight in the best gear a level 60 can wear, with an optional potion stack.</summary>
        private GameSession Knight(string potionId, int potions)
        {
            var session = Unlocked("Knight");
            session.Combat.TryUnequipItem("combat", EquipmentSlot.Potion);
            session.Inventory.TryRemove(GameSession.StarterPotionId, GameSession.StarterPotionCount);
            foreach (var skill in new[] { "melee", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(60));
            void Wear(string skill, EquipmentSlot slot, string id)
            {
                session.Inventory.Add(id, 1);
                Assert.IsTrue(session.Combat.TryEquipItem(skill, slot, database.FindItem(id)), id);
            }
            Wear("melee", EquipmentSlot.Tool, "bloodstone_sword");
            Wear("melee", EquipmentSlot.Helmet, "bloodstone_helmet");
            Wear("melee", EquipmentSlot.Chest, "bloodstone_chestplate");
            Wear("melee", EquipmentSlot.Legs, "bloodstone_leggings");
            Wear("melee", EquipmentSlot.Boots, "bloodstone_boots");
            Wear("defence", EquipmentSlot.Tool, "bloodstone_shield");
            if (potions > 0)
            {
                session.Inventory.Add(potionId, potions);
                Assert.IsTrue(session.Combat.TryEquipItem("combat", EquipmentSlot.Potion, database.FindItem(potionId)));
            }
            return session;
        }

        private (CombatAreaDefinition area, CombatEnemyDefinition enemy) EnemyAround(int level)
        {
            CombatAreaDefinition best = null; CombatEnemyDefinition pick = null;
            foreach (var area in database.CombatAreas)
                foreach (var enemy in area.Enemies)
                    if (!enemy.IsBoss && enemy.Level <= level && enemy.Level >= level - 6 && (pick == null || enemy.Level > pick.Level))
                    { best = area; pick = enemy; }
            Assert.IsNotNull(pick, $"an enemy near level {level}");
            return (best, pick);
        }

        /// <summary>Minutes survived against an enemy (capped), with the level held still so it measures the gear and potions.</summary>
        private float MinutesSurvived(GameSession session, CombatAreaDefinition area, CombatEnemyDefinition enemy, float capMinutes)
        {
            bool died = false;
            session.Combat.Died += (a, b) => died = true;
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"), session.Combat.LastMessage);
            long melee = session.Skills.GetXp("melee"), defence = session.Skills.GetXp("defence");
            float t = 0;
            for (; t < capMinutes * 60f && !died; t += 1f)
            {
                session.Skills.SetXp("melee", melee);
                session.Skills.SetXp("defence", defence);
                session.Combat.Tick(1f);
            }
            return t / 60f;
        }

        [Test]
        public void ThePotionOfYourTierBeatsOneThreeTiersLowerAndNoPotionAtAll()
        {
            var (area, enemy) = EnemyAround(60);
            float none = MinutesSurvived(Knight(null, 0), area, enemy, 600);
            float lower = MinutesSurvived(Knight("medium_health_potion", 150), area, enemy, 600);
            float right = MinutesSurvived(Knight("superior_health_potion", 150), area, enemy, 600);
            Assert.Less(none, 12f, "no potion: minutes, also for the safest class");
            Assert.Greater(right, 60f, "the potion of your level: more than an hour");
            Assert.Greater(right, lower * 1.3f, $"right {right:F0} min against three tiers lower {lower:F0} min");
        }

        [Test]
        public void EnemiesFarBelowYouCanBeFoughtForeverWithoutPotions()
        {
            var (area, enemy) = EnemyAround(45);
            Assert.GreaterOrEqual(MinutesSurvived(Knight(null, 0), area, enemy, 120), 120f);
        }

        [Test]
        public void OnePotionIsDrunkAtATimeWithAWaitBetween()
        {
            var (area, enemy) = EnemyAround(60);
            var session = Knight("tiny_health_potion", 200);
            var potion = "tiny_health_potion";
            Assert.IsTrue(session.Combat.StartAreaCombat(area, enemy, "melee"));
            long last = session.Inventory.Count(potion);
            float lastDrink = -100f;
            float shortest = 100f;
            int drinks = 0;
            for (float t = 0; t < 600f && session.Combat.IsActive; t += .1f)
            {
                session.Combat.Tick(.1f);
                long now = session.Inventory.Count(potion);
                if (now == last) continue;
                Assert.AreEqual(last - 1, now, "never more than one potion at once");
                shortest = Mathf.Min(shortest, t - lastDrink);
                lastDrink = t; last = now; drinks++;
            }
            Assert.Greater(drinks, 1);
            Assert.GreaterOrEqual(shortest, CombatManager.PotionCooldownSeconds - .15f);
        }

        [Test]
        public void TheEstimateCountsEnemyDamageAndPotions()
        {
            var (area, hard) = EnemyAround(60);
            var (easyArea, easy) = EnemyAround(40);
            var bare = Knight(null, 0);
            Assert.IsTrue(bare.Combat.StartAreaCombat(easyArea, easy, "melee"));
            Assert.IsTrue(double.IsInfinity(bare.Combat.EstimatedSecondsToFall));
            Assert.AreEqual("", bare.Combat.SurvivalText, "nothing is wrong");

            Assert.IsTrue(bare.Combat.StartAreaCombat(area, hard, "melee"));
            double without = bare.Combat.EstimatedSecondsToFall;
            Assert.Less(without, 700, "minutes, not hours");
            Assert.AreEqual(without < 300, bare.Combat.SurvivalText.StartsWith(CombatManager.TooStrongText), bare.Combat.SurvivalText);
            Assert.AreEqual("Potions: none", Supply.Lines(bare.Combat.SuppliesNow));

            var stocked = Knight("superior_health_potion", 150);
            Assert.IsTrue(stocked.Combat.StartAreaCombat(area, hard, "melee"));
            Assert.Greater(stocked.Combat.EstimatedSecondsToFall, without * 5);
            StringAssert.StartsWith("Potions: about ", Supply.Lines(stocked.Combat.SuppliesNow));
            // What an hour really brings counts only the time you stand. What the player reads is the pace of now.
            double ideal = 3600.0 / (System.Math.Ceiling(hard.MaximumHealth / (double)bare.Combat.PlayerDamage()) * 2.1 + CombatManager.EnemyRespawnDelaySeconds);
            Assert.Less(bare.Combat.EstimatedKillsPerHour, ideal * .5);
            Assert.AreEqual(bare.Combat.EstimatedKillsPerHour * 3600 / without, bare.Combat.WinsAtThisPace, .001 * ideal);
            Assert.AreEqual(bare.Combat.EstimatedXpPerHour("melee") * 3600 / without, bare.Combat.XpAtThisPace("melee"), .001 * bare.Combat.XpAtThisPace("melee"));
        }
    }
}
