using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>Selling and buying: by hand, on arrival, in the shop, at the merchant and for the town, and the gold it moves.</summary>
    public partial class GameSession
    {
        /// <summary>The player sold something or bought something from a shop or the merchant (for a sound).</summary>
        public event System.Action Traded;

        public bool SellItem(string itemId, long quantity, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || item.BaseValue <= 0 || quantity <= 0 || Inventory.Count(itemId) < quantity) return false;
            if (Inventory.IsLocked(itemId)) return false; // a locked item never sells
            long value = SellPrice(quantity, item);
            if (value <= 0) return false; // too few arrows for a coin
            if (!Inventory.TryRemove(itemId, quantity)) return false;
            AddGold(value);
            SoldLately.Record(itemId, quantity, value, DateTime.UtcNow);
            HasSold = true;
            Traded?.Invoke();
            return true;
        }

        /// <summary>Something was sold by hand since the profile was opened (for the beginner tip about selling).</summary>
        public bool HasSold { get; private set; }

        // Automatic selling is off while the player is buying, so a purchase always reaches the bank.
        private bool buying;

        internal bool AddBought(string itemId, long quantity)
        {
            buying = true;
            try { return Inventory.CanAdd(itemId) && Inventory.Add(itemId, quantity); }
            finally { buying = false; }
        }

        /// <summary>
        /// Whether a new arrival of this item turns into gold: it is marked, not locked, not worn, and the bank has as many as
        /// the quests of now still need.
        /// </summary>
        public bool ShouldSellOnArrival(string itemId) => IsForSaleOnArrival(itemId) && Quests.MissingOf(itemId) == 0;

        private bool IsForSaleOnArrival(string itemId)
        {
            if (buying || !Inventory.Marks.IsAutoSell(itemId) || Inventory.IsLocked(itemId)) return false;
            var item = skillDatabase?.FindItem(itemId);
            if (item == null || item.BaseValue <= 0) return false;
            return !Equipment.Wears(itemId) && !IsInUse(itemId);
        }

        internal bool IsQuestTarget(string itemId) => Quests.Wants(itemId);

        // Says how many were sold. Of a big arrival, such as a night's work, the quests keep what they still need.
        private long SellOnArrival(string itemId, long quantity)
        {
            if (!IsForSaleOnArrival(itemId)) return 0;
            long missing = Quests.MissingOf(itemId);
            if (missing > 0 && Inventory.IsFull && Inventory.Count(itemId) == 0) return 0; // no slot for what is kept: it all waits, as any other item does
            quantity -= missing;
            if (quantity <= 0) return 0;
            long gold = SellPrice(quantity, skillDatabase.FindItem(itemId)); // with the Market, like any other sale
            if (gold <= 0) return 0;
            AddGold(gold);
            Inventory.Marks.RecordSale(itemId, quantity, gold);
            SoldLately.Record(itemId, quantity, gold, DateTime.UtcNow, auto: true);
            return quantity;
        }

        /// <summary>What selling this many of an item pays, with the Market's bonus. Never overflows.</summary>
        public long SellPrice(long quantity, ItemDefinition item) => WithMarket(item.ValueOf(quantity));
        public long SellPrice(long quantity, long baseValue) => WithMarket(quantity > long.MaxValue / Math.Max(1, baseValue) ? long.MaxValue : quantity * baseValue);

        private long WithMarket(long value)
        {
            int percent = TownBonuses.SellPercent(Town);
            return percent <= 0 || value > long.MaxValue / 200 ? value : (value * (100 + percent) + 50) / 100;
        }

        /// <summary>What a shop offer costs after the Market's discount (never below 1).</summary>
        public int ShopPrice(int baseCost)
        {
            int percent = TownBonuses.ShopDiscountPercent(Town);
            return percent <= 0 ? baseCost : Math.Max(1, (int)(((long)baseCost * (100 - percent) + 50) / 100));
        }

        /// <summary>The next level of a building waits for nothing, and everything it still asks for lies in the bank and in the purse. What the player uses in a slot does not count: it is only given after a question.</summary>
        public bool CanPayBuilding(string buildingId)
        {
            var needs = Town.NextNeeds(buildingId);
            if (!TownConditions.MayRise(this, buildingId)) return false;
            for (int i = 0; i < needs.Count; i++)
            {
                long left = Town.Remaining(buildingId, i);
                if (left > 0 && (needs[i].IsGold ? Gold : TradeRules.IsItemLocked(this, needs[i].ItemId) || IsInUse(needs[i].ItemId) ? 0 : CountToGive(needs[i].ItemId)) < left) return false;
            }
            return needs.Count > 0;
        }

        /// <summary>
        /// How many of an item can go to the town, into an upgrade or to a quest: all in the bank, but for the last piece of gear that a saved
        /// gear set needs. (What is worn is not in the bank.)
        /// </summary>
        public long CountToGive(string itemId)
        {
            long count = Inventory.Count(itemId);
            if (count <= 0 || Equipment.Wears(itemId) || skillDatabase?.FindItem(itemId) is not { IsEquipment: true, IsAmmo: false, IsBait: false }) return count;
            foreach (var set in GearSets.All)
                foreach (var piece in set.Pieces)
                    if (piece.itemId == itemId) return count - 1;
            return count;
        }

        /// <summary>
        /// Gives gold or items from the bank toward a building's next need. Takes as much as the bank, the gold and the
        /// need allow, up to <paramref name="amount"/>; returns how much was given (0 when nothing could be).
        /// </summary>
        /// <param name="alsoInUse">The player said yes to giving the potions, arrows or bait in their slot.</param>
        public long DonateToTown(string buildingId, int need, long amount, bool alsoInUse = false)
        {
            var needs = Town.NextNeeds(buildingId);
            if (need < 0 || need >= needs.Count || amount <= 0 || !TownConditions.MayRise(this, buildingId)) return 0;
            if (!needs[need].IsGold && TradeRules.IsItemLocked(this, needs[need].ItemId)) return 0; // a locked item is never given away
            if (!needs[need].IsGold && !alsoInUse && IsInUse(needs[need].ItemId)) return 0;
            long give = Math.Min(amount, Town.Remaining(buildingId, need));
            give = Math.Min(give, needs[need].IsGold ? Gold : CountToGive(needs[need].ItemId));
            if (give <= 0) return 0;
            if (needs[need].IsGold)
            {
                Gold -= give;
                GoldChanged?.Invoke(Gold);
            }
            else if (!Inventory.TryRemove(needs[need].ItemId, give)) return 0;
            return Town.Give(buildingId, need, give);
        }

        public bool BuyShopOffer(string itemId, int purchaseCount, SkillDatabase database)
        {
            if (purchaseCount > 99) return false;
            return BuyPacks(ShopCatalog.FindOffer(itemId, database), purchaseCount);
        }

        // Any number of packs of one offer.
        private bool BuyPacks(ShopOffer offer, int purchaseCount)
        {
            if (purchaseCount <= 0 || offer?.Item == null || offer.GoldCost <= 0 || WhyNotSold(offer.Item).Length > 0) return false;
            string itemId = offer.Item.Id;
            if (offer.Item.IsEquipment && !offer.Item.IsAmmo)
            {
                if (purchaseCount != 1 || Inventory.Count(itemId) > 0 || Equipment.Wears(itemId)) return false;
            }
            if (offer.UnitsPerPurchase > long.MaxValue / purchaseCount || offer.GoldCost > long.MaxValue / purchaseCount) return false;
            int unitGold = ShopPrice(offer.GoldCost);
            long quantity = (long)offer.UnitsPerPurchase * purchaseCount;
            long cost = (long)unitGold * purchaseCount;
            if (Gold < cost || !AddBought(itemId, quantity)) return false;
            Gold -= cost;
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
            return true;
        }

        /// <summary>The level an upgrade is measured by: the skill's, or the total level for one that helps everything.</summary>
        public int UpgradeLevel(ToolUpgrade upgrade) =>
            upgrade.IsForEverything ? Skills.TotalLevel(skillDatabase.Skills) : Skills.GetLevel(upgrade.SkillId);

        /// <summary>Everything stopping an upgrade, in plain words; empty when it can be bought.</summary>
        public List<string> MissingFor(ToolUpgrade upgrade) =>
            Tools.WhatIsMissing(upgrade, upgrade == null ? 0 : UpgradeLevel(upgrade), Gold, Inventory, skillDatabase, CountToGive);

        /// <summary>Buys an upgrade from the shop: gold and any materials leave, the bonus is permanent. False (nothing changes) when anything is missing.</summary>
        /// <param name="alsoInUse">The player said yes to giving the potions or arrows in their slot.</param>
        public bool BuyToolUpgrade(string upgradeId, bool alsoInUse = false)
        {
            var upgrade = ToolUpgrades.Find(skillDatabase, upgradeId);
            if (upgrade == null || MissingFor(upgrade).Count > 0) return false;
            if (!alsoInUse && upgrade.Materials.Any(c => IsInUse(c.ItemId))) return false;
            // Gold is only taken once every material was really removed; otherwise give back what was taken.
            var taken = new List<ToolUpgradeCost>();
            foreach (var cost in upgrade.Materials)
            {
                if (!Inventory.TryRemove(cost.ItemId, cost.Count))
                {
                    foreach (var back in taken) Inventory.PutBack(back.ItemId, back.Count);
                    return false;
                }
                taken.Add(cost);
            }
            Gold -= upgrade.GoldCost;
            Tools.Grant(upgrade, skillDatabase);
            FitBank();
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
            return true;
        }

        /// <summary>Buys an outfit or a dye and puts it on. False (nothing changes) when it is owned already or the gold is missing.</summary>
        public bool BuyLook(string id)
        {
            var item = Wardrobe.Find(id);
            if (item == null || Wardrobe.IsHunterLook(item) || Wardrobe.IsGoalLook(item) || Wardrobe.Owns(id) || !TakeGold(item.GoldCost)) return false;
            Wardrobe.Add(id);
            Wardrobe.Wear(id);
            Traded?.Invoke();
            return true;
        }

        // The bank is as big as the bank space steps owned make it.
        private void FitBank() => Inventory.AddSlots(BankSpace.StartSlots + Tools.BankSlots - Inventory.Capacity);

        public bool BuyMerchantOffer(string itemId, int quantity, int goldCost, SkillDatabase database)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            if (item == null || quantity <= 0 || quantity > 99 || goldCost <= 0 || WhyNotSold(item).Length > 0) return false;
            if (item.IsEquipment && (quantity != 1 || Inventory.Count(itemId) > 0 || Equipment.Wears(itemId))) return false;
            if (Gold < goldCost || !AddBought(itemId, quantity)) return false;
            Gold -= goldCost;
            GoldChanged?.Invoke(Gold);
            Traded?.Invoke();
            return true;
        }

        /// <summary>Developer-only test grant; the UI that exposes this is hidden outside debug builds.</summary>
        public void AddTestGold(long amount) => AddGold(amount);

        /// <summary>Takes gold out of the bank for the trade vault. False (nothing taken) if there is not that much.</summary>
        internal bool TakeGold(long amount)
        {
            if (amount < 0 || Gold < amount) return false;
            if (amount == 0) return true;
            Gold -= amount;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        /// <summary>Gold changing hands in a trade, or coming back from one: it counts as held, not as earned.</summary>
        internal void GiveGold(long amount)
        {
            if (amount <= 0) return;
            Gold = long.MaxValue - Gold < amount ? long.MaxValue : Gold + amount;
            GoldChanged?.Invoke(Gold);
        }

        private void AddGold(long amount)
        {
            if (amount <= 0) return;
            Stats.Add(GameStats.GoldEarned, amount);
            GiveGold(amount);
        }
    }
}
