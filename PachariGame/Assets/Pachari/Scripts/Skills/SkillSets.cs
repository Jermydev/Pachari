using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;

namespace Pachari.Skills
{
    /// <summary>A set of work gear: wearing enough pieces of it in its skill gives a bonus on top of the pieces.</summary>
    public sealed class SkillSet
    {
        public const int FirstStep = 3, LastStep = 5, Whole = 6;

        public string Id { get; }
        public string SkillId { get; }
        public string Name { get; }
        public bool IsLegendary { get; }
        /// <summary>Of small and rare finds: three pieces, and no XP or speed in it.</summary>
        public bool IsOfFinds { get; }
        public bool IsCrafted => !IsLegendary && !IsOfFinds;
        /// <summary>The bonus of each step: 3 pieces, then all 6 of a crafted set or 5 of the 6 of a legendary one. A set of finds has only the first. The steps add up.</summary>
        public IReadOnlyList<(int pieces, IReadOnlyList<GearPerkAmount> bonus)> Steps { get; }
        /// <summary>How many pieces it takes to have all of its bonus.</summary>
        public int PiecesNeeded => Steps[Steps.Count - 1].pieces;

        internal SkillSet(string skillId, string name, bool legendary, params (int pieces, IReadOnlyList<GearPerkAmount> bonus)[] steps)
        {
            Id = IdOf(skillId, legendary); SkillId = skillId; Name = name; IsLegendary = legendary; Steps = steps;
        }

        /// <summary>A set of three finds.</summary>
        internal SkillSet(string skillId, string name, IReadOnlyList<GearPerkAmount> bonus)
        {
            Id = skillId + ".found"; SkillId = skillId; Name = name; IsOfFinds = true; Steps = new[] { (FirstStep, bonus) };
        }

        public static string IdOf(string skillId, bool legendary) => $"{skillId}.{(legendary ? "legendary" : "crafted")}";

        public int CountWorn(EquipmentLoadout equipment, SkillDatabase database)
        {
            int count = 0;
            if (equipment == null || database == null) return 0;
            foreach (var slot in EquipmentLoadout.AllSlots)
                if (equipment.GetItemId(SkillId, slot) is { Length: > 0 } id && database.FindItem(id)?.GearSetId == Id) count++;
            return count;
        }

        /// <summary>"2 of 3 worn", or "4 of 6 worn".</summary>
        public string Progress(int worn)
        {
            int needed = worn >= FirstStep ? PiecesNeeded : FirstStep;
            return $"{Math.Min(worn, needed)} of {needed} worn"; // a piece more adds nothing to the set
        }

        public static string BonusText(IReadOnlyList<GearPerkAmount> bonus, string skillId) =>
            string.Join(", ", bonus.Select(b => GearPerks.Describe(b.perk, b.amount, skillId)));
    }

    /// <summary>
    /// Every set of work gear. Both kinds pay a little at 3 pieces and a lot later: the crafted ones with all 6, the legendary ones
    /// with 5 of 6. A whole crafted set takes hours of work and three or four crafts, so it is as good as a full set of rare finds.
    /// </summary>
    public static class SkillSets
    {
        private static GearPerkAmount[] B(params (GearPerk perk, int amount)[] bonus) =>
            bonus.Select(b => new GearPerkAmount(b.perk, b.amount)).ToArray();

        private static SkillSet Crafted(string skill, string name, (GearPerk, int)[] three, params (GearPerk, int)[] six) =>
            new(skill, name, false, (SkillSet.FirstStep, B(three)), (SkillSet.Whole, B(six)));
        private static SkillSet Legendary(string skill, string name, (GearPerk, int)[] three, params (GearPerk, int)[] five) =>
            new(skill, name, true, (SkillSet.FirstStep, B(three)), (SkillSet.LastStep, B(five)));
        private static (GearPerk, int)[] Three(params (GearPerk, int)[] bonus) => bonus;

        /// <summary>Every set there is in the game now.</summary>
        public static IReadOnlyList<SkillSet> All => NewWorkGear.IsOn ? WithFinds : Old;

        private static readonly IReadOnlyList<SkillSet> Old = new[]
        {
            Crafted("woodcutting", "Timber Walker", Three((GearPerk.Speed, 2), (GearPerk.Yield, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Double, 5)),
            Crafted("mining", "Deep Shaft", Three((GearPerk.Xp, 3), (GearPerk.Gems, 3)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Gems, 6)),
            Crafted("fishing", "Harbor Hand", Three((GearPerk.Speed, 2), (GearPerk.LessJunk, 10)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.BigFish, 15)),
            Crafted("herbalism", "Meadow Keeper", Three((GearPerk.Xp, 3), (GearPerk.Yield, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Double, 5)),
            Crafted("farming", "Golden Field", Three((GearPerk.Speed, 2), (GearPerk.Yield, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Double, 6)),
            Crafted("hunting", "Trail Finder", Three((GearPerk.Speed, 2), (GearPerk.Spare, 5)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Spare, 12)),
            Crafted("smithing", "Anvil Guild", Three((GearPerk.Speed, 2), (GearPerk.Save, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("woodworking", "Master Joiner", Three((GearPerk.Xp, 3), (GearPerk.Save, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("cooking", "Kitchen Brigade", Three((GearPerk.Xp, 4), (GearPerk.Meals, 10)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("alchemy", "Bubbling Flask", Three((GearPerk.Xp, 3), (GearPerk.Double, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("leatherworking", "Tannery Guild", Three((GearPerk.Xp, 3), (GearPerk.Save, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("weaving", "Silver Thread", Three((GearPerk.Xp, 4), (GearPerk.Double, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),
            Crafted("runecarving", "Glowstone", Three((GearPerk.Xp, 3), (GearPerk.Save, 2)), (GearPerk.Xp, 6), (GearPerk.Speed, 3), (GearPerk.Save, 3)),

            Legendary("woodcutting", "Heart of the Forest", Three((GearPerk.Better, 5)), (GearPerk.Again, 2), (GearPerk.Double, 12)),
            Legendary("mining", "Heart of the Mountain", Three((GearPerk.Gems, 10)), (GearPerk.Again, 4), (GearPerk.Double, 10)),
            Legendary("fishing", "Tide of Legends", Three((GearPerk.BaitSave, 20)), (GearPerk.Again, 5), (GearPerk.RareTwice, 25)),
            Legendary("herbalism", "Breath of Spring", Three((GearPerk.Seeds, 20)), (GearPerk.Again, 2), (GearPerk.Better, 10)),
            Legendary("farming", "Blessing of Harvest", Three((GearPerk.Seeds, 100)), (GearPerk.Double, 15), (GearPerk.Speed, 2)),
            Legendary("hunting", "Spirit of the Wild", Three((GearPerk.Spare, 8)), (GearPerk.Again, 2), (GearPerk.Double, 12)),
            Legendary("smithing", "Flame of the First Forge", Three((GearPerk.Save, 2)), (GearPerk.Again, 2), (GearPerk.Double, 12)),
            Legendary("woodworking", "Soul of the Carver", Three((GearPerk.Double, 4)), (GearPerk.Again, 2), (GearPerk.Double, 10)),
            Legendary("cooking", "Feast of Kings", Three((GearPerk.Meals, 25)), (GearPerk.Again, 2), (GearPerk.Double, 10)),
            Legendary("alchemy", "Secret of the Ages", Three((GearPerk.Double, 4)), (GearPerk.Again, 2), (GearPerk.Double, 10)),
            Legendary("leatherworking", "Hide of the Ancients", Three((GearPerk.Double, 4)), (GearPerk.Again, 2), (GearPerk.Double, 10)),
            Legendary("weaving", "Dream of the Moon Spider", Three((GearPerk.Double, 4)), (GearPerk.Again, 2), (GearPerk.Save, 2)),
            Legendary("runecarving", "Voice of the First Rune", Three((GearPerk.Double, 4)), (GearPerk.Again, 2), (GearPerk.Double, 10)),
        };

        // For the three skills that find the least. They help to find things and never with the way to 99.
        private static readonly IReadOnlyList<SkillSet> OfFinds = new[]
        {
            new SkillSet("mining", "Echoes of the Deep", B((GearPerk.Treasure, 25), (GearPerk.Gems, 6))),
            new SkillSet("woodcutting", "Night in the Woods", B((GearPerk.Treasure, 25), (GearPerk.Meals, 20))),
            new SkillSet("hunting", "Quiet Steps", B((GearPerk.Spare, 8), (GearPerk.Treasure, 25))),
        };
        private static readonly IReadOnlyList<SkillSet> WithFinds = Old.Concat(OfFinds).ToArray();

        private static readonly Dictionary<string, SkillSet> ById = WithFinds.ToDictionary(s => s.Id, StringComparer.Ordinal);
        public static SkillSet Find(string id) => !string.IsNullOrEmpty(id) && ById.TryGetValue(id, out var set) ? set : null;
        public static SkillSet Of(ItemDefinition item) => Find(item?.GearSetId);
    }
}
