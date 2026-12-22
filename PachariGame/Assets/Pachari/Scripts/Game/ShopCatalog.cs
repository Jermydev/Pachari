using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    public sealed class ShopOffer
    {
        public ItemDefinition Item { get; }
        public int UnitsPerPurchase { get; }
        public int GoldCost { get; }
        public string Category { get; }
        public string Detail { get; }
        /// <summary>The skill whose tab sells it (gear and seeds); null for goods that belong to no skill.</summary>
        public string SkillId { get; }
        public bool IsSeed { get; }

        public ShopOffer(ItemDefinition item, int unitsPerPurchase, int goldCost, string category, string detail, string skillId = null, bool isSeed = false)
        {
            Item = item; UnitsPerPurchase = Math.Max(1, unitsPerPurchase); GoldCost = Math.Max(0, goldCost);
            Category = category ?? "Supplies"; Detail = detail ?? ""; SkillId = skillId; IsSeed = isSeed;
        }
    }

    /// <summary>Curated early-game offers. Later gear remains craftable or loot-only.</summary>
    public static class ShopCatalog
    {
        public const string PotionsCategory = "Health Potions";
        public const int PotionPackSize = 5;
        // " · +3% XP", and nothing at all for a bonus the item does not have.
        private static string Bonus(int percent, string name) => percent == 0 ? "" : $" · +{percent}% {name}";

        /// <summary>What one health potion costs, the weakest first: always much more than brewing it. The stronger kinds are only for people who could
        /// brew them (<see cref="GameSession.WhyNotSold"/>), so gold saves the time and never the skill.</summary>
        private static readonly (string id, int price)[] HealthPotions =
        {
            ("tiny_health_potion", 10), ("minor_health_potion", 20), ("small_health_potion", 35), ("medium_health_potion", 60), ("large_health_potion", 120),
            ("greater_health_potion", 200), ("superior_health_potion", 320), ("grand_health_potion", 600), ("royal_health_potion", 1000), ("divine_health_potion", 2000),
        };

        /// <summary>What one of these costs in the shop; null when it is not a health potion.</summary>
        public static int? PotionPrice(string itemId)
        {
            foreach (var (id, price) in HealthPotions) if (id == itemId) return price;
            return null;
        }

        public static IReadOnlyList<ShopOffer> GetOffers(SkillDatabase database)
        {
            var offers = new List<ShopOffer>();
            if (database == null) return offers;

            foreach (var skill in database.Skills)
            {
                if (skill == null || skill.Id == "defence") continue;
                foreach (var item in database.EquipmentFor(skill.Id))
                {
                    if (item == null || !item.IsEquipment || string.IsNullOrEmpty(item.Id) || !item.Id.EndsWith("_kit", StringComparison.Ordinal)) continue;
                    if (skill.Group == SkillGroup.Combat && item.ArmourStyle == null) continue;
                    string category = skill.Group == SkillGroup.Combat ? ItemDefinition.ClassName(skill.Id) : skill.DisplayName;
                    string detail = $"Needs {skill.DisplayName} level {item.RequiredSkillLevel}" + Bonus(item.SkillXpBonusPercent, "XP") + Bonus(item.ActionSpeedBonusPercent, "speed") + Bonus(item.YieldBonusPercent, "items");
                    int price = (int)Math.Min(int.MaxValue, Math.Max(20L, (long)item.BaseValue * 3));
                    offers.Add(new ShopOffer(item, 1, price, category, detail, skill.Id));
                }
            }

            var seedIds = new HashSet<string>(StringComparer.Ordinal);
            var farming = database.Get("farming");
            if (farming != null)
                foreach (var crop in farming.Crops)
                {
                    var seed = crop?.SeedItem;
                    if (seed == null || !seedIds.Add(seed.Id)) continue;
                    int price = 5 + Math.Max(1, crop.RequiredLevel) * 3;
                    offers.Add(new ShopOffer(seed, 5, price, "Farming supplies", $"5 seeds · {(crop.GrowthHours < 1 ? $"grows in {crop.GrowthHours * 60:0} minutes" : crop.GrowthHours == 1 ? "grows in 1 hour" : $"grows in {crop.GrowthHours:0.#} hours")}", "farming", true));
                }

            foreach (var (potionId, price) in HealthPotions)
                if (database.FindItem(potionId) is { } potion)
                    offers.Add(new ShopOffer(potion, PotionPackSize, price * PotionPackSize, PotionsCategory, $"{PotionPackSize} potions · heals {potion.HealingAmount} each"));

            return offers;
        }

        public static ShopOffer FindOffer(string itemId, SkillDatabase database) =>
            GetOffers(database).FirstOrDefault(offer => offer.Item.Id == itemId);
    }
}
