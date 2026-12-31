using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;

namespace Pachari.Game
{
    /// <summary>
    /// What is chosen in a fight and waits: a weapon, a shield, the points of the arrows or an element. It is put on in the moment the next enemy appears, in the
    /// tower with the next floor, in a raid or a dungeon with others when that is over (see <see cref="FightsElsewhere"/>), and at once when the fight ends.
    /// So the enemy that stands there is fought to its end with what was in the hands when it came.
    /// </summary>
    public sealed partial class CombatManager
    {
        // By HandOf. A weapon for both hands comes first, so that the shield finds the hands as they will be.
        private static readonly string[] Hands = { "melee", "ranged", "magic", "defence" };
        private const int ShieldHand = 3;
        private readonly ItemDefinition[] nextWeapons = new ItemDefinition[4];
        private CombatDamageType? nextPoints, nextElement;

        /// <summary>The points of a ranger or the element of a mage that wait for the next enemy, or null.</summary>
        public CombatDamageType? NextType(string style) => style == "magic" ? nextElement : style == "ranged" ? nextPoints : null;

        /// <summary>The weapon of a class ("melee", "ranged", "magic") or the shield ("defence") that waits for the next enemy, or null. It lies in the bank until then.</summary>
        public ItemDefinition NextWeapon(string owner) => HandOf(owner) is >= 0 and var hand ? nextWeapons[hand] : null;

        private static int HandOf(string owner) => Array.IndexOf(Hands, owner);
        private bool HasNextWeapon => nextWeapons[0] != null || nextWeapons[1] != null || nextWeapons[2] != null || nextWeapons[3] != null;
        private bool HasNext => nextPoints != null || nextElement != null || HasNextWeapon;

        // In a raid and a dungeon with others nothing changes until the end: the other computers know the gear from the start. The tower is climbed alone.
        internal bool WaitsForTheEnd => FightsElsewhere?.Invoke() == true && !isClimbing;
        internal string WhenText => WaitsForTheEnd ? "after this fight" : "from the next enemy on";
        /// <summary>The last words of "Switching to Ice next", or of "Switching to Ice after this fight".</summary>
        internal string NextWord => WaitsForTheEnd ? "after this fight" : DamageWords.Next;

        /// <summary>
        /// For the board of a class: "Switching to Yew Bow and Razor next" for the weapon, the shield and the points that wait, and then a shorter one for where that has no room:
        /// the slot of the piece that is left out shows it anyway. Nothing when nothing waits. The element says it on its own button, where only the short "next" has room.
        /// </summary>
        internal IEnumerable<string> SwitchTexts(string style)
        {
            var names = new List<string>();
            if (NextWeapon(style) is { } weapon) names.Add(weapon.DisplayName);
            if (style == "melee" && NextWeapon("defence") is { } shield) names.Add(shield.DisplayName);
            if (style == "ranged" && nextPoints is { } type) names.Add(DamageWords.Points(type));
            if (style == "magic" && WaitsForTheEnd && nextElement is { } element) names.Add(DamageWords.Name(element));
            if (names.Count > 0) yield return $"Switching to {string.Join(" and ", names)} {NextWord}";
            if (names.Count > 1) yield return $"Switching to {(style == "melee" ? names[0] : names[^1])} {NextWord}";
        }

        /// <summary>For a page that shows weapon or shield while a fight goes on: "Your shield changes with the next enemy."</summary>
        public string WaitsText(string owner) => $"Your {(owner == "defence" ? "shield" : "weapon")} changes {ChangesWhen}.";
        private string ChangesWhen => WaitsForTheEnd ? "after this fight" : "with the next enemy";

        // ---- Choosing ----

        // Weapon or shield while the fight goes on. The same rules as without a fight, tried on a copy of bank and gear. Choosing what is in the hands takes the waiting one back.
        private bool WaitWith(string owner, ItemDefinition item)
        {
            int hand = HandOf(owner);
            var before = (ItemDefinition[])nextWeapons.Clone();
            var held = WornNow(owner, EquipmentSlot.Tool);
            bool takesBack = item == held;
            nextWeapons[hand] = takesBack ? null : item;
            if (owner == "melee" && item.IsTwoHanded()) nextWeapons[ShieldHand] = null; // no hand is left for it
            var ahead = TryOut(hand, out bool fits, out string why);
            if (takesBack && owner == "defence" && ahead.EquippedShield != held) (fits, why) = (false, HandsFull(ahead.EquippedBlade));
            if (!fits)
            {
                before.CopyTo(nextWeapons, 0);
                LastMessage = why;
                Changed?.Invoke();
                return false;
            }
            NextChanged(ahead.equipment);
            LastMessage = takesBack ? $"You keep your {held.DisplayName}." : NextText(item, owner, ahead);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes back the weapon or shield that waits: what is in this hand stays there, also when that is nothing.</summary>
        public bool TakeBack(string owner)
        {
            if (NextWeapon(owner) == null) return false;
            if (WornNow(owner, EquipmentSlot.Tool) is { } held) return TryEquipItem(owner, EquipmentSlot.Tool, held);
            nextWeapons[HandOf(owner)] = null;
            NextChanged(null);
            LastMessage = "Your hand stays empty.";
            Changed?.Invoke();
            return true;
        }

        private string NextText(ItemDefinition item, string owner, CombatManager ahead)
        {
            var (now, then) = (EquippedShield, owner == "melee" ? ahead.EquippedShield : EquippedShield);
            string shield = then == now ? "." : then == null ? $". It needs both hands, so your {now.DisplayName} goes to the bank." : $", and your {then.DisplayName} with it.";
            return $"{item.DisplayName} {WhenText}{shield}";
        }

        // Points or an element while the fight goes on.
        private void WaitWith(string style, CombatDamageType type)
        {
            CombatDamageType? next = type == Chosen(style) ? null : type;
            if (style == "magic") nextElement = next; else nextPoints = next;
            suppliesOf = (-1, -1);
            string kind = style == "magic" ? DamageWords.Of(type) : DamageWords.Tips(type);
            LastMessage = next == null ? $"You keep {kind}." : $"{DamageWords.Upper(kind)} {WhenText}.{(NeededFor(style, type).Length > 0 ? " " + AmmoWords.NoRunes(type) : "")}";
        }

        // ---- What it will be like ----

        private EquipmentLoadout gearAhead;
        private int gearAheadOf, copies;
        private bool readsNext;

        // A copy of this player with everything on that waits. What came of this hand's piece is told.
        private CombatManager TryOut(int hand, out bool fits, out string why)
        {
            (fits, why) = (true, "");
            var ahead = new CombatManager(skills, inventory.Copy(), equipment.Copy(), database);
            for (int i = 0; i < Hands.Length; i++)
            {
                if (nextWeapons[i] == null) continue;
                bool put = ahead.PutOn(Hands[i], EquipmentSlot.Tool, nextWeapons[i]);
                if (i == hand) (fits, why) = (put, ahead.LastMessage);
            }
            ahead.equipment.MarkAsCopy(++copies);
            return ahead;
        }

        private EquipmentLoadout GearAhead()
        {
            if (!HasNextWeapon) return equipment;
            if (gearAhead == null || gearAheadOf != equipment.Version) (gearAhead, gearAheadOf) = (TryOut(-1, out _, out _).equipment, equipment.Version);
            return gearAhead;
        }

        /// <summary>
        /// Every question about the fights to come is answered for the gear that waits: how safe they are, how long the supplies last and what an hour brings. The fight itself never asks in here.
        /// </summary>
        internal T WithNext<T>(Func<T> read)
        {
            if (readsNext || !HasNext) return read();
            var now = (equipment, ArrowPoints, Element);
            readsNext = true;
            (equipment, ArrowPoints, Element) = (GearAhead(), nextPoints ?? ArrowPoints, nextElement ?? Element);
            try { return read(); }
            finally { (equipment, ArrowPoints, Element) = now; readsNext = false; }
        }

        /// <summary>What will be in this slot from the next enemy on.</summary>
        internal string ItemIdAhead(string owner, EquipmentSlot slot) => GearAhead()?.GetItemId(owner, slot);
        internal CombatDamageType ChosenAhead(string style) => NextType(style) ?? Chosen(style);

        // ---- Taking it ----

        // Puts on everything that waits, or only what is free now, by the rules of any other time: the bank may be full by now, and then the old one stays. Returns what to say about it.
        private string TakeNext(bool onlyFree = false)
        {
            if (!HasNext) return "";
            bool Goes(string owner) => !onlyFree || !IsInTheFight(owner, EquipmentSlot.Tool);
            var weapons = Hands.Select(h => Goes(h) ? NextWeapon(h) : null).ToArray();
            var (points, element) = (Goes("ranged") ? nextPoints : null, Goes("magic") ? nextElement : null);
            string before = LastMessage;
            var notes = new List<string>();
            for (int i = 0; i < Hands.Length; i++) if (weapons[i] != null) nextWeapons[i] = null;
            if (points != null) nextPoints = null;
            if (element != null) nextElement = null;
            NextChanged(null);
            for (int i = 0; i < Hands.Length; i++)
                if (weapons[i] != null) { PutOn(Hands[i], EquipmentSlot.Tool, weapons[i]); notes.Add(LastMessage); }
            foreach (var (style, type) in new[] { ("ranged", points), ("magic", element) })
                if (type is { } kind && IsOpen(kind)) { TakeType(kind); notes.Add(TypeText(style, kind)); }
            LastMessage = before;
            return string.Join(" ", notes);
        }

        // After a fight, whose last words stay in front.
        private void TakeNextAfterFight()
        {
            string note = TakeNext();
            if (note.Length > 0) LastMessage = $"{LastMessage} {note}";
        }

        /// <summary>A raid, a dungeon with others or a climb is over, or the next floor of the tower comes: what was chosen meanwhile is put on.</summary>
        internal void AfterOtherFight()
        {
            if (!HasNext || FightsElsewhere?.Invoke() == true) return;
            LastMessage = TakeNext();
            Changed?.Invoke();
        }

        // The bank is only watched while something in it waits.
        private bool watchesBank;
        private void NextChanged(EquipmentLoadout ahead)
        {
            (gearAhead, gearAheadOf, suppliesOf) = (ahead, equipment.Version, (-1, -1));
            if (HasNextWeapon == watchesBank) return;
            watchesBank = !watchesBank;
            if (watchesBank) inventory.Changed += LeftBank; else inventory.Changed -= LeftBank;
        }

        // Sold, taken apart or given away: then nothing waits any more.
        private void LeftBank(string itemId, long count)
        {
            if (count > 0) return;
            for (int i = 0; i < Hands.Length; i++)
            {
                if (nextWeapons[i]?.Id != itemId) continue;
                LastMessage = $"Your {nextWeapons[i].DisplayName} is no longer in your bank, so you keep what is in your hands.";
                nextWeapons[i] = null;
                NextChanged(null);
                Changed?.Invoke();
            }
        }

        // ---- Saving: in the order of Hands, "" where nothing waits ----

        private void SaveNext(SaveData data)
        {
            data.nextWeapons = HasNextWeapon ? nextWeapons.Select(w => w?.Id ?? "").ToList() : new List<string>();
            (data.nextArrowPoints, data.nextElement) = (nextPoints?.ToString() ?? "", nextElement?.ToString() ?? "");
        }

        private void RestoreNext(SaveData data)
        {
            for (int i = 0; i < Hands.Length; i++)
                nextWeapons[i] = data.nextWeapons?.Count > i && database?.FindItem(data.nextWeapons[i]) is { } item && item.Fits(Hands[i], EquipmentSlot.Tool) && inventory.Count(item.Id) > 0
                    && EquipLevel(Hands[i], item) >= item.RequiredSkillLevel ? item : null;
            nextPoints = Saved(data.nextArrowPoints, "ranged");
            nextElement = Saved(data.nextElement, "magic");
            NextChanged(null);

            CombatDamageType? Saved(string name, string style) =>
                !string.IsNullOrEmpty(name) && SavedType(name, style) is var type && type.ToString() == name && type != Chosen(style) && IsOpen(type) ? type : null;
        }
    }
}
