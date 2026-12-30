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
        public const string AmmoCategory = "Arrows and bolts";
        /// <summary>A pack is about 20 minutes of fighting, for a mage 10 to 15. Arrows cost this many times what they sell for.</summary>
        public const int AmmoPackSize = 500, AmmoPriceFactor = 2;
        // " · +3% XP", and nothing at all for a bonus the item does not have.
        private static string Bonus(int percent, string name) => percent == 0 ? "" : $" · +{percent}% {name}";

        /// <summary>The kinds for everybody cost this many times what they sell for: they carry the nights in the open land.</summary>
        private const double PotionPriceFactor = 3;
        /// <summary>The stronger ones are for bosses. They cost (Alchemy level / this)² times what they sell for.</summary>
        private const double LevelsOfAStep = 10;

        /// <summary>
        /// What one health potion costs in the shop, by its value and the level of its recipe: always much more than brewing it. The stronger kinds are
        /// only for people who could brew them (<see cref="GameSession.WhyNotSold"/>), so gold saves the time and never the skill. Null for other things.
        /// </summary>
        public static int? PotionPrice(SkillDatabase database, ItemDefinition potion)
        {
            int level = PotionPlaces.BrewLevel(database, potion);
            if (level <= 0) return null;
            double price = potion.BaseValue * (level < GameSession.PotionsForAll ? PotionPriceFactor : Math.Pow(level / LevelsOfAStep, 2));
            double step = Math.Max(1, Math.Pow(10, Math.Floor(Math.Log10(price)) - 1)); // two figures that count: easy to read
            return (int)(Math.Round(price / step) * step);
        }

        /// <summary>What a starter piece costs, by how much its place helps. It is a comfort and never needed: no skill asks for a tool at first
        /// but Fishing, and the first rod, weapon and armour are made. It still sells for next to nothing.</summary>
        internal static int StarterPrice(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => 2_000, EquipmentSlot.Accessory => 1_800, EquipmentSlot.Chest => 1_500, EquipmentSlot.Boots => 1_200, _ => 1_000,
        };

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
                    string detail = $"Needs {skill.DisplayName} level {item.RequiredSkillLevel}" + Bonus(item.SkillXpBonusPercent, "XP") + Bonus(item.ActionSpeedBonusPercent, "speed") + Bonus(GearPerks.YieldShown(item), "items");
                    offers.Add(new ShopOffer(item, 1, StarterPrice(item.EquipmentSlot), category, detail, skill.Id));
                }
            }

            // The first arrows and bolts and the weak runes, for whoever can't make them yet. Better kinds are only made. The runes of an element are sold from its level on
            // (GameSession.WhyNotSold).
            foreach (string style in new[] { "ranged", "magic" })
                foreach (var ammo in database.GearFor(style, EquipmentSlot.Ammo).Where(i => i.IsAmmo && (i.IsRune ? i.AmmoDamagePercent == 0 : i.RequiredSkillLevel <= 1) && i.BaseValue > 0))
                    offers.Add(new ShopOffer(ammo, AmmoPackSize, (int)ammo.ValueOf(AmmoPackSize) * AmmoPriceFactor, ammo.IsRune ? AmmoWords.ShopCategory : AmmoCategory,
                        $"{AmmoPackSize} {(ammo.IsRune ? "runes" : AmmoWords.Of(ammo))} · {AmmoWords.TakesOne(ammo)}", style));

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

            foreach (var potion in database.HealingItems.OrderBy(i => i.HealingAmount))
                if (PotionPrice(database, potion) is { } price)
                    offers.Add(new ShopOffer(potion, PotionPackSize, price * PotionPackSize, PotionsCategory, $"{PotionPackSize} potions · heals {potion.HealingAmount} each"));

            return offers;
        }

        public static ShopOffer FindOffer(string itemId, SkillDatabase database) =>
            GetOffers(database).FirstOrDefault(offer => offer.Item.Id == itemId);
    }
}
