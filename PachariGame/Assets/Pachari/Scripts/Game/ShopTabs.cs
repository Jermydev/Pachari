using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;

namespace Pachari.Game
{
    public enum ShopTabKind { Skill, Everything, Potions, BankSpace, Outfits }

    /// <summary>One tab of the shop. A skill's tab holds its gear, its seeds (Farming) and its upgrades, in separate parts.</summary>
    public sealed class ShopTab
    {
        public string Key { get; }
        public string Name { get; }
        public ShopTabKind Kind { get; }
        public SkillDefinition Skill { get; }
        public IReadOnlyList<ShopOffer> Gear { get; }
        /// <summary>The first arrows and bolts, on the Ranger's tab.</summary>
        public IReadOnlyList<ShopOffer> Ammo { get; }
        public IReadOnlyList<ShopOffer> Seeds { get; }
        public IReadOnlyList<ShopOffer> Potions { get; }
        public IReadOnlyList<ToolUpgrade> Upgrades { get; }

        public ShopTab(string key, string name, ShopTabKind kind, SkillDefinition skill, IReadOnlyList<ShopOffer> gear,
            IReadOnlyList<ShopOffer> seeds, IReadOnlyList<ShopOffer> potions, IReadOnlyList<ToolUpgrade> upgrades, IReadOnlyList<ShopOffer> ammo = null)
        {
            Ammo = ammo ?? Array.Empty<ShopOffer>();
            Key = key; Name = name; Kind = kind; Skill = skill; Gear = gear; Seeds = seeds; Potions = potions; Upgrades = upgrades;
        }

        public bool IsSkill => Kind == ShopTabKind.Skill;
        /// <summary>The offers this tab sells, gear and seeds and potions together.</summary>
        public IEnumerable<ShopOffer> Offers => Gear.Concat(Ammo).Concat(Seeds).Concat(Potions);
    }

    /// <summary>
    /// Which shop tab holds what. Every skill has one tab with its gear and its upgrades; what belongs to no skill (upgrades
    /// for everything, health potions, bank space, outfits) has its own tab after them. Each offer and each upgrade is on exactly one tab.
    /// </summary>
    public static class ShopTabs
    {
        public const string BankSpaceKey = "bankspace";
        public const string OutfitsKey = "outfit";
        public const string PotionsKey = ShopCatalog.PotionsCategory;
        public const string EverythingKey = SkillUpgradeCatalog.Everything;

        /// <summary>The tabs in the order shown: skills by group (gathering, crafting, combat), then the ones without a skill.</summary>
        // The shop is asked about on every redraw: the tabs are built once per database (and language, as upgrade names are).
        private static List<ShopTab> built;
        private static (SkillDatabase database, string language) builtFor;

        public static IReadOnlyList<ShopTab> All(SkillDatabase database)
        {
            if (database == null) return new List<ShopTab>();
            string language = database.Skills.Count > 0 && database.Skills[0] != null ? database.Skills[0].DisplayName : "";
            if (built != null && ReferenceEquals(builtFor.database, database) && builtFor.language == language) return built;
            var tabs = new List<ShopTab>();

            var offers = ShopCatalog.GetOffers(database).Where(o => o?.Item != null).ToList();
            var none = Array.Empty<ShopOffer>();
            foreach (var skill in database.Skills.Where(s => s != null).OrderBy(s => (int)s.Group))
            {
                var gear = offers.Where(o => o.SkillId == skill.Id && !o.IsSeed && !o.Item.IsAmmo).ToList();
                var ammo = offers.Where(o => o.SkillId == skill.Id && o.Item.IsAmmo).ToList();
                var seeds = offers.Where(o => o.SkillId == skill.Id && o.IsSeed).ToList();
                var upgrades = ToolUpgrades.ForSkill(database, skill.Id);
                if (gear.Count + ammo.Count + seeds.Count + upgrades.Count == 0) continue;
                tabs.Add(new ShopTab(skill.Id, skill.DisplayName, ShopTabKind.Skill, skill, gear, seeds, none, upgrades, ammo));
            }
            tabs.Add(new ShopTab(EverythingKey, "Everything", ShopTabKind.Everything, null, none, none, none, ToolUpgrades.ForSkill(database, EverythingKey)));
            tabs.Add(new ShopTab(PotionsKey, "Health potions", ShopTabKind.Potions, null, none, none, offers.Where(o => o.SkillId == null).ToList(), Array.Empty<ToolUpgrade>()));
            tabs.Add(new ShopTab(BankSpaceKey, "Bank space", ShopTabKind.BankSpace, null, none, none, none, Array.Empty<ToolUpgrade>()));
            tabs.Add(new ShopTab(OutfitsKey, "Outfits", ShopTabKind.Outfits, null, none, none, none, Array.Empty<ToolUpgrade>()));
            built = tabs;
            builtFor = (database, language);
            return tabs;
        }

        public static ShopTab Find(SkillDatabase database, string key) =>
            string.IsNullOrEmpty(key) ? null : All(database).FirstOrDefault(t => t.Key == key);

        /// <summary>The tab that sells this offer.</summary>
        public static string KeyFor(ShopOffer offer) => offer?.SkillId ?? PotionsKey;

        /// <summary>The tab that holds this upgrade (its skill, or Everything).</summary>
        public static string KeyFor(ToolUpgrade upgrade) => upgrade?.SkillId ?? EverythingKey;
    }
}
