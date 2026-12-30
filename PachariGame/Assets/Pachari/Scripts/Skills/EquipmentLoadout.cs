using System;
using System.Collections.Generic;
using Pachari.Items;
using Pachari.Save;

namespace Pachari.Skills
{
    public sealed class SmithingArmourSet
    {
        public readonly string Name;
        public readonly int Guard, DamagePercent, SpeedPercent;
        public readonly string Effect;
        private readonly string[] itemIds;
        public readonly string Style;
        private static readonly EquipmentSlot[] Slots =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots };
        private static readonly Dictionary<string, SmithingArmourSet> ByPiece = new();

        static SmithingArmourSet()
        {
            // Every set from level 40 up is worth more than the one before (SetsGetBetter in GearWithoutXpTests).
            Register(new SmithingArmourSet("Fox", "+3% damage", damage: 3, style: "ranged"));
            Register(new SmithingArmourSet("Bear", "+2 defense, +6% damage", guard: 2, damage: 6, style: "ranged"));
            Register(new SmithingArmourSet("Eagle", "+6% damage, 3% faster attacks", damage: 6, speed: 3, style: "ranged"));
            Register(new SmithingArmourSet("Moose", "+3 defense, +10% damage", guard: 3, damage: 10, style: "ranged"));
            Register(new SmithingArmourSet("Wyvern", "+11% damage", damage: 11, style: "ranged"));
            Register(new SmithingArmourSet("Phoenix", "+10% damage, 3% faster attacks", damage: 10, speed: 3, style: "ranged"));
            Register(new SmithingArmourSet("Thunderbird", "+12% damage, 4% faster attacks", damage: 12, speed: 4, style: "ranged"));

            Register(new SmithingArmourSet("Frostlace", "+3% damage", damage: 3, style: "magic"));
            Register(new SmithingArmourSet("Moonweave", "+4% damage", damage: 4, style: "magic"));
            Register(new SmithingArmourSet("Stormweave", "+7% damage", damage: 7, style: "magic"));
            Register(new SmithingArmourSet("Spidersilk", "+2 defense, +6% damage, 3% faster attacks", guard: 2, damage: 6, speed: 3, style: "magic"));
            Register(new SmithingArmourSet("Voidweave", "+11% damage", damage: 11, style: "magic"));
            Register(new SmithingArmourSet("Starsilk", "+13% damage, 3% faster attacks", damage: 13, speed: 3, style: "magic"));
            Register(new SmithingArmourSet("Worldweave", "+16% damage, 4% faster attacks", damage: 16, speed: 4, style: "magic"));

            Register(new SmithingArmourSet("Silver", "+3% damage", damage: 3));
            Register(new SmithingArmourSet("Obsidian", "+3 defense, +5% damage", guard: 3, damage: 5));
            Register(new SmithingArmourSet("Bloodstone", "+7% damage", damage: 7));
            Register(new SmithingArmourSet("Cobalt", "+6% damage, 3% faster attacks", damage: 6, speed: 3));
            Register(new SmithingArmourSet("Starmetal", "+2 defense, +11% damage", guard: 2, damage: 11));
            Register(new SmithingArmourSet("Aetherite", "+2 defense, +13% damage", guard: 2, damage: 13));
            Register(new SmithingArmourSet("Worldheart", "+3 defense, +16% damage", guard: 3, damage: 16));
        }

        private SmithingArmourSet(string name, string effect, int guard = 0, int damage = 0, int speed = 0, string style = "melee")
        {
            Name = Pachari.Game.ShownNames.Of(name); // shown; the item ids below come from the old word
            Effect = effect;
            Guard = guard;
            DamagePercent = damage;
            SpeedPercent = speed;
            Style = style;
            string prefix = name.ToLowerInvariant();
            string[] suffixes = style switch
            {
                "ranged" => new[] { "_leather_hood", "_leather_body", "_leather_chaps", "_leather_boots" },
                "magic" => new[] { "_cloth_hood", "_cloth_robe", "_cloth_leggings", "_cloth_shoes" },
                _ => new[] { "_helmet", "_chestplate", "_leggings", "_boots" }
            };
            itemIds = Array.ConvertAll(suffixes, suffix => prefix + suffix);
        }

        private static readonly Dictionary<string, List<SmithingArmourSet>> ByStyle = new();
        /// <summary>The set of a class at this level: 40 for the first with a bonus, then every ten levels, and 95 for the last. Null below.</summary>
        public static SmithingArmourSet At(string style, int level) => level >= 40 && ByStyle.TryGetValue(style ?? "", out var sets) ? sets[level >= 95 ? sets.Count - 1 : level / 10 - 4] : null;

        private static void Register(SmithingArmourSet set)
        {
            if (!ByStyle.TryGetValue(set.Style, out var row)) ByStyle[set.Style] = row = new List<SmithingArmourSet>();
            row.Add(set);
            foreach (string id in set.itemIds) ByPiece.Add(id, set);
        }

        /// <summary>Helmet, chest, legs and boots.</summary>
        public IReadOnlyList<string> Pieces => itemIds;

        public static SmithingArmourSet ForPiece(string id) =>
            id != null && ByPiece.TryGetValue(id, out var set) ? set : null;

        public int CountWorn(EquipmentLoadout equipment)
        {
            int count = 0;
            for (int i = 0; i < Slots.Length; i++)
                if (equipment?.GetItemId(Style, Slots[i]) == itemIds[i]) count++;
            return count;
        }
    }

    /// <summary>One independent loadout per skill. Equipped items are removed from the bank.</summary>
    [Serializable]
    public class EquipmentLoadout
    {
        private static readonly EquipmentSlot[] Slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
        public static IReadOnlyList<EquipmentSlot> AllSlots => Slots;
        // By skill and slot number. Read every frame, so a key must not cost a new string.
        private readonly Dictionary<(string skillId, int slot), string> equipped = new();
        [NonSerialized] private HashSet<string> wornIds; // made when asked for, cleared when gear changes
        // Bonus totals per skill, read every frame by the action progress bar. Cleared when gear changes.
        private readonly Dictionary<string, (int xp, int speed, int yield)> bonusCache = new();
        // What special gear and its sets do besides that, by skill and GearPerk. Read every frame as well.
        private readonly Dictionary<string, int[]> perkCache = new();
        [NonSerialized] private readonly Dictionary<string, SmithingArmourSet> armourSets = new();

        public SmithingArmourSet ArmourSetFor(string style)
        {
            if (style == "defence") style = "melee";
            if (string.IsNullOrEmpty(style)) return null;
            if (armourSets.TryGetValue(style, out var cached)) return cached;
            var set = SmithingArmourSet.ForPiece(GetItemId(style, EquipmentSlot.Helmet));
            return armourSets[style] = set?.Style == style && set.CountWorn(this) == 4 ? set : null;
        }

        /// <summary>Goes up whenever any gear changes, for sums over the gear that are kept elsewhere.</summary>
        internal int Version { get; private set; }

        private void InvalidateBonuses()
        {
            Version++;
            bonusCache.Clear();
            perkCache.Clear();
            armourSets.Clear();
            wornIds = null;
        }

        /// <summary>The same gear once more, to try something out with it.</summary>
        internal EquipmentLoadout Copy()
        {
            var copy = new EquipmentLoadout();
            foreach (var pair in equipped) copy.equipped[pair.Key] = pair.Value;
            return copy;
        }

        /// <summary>Whoever keeps sums by the version must not take a copy for the gear itself: copies have numbers below zero.</summary>
        internal void MarkAsCopy(int number) => Version = -1 - number;

        /// <summary>True if this item is in any slot of any skill.</summary>
        public bool Wears(string itemId) => itemId != null && (wornIds ??= new HashSet<string>(equipped.Values)).Contains(itemId);

        public event Action<string> Changed;

        private static (string, int) Key(string skillId, EquipmentSlot slot) =>
            (skillId == "defence" && ItemDefinition.IsBodyArmour(slot) ? "melee" : skillId ?? "", (int)slot);
        public string GetItemId(string skillId, EquipmentSlot slot) =>
            equipped.TryGetValue(Key(skillId, slot), out var id) ? id : null;

        public IEnumerable<EquipmentEntry> All
        {
            get
            {
                foreach (var pair in equipped)
                    if (pair.Key.skillId.Length > 0)
                        yield return new EquipmentEntry { skillId = pair.Key.skillId, slot = (EquipmentSlot)pair.Key.slot, itemId = pair.Value };
            }
        }

        /// <summary>Each ring is worn once: the same one is on the other finger already.</summary>
        public bool WearsOnOtherFinger(string skillId, EquipmentSlot slot, string itemId) => !string.IsNullOrEmpty(itemId) && ItemDefinition.IsRingSlot(slot)
            && GetItemId(skillId, slot == EquipmentSlot.Ring1 ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1) == itemId;

        public bool TryEquip(string skillId, EquipmentSlot slot, ItemDefinition item, Inventory inventory, int skillLevel = 1)
        {
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool isStackSelection = isPotionSelection || slot == EquipmentSlot.Bait || slot == EquipmentSlot.Ammo;
            bool fits = item != null && (isPotionSelection ? item.HealingAmount > 0 : item.Fits(skillId, slot));
            if (!fits || skillLevel < item.RequiredSkillLevel || inventory == null || inventory.Count(item.Id) < 1) return false;
            var key = Key(skillId, slot);
            string old = GetItemId(skillId, slot);
            if (old == item.Id) return true;
            if (WearsOnOtherFinger(skillId, slot, item.Id)) return false;
            // A potion, bait or ammo slot selects which stack to use; it doesn't take one from that stack.
            if (isStackSelection)
            {
                equipped[key] = item.Id;
                InvalidateBonuses();
                Changed?.Invoke(skillId);
                return true;
            }
            // Removing the replacement frees its slot before the previous item returns to the bank.
            if (!inventory.TryRemove(item.Id, 1)) return false;
            if (!string.IsNullOrEmpty(old) && !inventory.AddSilently(old, 1))
            {
                inventory.PutBack(item.Id, 1);
                return false;
            }
            equipped[key] = item.Id;
            InvalidateBonuses();
            Changed?.Invoke(skillId);
            return true;
        }

        /// <summary>
        /// Changes several pieces at once ("" empties a slot). The caller has made sure that every piece is there and that
        /// the bank has room for what comes off (see GearSets). Nothing can get lost on the way: the bank gets the difference.
        /// </summary>
        internal void Swap(IReadOnlyList<(string owner, EquipmentSlot slot, string itemId)> changes, Inventory inventory)
        {
            var toBank = new Dictionary<string, long>();
            void Count(string id, int change) { if (!string.IsNullOrEmpty(id)) toBank[id] = (toBank.TryGetValue(id, out long now) ? now : 0) + change; }
            foreach (var (owner, slot, itemId) in changes)
            {
                var key = Key(owner, slot);
                // A potion, bait or ammo slot only names the stack to use.
                if (slot != EquipmentSlot.Potion && slot != EquipmentSlot.Bait && slot != EquipmentSlot.Ammo) { Count(GetItemId(owner, slot), 1); Count(itemId, -1); }
                if (string.IsNullOrEmpty(itemId)) equipped.Remove(key); else equipped[key] = itemId;
            }
            InvalidateBonuses();
            foreach (var pair in toBank) if (pair.Value != 0) inventory.Set(pair.Key, inventory.Count(pair.Key) + pair.Value);
            foreach (string owner in new HashSet<string>(System.Linq.Enumerable.Select(changes, c => c.owner))) Changed?.Invoke(owner);
        }

        internal void DestroyEquipped(string owner, EquipmentSlot slot)
        {
            if (!equipped.Remove(Key(owner, slot))) return;
            InvalidateBonuses();
            Changed?.Invoke(owner);
        }

        public bool Unequip(string skillId, EquipmentSlot slot, Inventory inventory)
        {
            var key = Key(skillId, slot);
            if (!equipped.TryGetValue(key, out var old)) return true;
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool isStackSelection = isPotionSelection || slot == EquipmentSlot.Bait || slot == EquipmentSlot.Ammo;
            if (!isStackSelection && !inventory.AddSilently(old, 1)) return false;
            equipped.Remove(key);
            InvalidateBonuses();
            Changed?.Invoke(skillId);
            return true;
        }

        public int SkillXpBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).xp;
        public int ActionSpeedBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).speed;
        public int YieldBonusPercent(string skillId, SkillDatabase database) => Bonuses(skillId, database).yield;

        private (int xp, int speed, int yield) Bonuses(string skillId, SkillDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(skillId)) return default;
            if (bonusCache.TryGetValue(skillId, out var cached)) return cached;
            (int xp, int speed, int yield) total = default;
            bool fight = CombatSkills.Contains(skillId) || skillId == "combat"; // no gear gives XP there, not even the rings for any skill
            foreach (var slot in Slots)
            {
                if (skillId == "defence" && ItemDefinition.IsBodyArmour(slot)) continue;
                var item = database.FindItem(GetItemId(skillId, slot));
                if (item == null || !item.Fits(skillId, slot)) continue;
                if (!fight) total.xp += item.SkillXpBonusPercent;
                total.speed += item.ActionSpeedBonusPercent;
                total.yield += item.YieldBonusPercent;
            }
            foreach (var set in SkillSets.All)
                if (set.SkillId == skillId && set.CountWorn(this, database) is var worn and >= SkillSet.FirstStep)
                    foreach (var (pieces, bonus) in set.Steps)
                        if (worn >= pieces)
                            foreach (var part in bonus)
                                if (part.perk == GearPerk.Xp) total.xp += part.amount;
                                else if (part.perk == GearPerk.Speed) total.speed += part.amount;
                                else if (part.perk == GearPerk.Yield) total.yield += part.amount;
            bonusCache[skillId] = total;
            return total;
        }

        /// <summary>The sum of one special effect over the gear worn in a skill, with its sets. XP, speed and yield have their own sums above.</summary>
        public int Perk(string skillId, GearPerk perk, SkillDatabase database)
        {
            if (database == null || string.IsNullOrEmpty(skillId)) return 0;
            if (!perkCache.TryGetValue(skillId, out var sums)) perkCache[skillId] = sums = PerkSums(skillId, database);
            return sums[(int)perk];
        }

        private int[] PerkSums(string skillId, SkillDatabase database)
        {
            var sums = new int[GearPerks.Count];
            foreach (var slot in Slots)
            {
                var item = database.FindItem(GetItemId(skillId, slot));
                if (item == null || !item.Fits(skillId, slot)) continue;
                foreach (var part in item.GearPerks) sums[(int)part.perk] += part.amount;
            }
            foreach (var set in SkillSets.All)
                if (set.SkillId == skillId && set.CountWorn(this, database) is var worn and >= SkillSet.FirstStep)
                    foreach (var (pieces, bonus) in set.Steps)
                        if (worn >= pieces)
                            foreach (var part in bonus) sums[(int)part.perk] += part.amount;
            return sums;
        }

        /// <summary>Restores a save entry. Data is validated against the current catalog.</summary>
        public bool Restore(string skillId, EquipmentSlot slot, string itemId, SkillDatabase database, int skillLevel = 1)
        {
            var item = database != null ? database.FindItem(itemId) : null;
            bool isPotionSelection = slot == EquipmentSlot.Potion && skillId == "combat";
            bool fits = item != null && (isPotionSelection ? item.HealingAmount > 0 : item.Fits(skillId, slot));
            if (!fits || skillLevel < item.RequiredSkillLevel || WearsOnOtherFinger(skillId, slot, itemId)) return false;
            if (!equipped.TryAdd(Key(skillId, slot), itemId)) return false;
            InvalidateBonuses();
            return true;
        }
    }
}
