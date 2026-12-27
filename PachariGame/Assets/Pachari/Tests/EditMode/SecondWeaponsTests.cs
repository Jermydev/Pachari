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
    /// <summary>
    /// The 30 second weapons and shields: each is complete and has one place, no older piece gets rarer through them, and an old save loses nothing.
    /// </summary>
    public class SecondWeaponsTests
    {
        private static readonly (WeaponKind kind, bool legendary, string[] ids)[] All =
        {
            (WeaponKind.Greatsword, true, new[] { "long_winter_greatsword", "noonday_greatsword", "high_table_greatsword" }),
            (WeaponKind.Greatsword, false, new[] { "mirejaw_greatsword", "minute_hand_greatsword", "antler_greatsword" }),
            (WeaponKind.Spear, true, new[] { "cinderhorn_spear", "black_sun_spear", "ninefold_spear", "duskwyrm_spear" }),
            (WeaponKind.Spear, false, new[] { "goblin_toasting_fork", "sea_court_trident" }),
            (WeaponKind.Crossbow, true, new[] { "galeshriek_crossbow", "cinderhorn_crossbow", "blackguard_crossbow", "nightmaw_crossbow", "duskwyrm_crossbow" }),
            (WeaponKind.Crossbow, false, new[] { "geode_crossbow", "mirejaw_crossbow", "cuckoo_crossbow" }),
            (WeaponKind.Wand, true, new[] { "galeshriek_wand", "black_sun_wand", "casting_vote_wand", "long_evening_wand", "duskwyrm_wand" }),
            (WeaponKind.Wand, false, new[] { "cinder_wand", "tidemother_wand" }),
            (WeaponKind.Shield, true, new[] { "nightmaw_shield" }),
            (WeaponKind.Shield, false, new[] { "mine_door_shield", "tidemother_shield" }),
        };

        // The most common line of each chest before the second weapons came.
        private static readonly Dictionary<string, int> Common = new()
        {
            ["hobgoblin_camp"] = 44, ["sunken_mine"] = 44, ["ashen_sanctum"] = 41, ["tidal_court"] = 44, ["clockwork_cellar"] = 39, ["spiritwood_hollow"] = 44,
            ["frostbound_crypt"] = 39, ["void_citadel"] = 44, ["buried_sun"] = 39, ["starfall_raid"] = 44, ["hollow_throne"] = 44,
        };

        private static SkillDatabase Database() => AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
        internal static bool Has(string id) => All.Any(g => g.ids.Contains(id));
        private static IEnumerable<string> Ids => All.SelectMany(g => g.ids);


        private static ItemDefinition Made(string id, string skill, int level, int power, int guard)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.EditorInitEquipment(id, id, 1, skill, EquipmentSlot.Tool, 0, 0, 0);
            item.EditorSetRequiredSkillLevel(level);
            item.EditorSetCombatStats(power, guard);
            return item;
        }

        [Test]
        public void AllThirtyStandInTheTablesAndTheRulesKnowTheirKind()
        {
            Assert.AreEqual((30, 18), (Ids.Count(), All.Where(g => g.legendary).Sum(g => g.ids.Length)));
            Assert.IsEmpty(FirstTreasure.All.Intersect(Ids));
            var tables = RaidContentGenerator.Gear.Where(g => Has(g.id)).Select(g => (g.id, g.skill, g.level, g.power, g.guard))
                .Concat(ChestWeaponsGenerator.Weapons.Select(w => (w.id, w.skill, w.level, w.power, w.guard))).ToDictionary(g => g.id);
            CollectionAssert.AreEquivalent(Ids, tables.Keys);
            foreach (var (kind, _, ids) in All)
                foreach (string id in ids)
                {
                    var (_, skill, level, power, guard) = tables[id];
                    var item = Made(id, skill, level, power, guard);
                    Assert.AreEqual((kind == WeaponKind.Shield, kind == WeaponKind.Shield), (item.IsShield, guard > 0 && power == 0), id);
                    Assert.AreEqual((kind == WeaponKind.Greatsword, kind == WeaponKind.Crossbow, kind == WeaponKind.Wand, false),
                        (item.IsGreatsword(), item.IsCrossbow, item.IsWand(), item.IsStaff()), id);
                    if (kind == WeaponKind.Spear) Assert.IsTrue(CombatManager.IsLongWeapon(item, "melee"), id + " is long enough for the bosses that ask for it");
                    Object.DestroyImmediate(item);
                }
        }

        [Test]
        public void EachIsCompleteAndHasOnePlace()
        {
            var db = Database();
            var numbers = RaidContentGenerator.Gear.Where(g => Has(g.id)).Select(g => (g.id, g.name, g.skill, g.level, g.power, g.guard))
                .Concat(ChestWeaponsGenerator.Weapons.Select(w => (w.id, w.name, w.skill, w.level, w.power, w.guard))).ToDictionary(g => g.id);
            foreach (var (kind, legendary, ids) in All)
                foreach (string id in ids)
                {
                    var item = db.FindItem(id);
                    Assert.IsNotNull(item, id + ": run Pachari > Refresh New Weapons");
                    Assert.AreEqual(numbers[id], (item.Id, item.DisplayName, item.EquipmentSkillId, item.RequiredSkillLevel, item.CombatPower, item.CombatGuard), "run Pachari > Refresh New Weapons");
                    Assert.AreEqual("item_" + id, item.Icon != null ? item.Icon.name : null, id);
                    if (item.EquipmentSkillId == "melee")
                        Assert.AreEqual(kind == WeaponKind.Spear ? CombatDamageType.Piercing : CombatDamageType.Slashing, item.HitType(), id);
                    Assert.IsTrue(WeaponGrips.All.TryGetValue(item.Icon.name, out var grip) && grip.Kind == kind, id + ": its line in weapon_grips.txt");
                    Assert.AreEqual(legendary, GearEffects.For(item)?.IsBig, id + ": its line in gear_effects.txt");
                    var boss = RaidCatalog.ForGear(id);
                    var chests = db.Dungeons.SelectMany(d => d.ChestDrops).Where(c => c.Item == item).ToList();
                    Assert.AreEqual(boss == null ? 1 : 0, chests.Count, id);
                    if (boss == null) Assert.AreEqual(ChestWeaponsGenerator.Percent, chests[0].ChancePercent, id);
                    else Assert.AreEqual(boss.Level, item.RequiredSkillLevel, id);
                }
        }

        [Test]
        public void NoOlderPieceGetsRarer()
        {
            foreach (var boss in RaidCatalog.Bosses) Assert.AreEqual(1.25, boss.GearDropPercent / boss.GearIds.Count, 1e-9, boss.Name);
            var db = Database();
            CollectionAssert.AreEquivalent(Common.Keys, db.Dungeons.Select(d => d.Id));
            foreach (var dungeon in db.Dungeons)
            {
                var names = ChestWeaponsGenerator.Weapons.Where(w => w.dungeon == dungeon.Id).ToList();
                Assert.AreEqual(Common[dungeon.Id] - 3 * names.Count, dungeon.WrittenChestDrops[0].ChancePercent, dungeon.Id);

                // The same chest with all of them, and once more on top of that: nothing but the first line changes, and only once.
                var weapons = names.Select(w => Made(w.id, w.skill, w.level, w.power, w.guard)).ToList();
                var full = ChestWeaponsGenerator.With(dungeon, weapons);
                var again = ChestWeaponsGenerator.With(new DungeonDefinition(dungeon.Id, "", 1, "", dungeon.Waves, full), weapons);
                foreach (var table in new[] { full, again })
                {
                    Assert.AreEqual(100, table.Sum(d => d.ChancePercent), dungeon.Id);
                    Assert.AreEqual((dungeon.WrittenChestDrops[0].Item, Common[dungeon.Id] - 3 * names.Count), (table[0].Item, table[0].ChancePercent), dungeon.Id);
                    Assert.IsTrue(table.Skip(1).All(d => d.ChancePercent <= table[0].ChancePercent), dungeon.Id + ": the first line stays the most common one");
                    foreach (var old in dungeon.WrittenChestDrops.Skip(1).Where(d => !Has(d.Item.Id)))
                        Assert.AreEqual(old.ChancePercent, table.Single(d => d.Item == old.Item).ChancePercent, dungeon.Id + "/" + old.Item.Id);
                    foreach (var weapon in weapons) Assert.AreEqual(3, table.Single(d => d.Item == weapon).ChancePercent, weapon.Id);
                }
                foreach (var weapon in weapons) Object.DestroyImmediate(weapon);
            }
        }

        /// <summary>A set that was finished before, with its reward not yet taken, asks for none of the new pieces. A new save does.</summary>
        [Test]
        public void ASetFinishedInAnOlderSaveStaysFinished()
        {
            var db = Database();
            var session = GameSession.CreateNew(0, "Reader", System.DateTime.UtcNow, db);
            var set = session.ItemSets.Find("raid.mirejaw");
            foreach (string piece in set.Pieces.Where(p => !Has(p))) session.Statistics.RecordFound(piece);
            session.ItemSets.Check();
            Assert.IsFalse(session.ItemSets.IsFinished(set.Id), "today the new pieces belong to it");

            var old = session.ToSaveData(System.DateTime.UtcNow);
            Assert.IsTrue(old.setsKnowSecondWeapons);
            old.setsKnowSecondWeapons = false;
            old.itemSetsReady = null;
            GameSession Load(SaveData data) => GameSession.FromSave(0, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)), db);
            session = Load(old);
            session.ItemSets.Check();
            Assert.IsTrue(session.ItemSets.CanClaim(set.Id));
            Assert.IsFalse(session.ItemSets.HasItem("mirejaw_greatsword"), "nothing is found by it");

            session = Load(Load(session.ToSaveData(System.DateTime.UtcNow)).ToSaveData(System.DateTime.UtcNow)); // also when it is saved again before anything was looked at
            session.ItemSets.Check();
            Assert.IsTrue(session.ItemSets.CanClaim(set.Id), "and once more");
            Assert.Greater(session.ItemSets.Claim(set.Id), 0);
        }
    }
}
