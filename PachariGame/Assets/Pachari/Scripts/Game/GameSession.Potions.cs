using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;

namespace Pachari.Game
{
    /// <summary>What is missing for a night of the last fight. Only for judging: no screen tells the player how many potions a fight takes.</summary>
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

        /// <summary>Health potions of a lower Alchemy level than this are sold to everybody.</summary>
        public const int PotionsForAll = 30;

        /// <summary>Why nobody sells this health potion to the player: only people who could brew the stronger kinds get them, from the shop, Garrick and
        /// the peddler alike. And the runes of an element only from its level on. Empty when they do, and for everything else.</summary>
        public string WhyNotSold(ItemDefinition potion)
        {
            if (potion is { IsRune: true }) return Skills.GetLevel("magic") >= potion.RequiredSkillLevel ? "" : AmmoWords.OpensAt(potion.RuneElement, potion.RequiredSkillLevel);
            int level = PotionPlaces.BrewLevel(skillDatabase, potion);
            return level < PotionsForAll || Skills.GetLevel("alchemy") >= level ? "" : $"{(StorySwitch.IsOn ? "Ysolde sells these only" : "These are sold only")} to people who know what is in them. Alchemy {level}.";
        }

        /// <summary>The potion to buy: the one in the slot when it is sold and strong enough for the last fight, or else the weakest that is; they cost
        /// the least for what they heal. When none is, the strongest the gold is enough for.</summary>
        public ShopOffer PotionToBuy(IEnumerable<ShopOffer> potions)
        {
            var sold = Sold(potions);
            var worn = sold.FirstOrDefault(o => o.Item.Id == Equipment.GetItemId("combat", EquipmentSlot.Potion));
            if (worn != null && Combat.SuitsLastFight(worn.Item)) return worn;
            if (worn == null && Combat.LastFightName == null) return Strongest(sold);
            return sold.FirstOrDefault(o => Combat.SuitsLastFight(o.Item)) ?? Strongest(sold);
        }

        private List<ShopOffer> Sold(IEnumerable<ShopOffer> potions) =>
            potions.Where(o => o?.Item != null && o.Item.HealingAmount > 0 && WhyNotSold(o.Item).Length == 0).OrderBy(o => o.Item.HealingAmount).ToList();

        private ShopOffer Strongest(List<ShopOffer> sold) => sold.LastOrDefault(o => ShopPrice(o.GoldCost) <= Gold) ?? sold.FirstOrDefault();

        /// <summary><see cref="PotionToBuy"/> can answer at once. When not, a moment is spent on it: ask again with the next picture.</summary>
        public bool KnowsPotionToBuy(IReadOnlyList<ShopOffer> potions)
        {
            if (!Combat.KnowsLastFight(null)) return false;
            var sold = Sold(potions);
            if (sold.FirstOrDefault(o => o.Item.Id == Equipment.GetItemId("combat", EquipmentSlot.Potion)) is { } worn && Combat.SuitsLastFight(worn.Item)) return true;
            foreach (var offer in sold)
            {
                if (!Combat.KnowsLastFight(offer.Item)) return false;
                if (Combat.SuitsLastFight(offer.Item)) return true;
            }
            return true;
        }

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

        /// <summary><see cref="PotionAdvice"/> can answer at once.</summary>
        public bool KnowsPotionAdvice(ItemDefinition offered) => Combat.KnowsLastFight(offered) && Combat.PotionsInOrder().All(p => Combat.KnowsLastFight(p.potion));

        /// <summary>How the potions of the player do in a night of the last fight, in words. Every strong kind in the bank counts, also one that nobody sells to the player.</summary>
        /// <param name="offered">The kind on sale: it is judged when the player has none that is strong enough.</param>
        public string PotionAdvice(ItemDefinition offered)
        {
            const double night = PotionHours * 3600;
            if (Combat.PotionsForTime(offered, night) == 0) return "you hold out there without potions.";
            var mine = Combat.PotionsInOrder();
            var strong = mine.Where(p => Combat.SuitsLastFight(p.potion)).ToList();
            if (strong.Count == 0 && !Combat.SuitsLastFight(offered)) return CombatManager.TooWeakText(offered, "there");
            double nights = strong.Sum(p => p.count / (double)Math.Max(1, Combat.PotionsForTime(p.potion, night)));
            return nights >= 1 ? "your potions should last you a long night there."
                : nights >= .25 ? "your potions will last a while there, but not for a long night."
                : "you have very few potions for that place.";
        }

        /// <summary>Buys health potions, and puts them in the slot when the kind there is too weak for the last fight.</summary>
        /// <param name="inSlot">What went into the slot, or null.</param>
        public bool BuyPotions(ShopOffer offer, int packs, out ItemDefinition inSlot)
        {
            inSlot = null;
            if (offer?.Category != ShopCatalog.PotionsCategory || !BuyPacks(offer, packs)) return false;
            inSlot = Combat.PutStrongPotionIn(offer.Item);
            return true;
        }
    }
}
