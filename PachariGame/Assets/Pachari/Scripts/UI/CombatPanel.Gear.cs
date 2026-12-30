using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The gear on the fight page: the slots around the body, and the window to choose a piece.</summary>
    public sealed partial class CombatPanel
    {
        private EquipmentSlot pickerSlot;
        // What the slot buttons and the enemy card last showed, so they are only rebuilt on change.
        private string shownSlotsKey, shownCountsKey;
        private readonly List<(Button button, GearSlot look, Label name, Label shortName, EquipmentSlot slot, ItemDefinition item, ItemDefinition worn)> countedSlots = new();
        private static readonly EquipmentSlot[] CombatSlots =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool, EquipmentSlot.Accessory,
              EquipmentSlot.Ring1, EquipmentSlot.Ring2, EquipmentSlot.Charm, EquipmentSlot.Potion };
        // Reserve empty cells to arrange equipment like a body silhouette: head, torso, legs, feet.
        private static readonly EquipmentSlot?[] CombatSlotLayout =
        {
            null, EquipmentSlot.Helmet, null,
            EquipmentSlot.Ring1, EquipmentSlot.Charm, EquipmentSlot.Accessory,
            EquipmentSlot.Tool, EquipmentSlot.Chest, null, // see OffHandCell
            EquipmentSlot.Potion, EquipmentSlot.Legs, EquipmentSlot.Ring2,
            null, EquipmentSlot.Boots, null // see AmmoCell
        };

        // Beside the chest, the other hand: a knight's shield (which uses the Defence tool loadout), or "Both hands" for a
        // greatsword, a spear or a bow. A mage holds nothing there, so there is no cell. An archer's ammo and a mage's runes are at the bottom right.
        private const int OffHandCell = 8, AmmoCell = 14;

        // What the cells are called in the styles: on a computer they hang like a body on the board, the small things lie on a shelf below (Painted.uss).
        private static readonly string[] CellNames = { "", "helmet", "", "ring1", "charm", "accessory", "weapon", "chest", "offhand", "potion", "legs", "ring2", "", "boots", "ammo" };

        /// <summary>The fifteen cells of a fighter's gear, three beside each other: which slot each is, or the shield; neither is an empty cell.</summary>
        internal static IEnumerable<(EquipmentSlot? slot, bool shield)> CellsFor(string style) => CombatSlotLayout.Select((_, i) => CellAt(i, style));

        private static (EquipmentSlot? slot, bool shield) CellAt(int i, string style) =>
            (i == AmmoCell && CombatManager.UsesAmmo(style) ? EquipmentSlot.Ammo : CombatSlotLayout[i], i == OffHandCell && style == "melee");
        private void HideEquipmentPicker() => equipmentModal.style.display = DisplayStyle.None;

        private Texture2D EmptyPlace(EquipmentSlot slot, bool shield = false) => !OnPhone() ? EquipmentSlotIcons.Chalk(slot, combat: true, shield: shield)
            : shield ? EquipmentSlotIcons.Shield : EquipmentSlotIcons.For(slot, combat: true);

        private void RefreshEquipmentSlots(string style)
        {
            // The buttons only change with the style and the gear: rebuild them then. How many potions, arrows and runes are left is only a text on them.
            var key = new System.Text.StringBuilder(style);
            key.Append('|').Append(combat.GetEquippedItemId("defence", EquipmentSlot.Tool));
            foreach (var slot in CombatSlots)
                key.Append('|').Append(combat.GetEquippedItemId(CombatManager.EquipmentOwner(slot, style), slot));
            string potionId = combat.GetEquippedItemId("combat", EquipmentSlot.Potion);
            if (!string.IsNullOrEmpty(potionId)) key.Append('#').Append(combat.NextPotion?.Id);
            var shot = combat.AmmoFor(style);
            if (style == "ranged")
            {
                string ammoId = combat.GetEquippedItemId("ranged", EquipmentSlot.Ammo);
                if (combat.GetEquippedItemId("ranged", EquipmentSlot.Tool) is null or "") shot ??= database?.FindItem(ammoId); // no bow in hand yet: they wait for one
                key.Append("~").Append(ammoId).Append(combat.ArrowPoints);
            }
            else if (style == "magic") key.Append("~").Append(combat.Element);
            key.Append('~').Append(shot?.Id).Append('>').Append(combat.NextWeapon(style)?.Id).Append('>').Append(combat.NextWeapon("defence")?.Id);
            string slotsKey = key.ToString();
            key.Clear().Append(combat.AutoPotionPercent);
            if (!string.IsNullOrEmpty(potionId)) key.Append('#').Append(combat.GetItemCount(potionId)).Append('#').Append(combat.OtherPotionsHeld);
            if (shot != null) key.Append('~').Append(combat.AmmoHeld(style)).Append('~').Append(combat.GetItemCount(shot.Id));
            string countsKey = key.ToString();
            if (slotsKey == shownSlotsKey)
            {
                if (countsKey == shownCountsKey) return;
                shownCountsKey = countsKey;
                foreach (var counted in countedSlots) ShowSlotCount(counted);
                return;
            }
            shownSlotsKey = slotsKey;
            shownCountsKey = countsKey;
            var set = combat.SetFor(style);
            combatEquipmentHeading.text = $"{ItemDefinition.ClassName(style)} gear";
            wornSet.text = set == null ? "" : $"{set.Name} 4/4";
            wornSet.tooltip = set == null ? "" : $"{set.Name} set · {set.Effect}";

            var wornNow = CombatSlots.Select(s => database?.FindItem(combat.GetEquippedItemId(CombatManager.EquipmentOwner(s, style), s))).ToList();
            countedSlots.Clear();
            combatEquipmentSlots.Clear(); // the card of the slot under the mouse stays: the new slot takes over
            for (int i = 0; i < CombatSlotLayout.Length; i++)
            {
                if (i == OffHandCell && style != "magic" && (style == "ranged" || combat.BothHandsTaken(style))) { var taken = BothHandsCell(style); if (style == "melee") ShowNext(taken, combat.NextWeapon("defence")); taken.AddToClassList("gear-cell--offhand"); combatEquipmentSlots.Add(taken); continue; }
                var (position, shield) = CellAt(i, style);
                if (!position.HasValue && !shield)
                {
                    var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
                    spacer.AddToClassList("combat-equipment-spacer");
                    combatEquipmentSlots.Add(spacer);
                    continue;
                }

                var slot = position ?? EquipmentSlot.Tool;
                bool runes = slot == EquipmentSlot.Ammo && style == "magic"; // nothing is put in here: the element below says which are used
                string slotLabel = shield ? "Shield" : runes ? "Runes" : SlotName(slot);
                string owner = shield ? "defence" : CombatManager.EquipmentOwner(slot, style);
                var item = database?.FindItem(combat.GetEquippedItemId(owner, slot));
                var worn = item;
                if (slot == EquipmentSlot.Potion) item = combat.NextPotion ?? item; // the kind in the slot is used up: this one is drunk now
                bool makeshift = slot == EquipmentSlot.Ammo && shot == null;
                if (slot == EquipmentSlot.Ammo) item = shot; // the same for arrows and runes, and with none the slot says what is used instead
                var button = new Button(() => { if (!runes) OpenEquipmentPicker(slot, shield); });
                button.AddToClassList("combat-equipment-slot");
                button.AddToClassList("gear-cell--" + CellNames[i]);
                button.EnableInClassList("gear-cell--runes", runes);
                GearLook.Mark(button, item);
                if (slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo) button.AddToClassList("combat-equipment-slot--potion");
                button.tooltip = makeshift ? combat.NoAmmoText(style) : item != null ? $"{(slot == EquipmentSlot.Ammo ? DamageWords.WithPoints(item, combat.ArrowPoints) : item.DisplayName)} · click to change"
                    : $"Choose a {slotLabel} from your bank";
                var marker = makeshift && combat.FirstAmmo(style)?.Icon is { } stone ? stone : EmptyPlace(slot, shield);
                var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                GearPicture.Show(icon, item?.Icon ?? marker, GearEffects.LivesWorn(item, wornNow));
                icon.AddToClassList("combat-equipment-slot__icon");
                if (item == null) icon.AddToClassList("combat-equipment-slot__icon--empty");
                // Which kind is drunk now: when the kind in the slot is used up it is another one.
                var slotName = new Label(slot == EquipmentSlot.Potion && item != null ? (item != worn ? "Now: " : "") + PotionKind(item) : slotLabel);
                slotName.AddToClassList("combat-equipment-slot__name");
                var itemName = new Label(item != null ? SlotItemName(item.DisplayName, false)
                    : makeshift ? MakeshiftWord(style) : "Empty");
                itemName.AddToClassList("combat-equipment-slot__item");
                button.Add(icon);
                button.Add(slotName);
                button.Add(itemName);
                // Two lines hold the name. Where there is room for one only, its first word says enough: the slot is named above it.
                bool isCount = slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo;
                var shortName = new Label(item != null ? SlotItemName(item.DisplayName, true) : itemName.text);
                shortName.AddToClassList("combat-equipment-slot__item");
                shortName.AddToClassList("combat-equipment-slot__item--short");
                button.Add(shortName);
                var look = new GearSlot(button, icon);
                button.EnableInClassList("combat-equipment-slot--makeshift", makeshift);
                look.Say(makeshift ? MakeshiftWord(style) : runes ? DamageWords.Name(item.RuneElement) : item == null ? ItemDefinition.IsRingSlot(slot) ? "Ring" : slot == EquipmentSlot.Potion ? "No potion" : slotLabel : SlotWord(slot == EquipmentSlot.Potion ? PotionKind(item) : item.DisplayName), empty: item == null);
                if (item != null && isCount)
                {
                    countedSlots.Add((button, look, itemName, shortName, slot, item, worn));
                    ShowSlotCount(countedSlots[^1]);
                }
                if (slot == EquipmentSlot.Tool)
                {
                    var waits = combat.NextWeapon(owner);
                    if (shield && waits == null && combat.NextWeapon("melee") is { } large && large.IsTwoHanded()) waits = large; // it takes this hand too
                    ShowNext(button, waits);
                    if (waitedWeapons.TryGetValue(owner, out var before) && before != null && before == item && waits == null) Settled?.Invoke(icon);
                    waitedWeapons[owner] = combat.NextWeapon(owner);
                }
                ItemHover.Mark(button, () => item);
                combatEquipmentSlots.Add(button);
            }
        }

        private readonly Dictionary<string, ItemDefinition> waitedWeapons = new(); // by owner: what waited when the slots were drawn last

        // What was chosen in a fight and waits for the next enemy: a small picture in the corner of the slot.
        private void ShowNext(VisualElement slot, ItemDefinition next)
        {
            if (next == null) return;
            var corner = new VisualElement { name = "slot-next", pickingMode = PickingMode.Ignore, userData = NextText(next) };
            corner.AddToClassList("gear-slot__next");
            var picture = new Image { image = next.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("gear-slot__next-picture");
            corner.Add(picture);
            var word = new Label(DamageWords.Next) { pickingMode = PickingMode.Ignore };
            word.AddToClassList("gear-slot__next-word");
            corner.Add(word);
            slot.Add(corner);
            slot.AddToClassList("gear-slot--next");
            slot.tooltip = $"{NextText(next)}\n{slot.tooltip}";
        }

        private string NextText(ItemDefinition next) => $"{next.DisplayName} {combat.WhenText}.";

        /// <summary>"Birch Maul from the next enemy on.", for the card of what is in this slot now, or null.</summary>
        internal static string WaitsAt(VisualElement slot) => slot?.Q("slot-next")?.userData as string;

        private static string MakeshiftWord(string style) => style == "magic" ? AmmoWords.WeakSpell : "Makeshift";

        // The potions and the ammunition say how many are left, and that changes all the time.
        private void ShowSlotCount((Button button, GearSlot look, Label name, Label shortName, EquipmentSlot slot, ItemDefinition item, ItemDefinition worn) counted)
        {
            var (button, look, name, shortName, slot, item, worn) = counted;
            long count = combat.GetItemCount(item.Id);
            bool potion = slot == EquipmentSlot.Potion;
            button.tooltip = potion ? PotionTip(item, worn, count) : AmmoTip(item, worn, count);
            button.EnableInClassList("combat-equipment-slot--low", !potion && combat.IsLowOnAmmo(item.EquipmentSkillId, System.Math.Max(count, combat.AmmoHeld(item.EquipmentSkillId))));
            name.text = potion ? $"{count:N0}\nin bank" : $"{count:N0}\nleft";
            shortName.text = $"{count:N0}";
            look.Count(count);
        }

        /// <summary>The other hand's place while the weapon needs both: shown as taken, with the weapon itself faded.</summary>
        private VisualElement BothHandsCell(string style)
        {
            var weapon = database?.FindItem(combat.GetEquippedItemId(style, EquipmentSlot.Tool));
            var cell = new VisualElement { tooltip = style == "melee" ? $"A {(weapon.IsSpear() ? "spear" : weapon.IsMaul() ? "maul" : "greatsword")} needs both hands. Wear a sword to hold a shield here." : "A bow or crossbow needs both hands." };
            cell.AddToClassList("combat-equipment-slot");
            cell.AddToClassList("combat-equipment-slot--taken");
            var icon = new Image { image = weapon?.Icon ?? EmptyPlace(EquipmentSlot.Tool), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("combat-equipment-slot__icon");
            icon.AddToClassList("combat-equipment-slot__icon--empty");
            cell.Add(icon);
            var name = new Label("Both hands") { pickingMode = PickingMode.Ignore };
            name.AddToClassList("combat-equipment-slot__name");
            cell.Add(name);
            new GearSlot(cell, icon).Say(name.text, taken: true);
            return cell;
        }

        /// <summary>A gear name that fits its slot: the first and last word on a line each, or only the first. The whole name shows on hover.</summary>
        public static string SlotItemName(string name, bool oneWord)
        {
            // "Ring of the Dragon Hoard" is "Dragon Hoard" there, and "Eye of the Storm" keeps all of its words.
            int of = name.IndexOf(" of ", System.StringComparison.Ordinal);
            if (of > 0)
            {
                string rest = name.Substring(of + 4), bare = rest.StartsWith("the ", System.StringComparison.Ordinal) ? rest.Substring(4) : rest;
                if (bare.Contains(' ')) name = bare;
                else return oneWord ? bare : $"{name.Substring(0, of + 3)}\n{rest}";
            }
            var words = name.Split(' ');
            words[0] = Main(words[0]);
            return words.Length == 1 || oneWord ? words[0] : $"{words[0]}\n{words[^1]}";
        }

        // "Flour" of Flour-Dusted Apron: a slot has no room for more.
        private static string Main(string word) => word.Split('-')[0];

        // First words that tell nobody which piece it is: such a piece is called by what it is.
        private static readonly HashSet<string> EmptyWords = new(("Old Two Nine Deep Long Hot Checked Checkered Dusty Mossy Muddy Spiked Silent Carved Living Padded Yellow Glass Grass Pressed Humming Patched " +
            "Lucky White Wild Scorched Riveted Molten Magnifying Canvas Varnished Wood Many Dancing Bent Ivory Folding Grand Striped Slippery Worn Rainbow Pointed Acid Cracked Floating Chipped " +
            "Bottled Stitched Fringed Laced Rusty Waxed Knitted Feathered Colorful Ribboned Woolen Felt Drowned Sunken Flour Tincture Soot Pocket Everburning Lure Road Antlered Last").Split(' '));

        /// <summary>The one word in a slot: the set or the material ("Harbor", "Silver"), or the thing itself where the first word says nothing ("Cloak" for a Cloak of Falling Stars).</summary>
        public static string SlotWord(string name)
        {
            int of = name.IndexOf(" of ", System.StringComparison.Ordinal);
            var words = (of > 0 ? name.Substring(0, of) : name).Split(' ');
            words[0] = Main(words[0]);
            if (words.Length > 1 && words[0] is ("Elite" or "Master" or "Bubbling")) return words[1]; // Elite Boglight Wand, Master Joiner Cap, Bubbling Flask Coat
            return of > 0 || words[0].EndsWith("'s") || words[0].EndsWith("s'") || EmptyWords.Contains(words[0]) ? words[^1] : words[0];
        }

        /// <summary>"Large" for a Large Health Potion; the whole name for healing food.</summary>
        internal static string PotionKind(ItemDefinition potion) => potion.DisplayName.Replace(" Health Potion", "");

        private string PotionTip(ItemDefinition now, ItemDefinition worn, long count)
        {
            string first = now != worn ? $"Your {worn.DisplayName}s are used up. Now {now.DisplayName}" : now.DisplayName;
            long others = combat.OtherPotionsHeld - (now != worn ? count : 0);
            return $"{first} · {count:N0} in bank{(others > 0 ? $", then {others:N0} others" : "")} · you drink at {combat.AutoPotionPercent}% health · click to change";
        }

        private string AmmoTip(ItemDefinition now, ItemDefinition worn, long count)
        {
            if (now.IsRune) return AmmoWords.RuneTip(now, count, combat.AmmoHeld("magic") - count);
            string first = now != worn && worn != null ? $"Your {worn.DisplayName} are not in use. Now {DamageWords.WithPoints(now, combat.ArrowPoints)}" : DamageWords.WithPoints(now, combat.ArrowPoints);
            long others = combat.AmmoHeld("ranged") - count;
            return $"{first} · {count:N0} left{(others > 0 ? $", then {others:N0} others" : "")} · {AmmoWords.Effect(now)} · without any you do half the damage · click to change";
        }

        // Under the potions to choose from: what happens when the chosen kind runs out.
        private VisualElement OtherPotionsSwitch()
        {
            var box = new VisualElement();
            var others = new Toggle("Then use my other health potions") { value = combat.OtherPotions, name = "other-potions" };
            others.tooltip = "When these run out the fight goes on with your other health potions: weaker ones first, then stronger ones. One that is too weak for the enemy comes last. "
                + "Locked ones are kept. At places and in dungeons you fight alone, even while you are away.";
            others.AddToClassList("combat-other-potions");
            others.RegisterValueChangedCallback(e => combat.UseOtherPotions(e.newValue));
            box.Add(others);
            var where = new Label("Only in fights and dungeons you do alone. Raids, group dungeons and the tower use only the kind in the slot.");
            where.AddToClassList("combat-other-potions__where");
            box.Add(where);
            return box;
        }

        private void OpenEquipmentPicker(EquipmentSlot slot, bool shield = false)
        {
            if (combat == null || database == null) return;
            ItemHoverEnded?.Invoke();
            pickerSlot = slot;
            string style = selectedCombatSkill;
            string owner = shield ? "defence" : CombatManager.EquipmentOwner(slot, style);
            string slotLabel = shield ? "Shield" : SlotName(slot);
            bool phone = OnPhone();
            equipmentPickerTitle.text = !phone ? slot == EquipmentSlot.Tool && !shield ? "Choose a weapon" : GearPick.Title(slot, shield)
                : ItemDefinition.IsBodyArmour(slot) ? $"{ItemDefinition.ClassName(style)} · {slotLabel}" : $"Choose {slotLabel}";
            equipmentPickerCaption.text = $"Showing {slotLabel.ToLowerInvariant()} items in your bank for {(owner == "combat" ? "every class" : $"the {CombatManager.StyleName(owner)}")}.";
            equipmentPickerItems.Clear();
            var candidates = slot == EquipmentSlot.Potion
                ? database.HealingItems.Where(item => item != null && combat.GetItemCount(item.Id) > 0)
                    .OrderBy(item => item.HealingAmount).ThenBy(item => item.DisplayName).ToList()
                : database.WearableBy(owner).Where(item => item != null && item.Fits(owner, slot) && (!shield || item.EquipmentSkillId == "defence") && combat.GetItemCount(item.Id) > 0)
                    .OrderByDescending(item => item.GearRarity).ThenBy(item => item.GearLevel).ThenBy(item => item.DisplayName).ToList();
            if (candidates.Count == 0)
            {
                var empty = new Label(EquipmentCompare.EmptyText(slotLabel, slot == EquipmentSlot.Potion, null));
                empty.AddToClassList("combat-equipment-empty");
                equipmentPickerItems.Add(empty);
            }
            string equippedId = combat.GetEquippedItemId(owner, slot);
            var wornItem = string.IsNullOrEmpty(equippedId) ? null : database.FindItem(equippedId);
            if (wornItem != null) equipmentPickerCaption.text = $"You wear {wornItem.DisplayName}. Each choice shows what changes.";
            // On a computer what is worn stands beside the choices, so the line is kept for what the player must know.
            if (!phone) equipmentPickerCaption.text = "";
            if (combat.IsInTheFight(owner, slot)) equipmentPickerCaption.text = combat.WaitsText(owner);
            // Always shown so the picker looks the same each time; greyed out when nothing is worn. While another one waits for the next enemy it keeps the one in the hands.
            bool waits = slot == EquipmentSlot.Tool && wornItem != null && combat.NextWeapon(owner) != null;
            {
                var clear = new Button(() =>
                {
                    if (waits ? combat.TryEquipItem(owner, slot, wornItem) : combat.TryUnequipItem(owner, slot)) HideEquipmentPicker();
                    else equipmentPickerCaption.text = combat.LastMessage;
                }) { text = waits ? "Keep it" : slot == EquipmentSlot.Potion ? "Take the potion out" : phone ? $"Unequip {slotLabel}" : "Take it off" };
                clear.AddToClassList("button");
                clear.AddToClassList("combat-equipment-choice__clear");
                MainScreenController.Allow(clear, string.IsNullOrEmpty(equippedId) ? "Nothing is equipped here." : null);
                if (slot == EquipmentSlot.Potion) equipmentPickerItems.Add(OtherPotionsSwitch());
                if (phone) equipmentPickerItems.Add(clear);
                else
                {
                    clear.AddToClassList("word-button");
                    var body = equipmentPickerItems.parent;
                    if (body.Q<GearPick>() is not { } wornNow) body.Insert(0, wornNow = new GearPick());
                    wornNow.Show(wornItem, slot, EmptyPlace(slot, shield),
                        wornItem == null ? "" : slot == EquipmentSlot.Potion ? $"{combat.GetItemCount(wornItem.Id):N0} in your bank, each heals {wornItem.HealingAmount}" : EquipmentInfo(wornItem), clear);
                }
            }
            foreach (var item in candidates)
            {
                bool other = combat.WearsOnOtherFinger(owner, slot, item);
                var choice = new Button(() =>
                {
                    if (combat.TryEquipItem(owner, pickerSlot, item)) HideEquipmentPicker();
                    else equipmentPickerCaption.text = combat.LastMessage;
                });
                choice.AddToClassList("combat-equipment-choice");
                GearLook.Mark(choice, item);
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                GearPicture.ShowSmall(icon, item.Icon);
                icon.AddToClassList("combat-equipment-choice__icon");
                var details = new VisualElement();
                details.AddToClassList("combat-equipment-choice__details");
                var name = new Label(item.DisplayName);
                name.AddToClassList("combat-equipment-choice__name");
                var info = new Label(EquipmentInfo(item));
                info.AddToClassList("combat-equipment-choice__info");
                Label change = null;
                if (slot != EquipmentSlot.Potion)
                {
                    change = new Label(other ? GearLook.SameRingText : item == wornItem ? "Worn now" : GearLook.Difference(wornItem, item, inFights: true));
                    change.AddToClassList("combat-equipment-choice__change");
                    // One piece breaks a whole set that is worn: that is said, and it is only green when it is worth it all the same.
                    if (item != wornItem && ItemDefinition.IsBodyArmour(slot) && combat.SetFor(owner) is { } set) change.text += $"\nYou lose your {set.Name} set: {set.Effect}";
                    if (!other && item != wornItem && GearLook.IsUpgrade(wornItem, item, inFights: true) && combat.BetterSetThan(owner, item) == null) change.AddToClassList("combat-equipment-choice__change--up");
                }
                details.Add(name);
                details.Add(info);
                if (change != null) details.Add(phone ? change : GearPick.InLines(change));
                long held = combat.GetItemCount(item.Id);
                bool tooLow = slot != EquipmentSlot.Potion && combat.EquipLevel(owner, item) < item.RequiredSkillLevel;
                if (tooLow) details.Add(GearPick.Needs($"{(phone ? "Needs" : "Requires")} {(item.WearStyle == null ? "" : item.WearStyleName + " ")}level {item.RequiredSkillLevel}"));
                var count = new Label(slot == EquipmentSlot.Potion
                    ? phone ? $"×{held} · heals {item.HealingAmount} HP" : $"{held:N0}, heals {item.HealingAmount}"
                    : phone || !item.IsAmmo ? $"×{held}" : $"{held:N0}");
                count.EnableInClassList("gear-pick__one", held == 1);
                count.AddToClassList("combat-equipment-choice__count");
                choice.Add(icon);
                choice.Add(details);
                choice.Add(count);
                ItemHover.Mark(choice, () => item);
                choice.SetEnabled(slot == EquipmentSlot.Potion || !other && combat.EquipLevel(owner, item) >= item.RequiredSkillLevel);
                equipmentPickerItems.Add(choice);
            }
            equipmentModal.style.display = DisplayStyle.Flex;
            equipmentModal.BringToFront();
        }

        private static string EquipmentInfo(ItemDefinition item)
        {
            var parts = new List<string> { item.WearStyle == null ? $"Needs level {item.RequiredSkillLevel}"
                : $"{item.WearStyleName} level {item.RequiredSkillLevel}" };
            if (item.GearRarity != GearRarity.None) parts.Insert(0, item.Rarity);
            if (item.SkillXpBonusPercent > 0) parts.Add(GearPerks.Describe(GearPerk.Xp, item.SkillXpBonusPercent, item.EquipmentSkillId));
            if (item.ActionSpeedBonusPercent > 0) parts.Add($"+{item.ActionSpeedBonusPercent}% speed");
            if (GearPerks.YieldShown(item) is > 0 and var more) parts.Add($"{more}% more items");
            if (item.CombatPower > 0) parts.Add($"{item.CombatPower} power");
            if (item.IsCrossbow) parts.Add("slower, harder shots");
            else if (MageWeapons.ShortText(item) is { Length: > 0 } hands) parts.Add(hands);
            if (item.IsAmmo) parts.Add(AmmoWords.Effect(item));
            if (item.CombatGuard > 0) parts.Add($"{item.CombatGuard} defense");
            if (ClassDefence.TextOf(item) is { Length: > 0 } own) parts.Add(own);
            if (item.HealingAmount > 0) parts.Add($"heals {item.HealingAmount} HP per potion");
            foreach (var perk in item.GearPerks) parts.Add(GearPerks.Describe(perk.perk, perk.amount, item.EquipmentSkillId));
            return string.Join(" · ", parts);
        }

        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => "Weapon", EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2",
            _ => slot.ToString(),
        };
    }
}
