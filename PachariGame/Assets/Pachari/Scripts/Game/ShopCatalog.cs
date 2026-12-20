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
        public const double PotionPriceFactor = 2.5;
        public const int PotionPackSize = 5;
        // " · +3% XP", and nothing at all for a bonus the item does not have.
        private static string Bonus(int percent, string name) => percent == 0 ? "" : $" · +{percent}% {name}";

        private static readonly string[] HealthPotionIds = { "tiny_health_potion", "small_health_potion", "medium_health_potion", "large_health_potion" };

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

            // Health potions, for fighters who don't brew: 2.5 times what one sells for, in packs of five.
            foreach (string potionId in HealthPotionIds)
            {
                var potion = database.FindItem(potionId);
                if (potion == null) continue;
                int price = (int)Math.Ceiling(potion.BaseValue * PotionPriceFactor * PotionPackSize);
                offers.Add(new ShopOffer(potion, PotionPackSize, price, PotionsCategory,
                    $"{PotionPackSize} potions · heals {potion.HealingAmount} each"));
            }

            return offers;
        }

        public static ShopOffer FindOffer(string itemId, SkillDatabase database) =>
            GetOffers(database).FirstOrDefault(offer => offer.Item.Id == itemId);
    }
}
