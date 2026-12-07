using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;

namespace Pachari.Game
{
    public sealed class TravelingMerchantOffer
    {
        public ItemDefinition Item { get; }
        public int GoldCost { get; }
        public int UnitsPerPurchase { get; }
        public int StockRemaining { get; internal set; }
        public string Rarity { get; }
        public string Detail { get; }

        internal TravelingMerchantOffer(ItemDefinition item, int goldCost, int unitsPerPurchase, int stock, string rarity, string detail)
        {
            Item = item;
            GoldCost = goldCost;
            UnitsPerPurchase = unitsPerPurchase;
            StockRemaining = stock;
            Rarity = rarity;
            Detail = detail;
        }
    }

    /// <summary>Short-lived, limited stock for the wandering Gloam Peddler.</summary>
    public sealed class TravelingMerchant
    {
        public const float VisitDurationSeconds = 150f;
        private const float MinimumArrivalSeconds = 300f;
        private const float MaximumArrivalSeconds = 720f;

        private sealed class Listing
        {
            public string ItemId;
            public int GoldCost;
            public int UnitsPerPurchase;
            public int Stock;
            public string Rarity;
            public string Detail;
        }

        private static readonly Listing[] Listings =
        {
            new() { ItemId = "moonfang_blade", GoldCost = 225_000, UnitsPerPurchase = 1, Stock = 1,
                Rarity = "RELIC · ONE IN STOCK", Detail = "Melee weapon · +9 combat power · +6% combat XP" },
            new() { ItemId = "gloamward_charm", GoldCost = 375_000, UnitsPerPurchase = 1, Stock = 1,
                Rarity = "MYTHIC · ONE IN STOCK", Detail = "Combat charm · +12 power · +14 guard · requires Combat Level 30" },
            new() { ItemId = "grand_health_potion", GoldCost = 22_500, UnitsPerPurchase = 3, Stock = 2,
                Rarity = "RARE TONIC · 2 BUNDLES", Detail = "3 potions · restores 200 HP each · equip a potion to auto-heal at 10% HP" }
        };

        private readonly SkillDatabase database;
        private readonly List<TravelingMerchantOffer> offers = new();
        private float arrivalRemaining;
        private float visitRemaining;

        public event Action Changed;
        public bool IsPresent { get; private set; }
        public float SecondsRemaining => IsPresent ? Mathf.Max(0, visitRemaining) : 0;
        public IReadOnlyList<TravelingMerchantOffer> Offers => offers;

        public TravelingMerchant(SkillDatabase database)
        {
            this.database = database;
            ScheduleNextVisit();
        }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0) return;
            if (IsPresent)
            {
                visitRemaining -= deltaSeconds;
                if (visitRemaining <= 0)
                {
                    IsPresent = false;
                    visitRemaining = 0;
                    offers.Clear();
                    ScheduleNextVisit();
                    Changed?.Invoke();
                }
                return;
            }

            arrivalRemaining -= deltaSeconds;
            if (arrivalRemaining <= 0) ForceAppear();
        }

        /// <summary>Development hook for testing the merchant without waiting for a random arrival.</summary>
        public void ForceAppear()
        {
            offers.Clear();
            foreach (var listing in Listings)
            {
                var item = database != null ? database.FindItem(listing.ItemId) : null;
                if (item == null) continue;
                offers.Add(new TravelingMerchantOffer(item, listing.GoldCost, listing.UnitsPerPurchase,
                    listing.Stock, listing.Rarity, listing.Detail));
            }
            IsPresent = true;
            visitRemaining = VisitDurationSeconds;
            Changed?.Invoke();
        }

        public bool TryPurchase(string itemId, GameSession session)
        {
            if (!IsPresent || session == null) return false;
            var offer = offers.Find(candidate => candidate.Item != null && candidate.Item.Id == itemId);
            if (offer == null || offer.StockRemaining <= 0) return false;
            if (!session.BuyMerchantOffer(offer.Item.Id, offer.UnitsPerPurchase, offer.GoldCost, database)) return false;
            offer.StockRemaining--;
            Changed?.Invoke();
            return true;
        }

        private void ScheduleNextVisit() => arrivalRemaining = UnityEngine.Random.Range(MinimumArrivalSeconds, MaximumArrivalSeconds);
    }
}
