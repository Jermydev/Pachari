using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The equipment drawer, bank-backed item picker, and equipped slot display.</summary>
    public partial class MainScreenController
    {
        private VisualElement equipmentTooltip, equipmentTooltipHost, equipmentTooltipStats;
        private VisualElement equipmentTooltipDetails;
        private Image equipmentTooltipIcon;
        private Label equipmentTooltipName, equipmentTooltipRarity;
        private Label equipmentTooltipValue;
        private VisualElement equipmentTooltipAnchor;

        private void BuildEquipmentTooltip(VisualElement root)
        {
            if (root == null || equipmentTooltipHost == root) return;
            equipmentTooltipHost = root;
            equipmentTooltip = new VisualElement { pickingMode = PickingMode.Ignore };
            equipmentTooltip.AddToClassList("equipment-tooltip");
            var header = new VisualElement();
            header.AddToClassList("equipment-tooltip__header");
            equipmentTooltipIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            equipmentTooltipIcon.AddToClassList("equipment-tooltip__icon");
            var title = new VisualElement();
            title.AddToClassList("equipment-tooltip__title");
            equipmentTooltipName = new Label();
            equipmentTooltipName.AddToClassList("equipment-tooltip__name");
            equipmentTooltipRarity = new Label();
            equipmentTooltipRarity.AddToClassList("equipment-tooltip__rarity");
            title.Add(equipmentTooltipName);
            title.Add(equipmentTooltipRarity);
            var value = new VisualElement();
            value.AddToClassList("equipment-tooltip__value");
            var coin = new VisualElement();
            coin.AddToClassList("equipment-tooltip__coin");
            equipmentTooltipValue = new Label();
            equipmentTooltipValue.AddToClassList("equipment-tooltip__value-label");
            value.Add(coin);
            value.Add(equipmentTooltipValue);
            header.Add(equipmentTooltipIcon);
            header.Add(title);
            header.Add(value);
            equipmentTooltipStats = new VisualElement();
            equipmentTooltipStats.AddToClassList("equipment-tooltip__stats");
            equipmentTooltipDetails = new VisualElement();
            equipmentTooltipDetails.AddToClassList("equipment-tooltip__details");
            // What the item is for, in a line or two, right under its name.
            equipmentTooltipUse = new Label { pickingMode = PickingMode.Ignore };
            equipmentTooltipUse.AddToClassList("equipment-tooltip__use");
            equipmentTooltip.Add(header);
            equipmentTooltip.Add(equipmentTooltipUse);
            equipmentTooltip.Add(equipmentTooltipStats);
            equipmentTooltip.Add(equipmentTooltipDetails);
            equipmentTooltip.style.position = Position.Absolute;
            equipmentTooltip.style.display = DisplayStyle.None;
            // Re-place after a resize on the NEXT frame, never inside the layout pass: placing it during
            // layout could nudge it by a fraction of a pixel, change its rounded size and resize it again,
            // an endless loop that froze the game. The mouse-side tooltip doesn't need its size at all.
            equipmentTooltip.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.size != evt.oldRect.size && !IsCursorTooltip) SchedulePositionEquipmentTooltip();
            });
            root.Add(equipmentTooltip);
            root.RegisterCallback<GeometryChangedEvent>(_ => SchedulePositionEquipmentTooltip());
        }

        // Anchors with this class get the large tooltip, placed beside the mouse and following it.
        private const string CursorTooltipAnchor = "item-tooltip-anchor--cursor";
        private Vector2 tooltipPointer;
        private Label equipmentTooltipUse;
        private IVisualElementScheduledItem tooltipPositionSchedule;

        private bool IsCursorTooltip => equipmentTooltipAnchor != null && equipmentTooltipAnchor.ClassListContains(CursorTooltipAnchor);

        private void SchedulePositionEquipmentTooltip()
        {
            if (equipmentTooltip == null) return;
            tooltipPositionSchedule?.Pause();
            tooltipPositionSchedule = equipmentTooltip.schedule.Execute(PositionEquipmentTooltip);
        }

        // Only moves the tooltip when the place really changes (by a pixel or more).
        private static void SetIfMoved(ref StyleLength current, float value, System.Action<StyleLength> set)
        {
            if (current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - value) < 1f) return;
            set(value);
        }

        /// <summary>The large item tooltip that sits by the mouse (used by the fishing catch table).</summary>
        private void RegisterCursorItemTooltip(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            element.AddToClassList(CursorTooltipAnchor);
            // Registered before the shared tooltip's callbacks, so the pointer is known when it opens.
            element.RegisterCallback<PointerEnterEvent>(e => tooltipPointer = e.position, TrickleDown.TrickleDown);
            element.RegisterCallback<MouseEnterEvent>(e => tooltipPointer = e.mousePosition, TrickleDown.TrickleDown);
            element.RegisterCallback<PointerMoveEvent>(e => FollowPointer(element, e.position), TrickleDown.TrickleDown);
            element.RegisterCallback<MouseMoveEvent>(e => FollowPointer(element, e.mousePosition), TrickleDown.TrickleDown);
            RegisterItemTooltip(element, item);
        }

        private void FollowPointer(VisualElement anchor, Vector2 position)
        {
            tooltipPointer = position;
            if (equipmentTooltipAnchor == anchor) PositionEquipmentTooltip();
        }

        private void RegisterItemTooltip(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            RegisterItemTooltip(element, () => item);
        }

        /// <summary>For a spot whose item changes (a picker, a selected recipe): asked on each hover;
        /// null shows nothing.</summary>
        private void RegisterItemTooltip(VisualElement element, System.Func<ItemDefinition> itemNow)
        {
            if (element == null || itemNow == null) return;
            if (element.pickingMode == PickingMode.Ignore) element.pickingMode = PickingMode.Position;
            void Show() { var item = itemNow(); if (item != null) ShowEquipmentTooltip(item, element); else HideTooltipFor(element); }
            element.RegisterCallback<PointerEnterEvent>(_ => Show(), TrickleDown.TrickleDown);
            // Trickle-down also hears a child (icon, name, percentage) being left as the mouse moves
            // inside the row; only leaving the row itself should start the hide.
            // Leaving the item closes its tooltip at once (no delay).
            element.RegisterCallback<PointerLeaveEvent>(evt => { if (evt.target == element) HideTooltipFor(element); }, TrickleDown.TrickleDown);
            // Game-view input can arrive through the mouse event path on some platforms,
            // while bank and editor-hosted UI use pointer events. Support both paths.
            element.RegisterCallback<MouseEnterEvent>(_ => Show(), TrickleDown.TrickleDown);
            element.RegisterCallback<MouseLeaveEvent>(evt => { if (evt.target == element) HideTooltipFor(element); }, TrickleDown.TrickleDown);
            element.RegisterCallback<PointerMoveEvent>(_ => Show());
            element.RegisterCallback<MouseMoveEvent>(_ => Show());
        }

        // Extra lines the item tooltip shows for one anchor, such as where a recipe's XP boost comes from.
        // Cards are rebuilt all the time: a note goes away with its card instead of keeping the old card in memory.
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string> tooltipNotes = new();

        private void SetTooltipNote(VisualElement anchor, string note)
        {
            if (anchor == null) return;
            if (string.IsNullOrEmpty(note)) tooltipNotes.Remove(anchor);
            else tooltipNotes.AddOrUpdate(anchor, note);
        }

        // On an action's card: what makes it faster than usual, such as "Mastery, Gear".
        private string SpeedNoteFor(VisualElement anchor)
        {
            if (runner == null || currentSession == null) return null;
            foreach (var (action, card) in cards)
                if (card.Root == anchor)
                    return !action.CatchesFromTool && runner.DurationFor(action) < action.Duration - 0.004f
                        ? string.Join(", ", currentSession.SpeedBonusSources(action.Skill.Id)) : null;
            return null;
        }

        private void ShowEquipmentTooltip(ItemDefinition item, VisualElement anchor)
        {
            if (item == null || anchor == null || equipmentTooltip == null)
            {
                HideEquipmentTooltip();
                return;
            }
            if (equipmentTooltipAnchor == anchor && equipmentTooltip.style.display == DisplayStyle.Flex) return;
            equipmentTooltipAnchor = anchor;
            tooltipItem = item;
            RefreshTooltipMore(anchor);
            equipmentTooltip.EnableInClassList("equipment-tooltip--large", anchor.ClassListContains(CursorTooltipAnchor));
            equipmentTooltipIcon.image = ItemImage(item);
            equipmentTooltipName.text = item.DisplayName;
            equipmentTooltipRarity.text = item.Rarity;
            GearLook.Mark(equipmentTooltip, item);
            equipmentTooltip.EnableInClassList("equipment-tooltip--gear", item.GearRarity != GearRarity.None);
            SetDisplay(equipmentTooltipRarity, !string.IsNullOrWhiteSpace(item.Rarity));
            equipmentTooltipValue.text = item.BaseValue > 0 ? item.BaseValue.ToString("N0") : "—";
            equipmentTooltipValue.parent.tooltip = item.BaseValue > 0 ? $"Worth {item.BaseValue:N0} gold" : "No shop value";
            equipmentTooltipUse.text = ItemUseText(item);
            SetDisplay(equipmentTooltipUse, !string.IsNullOrEmpty(equipmentTooltipUse.text));
            equipmentTooltipStats.Clear();
            if (item.ArmourStyle != null || item.IsShield) AddEquipmentTooltipStat("Class", ItemDefinition.ClassName(item.ArmourStyle ?? "melee"));
            if (item.IsEquipment && item.RequiredSkillLevel > (item.GearRarity != GearRarity.None ? 1 : 0))
                AddEquipmentTooltipStat(item.WearStyle != null ? $"Needs {item.WearStyleName} level" : "Level", item.RequiredSkillLevel.ToString());
            if (item.SkillXpBonusPercent > 0) AddEquipmentTooltipStat("XP", $"+{item.SkillXpBonusPercent}%");
            if (tooltipNotes.TryGetValue(anchor, out var note)) { AddEquipmentTooltipStat("XP boost", note); MarkLastTooltipStatFullWidth(); }
            if (SpeedNoteFor(anchor) is { } faster) { AddEquipmentTooltipStat("Faster", faster); MarkLastTooltipStatFullWidth(); }
            if (item.ActionSpeedBonusPercent > 0) AddEquipmentTooltipStat("Faster by", $"{item.ActionSpeedBonusPercent}%");
            if (item.YieldBonusPercent > 0) AddEquipmentTooltipStat("Items", $"+{item.YieldBonusPercent}%");
            if (item.ToolTier > 0) AddEquipmentTooltipStat("Tool tier", item.ToolTier.ToString());
            if (item.BiteSeconds > 0) AddEquipmentTooltipStat("Bite every", $"{item.BiteSeconds:0.#}s");
            if (item.IsBait) AddEquipmentTooltipStat("Bait", item.BaitEffectText);
            if (item.IsAmmo) AddEquipmentTooltipStat("Ammo damage", $"+{item.AmmoDamagePercent}%");
            if (item.CombatPower > 0) AddEquipmentTooltipStat("Combat power", $"+{item.CombatPower}");
            if (item.IsCrossbow)
            {
                AddEquipmentTooltipStat("Damage per shot", $"+{(ItemDefinition.CrossbowDamageMultiplier - 1f) * 100f:0}%");
                AddEquipmentTooltipStat("Time between shots", $"+{(ItemDefinition.CrossbowIntervalMultiplier - 1f) * 100f:0}%");
            }
            if (item.IsGreatsword())
            {
                AddEquipmentTooltipStat("Damage per blow", $"+{(ClassBalance.GreatswordDamage - 1f) * 100f:0}%");
                AddEquipmentTooltipStat("Time between blows", $"+{(ClassBalance.GreatswordInterval - 1f) * 100f:0}%");
            }
            if (item.IsTwoHanded()) AddEquipmentTooltipStat("Hands", "Both");
            if (item.IsWand())
            {
                AddEquipmentTooltipStat("Damage per spell", $"−{(1f - MageWeapons.WandDamage) * 100f:0}%");
                AddEquipmentTooltipStat("Time between spells", $"−{(1f - MageWeapons.WandInterval) * 100f:0}%");
            }
            if (item.AutoPotionThresholdBonus > 0) AddEquipmentTooltipStat("Auto-potion threshold", $"+{item.AutoPotionThresholdBonus} percentage points");
            if (item.CombatGuard > 0) AddEquipmentTooltipStat("Defense", $"+{item.CombatGuard}");
            if (ClassDefence.BlockOf(item) is > 0 and var block) AddEquipmentTooltipStat("Chance to block a hit", $"+{block}%");
            if (ClassDefence.EvasionOf(item) is > 0 and var evasion) AddEquipmentTooltipStat("Chance to dodge a hit", $"+{evasion}%");
            if (ClassDefence.BarrierOf(item) is > 0 and var barrier) AddEquipmentTooltipStat("Magic barrier", $"+{barrier}% of health");
            AddGearTooltip(item);
            var armourSet = SmithingArmourSet.ForPiece(item.Id);
            if (armourSet != null)
            {
                int worn = armourSet.CountWorn(equipment);
                AddEquipmentTooltipStat($"{armourSet.Name} set", $"{worn}/4 equipped");
                AddEquipmentTooltipStat(worn == 4 ? "Active bonus" : "Full set bonus", armourSet.Effect);
            }
            if (item.HealingAmount > 0) AddEquipmentTooltipStat("Healing", $"{item.HealingAmount} HP");
            if (item.HasSkillBuff)
            {
                string buffSkill = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                string parts = item.SkillBuffXpPercent > 0 ? $"+{item.SkillBuffXpPercent}% XP" : "";
                if (item.SkillBuffActionSpeedPercent > 0)
                    parts += (parts.Length > 0 ? " · " : "") + $"{item.SkillBuffActionSpeedPercent}% faster";
                AddEquipmentTooltipStat($"{buffSkill} buff", $"{parts} · {item.SkillBuffDurationSeconds / 60} min");
            }
            var dungeon = database?.DungeonForChest(item.Id);
            if (dungeon != null)
            {
                AddEquipmentTooltipStat("From", dungeon.DisplayName);
                AddEquipmentTooltipStat("Open in bank", "One reward");
                MarkLastTooltipStatFullWidth();
                foreach (var drop in dungeon.ChestDrops)
                {
                    string amount = drop.MinimumQuantity == drop.MaximumQuantity
                        ? $"×{drop.MinimumQuantity}" : $"×{drop.MinimumQuantity}–{drop.MaximumQuantity}";
                    AddEquipmentTooltipStat($"{drop.Item.DisplayName}  {amount}", $"{drop.ChancePercent}%", drop.Item.Icon);
                }
                AddGearChances(GearFinds.ChestOf(dungeon, currentSession?.FightLevel ?? 1), null);
            }
            else if (item.IsChest)
            {
                AddEquipmentTooltipStat("Open in bank", item.ChestRolls > 1 ? $"{item.ChestRolls} finds, each rolled" : "One find");
                MarkLastTooltipStatFullWidth();
                foreach (var drop in item.ChestLoot.Where(d => d.item != null).OrderByDescending(d => d.chancePercent))
                {
                    string amount = drop.minimum == drop.maximum ? $"×{drop.minimum}" : $"×{drop.minimum}–{drop.maximum}";
                    AddEquipmentTooltipStat($"{drop.item.DisplayName}  {amount}", $"{drop.chancePercent:0.#}%", drop.item.Icon);
                }
                if (GearFinds.WorkFindOf(item.Id) is { } workFind) AddGearChances(GearFinds.Opening, workFind);
            }

            // A chest's list of finds is laid out wider, in two columns.
            equipmentTooltip.EnableInClassList("equipment-tooltip--chest", dungeon != null || item.IsChest);
            equipmentTooltipDetails.Clear();
            // The chest rows already show the dungeon and every possible result.
            SetDisplay(equipmentTooltipDetails, dungeon == null);
            SetDisplay(equipmentTooltipValue.parent, dungeon == null || item.BaseValue > 0);
            if (dungeon == null)
            {
                foreach (var section in ItemCatalog.GetVisualProvenance(item, database, currentSession?.Quests))
                {
                    // A chest's contents are already listed above, with their odds.
                    if ((item.IsChest || item.GearRarity != GearRarity.None) && section.Title == "Used in") continue; // special gear says it above
                    var group = new VisualElement();
                    group.AddToClassList("equipment-tooltip__section");
                    var heading = new Label(section.Title);
                    heading.AddToClassList("equipment-tooltip__section-title");
                    var entries = new VisualElement();
                    entries.AddToClassList("equipment-tooltip__section-icons");
                    group.Add(heading);
                    if (section.Entries.Count == 0)
                    {
                        var empty = new Label(section.EmptyText);
                        empty.AddToClassList("equipment-tooltip__section-empty");
                        entries.Add(empty);
                    }
                    else
                    {
                        // Every entry is a skill (or Combat / Shop), shown with its name.
                        foreach (var entry in section.Entries)
                            AddEquipmentTooltipProvenanceChip(entries, entry, named: true);
                    }
                    group.Add(entries);
                    equipmentTooltipDetails.Add(group);
                }
            }
            IgnoreTooltipPicking(equipmentTooltip);
            equipmentTooltip.style.display = DisplayStyle.Flex;
            equipmentTooltip.BringToFront();
            equipmentTooltip.schedule.Execute(PositionEquipmentTooltip).StartingIn(0);
        }

        /// <summary>The item's own words, as they read at this point of the story.</summary>
        private string StoryText(ItemDefinition item) => LaterTexts.Or(item.Id, item.Description, currentSession?.Quests);

        // What an item is for: its own description, then a plain line on how it's used.
        private string ItemUseText(ItemDefinition item)
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Description)) lines.Add(StoryText(item).Trim());
            string skill = database?.Get(item.EquipmentSkillId)?.DisplayName ?? item.EquipmentSkillId;
            if (item.IsFishingRod)
                lines.Add("Fishing rod: equip it in Fishing to fish every spot that needs this rod or an older one.");
            else if (item.IsBait)
                lines.Add("Bait: put it on the hook in Fishing. One is used each cast.");
            else if (item.IsAmmo)
                lines.Add($"Ammo: put it in the Ammo slot of a Ranger. {(item.IsBoltAmmo ? "Crossbows" : "Bows")} fire it for {item.AmmoDamagePercent}% more damage. You pick most of it up again, so one lasts {CombatManager.ShotsPerAmmo} shots. Without it the weapon still shoots at normal strength.");
            else if (MageWeapons.LongText(item) is { Length: > 0 } mage)
                lines.Add(mage);
            else if (item.IsCrossbow)
                lines.Add($"Crossbow: equip it in {skill}. Slower than a bow, but each shot hits harder.");
            else if (item.IsForAnySkill)
                lines.Add($"{WornAs(item)} to wear in any skill.");
            else if (item.IsEquipment && item.ToolTier > 0)
                lines.Add($"Tool: equip it in {skill} to gather tier {item.ToolTier} and lower.");
            else if (item.IsEquipment)
                lines.Add(item.EquipmentSkillId == "combat" ? $"{WornAs(item)} to wear in fights." : $"{WornAs(item)} for {skill}.");
            if (item.HealingAmount > 0) lines.Add($"Food: eaten in combat, heals {item.HealingAmount} HP.");
            if (BrewCatalog.Of(item.Id) is { } brew) lines.Add($"Drink it from the bank: {brew.Line}");
            if (item.HasSkillBuff)
                lines.Add($"Use it for {WithArticle(database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId)} boost.");
            var dungeon = database?.DungeonForChest(item.Id);
            if (dungeon != null) lines.Add(RareMomentWords.DungeonChestText(dungeon));
            if (item.IsChest && item.Description.IndexOf("bank", StringComparison.OrdinalIgnoreCase) < 0) lines.Add("Open it in the bank.");
            bool isMaterial = database != null && database.Skills.Where(s => s != null).Any(s =>
                s.Actions.Any(a => a != null && a.Ingredients.Any(i => i.Accepts(item))) ||
                s.Crops.Any(c => c != null && c.SeedItem == item));
            if (!isMaterial && !item.IsChest && dungeon == null && (lines.Count == 0 || (lines.Count == 1 && !string.IsNullOrWhiteSpace(item.Description))))
                lines.Add(item.BaseValue > 0 ? $"Sell it at the bank for {item.BaseValue:N0} gold." : "A keepsake: it has no use yet.");
            return string.Join("\n", lines);
        }

        // "Helmet", "Ring", "Sword" for a fighter's tool, "Tool" for everyone else's.
        private static string WornAs(ItemDefinition item) =>
            ItemDefinition.IsRingSlot(item.EquipmentSlot) ? "Ring"
            : item.EquipmentSlot == EquipmentSlot.Tool && RaidFighter.Styles.Contains(item.EquipmentSkillId) ? "Weapon" : PickerSlotName(item.EquipmentSlot);

        // "Open in bank" sits on its own line above a chest's finds.
        private void MarkLastTooltipStatFullWidth()
        {
            if (equipmentTooltipStats.childCount > 0)
                equipmentTooltipStats[equipmentTooltipStats.childCount - 1].AddToClassList("equipment-tooltip__stat--full");
        }

        private void AddEquipmentTooltipStat(string label, string value, Texture2D rewardIcon = null)
        {
            var row = new VisualElement();
            row.AddToClassList("equipment-tooltip__stat");
            if (rewardIcon != null)
            {
                row.AddToClassList("equipment-tooltip__stat--drop");
                var icon = new Image { image = rewardIcon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("equipment-tooltip__drop-icon");
                row.Add(icon);
            }
            var name = new Label(label);
            name.AddToClassList("equipment-tooltip__stat-name");
            var amount = new Label(value);
            amount.AddToClassList("equipment-tooltip__stat-value");
            row.Add(name);
            row.Add(amount);
            equipmentTooltipStats.Add(row);
        }

        private static void AddEquipmentTooltipProvenanceChip(VisualElement container, ItemProvenanceVisual entry, bool named = false)
        {
            var chip = new VisualElement { tooltip = BuildProvenanceTooltip(entry) };
            chip.AddToClassList("equipment-tooltip__source-chip");
            chip.EnableInClassList("equipment-tooltip__source-chip--named", named);
            if (entry.Icon != null)
            {
                var icon = new Image { image = SmallPicture.Of(entry.Icon), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("equipment-tooltip__source-icon");
                chip.Add(icon);
            }
            else
            {
                string glyph = entry.Name.IndexOf("shop", StringComparison.OrdinalIgnoreCase) >= 0 ? "G" :
                    entry.Name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) >= 0 ? "C" : entry.Name.Substring(0, 1).ToUpperInvariant();
                var fallback = new Label(glyph) { pickingMode = PickingMode.Ignore };
                fallback.AddToClassList("equipment-tooltip__source-fallback");
                chip.Add(fallback);
            }
            if (named)
            {
                var label = new Label(entry.Name) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("equipment-tooltip__source-name");
                chip.Add(label);
            }
            container.Add(chip);
        }

        private static string BuildProvenanceTooltip(ItemProvenanceVisual entry)
        {
            if (entry == null) return string.Empty;
            var details = entry.Details.Where(detail => !string.IsNullOrWhiteSpace(detail));
            string joined = string.Join("\n", details);
            return string.IsNullOrWhiteSpace(joined) ? entry.Name : $"{entry.Name}\n{joined}";
        }

        private void PositionEquipmentTooltip()
        {
            if (equipmentTooltip?.style.display != DisplayStyle.Flex || equipmentTooltipAnchor == null) return;
            var anchorPosition = equipmentTooltipHost.WorldToLocal(equipmentTooltipAnchor.worldBound.position);
            float width = Mathf.Max(280, equipmentTooltip.resolvedStyle.width);
            float height = Mathf.Max(100, equipmentTooltip.resolvedStyle.height);
            float hostWidth = equipmentTooltipHost.contentRect.width;
            float hostHeight = equipmentTooltipHost.contentRect.height;
            if (!float.IsFinite(width) || !float.IsFinite(height)) return;
            if (equipmentTooltipAnchor.ClassListContains(CursorTooltipAnchor))
            {
                // Beside the mouse. Which side it opens on comes from where the mouse is, never from the
                // tooltip's own height: placing it by its height let a resize move it, and the move resize
                // it, in an endless layout loop that froze the game.
                var pointer = equipmentTooltipHost.WorldToLocal(tooltipPointer);
                float x = pointer.x + 18;
                if (x + width > hostWidth - 8) x = pointer.x - width - 18;
                var st = equipmentTooltip.style;
                var leftCursor = st.left;
                SetIfMoved(ref leftCursor, Mathf.Round(Mathf.Clamp(x, 8, Mathf.Max(8, hostWidth - width - 8))), v => st.left = v);
                if (pointer.y > hostHeight * 0.5f)
                {
                    // Lower half: grows upward from just above the mouse.
                    if (st.top.keyword != StyleKeyword.Auto) st.top = StyleKeyword.Auto;
                    var bottom = st.bottom;
                    SetIfMoved(ref bottom, Mathf.Round(hostHeight - pointer.y + 10), v => st.bottom = v);
                    var maxHeight = st.maxHeight;
                    SetIfMoved(ref maxHeight, Mathf.Round(Mathf.Max(120, pointer.y - 18)), v => st.maxHeight = v);
                }
                else
                {
                    if (st.bottom.keyword != StyleKeyword.Auto) st.bottom = StyleKeyword.Auto;
                    var topNow = st.top;
                    SetIfMoved(ref topNow, Mathf.Round(pointer.y + 16), v => st.top = v);
                    var maxHeight = st.maxHeight;
                    SetIfMoved(ref maxHeight, Mathf.Round(Mathf.Max(120, hostHeight - pointer.y - 24)), v => st.maxHeight = v);
                }
                return;
            }
            // Other tooltips are placed by their top edge, with the stylesheet's height limit.
            if (equipmentTooltip.style.bottom.keyword != StyleKeyword.Auto) equipmentTooltip.style.bottom = StyleKeyword.Auto;
            if (equipmentTooltip.style.maxHeight.keyword != StyleKeyword.Null) equipmentTooltip.style.maxHeight = StyleKeyword.Null;
            float left = anchorPosition.x + equipmentTooltipAnchor.worldBound.width + 10;
            if (left + width > hostWidth - 8) left = anchorPosition.x - width - 10;
            float top = anchorPosition.y;
            if (left < 8)
            {
                // A wide action or bank footer leaves room above or below instead.
                left = anchorPosition.x;
                top = anchorPosition.y >= height + 12 ? anchorPosition.y - height - 5
                    : anchorPosition.y + equipmentTooltipAnchor.worldBound.height + 5;
            }
            if (top + height > hostHeight - 8) top = hostHeight - height - 8;
            var style = equipmentTooltip.style;
            var leftNow = style.left;
            SetIfMoved(ref leftNow, Mathf.Round(Mathf.Clamp(left, 8, Mathf.Max(8, hostWidth - width - 8))), v => style.left = v);
            var topNow2 = style.top;
            SetIfMoved(ref topNow2, Mathf.Round(Mathf.Clamp(top, 8, Mathf.Max(8, hostHeight - height - 8))), v => style.top = v);
        }

        // Closes the tooltip if it belongs to this item (moving straight onto another item has already
        // switched it to that one, which stays up).
        private void HideTooltipFor(VisualElement anchor)
        {
            if (equipmentTooltipAnchor == anchor) HideEquipmentTooltip();
        }

        // Newly generated stat rows and source chips can intercept hits independently of their parent.
        private static void IgnoreTooltipPicking(VisualElement node)
        {
            node.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < node.hierarchy.childCount; i++) IgnoreTooltipPicking(node.hierarchy[i]);
        }

        private void HideEquipmentTooltip()
        {
            if (equipmentTooltip != null) equipmentTooltip.style.display = DisplayStyle.None;
            equipmentTooltipAnchor = null;
        }

        private void ShowSkillEquipmentTooltip(EquipmentSlot slot, VisualElement anchor)
        {
            if (selected == null || equipment == null || database == null)
            {
                HideEquipmentTooltip();
                return;
            }
            ShowEquipmentTooltip(database.FindItem(equipment.GetItemId(selected.Id, slot)), anchor);
        }

        private void ToggleEquipmentDrawer()
        {
            if (selected == null || equipmentDrawer == null) return;
            bool open = equipmentDrawer.style.display != DisplayStyle.Flex;
            equipmentDrawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open)
            {
                CloseSkillEquipmentPicker();
                hoveredSlot = null;
                HideEquipmentTooltip();
            }
            // Beside the recipe panel, not on top of it, so Create and the ingredients stay visible.
            bool recipePanelShown = craftingPanels != null && craftingPanels.resolvedStyle.display != DisplayStyle.None;
            equipmentDrawer.style.right = recipePanelShown ? 330 : 0;
            if (open) equipmentDrawer.BringToFront();   // draw over the skill header and action cards
            equipmentToggle.text = open ? "Hide" : "Equipment";
        }

        private void BuildEquipment()
        {
            equipmentList.Clear();
            equipmentCards.Clear();
            hoveredSlot = null;
            var doll = new VisualElement();
            doll.AddToClassList("equipment-doll");
            foreach (var row in selected?.Id == "fishing" ? FishingEquipmentLayout : EquipmentLayout)
            {
                var line = new VisualElement();
                line.AddToClassList("equipment-doll__row");
                foreach (var cell in row)
                {
                    if (cell is not EquipmentSlot slot)
                    {
                        var gap = new VisualElement();
                        gap.AddToClassList("equipment-doll__gap");
                        line.Add(gap);
                        continue;
                    }
                    var button = new Button(() => OpenSkillEquipmentPicker(slot));
                    button.AddToClassList("equipment-doll__slot");
                    var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("equipment-doll__icon");
                    button.Add(icon);
                    var card = new EquipmentCard { Button = button, Icon = icon };
                    button.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        hoveredSlot = slot;
                        equipmentInfo.text = card.Info;
                        ShowSkillEquipmentTooltip(slot, button);
                    });
                    button.RegisterCallback<PointerLeaveEvent>(_ =>
                    {
                        hoveredSlot = null;
                        equipmentInfo.text = EquipmentHint;
                        HideTooltipFor(button);
                    });
                    line.Add(button);
                    equipmentCards[slot] = card;
                }
                doll.Add(line);
            }
            equipmentList.Add(doll);
            equipmentInfo = new Label(EquipmentHint);
            equipmentInfo.AddToClassList("equipment-doll__info");
            equipmentList.Add(equipmentInfo);
        }

        private const string EquipmentHint = "Click a slot to choose gear from your bank.";

        private void OpenSkillEquipmentPicker(EquipmentSlot slot)
        {
            if (selected == null || database == null || inventory == null || IsCombatSkill(selected.Id)
                || skillEquipmentModal == null) return;
            HideEquipmentTooltip();
            skillEquipmentPickerSlot = slot;
            skillEquipmentTitle.text = $"{selected.DisplayName} {PickerSlotName(slot)}";
            if (skillEquipmentSearch != null) skillEquipmentSearch.value = string.Empty;
            skillEquipmentModal.style.display = DisplayStyle.Flex;
            skillEquipmentModal.BringToFront();
            RefreshSkillEquipmentPicker();
        }

        private void RefreshSkillEquipmentPicker()
        {
            if (skillEquipmentModal?.style.display != DisplayStyle.Flex || selected == null || database == null
                || inventory == null || skillEquipmentPickerSlot is not EquipmentSlot slot
                || skillEquipmentPickerItems == null) return;

            skillEquipmentPickerDirty = false;
            skillEquipmentPickerItems.Clear();
            var candidates = new List<(ItemDefinition Item, long Count)>();
            foreach (var entry in inventory.All)
            {
                if (entry.Value <= 0) continue;
                var item = database.FindItem(entry.Key);
                if (item != null && item.Fits(selected.Id, slot)) candidates.Add((item, entry.Value));
            }
            candidates.Sort((a, b) =>
            {
                int rarityOrder = b.Item.GearRarity.CompareTo(a.Item.GearRarity); // the best finds on top
                if (rarityOrder != 0) return rarityOrder;
                int levelOrder = a.Item.RequiredSkillLevel.CompareTo(b.Item.RequiredSkillLevel);
                return levelOrder != 0 ? levelOrder : string.Compare(a.Item.DisplayName, b.Item.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            string equippedNow = equipment?.GetItemId(selected.Id, slot);
            var worn = !string.IsNullOrEmpty(equippedNow) ? database.FindItem(equippedNow) : null;
            skillEquipmentCaption.text = worn != null
                ? $"You wear {worn.DisplayName} ({BonusText(worn)}). Each choice shows what changes."
                : "You wear nothing here. Click a piece to put it on.";
            if (candidates.Count == 0)
            {
                var none = new Label(EquipmentCompare.EmptyText(PickerSlotName(slot), false, null));
                none.AddToClassList("skill-equipment-empty");
                skillEquipmentPickerItems.Add(none);
            }
            string query = skillEquipmentSearch?.value?.Trim() ?? string.Empty;
            int level = playerSkills.GetLevel(selected.Id);
            int shown = 0;
            foreach (var candidate in candidates)
            {
                var item = candidate.Item;
                if (!string.IsNullOrEmpty(query) && item.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown++;
                var choice = new Button(() => EquipFromSkillEquipmentPicker(item));
                choice.AddToClassList("skill-equipment-choice");
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("skill-equipment-choice__icon");
                var details = new VisualElement();
                details.AddToClassList("skill-equipment-choice__details");
                var name = new Label(item.DisplayName);
                name.AddToClassList("skill-equipment-choice__name");
                GearLook.Mark(choice, item);
                // The level is only worth a word while it is missing.
                string requirement = item.RequiredSkillLevel > level ? $"Needs {selected.DisplayName} level {item.RequiredSkillLevel} · "
                    : item.GearRarity != GearRarity.None ? item.Rarity + " · " : "";
                var info = new Label(requirement + BonusText(item));
                info.AddToClassList("skill-equipment-choice__info");
                var change = new Label(item == worn ? "Worn now" : GearLook.Difference(worn, item));
                change.AddToClassList("skill-equipment-choice__change");
                if (item != worn && GearLook.IsUpgrade(worn, item)) change.AddToClassList("skill-equipment-choice__change--up");
                details.Add(name);
                details.Add(info);
                details.Add(change);
                var count = new Label($"×{candidate.Count}");
                count.AddToClassList("skill-equipment-choice__count");
                choice.Add(icon);
                choice.Add(details);
                choice.Add(count);
                RegisterItemTooltip(choice, item);
                choice.tooltip = item.RequiredSkillLevel > level
                    ? $"Needs {selected.DisplayName} level {item.RequiredSkillLevel}"
                    : $"Equip {item.DisplayName}";
                choice.SetEnabled(item.RequiredSkillLevel <= level);
                skillEquipmentPickerItems.Add(choice);
            }

            if (skillEquipmentCount != null)
                skillEquipmentCount.text = $"{shown} {(shown == 1 ? "item" : "items")} in bank";
            string equippedId = equipment?.GetItemId(selected.Id, slot);
            if (skillEquipmentUnequip != null) Allow(skillEquipmentUnequip, string.IsNullOrEmpty(equippedId) ? "Nothing is equipped here." : null);
        }

        private void EquipFromSkillEquipmentPicker(ItemDefinition item)
        {
            if (selected == null || item == null || skillEquipmentPickerSlot is not EquipmentSlot slot
                || inventory == null || equipment == null || database == null) return;
            int level = playerSkills.GetLevel(selected.Id);
            if (!item.Fits(selected.Id, slot) || inventory.Count(item.Id) < 1)
            {
                skillEquipmentCaption.text = "That item is no longer available in your bank.";
                RefreshSkillEquipmentPicker();
                return;
            }
            if (!equipment.TryEquip(selected.Id, slot, item, inventory, level))
            {
                skillEquipmentCaption.text = item.RequiredSkillLevel > level
                    ? $"Needs {selected.DisplayName} level {item.RequiredSkillLevel}."
                    : "Your bank is full; make room before swapping this gear.";
                return;
            }
            ShowNotice($"{item.DisplayName} equipped for {selected.DisplayName}");
            CloseSkillEquipmentPicker();
        }

        private void UnequipFromSkillEquipmentPicker()
        {
            if (selected == null || skillEquipmentPickerSlot is not EquipmentSlot slot || equipment == null || inventory == null) return;
            if (!equipment.Unequip(selected.Id, slot, inventory))
            {
                skillEquipmentCaption.text = "Your bank is full; make room before unequipping this gear.";
                return;
            }
            ShowNotice($"{selected.DisplayName} {PickerSlotName(slot)} unequipped");
            CloseSkillEquipmentPicker();
        }

        private void CloseSkillEquipmentPicker()
        {
            if (skillEquipmentModal != null) skillEquipmentModal.style.display = DisplayStyle.None;
            skillEquipmentPickerSlot = null;
            skillEquipmentPickerDirty = false;
        }

        private void OnSkillEquipmentModalPointerDown(PointerDownEvent evt)
        {
            if (evt.target == skillEquipmentModal) CloseSkillEquipmentPicker();
        }

        private void RefreshEquipment()
        {
            if (selected == null || equipment == null || database == null || equipmentCards.Count == 0) return;
            foreach (var (slot, card) in equipmentCards)
            {
                string currentId = equipment.GetItemId(selected.Id, slot);
                var current = database.FindItem(currentId);
                ItemDefinition preview = null;
                foreach (var item in selected.EquipmentItems)
                    if (item != null && item.EquipmentSlot == slot) { preview = item; break; }
                card.Icon.image = current != null ? current.Icon : EquipmentSlotIcons.For(slot);
                card.Button.EnableInClassList("equipment-doll__slot--filled", current != null);
                GearLook.Mark(card.Button, current);
                card.Info = current != null && current.IsBait
                    ? $"Bait: {current.DisplayName} · {inventory.Count(current.Id):N0} left (one per cast)\n{BonusText(current)}"
                    : current != null
                    ? $"{SlotName(slot)}: {current.DisplayName}\n{BonusText(current)}"
                    : preview != null
                        ? $"{SlotName(slot)}: empty\nSet piece: {preview.DisplayName} · requires level {preview.RequiredSkillLevel}"
                        : slot == EquipmentSlot.Bait
                            ? "Bait: none (optional)\nCook bait in Cooking (Bait tab) from worms and raw meat"
                            : $"{SlotName(slot)}: empty\nFind or craft gear for this slot";
                card.Button.tooltip = current != null ? $"{current.DisplayName} · click to choose gear or unequip" : $"{SlotName(slot)} · click to choose gear from your bank";
            }
            if (equipmentInfo != null)
                equipmentInfo.text = hoveredSlot is { } shown && equipmentCards.TryGetValue(shown, out var hovered) ? hovered.Info : EquipmentHint;
            if (hoveredSlot is { } tooltipSlot && equipmentCards.TryGetValue(tooltipSlot, out var tooltipCard))
            {
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) HideEquipmentTooltip();
                else ShowSkillEquipmentTooltip(tooltipSlot, tooltipCard.Button);
            }
            int xp = equipment.SkillXpBonusPercent(selected.Id, database);
            int speed = equipment.ActionSpeedBonusPercent(selected.Id, database);
            int yield = equipment.YieldBonusPercent(selected.Id, database);
            RefreshWornSets();
            var worn = new List<string>();
            if (xp > 0) worn.Add($"+{xp}% XP");
            if (speed > 0) worn.Add($"{speed}% faster");
            if (yield > 0) worn.Add($"{yield}% more items");
            equipmentBonuses.text = worn.Count == 0 ? $"Only for {selected.DisplayName}. Rings fit every skill." : $"Your gear gives  {string.Join("  ·  ", worn)}";
        }

        private void OnEquipmentChanged(string skillId)
        {
            if (selected != null && selected.Id == skillId)
            {
                RefreshEquipment();
                QueueForecastRefresh();
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) skillEquipmentPickerDirty = true;
            }
            combatPanel?.Refresh();
            RefreshCards();
            RefreshCraftingPanels();
        }

        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2", EquipmentSlot.Book => "Spell book",
            _ => slot.ToString(),
        };
        private static string PickerSlotName(EquipmentSlot slot) => ItemDefinition.IsRingSlot(slot) ? "Ring" : SlotName(slot);
        private static string BonusText(ItemDefinition item)
        {
            if (item.IsBait) return item.BaitEffectText;
            if (item.GearRarity != GearRarity.None) return GearLook.Effects(item);
            // Only what the piece really gives, in the words used everywhere else.
            var gives = new List<string>();
            if (GearLook.Effects(item) is { Length: > 0 } effects) gives.Add(effects);
            if (item.CombatPower > 0) gives.Add($"+{item.CombatPower} combat power");
            if (item.CombatGuard > 0) gives.Add($"+{item.CombatGuard} defense");
            if (ClassDefence.TextOf(item) is { Length: > 0 } own) gives.Add(own);
            return gives.Count == 0 ? "no bonus" : string.Join(" · ", gives);
        }
    }
}
