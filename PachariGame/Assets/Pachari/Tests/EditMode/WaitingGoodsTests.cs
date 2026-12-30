using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using UnityEditor;

namespace Pachari.Tests
{
    /// <summary>
    /// A full bank with goods waiting for room (a trade, supplies that came back). What waits may only come in when nothing
    /// else is going on: never into the slot that a swap, a chest or a craft has just freed for its own result.
    /// </summary>
    public class WaitingGoodsTests
    {
        private SkillDatabase database;

        [SetUp]
        public void SetUp()
        {
            database = AssetDatabase.LoadAssetAtPath<SkillDatabase>("Assets/Pachari/Data/SkillDatabase.asset");
            database.ClearIndex();
        }

        private GameSession New()
        {
            var session = GameSession.CreateNew(0, "Full", DateTime.UtcNow, database);
            foreach (string skill in new[] { "melee", "ranged", "magic", "defence" }) session.Skills.SetXp(skill, XpTable.XpForLevel(99));
            return session;
        }

        private List<ItemDefinition> Weapons() =>
            database.AllItems.Where(i => i.IsEquipment && i.Fits("melee", EquipmentSlot.Tool)).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();

        /// <summary>Fills the last slots with plain goods and lets one more kind wait outside.</summary>
        private string FillAndWait(GameSession session)
        {
            foreach (var item in Plain()) if (!session.Inventory.IsFull) session.Inventory.AddSilently(item.Id, 1);
            string waits = Plain().First(i => session.Inventory.Count(i.Id) == 0).Id;
            session.Trade.GiveBack(waits, 7);
            Assert.AreEqual(7, session.Trade.WaitingCount(waits));
            return waits;
        }

        private IEnumerable<ItemDefinition> Plain() =>
            database.AllItems.Where(i => !i.IsEquipment && !i.IsChest && i.HealingAmount <= 0 && !i.Id.EndsWith("_shard", StringComparison.Ordinal)).OrderBy(i => i.Id, StringComparer.Ordinal);

        /// <summary>Banked, worn, waiting and not yet collected.</summary>
        private static Dictionary<string, long> Owned(GameSession session)
        {
            var all = new Dictionary<string, long>();
            void Count(string id, long n) => all[id] = (all.TryGetValue(id, out long had) ? had : 0) + n;
            foreach (var pair in session.Inventory.All) Count(pair.Key, pair.Value);
            foreach (var pair in session.Trade.Waiting) Count(pair.Key, pair.Value);
            foreach (var loot in session.Combat.PendingLoot) Count(loot.item.Id, loot.quantity);
            foreach (var worn in session.Equipment.All)
                if (worn.slot != EquipmentSlot.Potion && worn.slot != EquipmentSlot.Bait && worn.slot != EquipmentSlot.Ammo) Count(worn.itemId, 1);
            return all;
        }

        [Test]
        public void AWeaponSwapKeepsTheSlotItFreedForTheOldWeapon()
        {
            var session = New();
            ItemDefinition old = Weapons()[0], better = Weapons()[1];
            session.Inventory.Add(old.Id, 1);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, old));
            session.Inventory.Add(better.Id, 1);
            string waits = FillAndWait(session);
            var owned = Owned(session);
            Assert.IsTrue(session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, better));
            Assert.AreEqual(better.Id, session.Equipment.GetItemId("melee", EquipmentSlot.Tool));
            Assert.AreEqual(1, session.Inventory.Count(old.Id));
            CollectionAssert.AreEquivalent(owned, Owned(session));
            // Once the player makes room, the goods come in with the next frame.
            session.Inventory.Set(session.Inventory.Slots.First(id => id != old.Id), 0);
            session.TickContent(.02f);
            Assert.AreEqual(7, session.Inventory.Count(waits));
            Assert.IsFalse(session.Trade.HasWaiting);
        }

        [Test]
        public void ASwapThatFailsInABankOverItsLimitKeepsBothWeapons()
        {
            var session = New();
            ItemDefinition old = Weapons()[0], better = Weapons()[1];
            session.Inventory.Add(old.Id, 1);
            session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, old);
            session.Inventory.Add(better.Id, 1);
            foreach (var item in Plain().Take(session.Inventory.Capacity + 5)) session.Inventory.Set(item.Id, 1); // an old save may hold more than fits
            var owned = Owned(session);
            session.Combat.TryEquipItem("melee", EquipmentSlot.Tool, better);
            CollectionAssert.AreEquivalent(owned, Owned(session));
        }

        [TestCase(0)]
        [TestCase(5)]
        public void RaidGearMadeFromTheLastShardsIsNeverLost(int overTheLimit)
        {
            var session = New();
            var boss = RaidCatalog.Bosses[0];
            string gear = boss.GearIds.First();
            session.Inventory.Add(boss.ShardId, RaidCatalog.ShardsForGear);
            FillAndWait(session);
            foreach (var item in Plain().Where(i => session.Inventory.Count(i.Id) + session.Trade.WaitingCount(i.Id) == 0).Take(overTheLimit).ToList()) session.Inventory.Set(item.Id, 1);
            bool made = session.Raids.Make(gear);
            Assert.AreEqual(made ? (0L, 1L) : (RaidCatalog.ShardsForGear, 0L), (session.Inventory.Count(boss.ShardId), session.Inventory.Count(gear)));
            Assert.AreEqual(overTheLimit == 0, made);
        }

        [Test]
        public void TheLastChestOpensIntoItsOwnSlot()
        {
            foreach (var dungeon in database.Dungeons.Where(d => d.Chest != null))
            {
                var session = New();
                session.Inventory.Add(dungeon.Chest.Id, 1);
                FillAndWait(session);
                if (!dungeon.CanOpen(session.Inventory)) continue;
                Assert.IsTrue(dungeon.TryOpen(session.Inventory, out var found), dungeon.Id);
                Assert.AreEqual(0, session.Inventory.Count(dungeon.Chest.Id));
                Assert.GreaterOrEqual(session.Inventory.Count(found.item.Id), found.quantity);
            }
        }

        [Test]
        public void RandomPlayWithAFullBankAndWaitingGoodsNeverLosesOrDoublesAnything()
        {
            int swaps = 0, opened = 0, made = 0, sets = 0, refused = 0;
            for (int run = 0; run < 12; run++)
            {
                var random = new Random(100 + run);
                var session = New();
                var chests = database.Dungeons.Where(d => d.Chest != null).ToList();
                var coffers = database.AllItems.Where(i => i.IsChest).ToList();
                var gear = new List<ItemDefinition>();
                foreach (string style in RaidFighter.Styles)
                    foreach (var (owner, slot) in GearSets.SlotsOf(style))
                        if (slot != EquipmentSlot.Potion && slot != EquipmentSlot.Ammo)
                            gear.AddRange(database.AllItems.Where(i => i.IsEquipment && i.Fits(owner, slot)).OrderBy(i => i.Id, StringComparer.Ordinal).Take(3));
                foreach (var item in gear.Distinct().OrderBy(_ => random.Next()).Take(40)) if (session.Inventory.CanAdd(item.Id)) session.Inventory.AddSilently(item.Id, random.Next(1, 3));
                FillAndWait(session);
                if (run % 4 == 3) foreach (var item in Plain().Reverse().Take(4)) session.Inventory.Set(item.Id, session.Inventory.Count(item.Id) + 1); // over the limit
                var owned = Owned(session);
                void Change(string id, long by) { owned[id] = (owned.TryGetValue(id, out long n) ? n : 0) + by; if (owned[id] == 0) owned.Remove(id); }
                // Things from outside, as a trade or a bounty brings them.
                void Bring(string id, int count) { session.Trade.GiveBack(id, count); Change(id, count); }
                bool firstStaff = false, firstBow = false;
                for (int step = 0; step < 500; step++)
                {
                    string style = RaidFighter.Styles[random.Next(3)], what = "";
                    switch (random.Next(12))
                    {
                        case 0: case 1: case 2: case 3:
                            var slots = GearSets.SlotsOf(style).Where(s => s.slot != EquipmentSlot.Potion && s.slot != EquipmentSlot.Ammo).ToList();
                            var (owner, slot) = slots[random.Next(slots.Count)];
                            var fits = session.Inventory.All.Select(p => database.FindItem(p.Key)).Where(i => i != null && i.Fits(owner, slot)).ToList();
                            what = $"gear {owner} {slot}";
                            if (fits.Count > 0 && session.Combat.TryEquipItem(owner, slot, fits[random.Next(fits.Count)])) swaps++;
                            break;
                        case 4:
                            var worn = session.Equipment.All.ToList();
                            what = "take off";
                            if (worn.Count > 0) { var one = worn[random.Next(worn.Count)]; session.Equipment.Unequip(one.skillId, one.slot, session.Inventory); }
                            break;
                        case 5:
                            if (session.GearSets.IsFull) session.GearSets.Delete(session.GearSets.All[random.Next(GearSets.MostSets)]);
                            session.GearSets.SaveNew(style);
                            break;
                        case 6: case 7:
                            what = "set";
                            if (session.GearSets.All.Count == 0) break;
                            var report = session.GearSets.Wear(session.GearSets.All[random.Next(session.GearSets.All.Count)]);
                            if (report.Changed > 0) sets++;
                            if (!report.Complete) refused++;
                            break;
                        case 8:
                            var dungeon = chests[random.Next(chests.Count)];
                            what = "chest " + dungeon.Id;
                            if (session.Inventory.Count(dungeon.Chest.Id) == 0) Bring(dungeon.Chest.Id, 1);
                            if (dungeon.TryOpen(session.Inventory, out var found)) { opened++; Change(dungeon.Chest.Id, -1); Change(found.item.Id, found.quantity); }
                            break;
                        case 9:
                            var boss = RaidCatalog.Bosses[random.Next(RaidCatalog.Bosses.Count)];
                            string piece = boss.GearIds.ElementAt(random.Next(boss.GearIds.Count()));
                            what = "make " + piece;
                            if (session.Inventory.Count(boss.ShardId) == 0) Bring(boss.ShardId, RaidCatalog.ShardsForGear);
                            if (session.Raids.Make(piece)) { made++; Change(boss.ShardId, -RaidCatalog.ShardsForGear); Change(piece, 1); }
                            break;
                        case 10:
                            if (coffers.Count == 0) break;
                            var coffer = coffers[random.Next(coffers.Count)];
                            what = "coffer " + coffer.Id;
                            if (session.Inventory.Count(coffer.Id) == 0) Bring(coffer.Id, 1);
                            if (!coffer.CanOpenChest(session.Inventory)) break;
                            var results = coffer.OpenChest(session.Inventory, random);
                            Assert.AreEqual(coffer.ChestRolls, results.Count, "every roll reached the bank");
                            Change(coffer.Id, -1);
                            foreach (var (item, count) in results) Change(item.Id, count);
                            break;
                        case 11:
                            what = "sell";
                            string spare = session.Inventory.Slots[random.Next(session.Inventory.UsedSlots)];
                            long all = session.Inventory.Count(spare);
                            if (random.Next(3) == 0 && session.Inventory.TryRemove(spare, all)) Change(spare, -all);
                            break;
                    }
                    // The first bow or crossbow brings its arrows or bolts, once, and the first staff or wand its runes.
                    if (!firstBow && database.FindItem(session.Equipment.GetItemId("ranged", EquipmentSlot.Tool)) is { } bow)
                    {
                        firstBow = true;
                        Change(database.GearFor("ranged", EquipmentSlot.Ammo).First(i => i.RequiredSkillLevel <= 1 && i.AmmoFitsWeapon(bow)).Id, GameSession.FirstArrows);
                    }
                    if (!firstStaff && session.Equipment.GetItemId("magic", EquipmentSlot.Tool) is { Length: > 0 })
                    {
                        firstStaff = true;
                        Change("rune_fire_1", GameSession.FirstRunes);
                    }
                    if (random.Next(3) == 0) session.TickContent(.02f);
                    var now = Owned(session);
                    foreach (string id in owned.Keys.Union(now.Keys))
                        Assert.AreEqual(owned.TryGetValue(id, out long had) ? had : 0, now.TryGetValue(id, out long has) ? has : 0, $"run {run}, step {step}, {what}: {id}");
                }
            }
            Assert.Greater(Math.Min(Math.Min(swaps, opened), Math.Min(made, sets)), 20, $"{swaps} swaps, {opened} chests, {made} made, {sets} sets, {refused} refused: all of it has to happen");
        }

        [Test]
        public void BoughtBankSlotsBringInWhatWaited()
        {
            var session = New();
            string waits = FillAndWait(session);
            session.AddTestGold(100_000);
            session.Skills.SetXp("mining", XpTable.XpForLevel(20));
            Assert.IsTrue(session.BuyToolUpgrade("up.mining.bank.1"));
            session.TickContent(.02f);
            Assert.AreEqual(7, session.Inventory.Count(waits));

            // Combat loot that waits looks for room every frame, also without a fight.
            session = New();
            waits = FillAndWait(session);
            var loot = Plain().First(i => i.Id != waits && session.Inventory.Count(i.Id) == 0);
            session.Combat.RestoreLoot(loot, 3);
            session.AddTestGold(100_000);
            session.Combat.Tick(.02f);
            Assert.AreEqual(0, session.Inventory.Count(loot.Id));
            session.Skills.SetXp("mining", XpTable.XpForLevel(20));
            Assert.IsTrue(session.BuyToolUpgrade("up.mining.bank.1"));
            session.Combat.Tick(.02f);
            Assert.AreEqual(3, session.Inventory.Count(loot.Id));
        }

        // What an older save holds outside the bank ------------------------------------------------------

        [Test]
        public void RenamedAndRetiredGoodsOutsideTheBankAreNotLostOnLoading()
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            var plain = GameSession.FromSave(0, data, database);
            long gold = plain.Gold;
            List<ItemCountEntry> Old() => new() { new() { id = "flax_twine", count = 4 }, new() { id = "lead_bar", count = 3 } };
            data.tradeHeldItems = Old();
            data.pendingCombatLoot = Old();
            var loaded = GameSession.FromSave(0, data, database);
            var owned = Owned(loaded);
            Assert.AreEqual(2 * 8, owned["linen_thread"] - (Owned(plain).TryGetValue("linen_thread", out long had) ? had : 0), "a twine is two threads now, in both lists");
            Assert.AreEqual(gold + 2 * 3 * RetiredItems.ValueOf("lead_bar"), loaded.Gold, "and what is gone is paid");
            Assert.IsFalse(owned.ContainsKey("flax_twine") || owned.ContainsKey("lead_bar"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AnAcceptedTradeWithOldGoodsStillEndsOneWayOnly(bool happened)
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            long gold = GameSession.FromSave(0, data, database).Gold;
            data.tradePendingId = "tsomeone-1-abc";
            data.tradePendingHost = "1";
            data.tradePendingItems = new List<ItemCountEntry> { new() { id = "flax_twine", count = 4 }, new() { id = "lead_bar", count = 3 } };
            data.tradePendingGet = "0|hemp_twine*5";
            var loaded = GameSession.FromSave(0, data, database);
            Assert.AreEqual(gold, loaded.Gold, "nothing is decided yet");
            loaded = GameSession.FromSave(0, loaded.ToSaveData(DateTime.UtcNow), database); // saved and opened again while it waits
            loaded.Trade.ResolvePending(happened);
            Assert.AreEqual(happened ? gold : gold + 3 * RetiredItems.ValueOf("lead_bar"), loaded.Gold);
            Assert.AreEqual(happened ? 0 : 8, loaded.Inventory.Count("linen_thread"));
            Assert.AreEqual(happened ? 10 : 0, loaded.Inventory.Count("hemp_thread"));
        }

        [Test]
        public void AHeldGiftOfARenamedItemComesBackAsTheNewOne()
        {
            var data = New().ToSaveData(DateTime.UtcNow);
            data.raidHeldGifts.Add(new RaidHeldGift { gift = 5, camp = "elsewhere", host = "Ann", boss = RaidCatalog.Bosses[0].Id, item = "flax_twine", count = 6 });
            var loaded = GameSession.FromSave(0, data, database);
            var gift = loaded.Raids.HeldGifts.Single();
            Assert.AreEqual(("flax_twine", 6), (gift.item, gift.count), "asked for in the words the host knows");
            // Ann's camp had taken two before the update; the other four come back as what they are now.
            loaded.Raids.SetCamp(false, 2, 1, new (ulong, string)[] { (1, "Ann"), (2, "Me") });
            loaded.Raids.HearGave(new RaidGiftMessage { gift = 5, camp = "elsewhere", count = 2 });
            loaded.TickContent(.02f);
            Assert.AreEqual(8, loaded.Inventory.Count("linen_thread"));
            Assert.IsEmpty(loaded.Raids.HeldGifts);
        }
    }
}
