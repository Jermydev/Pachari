using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>A named set of gear for one fighting style, to put on with one click.</summary>
    public sealed class GearSet
    {
        public string Name { get => Shown(SavedName, Style); internal set => SavedName = value; }
        /// <summary>The name as it stands in the save.</summary>
        internal string SavedName { get; private set; }
        /// <summary>melee, ranged or magic.</summary>
        public string Style { get; internal set; }
        /// <summary>The pieces: whose slot, which slot and which item. Slots that were empty are not listed.</summary>
        public IReadOnlyList<EquipmentEntry> Pieces { get; internal set; } = Array.Empty<EquipmentEntry>();

        // "Melee 1" was the name the game gave before the classes had names. It is only shown as "Knight 1", the save keeps it.
        private static string Shown(string name, string style)
        {
            string old = style == "ranged" ? "Ranged " : style == "magic" ? "Magic " : "Melee ";
            return name != null && name.StartsWith(old, StringComparison.Ordinal) && int.TryParse(name.Substring(old.Length), System.Globalization.NumberStyles.None, null, out int number)
                ? $"{CombatManager.StyleName(style)} {number}" : name;
        }

        /// <summary>The arrow points of a ranger's set and the element of a mage's. A knight's weapon has its own kind.</summary>
        public CombatDamageType DamageType { get; internal set; }

        public string ItemIn(string owner, EquipmentSlot slot) =>
            Pieces.FirstOrDefault(p => p.skillId == owner && p.slot == slot).itemId;
    }

    /// <summary>What came of putting on a set: how many pieces changed, and what could not be worn and why.</summary>
    public sealed class GearSetReport
    {
        public string SetName = "";
        public int Changed;
        /// <summary>What is put on later, because a fight goes on: "Birch Maul from the next enemy on."</summary>
        public readonly List<string> Waiting = new();
        public readonly List<string> Problems = new();
        public bool Complete => Problems.Count == 0;
        public string Text => Complete ? Changed + Waiting.Count == 0 ? $"You already wear {SetName}." : $"You now wear {SetName}.{Later}"
            : $"You wear {SetName}, but not all of it.{Later} {string.Join(" ", Problems)}";
        private string Later => string.Concat(Waiting.Select(w => " " + w));
    }

    /// <summary>
    /// Up to six saved sets in a profile. They only remember item ids: the items stay in the bank or on the player, so
    /// a set can never hold, copy or lose anything. Each style's own gear (EquipmentLoadout) works as it always did.
    /// Putting a set on changes every piece at once, so two rings can trade places even with a full bank.
    /// </summary>
    public sealed class GearSets
    {
        public const int MostSets = 6, LongestName = 18;

        private readonly GameSession session;
        private readonly SkillDatabase database;
        private readonly List<GearSet> sets = new();

        public IReadOnlyList<GearSet> All => sets;
        public bool IsFull => sets.Count >= MostSets;
        public event Action Changed;

        public GearSets(GameSession session, SkillDatabase database) { this.session = session; this.database = database; }

        private static readonly EquipmentSlot[] OwnSlots =
        {
            EquipmentSlot.Tool, EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots,
            EquipmentSlot.Accessory, EquipmentSlot.Ring1, EquipmentSlot.Ring2,
        };

        /// <summary>Every slot a set of this style covers: its own gear, the charm, the potion, for Melee the shield and for Ranged the ammo.</summary>
        public static IEnumerable<(string owner, EquipmentSlot slot)> SlotsOf(string style)
        {
            foreach (var slot in OwnSlots) yield return (CombatManager.EquipmentOwner(slot, style), slot);
            if (style == "melee") yield return ("defence", EquipmentSlot.Tool); // older sets of the others may name a shield: it is left alone
            yield return ("combat", EquipmentSlot.Charm);
            yield return ("combat", EquipmentSlot.Potion);
            if (style == "ranged") yield return ("ranged", EquipmentSlot.Ammo);
        }

        private static bool IsStyle(string style) => CombatManager.IsStyle(style);

        // ---- Keeping sets ----

        /// <summary>Saves what is worn for this style as a new set. Null when there are six already or nothing is worn.</summary>
        public GearSet SaveNew(string style, string name = null)
        {
            if (IsFull || !IsStyle(style)) return null;
            var worn = Worn(style);
            if (worn.Count == 0) return null;
            var set = new GearSet { Style = style, Pieces = worn, DamageType = ChosenFor(style) };
            set.Name = CleanName(name) ?? FreeName(style);
            sets.Add(set);
            Changed?.Invoke();
            return set;
        }

        /// <summary>The set now holds what is worn for its style.</summary>
        public bool Overwrite(GearSet set)
        {
            if (!sets.Contains(set)) return false;
            var worn = Worn(set.Style);
            if (worn.Count == 0) return false;
            set.Pieces = worn;
            set.DamageType = ChosenFor(set.Style);
            Changed?.Invoke();
            return true;
        }

        public bool Rename(GearSet set, string name)
        {
            name = CleanName(name);
            if (name == null || !sets.Contains(set) || set.Name == name) return false;
            set.Name = name;
            Changed?.Invoke();
            return true;
        }

        public bool Delete(GearSet set)
        {
            if (!sets.Remove(set)) return false;
            Changed?.Invoke();
            return true;
        }

        private List<EquipmentEntry> Worn(string style)
        {
            var worn = new List<EquipmentEntry>();
            foreach (var (owner, slot) in SlotsOf(style))
                if (session.Equipment.GetItemId(owner, slot) is { Length: > 0 } id)
                    worn.Add(new EquipmentEntry { skillId = owner, slot = slot, itemId = id });
            return worn;
        }

        private CombatDamageType ChosenFor(string style) => style == "magic" ? session.Combat.Element : session.Combat.ArrowPoints;

        private string FreeName(string style)
        {
            for (int number = 1; ; number++)
            {
                string name = $"{CombatManager.StyleName(style)} {number}";
                if (sets.All(s => s.Name != name)) return name;
            }
        }

        private static string CleanName(string name)
        {
            name = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (name.Length > LongestName) name = name.Substring(0, LongestName).Trim();
            return name.Length == 0 ? null : name;
        }

        // ---- Wearing ----

        /// <summary>True when everything the set names is worn, or waits for the next enemy.</summary>
        public bool IsWorn(GearSet set)
        {
            foreach (var (owner, slot) in SlotsOf(set.Style))
            {
                string wanted = set.ItemIn(owner, slot);
                if (string.IsNullOrEmpty(wanted) && SelectsStack(slot)) continue;
                if ((wanted ?? "") != (session.Combat.ItemIdAhead(owner, slot) ?? "")) return false;
            }
            return set.Style == "melee" || set.DamageType == session.Combat.ChosenAhead(set.Style);
        }

        private static bool SelectsStack(EquipmentSlot slot) => slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo;

        private sealed class Change
        {
            public string Owner, Wanted, Worn;
            public EquipmentSlot Slot;
        }

        /// <summary>
        /// Puts the set on. Slots the set had empty are emptied too, but an empty potion or ammo slot leaves yours alone.
        /// What is gone, too high level or worn for another skill is named, and what you wear in that slot stays on.
        /// With <paramref name="fightWithIt"/> (the raid, dungeon and tower pages) the fight goes on in the set's style.
        /// </summary>
        public GearSetReport Wear(GearSet set, bool fightWithIt = false)
        {
            var report = new GearSetReport { SetName = set.Name };
            var changes = new List<Change>();
            var later = new List<string>();
            foreach (var (owner, slot) in SlotsOf(set.Style))
            {
                if (session.Combat.IsInTheFight(owner, slot)) { later.Add(owner); continue; }
                string wanted = set.ItemIn(owner, slot) ?? "", worn = session.Equipment.GetItemId(owner, slot) ?? "";
                if (wanted == worn || (wanted.Length == 0 && SelectsStack(slot))) continue;
                if (wanted.Length > 0 && WhyNot(owner, slot, wanted) is { } problem) { report.Problems.Add(problem); continue; }
                changes.Add(new Change { Owner = owner, Slot = slot, Wanted = wanted, Worn = worn });
            }
            DropImpossible(changes, report);
            report.Changed = changes.Count;
            if (changes.Count > 0)
            {
                session.Combat.TellOutfit(report.Text); // first: the page is drawn again with the swap
                session.Equipment.Swap(changes.Select(c => (c.Owner, c.Slot, c.Wanted)).ToList(), session.Inventory);
            }
            foreach (string owner in later) Wait(set, owner, report);
            if (set.Style != "melee" && set.DamageType != session.Combat.ChosenAhead(set.Style) && session.Combat.IsOpen(set.DamageType))
            {
                bool waits = session.Combat.IsTypeFixed(set.Style);
                session.Combat.ChooseType(set.DamageType);
                if (waits) report.Waiting.Add(session.Combat.LastMessage); else report.Changed++;
                session.Combat.TellOutfit(report.Text);
            }
            FollowInFights(set.Style, changes.Count > 0, fightWithIt);
            return report;
        }

        // Weapon and shield of a fight that goes on. The weapon comes first (SlotsOf), so a shield finds the hands as they will be.
        private void Wait(GearSet set, string owner, GearSetReport report)
        {
            string wanted = set.ItemIn(owner, EquipmentSlot.Tool) ?? "";
            if (wanted == (session.Combat.ItemIdAhead(owner, EquipmentSlot.Tool) ?? "")) return;
            if (wanted.Length == 0) session.Combat.TryUnequipItem(owner, EquipmentSlot.Tool); // says that this has to wait
            else if (wanted != session.Equipment.GetItemId(owner, EquipmentSlot.Tool) && WhyNot(owner, EquipmentSlot.Tool, wanted) is { } problem) { report.Problems.Add(problem); return; }
            else if (session.Combat.TryEquipItem(owner, EquipmentSlot.Tool, database.FindItem(wanted))) { report.Waiting.Add(session.Combat.LastMessage); return; }
            report.Problems.Add(session.Combat.LastMessage);
        }

        /// <summary>A reason that has nothing to do with the other pieces, or null.</summary>
        private string WhyNot(string owner, EquipmentSlot slot, string itemId)
        {
            var item = database?.FindItem(itemId);
            if (item == null) return "One piece is no longer in the game.";
            if (slot == EquipmentSlot.Potion ? item.HealingAmount <= 0 : !item.Fits(owner, slot)) return $"{item.DisplayName} doesn't fit there anymore.";
            if (SelectsStack(slot)) return session.Inventory.Count(itemId) > 0 ? null : $"You have no {item.DisplayName} left.";
            if (session.Combat.EquipLevel(owner, item) < item.RequiredSkillLevel)
            {
                string skill = CombatManager.EquipmentLevelSkill(owner, item);
                return $"{item.DisplayName} needs {(skill == "combat" ? "combat" : SkillName(skill))} level {item.RequiredSkillLevel}.";
            }
            return null;
        }

        /// <summary>
        /// Takes out the changes that can't be done: a piece that is not in the bank or on these slots, and a piece to take
        /// off with no room for it. Taking one out can make another impossible, so it looks again until all of it works.
        /// </summary>
        private void DropImpossible(List<Change> changes, GearSetReport report)
        {
            var bank = session.Inventory;
            while (true)
            {
                var after = new Dictionary<string, long>();
                void Move(string id, int count) { if (id.Length > 0) after[id] = (after.TryGetValue(id, out long now) ? now : bank.Count(id)) + count; }
                foreach (var change in changes.Where(c => !SelectsStack(c.Slot))) { Move(change.Worn, 1); Move(change.Wanted, -1); }

                var missing = changes.LastOrDefault(c => !SelectsStack(c.Slot) && c.Wanted.Length > 0 && after[c.Wanted] < 0);
                if (missing != null)
                {
                    changes.Remove(missing);
                    report.Problems.Add(WhyMissing(missing));
                    continue;
                }
                // Each ring is worn once: a change that puts the same one on both hands is left out, however the other one got there.
                string Ends(string owner, EquipmentSlot slot) => changes.FirstOrDefault(o => o.Owner == owner && o.Slot == slot)?.Wanted ?? session.Equipment.GetItemId(owner, slot);
                var second = changes.LastOrDefault(c => ItemDefinition.IsRingSlot(c.Slot) && c.Wanted.Length > 0 && Ends(c.Owner, EquipmentSlot.Ring1) == Ends(c.Owner, EquipmentSlot.Ring2));
                if (second != null)
                {
                    changes.Remove(second);
                    report.Problems.Add($"You wear {ItemName(second.Wanted)} already. Each ring is worn once.");
                    continue;
                }
                if (FreeTheHands(changes, report, Ends)) continue;
                // A bank that is over its limit already (an old save) must only not get fuller.
                int slots = bank.UsedSlots + after.Count(a => a.Value > 0 && bank.Count(a.Key) == 0) - after.Count(a => a.Value == 0 && bank.Count(a.Key) > 0);
                if (slots <= Math.Max(bank.Capacity, bank.UsedSlots)) return;
                // A piece that only trades places with one from the bank needs no room, unless more of that one stay behind.
                // So what comes off with nothing in its place stays on first.
                var needRoom = changes.Where(c => !SelectsStack(c.Slot) && c.Worn.Length > 0 && bank.Count(c.Worn) == 0 && after[c.Worn] > 0).ToList();
                var noRoom = needRoom.LastOrDefault(c => c.Wanted.Length == 0) ?? needRoom.LastOrDefault(c => after[c.Wanted] > 0) ?? needRoom.LastOrDefault();
                if (noRoom == null) return; // cannot happen: every extra bank slot comes from a piece taken off
                changes.Remove(noRoom);
                report.Problems.Add(StaysOn(noRoom.Worn));
            }
        }

        private string StaysOn(string itemId) => $"Your bank is full, so you keep your {ItemName(itemId)} on.";

        /// <summary>
        /// No shield beside a weapon for both hands: it would count for nothing and be seen nowhere. When the set cannot go on whole, a
        /// shield for a hand that is taken stays in the bank, and a shield that finds no room there keeps its weapon. True when a change was taken out.
        /// </summary>
        private bool FreeTheHands(List<Change> changes, GearSetReport report, Func<string, EquipmentSlot, string> ends)
        {
            var weapon = database?.FindItem(ends("melee", EquipmentSlot.Tool));
            if (!weapon.IsTwoHanded() || database.FindItem(ends("defence", EquipmentSlot.Tool)) is not { } held) return false;
            if (changes.FirstOrDefault(c => c.Owner == "defence" && c.Slot == EquipmentSlot.Tool) is { } beside)
            {
                changes.Remove(beside);
                report.Problems.Add(CombatManager.HandsFull(weapon));
                return true;
            }
            if (changes.FirstOrDefault(c => c.Owner == "melee" && c.Slot == EquipmentSlot.Tool) is not { } taken) return false;
            changes.Remove(taken);
            report.Problems.Remove(StaysOn(held.Id)); // the same said once
            report.Problems.Add(CombatManager.NoRoomBeside(weapon, held));
            return true;
        }

        private string WhyMissing(Change change)
        {
            string name = ItemName(change.Wanted);
            foreach (var entry in session.Equipment.All)
            {
                if (entry.itemId != change.Wanted || SelectsStack(entry.slot)) continue;
                return $"You wear your only {name} {(entry.skillId == change.Owner ? "in another slot" : CombatManager.IsStyle(entry.skillId) ? $"as a {SkillName(entry.skillId)}" : $"for {SkillName(entry.skillId)}")}.";
            }
            return $"You have no {name}.";
        }

        private string ItemName(string id) => database?.FindItem(id)?.DisplayName ?? "old item";
        private string SkillName(string id) => id == "combat" ? "combat" : database?.Get(id)?.DisplayName ?? id;

        // Other gear in a fight takes a moment, whether it is a raid, a dungeon together or the tower. Another class is only taken where it is free (Raids, EndlessTower).
        private void FollowInFights(string style, bool gearChanged, bool useStyle)
        {
            // In armour that is far too weak the page asks before it changes the style.
            if (useStyle && !session.Tower.IsRiskyChange(style)) { session.Raids.UseStyle(style); session.Tower.UseStyle(style); }
            if (!gearChanged) return;
            foreach (var fighter in new[] { session.Raids.Fighter, session.Tower.Fighter })
                if (fighter != null && fighter.Style == style) fighter.ChangeGear();
        }

        // ---- Saving ----

        public void Save(SaveData data) => data.gearSets = sets.Select(s => new GearSetEntry { name = s.SavedName, style = s.Style, damageType = s.Style == "melee" ? "" : s.DamageType.ToString(), pieces = s.Pieces.ToList() }).ToList();

        public void Restore(SaveData data)
        {
            sets.Clear();
            foreach (var entry in data?.gearSets ?? new List<GearSetEntry>())
            {
                if (entry == null || !IsStyle(entry.style) || IsFull) continue;
                var allowed = new HashSet<(string, EquipmentSlot)>(SlotsOf(entry.style));
                var pieces = (entry.pieces ?? new List<EquipmentEntry>())
                    .Where(p => !string.IsNullOrEmpty(p.itemId) && allowed.Remove((p.skillId, p.slot))) // each slot once
                    .Select(p => { if (ReplacedItems.TryGet(p.itemId, out var now)) p.itemId = now.id; return p; }).ToList();
                // Greatswords and spears need both hands since December 2026: a shield saved beside one stays in the bank.
                if (pieces.Any(p => p.skillId == "melee" && p.slot == EquipmentSlot.Tool && database?.FindItem(p.itemId).IsTwoHanded() == true)) pieces.RemoveAll(p => p.skillId == "defence");
                // Sets from the time when the same ring could be worn twice: the second place is empty.
                pieces.RemoveAll(p => p.slot == EquipmentSlot.Ring2 && pieces.Any(o => o.slot == EquipmentSlot.Ring1 && o.skillId == p.skillId && o.itemId == p.itemId));
                if (pieces.Count > 0) sets.Add(new GearSet { Style = entry.style, Name = CleanName(entry.name) ?? FreeName(entry.style), Pieces = pieces, DamageType = CombatManager.SavedType(entry.damageType, entry.style) });
            }
        }
    }

    public sealed partial class RaidFighter
    {
        /// <summary>Puts on other gear of the same style: the same wait as changing the style.</summary>
        public void ChangeGear()
        {
            if (IsDown) return;
            SwitchSecondsLeft = RaidCatalog.StyleSwitchSeconds;
            hitTimer = 0;
        }
    }
}
