using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>One piece from the bank that is better than what is worn, and what the player would give up for it.</summary>
    public sealed class GearSwap
    {
        public SkillDefinition Skill { get; internal set; }
        public EquipmentSlot Slot { get; internal set; }
        /// <summary>What is worn now; null for an empty slot.</summary>
        public ItemDefinition Old { get; internal set; }
        public ItemDefinition New { get; internal set; }
        /// <summary>What the old piece gives and the new one has nothing of, in words.</summary>
        public IReadOnlyList<string> Lost { get; internal set; }
        /// <summary>The set of work clothes that this piece adds to, once everything is on: "Anvil Guild set: 6 of 6 worn". Null when there is none.</summary>
        public string Set { get; internal set; }
    }

    /// <summary>
    /// All better gear in the bank at once, for one skill or for every one of them: the whole new outfit is thought out first
    /// (see SkillGear, and GearPath for fights), so the player sees every change before one is made.
    /// </summary>
    public static class BetterGear
    {
        // Knight armour fits Defence as well: it is one outfit, so it is named under Melee only.
        public static List<GearSwap> ForAll(GameSession session, SkillDatabase database) =>
            database.Skills.Where(s => s != null && (s.Group != SkillGroup.Combat || session.Skills.GetLevel(s.Id) > 1))
                .SelectMany(s => For(session, database, s)).Where(s => s.Skill.Id != "defence" || !ItemDefinition.IsBodyArmour(s.Slot))
                .GroupBy(s => s.Slot == EquipmentSlot.Charm ? (object)s.Slot : s).Select(g => g.First()).ToList(); // one necklace for all fights

        public static List<GearSwap> For(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            if (session == null || database == null || skill == null) return new List<GearSwap>();
            return skill.Group == SkillGroup.Combat ? ForFights(session, database, skill) : ForWork(session, database, skill);
        }

        private static List<GearSwap> ForWork(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var before = SkillGear.Slots.Select(s => database.FindItem(session.Equipment.GetItemId(skill.Id, s))).ToArray();
            var after = SkillGear.BestOutfit(session, database, skill);
            var swaps = new List<GearSwap>();
            for (int i = 0; i < before.Length; i++)
            {
                if (after[i] == before[i] || after[i] == null) continue;
                var lost = LostPerks(before[i], after[i], skill.Id);
                if (SkillSets.Of(before[i]) is { } set && before.Count(p => p?.GearSetId == set.Id) is var had && had >= SkillSet.FirstStep && after.Count(p => p?.GearSetId == set.Id) < had)
                    lost.Add($"a piece of your {set.Name} set");
                string grows = null;
                if (SkillSets.Of(after[i]) is { } next && after.Count(p => p?.GearSetId == next.Id) is var have && have >= SkillSet.FirstStep && have > before.Count(p => p?.GearSetId == next.Id))
                    grows = $"{next.Name} set: {next.Progress(have)}";
                swaps.Add(new GearSwap { Skill = skill, Slot = SkillGear.Slots[i], Old = before[i], New = after[i], Lost = lost, Set = grows });
            }
            return swaps;
        }

        private static List<GearSwap> ForFights(GameSession session, SkillDatabase database, SkillDefinition skill)
        {
            var set = session.Combat.SetFor(skill.Id);
            var path = GearPath.For(session, database, skill.Id);
            // The set that is whole once all of these are on.
            var next = path.Where(p => ItemDefinition.IsBodyArmour(p.Slot)).Select(p => SmithingArmourSet.ForPiece((p.Step == GearStep.Wear ? p.Next : p.Worn)?.Id)).ToList();
            string whole = next.Count == 4 && next[0] != null && next.All(s => s == next[0]) ? $"{next[0].Name} set: {next[0].Effect}" : null;
            var swaps = path.Where(p => p.Step == GearStep.Wear && !(p.Slot == EquipmentSlot.Tool && p.Next == session.Combat.NextWeapon(skill.Id))).Select(p =>
            {
                var lost = LostPerks(p.Worn, p.Next, skill.Id);
                if (set != null && ItemDefinition.IsBodyArmour(p.Slot)) lost.Add($"your {set.Name} set: {set.Effect}");
                if (CombatManager.IsLongWeapon(p.Worn, skill.Id) && !CombatManager.IsLongWeapon(p.Next, skill.Id)) lost.Add("the reach of a long weapon, which some bosses ask for");
                return new GearSwap { Skill = skill, Slot = p.Slot, Old = p.Worn, New = p.Next, Lost = lost, Set = ItemDefinition.IsBodyArmour(p.Slot) ? whole : null };
            }).ToList();
            if (NewJewelry.IsOn && BetterNecklace(session, database) is { } necklace)
            {
                var worn = database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Charm));
                swaps.Add(new GearSwap { Skill = skill, Slot = EquipmentSlot.Charm, Old = worn, New = necklace, Lost = LostPerks(worn, necklace, skill.Id) });
            }
            return swaps;
        }

        /// <summary>The best necklace in the bank if it is better than the one worn, else null. Comes with the necklaces of the small gems, which are the first that anyone can make early.</summary>
        private static ItemDefinition BetterNecklace(GameSession session, SkillDatabase database)
        {
            var best = database.GearFor("combat", EquipmentSlot.Charm)
                .Where(i => session.Inventory.Count(i.Id) > 0 && session.Combat.EquipLevel("combat", i) >= i.RequiredSkillLevel)
                .OrderByDescending(NecklaceWorth).FirstOrDefault();
            return NecklaceWorth(best) > NecklaceWorth(database.FindItem(session.Equipment.GetItemId("combat", EquipmentSlot.Charm))) ? best : null;
        }

        /// <summary>Power and defense first. The gold it finds decides between two that are alike, so a necklace with gold alone is better than none.</summary>
        internal static double NecklaceWorth(ItemDefinition item) =>
            item == null ? 0 : GearPath.Worth(item) + GearPerks.Of(item).Where(p => p.perk == GearPerk.EnemyGold).Sum(p => p.amount) / 100.0;

        private static List<string> LostPerks(ItemDefinition old, ItemDefinition next, string skillId)
        {
            var now = GearPerks.Of(next).Select(p => p.perk).ToHashSet();
            return GearPerks.Of(old).Where(p => !now.Contains(p.perk)).Select(p => GearPerks.Describe(p.perk, p.amount, skillId)).Where(t => t.Length > 0).ToList();
        }

        /// <summary>Puts these on; the old pieces go to the bank. Returns how many it could.</summary>
        public static int Wear(GameSession session, IEnumerable<GearSwap> swaps)
        {
            int worn = 0;
            foreach (var swap in swaps)
                if (swap.Skill.Group == SkillGroup.Combat ? session.Combat.TryEquipItem(swap.Skill.Id, swap.Slot, swap.New)
                    : session.Equipment.TryEquip(swap.Skill.Id, swap.Slot, swap.New, session.Inventory, session.Skills.GetLevel(swap.Skill.Id))) worn++;
            return worn;
        }
    }
}
