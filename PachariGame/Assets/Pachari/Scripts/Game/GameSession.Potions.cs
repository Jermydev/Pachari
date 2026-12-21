using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>What "enough for 10 hours" would buy now.</summary>
    public readonly struct PotionPurchase
    {
        /// <summary>How many the fight takes in the whole time, and how many of them are in the bank.</summary>
        public readonly long Needed, Held;
        /// <summary>What is bought: never for more gold than there is.</summary>
        public readonly int Packs;
        public readonly long Count, Gold;
        public bool IsAll => Held + Count >= Needed;
        public PotionPurchase(long needed, long held, int packs, long count, long gold) { Needed = needed; Held = held; Packs = packs; Count = count; Gold = gold; }
    }

    /// <summary>Buying health potions by the time they last instead of by the pack.</summary>
    public partial class GameSession
    {
        public const double PotionHours = 10;

        /// <summary>The potion to buy: the one in the slot when it is sold and strong enough for the last fight, or else the strongest the gold is enough for.</summary>
        public ShopOffer PotionToBuy(IEnumerable<ShopOffer> potions)
        {
            var sold = potions.Where(o => o?.Item != null && o.Item.HealingAmount > 0).OrderByDescending(o => o.Item.HealingAmount).ToList();
            var worn = sold.FirstOrDefault(o => o.Item.Id == Equipment.GetItemId("combat", EquipmentSlot.Potion));
            var strongest = sold.FirstOrDefault(o => ShopPrice(o.GoldCost) <= Gold) ?? sold.LastOrDefault();
            if (worn == null) return strongest;
            return Combat.SuitsLastFight(worn.Item) || strongest == null || strongest.Item.HealingAmount <= worn.Item.HealingAmount ? worn : strongest;
        }

        /// <summary><see cref="PotionToBuy"/> can answer at once. When not, a moment is spent on it: ask again with the next picture.</summary>
        public bool KnowsPotionToBuy(IReadOnlyList<ShopOffer> potions) => Combat.KnowsLastFight(null) && Combat.KnowsLastFight(PotionToBuy(potions)?.Item);

        /// <summary>The packs that are missing for <see cref="PotionHours"/> of the last fight.</summary>
        public PotionPurchase PotionsMissing(ShopOffer offer)
        {
            if (offer?.Item == null) return default;
            long needed = Combat.PotionsForTime(offer.Item, PotionHours * 3600), held = Inventory.Count(offer.Item.Id);
            int price = ShopPrice(offer.GoldCost);
            long packs = Math.Max(0, needed - held + offer.UnitsPerPurchase - 1) / offer.UnitsPerPurchase;
            if (price > 0) packs = Math.Min(packs, Gold / price);
            int whole = (int)Math.Min(packs, 1_000_000);
            return new PotionPurchase(needed, held, whole, (long)whole * offer.UnitsPerPurchase, (long)whole * price);
        }

        /// <summary>Buys them, and puts them in the slot when the kind there is too weak for the fight.</summary>
        /// <param name="shown">The packs the button named: never more than that, whatever was drunk or earned since.</param>
        /// <param name="inSlot">What went into the slot, or null.</param>
        public bool BuyPotionsForHours(ShopOffer offer, int shown, out ItemDefinition inSlot)
        {
            inSlot = null;
            if (offer?.Category != ShopCatalog.PotionsCategory || !BuyPacks(offer, Math.Min(shown, PotionsMissing(offer).Packs))) return false;
            inSlot = Combat.PutStrongPotionIn(offer.Item);
            return true;
        }
    }
}
