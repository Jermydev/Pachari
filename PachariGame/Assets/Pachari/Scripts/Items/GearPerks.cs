using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Items
{
    /// <summary>How special a piece of work gear or combat jewellery is. Plain gear has none of these.</summary>
    public enum GearRarity { None, Uncommon, Rare, Legendary }

    /// <summary>
    /// What a special piece of gear does. Items store the number: add new ones at the end only. Amounts are percent; for
    /// Seeds and Gems they are tenths of a percent, because those chances are small.
    /// </summary>
    public enum GearPerk
    {
        Xp, Speed, Yield,
        /// <summary>The thing made or gathered comes twice.</summary>
        Double,
        /// <summary>A round of crafting uses no materials.</summary>
        Save,
        /// <summary>Lucky finds and rare catches turn up more often.</summary>
        LuckyFinds,
        /// <summary>Geodes, hollow logs and pieces of gear turn up more often while working.</summary>
        Treasure,
        /// <summary>A rare catch comes up twice.</summary>
        RareTwice,
        /// <summary>A seed turns up, in tenths of a percent.</summary>
        Seeds,
        /// <summary>The meat and feathers of a hunt come twice.</summary>
        Spare,
        /// <summary>Meals last longer.</summary>
        Meals,
        /// <summary>Gold with every action, as a share of what it made.</summary>
        Gold,
        /// <summary>An uncut gem turns up, in tenths of a percent.</summary>
        Gems,
        /// <summary>A cast uses no bait.</summary>
        BaitSave,
        LessJunk, BigFish,
        /// <summary>The next better kind comes instead.</summary>
        Better,
        /// <summary>The whole round counts twice: the thing and the XP.</summary>
        Again,
        /// <summary>Twice the XP.</summary>
        Insight,
        // 19 was more luck with companions. No gear gives that any more, and the items store these numbers: leave it empty.
        // For fighting.
        EnemyGold = 20, DoubleGold, TripleGold, Damage, Guard, PotionHeal, PotionSave, ChestLoot, RareLoot, Critical, HealAfterWin,
        LastGuard, BossDamage, LastStand, StrikeTwice,
    }

    [Serializable]
    public struct GearPerkAmount
    {
        public GearPerk perk;
        public int amount;
        public GearPerkAmount(GearPerk perk, int amount) { this.perk = perk; this.amount = amount; }
    }

    /// <summary>The words for what gear does, in one place for tooltips, choices, the equipment window and the bonus overview.</summary>
    public static class GearPerks
    {
        /// <summary>One more than the highest number, for lists with a place for every effect.</summary>
        public static readonly int Count = Enum.GetValues(typeof(GearPerk)).Cast<int>().Max() + 1;

        /// <summary>Chances to get something twice or to use nothing are never higher than this, so nothing is ever free.</summary>
        public const int MostChance = 50;

        private static string Tenths(int amount) => $"{amount / 10.0:0.#}";

        /// <summary>What a piece does, in plain words, starting with a small letter or a number.</summary>
        public static string Describe(GearPerk perk, int amount, string skillId) => perk switch
        {
            GearPerk.Xp when skillId == ItemDefinition.AnySkill => $"+{amount}% XP at work", // a ring for any skill: in a fight it gives none
            GearPerk.Xp => $"+{amount}% XP",
            GearPerk.Speed when skillId == "farming" => $"crops grow {amount}% faster",
            GearPerk.Speed when skillId == "fishing" => $"fish bite {amount}% sooner",
            GearPerk.Speed when skillId is "combat" or "melee" or "ranged" or "magic" => $"attacks {amount}% faster",
            GearPerk.Speed when skillId == "alchemy" => $"your own brewing {amount}% faster", // as the shop says it: a cauldron has its own fire
            GearPerk.Speed => $"{amount}% faster",
            GearPerk.Yield => $"{amount}% more items",
            GearPerk.Double when skillId == "farming" => $"{amount}% chance of a double harvest",
            GearPerk.Double when skillId == "fishing" => $"{amount}% chance to catch two",
            GearPerk.Double => $"{amount}% chance to get two",
            GearPerk.Save => $"{amount}% chance to use no materials",
            GearPerk.LuckyFinds when skillId == "fishing" => $"rare catches come up {amount}% more often",
            GearPerk.LuckyFinds => $"lucky finds turn up {amount}% more often",
            GearPerk.Treasure when skillId == "mining" => $"geodes turn up {amount}% more often",
            GearPerk.Treasure when skillId == "woodcutting" => $"hollow logs turn up {amount}% more often",
            GearPerk.Treasure when skillId == "alchemy" => $"you find gear {amount}% more often while you brew by hand",
            GearPerk.Treasure => $"you find gear {amount}% more often while working",
            GearPerk.RareTwice => $"{amount}% chance that a rare catch comes twice",
            GearPerk.Seeds when skillId == "farming" => $"{Tenths(amount)}% chance of an extra seed with a harvest",
            GearPerk.Seeds => $"{Tenths(amount)}% chance to find a seed",
            GearPerk.Spare => $"{amount}% chance of double meat and feathers",
            GearPerk.Meals when skillId == "cooking" => $"every meal you eat lasts {amount}% longer",
            GearPerk.Meals => $"meals for this skill last {amount}% longer",
            GearPerk.Gold => $"also pays gold: {amount}% of what your items are worth",
            GearPerk.Gems => $"{Tenths(amount)}% chance to find an uncut gem",
            GearPerk.BaitSave => $"{amount}% chance to keep the bait",
            GearPerk.LessJunk => $"{amount}% less junk",
            GearPerk.BigFish => $"the best fish come up {amount}% more often",
            GearPerk.Better => $"{amount}% chance to get the next better kind",
            GearPerk.Again => $"{amount}% chance that one action counts as two",
            GearPerk.Insight => $"{amount}% chance of double XP",
            GearPerk.EnemyGold => $"+{amount}% gold from enemies",
            GearPerk.DoubleGold => $"{amount}% chance of double gold from an enemy",
            GearPerk.TripleGold => $"{amount}% chance of triple gold from an enemy",
            GearPerk.Damage when skillId == ItemDefinition.AnySkill => $"+{amount}% damage in fights",
            GearPerk.Damage => $"+{amount}% damage",
            GearPerk.Guard => $"{amount}% less damage taken",
            GearPerk.PotionHeal => $"potions heal {amount}% more",
            GearPerk.PotionSave => $"{amount}% chance that a potion is not used up",
            GearPerk.ChestLoot => $"{amount}% chance of double loot from a dungeon chest",
            GearPerk.RareLoot => $"rare loot drops {amount}% more often",
            GearPerk.Critical => $"{amount}% chance that a hit does double damage",
            GearPerk.HealAfterWin => $"heals {amount}% of your health after each win",
            GearPerk.LastGuard => $"{amount}% less damage taken below a third of your health",
            GearPerk.BossDamage => $"+{amount}% damage against bosses",
            GearPerk.LastStand => "once per fight, a deadly hit leaves you with 1 health. A climb in the Endless Tower counts as one fight",
            GearPerk.StrikeTwice => $"{amount}% chance to strike twice",
            _ => "",
        };

        /// <summary>The same as a sentence of its own.</summary>
        public static string Sentence(GearPerk perk, int amount, string skillId)
        {
            string text = Describe(perk, amount, skillId);
            return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        /// <summary>
        /// "More items" as the pages say it. It belongs to work: no enemy and no chest asks for it, so gear for fighters keeps quiet about it.
        /// </summary>
        public static int YieldShown(ItemDefinition item) => item == null || item.IsForFights ? 0 : item.YieldBonusPercent;

        /// <summary>Everything a piece does, its XP, speed and yield first. Empty for plain materials.</summary>
        public static IEnumerable<GearPerkAmount> Of(ItemDefinition item)
        {
            if (item == null) yield break;
            if (item.SkillXpBonusPercent > 0) yield return new GearPerkAmount(GearPerk.Xp, item.SkillXpBonusPercent);
            if (item.ActionSpeedBonusPercent > 0) yield return new GearPerkAmount(GearPerk.Speed, item.ActionSpeedBonusPercent);
            if (YieldShown(item) is > 0 and var more) yield return new GearPerkAmount(GearPerk.Yield, more);
            foreach (var perk in item.GearPerks) yield return perk;
        }

        /// <summary>What a slot is called for the player.</summary>
        public static string SlotWord(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Helmet => "Hat", EquipmentSlot.Chest => "Coat", EquipmentSlot.Ring1 or EquipmentSlot.Ring2 => "Ring", _ => slot.ToString(),
        };

        public static string RarityName(GearRarity rarity) => rarity == GearRarity.None ? "" : rarity.ToString();
    }
}
