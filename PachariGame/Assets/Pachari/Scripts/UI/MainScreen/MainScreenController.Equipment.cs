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
        private ItemHover itemHover;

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
            // The foot is the same on every card: how many there are at the left, what one sells for at the right.
            cardFoot = Div("equipment-tooltip__foot");
            cardCount = Words("", "equipment-tooltip__count");
            cardCount.name = "card-count";
            cardFoot.Add(cardCount);
            cardFoot.Add(value);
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
            equipmentTooltip.Add(cardFoot);
            equipmentTooltip.style.position = Position.Absolute;
            equipmentTooltip.style.display = DisplayStyle.None;
            // It always stands in the corner and is moved with translate, which never asks for a new layout. Moving it by its left
            // and top edge during the layout pass once made an endless loop that froze the game; waiting for the next frame
            // instead showed it for one frame in the wrong place.
            equipmentTooltip.style.left = equipmentTooltip.style.top = 0f;
            equipmentTooltip.RegisterCallback<GeometryChangedEvent>(evt => { if (evt.newRect.size != evt.oldRect.size) PositionEquipmentTooltip(); });
            root.Add(equipmentTooltip);
            root.RegisterCallback<GeometryChangedEvent>(_ => { LimitTooltipHeight(); PositionEquipmentTooltip(); });
            itemHover = new ItemHover(root, ShowEquipmentTooltip, CloseEquipmentTooltip, PositionEquipmentTooltip, () => pad?.Active == true);
        }

        // Anchors with this class get the card beside the mouse, following it.
        private const string CursorTooltipAnchor = "item-tooltip-anchor--cursor";
        private Label equipmentTooltipUse;
        private bool tooltipLeftOfMouse;

        /// <summary>The item card that sits by the mouse (used by the fishing catch table).</summary>
        private void RegisterCursorItemTooltip(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            element.AddToClassList(CursorTooltipAnchor);
            RegisterItemTooltip(element, item);
        }

        private void RegisterItemTooltip(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            RegisterItemTooltip(element, () => item);
        }

        /// <summary>For a spot whose item changes (a picker, a selected recipe): asked while the mouse is on it;
        /// null shows nothing.</summary>
        private void RegisterItemTooltip(VisualElement element, System.Func<ItemDefinition> itemNow)
        {
            ItemHover.Mark(element, itemNow);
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

        private IEnumerable<(string name, string value)> WorkNotesFor(VisualElement anchor)
        {
            if (tooltipNotes.TryGetValue(anchor, out var note)) yield return ("XP boost", note);
            if (SpeedNoteFor(anchor) is { } faster) yield return ("Faster", faster);
            if (bestXpMark?.parent == anchor) yield return (bestXpMark.text == BestStar ? BestStar + " Best XP" : bestXpMark.text, bestXpMark.tooltip);
            foreach (var leftOut in SquareNotes(anchor)) yield return leftOut;
        }

        // Called by ItemHover, when the mouse comes to another item.
        private void ShowEquipmentTooltip(ItemDefinition item, VisualElement anchor)
        {
            hoverBox?.Hide(); // the small box of help says less, and the two would lie over each other
            tooltipLeftOfMouse = false;
            RefreshTooltipMore(anchor);
            GearPicture.Show(equipmentTooltipIcon, ItemImage(item));
            equipmentTooltipName.text = item.DisplayName;
            equipmentTooltipRarity.text = KindLine(item);
            GearLook.Mark(equipmentTooltip, item);
            equipmentTooltip.EnableInClassList("equipment-tooltip--gear", item.GearRarity != GearRarity.None);
            SetDisplay(equipmentTooltipRarity, equipmentTooltipRarity.text.Length > 0);
            equipmentTooltipValue.text = item.BaseValue > 0 ? SellsFor(item, item.PricedBy).ToString("N0") + (item.PricedBy > 1 ? $" {item.PricedWords}" : "") : "Not for sale";
            equipmentTooltipValue.parent.EnableInClassList("equipment-tooltip__value--none", item.BaseValue <= 0);
            equipmentTooltipUse.text = UseWithoutKind(item);
            SetDisplay(equipmentTooltipUse, !string.IsNullOrEmpty(equipmentTooltipUse.text));
            equipmentTooltipStats.Clear();
            foreach (var fact in FactsOf(item)) AddEquipmentTooltipStat(fact);
            // What only this card can say: about the work, not about the item.
            foreach (var (name, value) in WorkNotesFor(anchor)) AddEquipmentTooltipStat(new ItemFact { Name = name, Value = value, Full = true });
            ShowCardCount(item);
            if (PlacesFor(anchor, item) is { Length: > 0 } places)
            {
                var where = Div("equipment-tooltip__stat", "equipment-tooltip__stat--places");
                where.Add(Words("Where to get it", "equipment-tooltip__stat-name"));
                where.Add(Words(places, "equipment-tooltip__stat-value"));
                equipmentTooltipStats.Add(where);
            }
            var dungeon = database?.DungeonForChest(item.Id);

            // A chest's list of finds is laid out wider, in two columns.
            equipmentTooltip.EnableInClassList("equipment-tooltip--chest", dungeon != null || item.IsChest);
            equipmentTooltipDetails.Clear();
            // The chest rows already show the dungeon and every possible result.
            SetDisplay(equipmentTooltipDetails, dungeon == null);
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
            // Nothing but where it comes from: the line under the name is then the first of that list.
            SetDisplay(equipmentTooltipStats, equipmentTooltipStats.childCount > 0);
            equipmentTooltip.EnableInClassList("equipment-tooltip--short", equipmentTooltipStats.childCount == 0 && string.IsNullOrEmpty(equipmentTooltipUse.text) && equipmentTooltipDetails.childCount > 0);
            IgnoreTooltipPicking(equipmentTooltip);
            LimitTooltipHeight();
            equipmentTooltip.style.display = DisplayStyle.Flex;
            equipmentTooltip.BringToFront();
            PositionEquipmentTooltip(); // once more when the layout knows how large it is, still before it is drawn
        }

        /// <summary>The item's own words, as they read at this point of the story.</summary>
        private string StoryText(ItemDefinition item) => LaterTexts.Or(item.Id, item.Description, currentSession?.Quests);

        /// <summary>"Rare   ·   Ring for any skill": what stands under the name, in the card and in the item's window.</summary>
        private string KindLine(ItemDefinition item) => string.Join("   ·   ", new[] { item.Rarity, KindOf(item) }.Where(f => !string.IsNullOrWhiteSpace(f)));

        // What stands under the name already is not said twice.
        private string UseWithoutKind(ItemDefinition item)
        {
            string worn = WornAs(item);
            var said = new[] { KindOf(item) + ".", $"{worn} for {WearerOf(item.EquipmentSkillId)}.", $"{worn} to wear in fights.", $"{worn} to wear in any skill." };
            return string.Join("\n", ItemUseText(item).Split('\n').Except(said));
        }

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
                lines.Add($"Ammo: put it in the Ammo slot of a Ranger. {(item.IsBoltAmmo ? "Crossbows need bolts" : "Bows need arrows")}: without any you do half the damage.{(item.AmmoDamagePercent > 0 ? $" These add {item.AmmoDamagePercent}%." : "")} Every shot takes one.");
            else if (MageWeapons.LongText(item) is { Length: > 0 } mage)
                lines.Add(mage);
            else if (item.IsCrossbow)
                lines.Add($"Crossbow: equip it as a {skill}. Slower than a bow, but each shot hits harder.");
            else if (item.IsForAnySkill)
                lines.Add($"{WornAs(item)} to wear in any skill.");
            else if (item.IsEquipment && item.ToolTier > 0)
                lines.Add($"Tool: equip it in {skill} to gather tier {item.ToolTier} and lower.");
            else if (item.IsEquipment)
                lines.Add(item.EquipmentSkillId == "combat" ? $"{WornAs(item)} to wear in fights." : $"{WornAs(item)} for {WearerOf(item.EquipmentSkillId)}.");
            if (item.HealingAmount > 0) lines.Add($"You {(item.Id.Contains("potion") ? "drink" : "eat")} it in a fight. It heals {item.HealingAmount} HP.");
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
                lines.Add(item.BaseValue > 0 ? $"Sell it at the bank for {SellsFor(item):N0} gold." : "A keepsake: it has no use yet.");
            return string.Join("\n", lines);
        }

        // "Helmet", "Ring", "Sword" for a fighter's tool, "Tool" for everyone else's.
        private static string WornAs(ItemDefinition item) =>
            ItemDefinition.IsRingSlot(item.EquipmentSlot) ? "Ring"
            : item.EquipmentSlot == EquipmentSlot.Tool && RaidFighter.Styles.Contains(item.EquipmentSkillId) ? "Weapon" : PickerSlotName(item.EquipmentSlot);

        private void AddEquipmentTooltipStat(ItemFact fact)
        {
            var row = Div("equipment-tooltip__stat");
            row.EnableInClassList("equipment-tooltip__stat--full", fact.Full);
            row.EnableInClassList("equipment-tooltip__stat--perk", fact.Perk);
            row.EnableInClassList("equipment-tooltip__stat--off", fact.Off);
            if (fact.Icon != null)
            {
                row.AddToClassList("equipment-tooltip__stat--drop");
                var icon = new Image { image = fact.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("equipment-tooltip__drop-icon");
                row.Add(icon);
            }
            row.Add(Words(fact.Name, "equipment-tooltip__stat-name"));
            row.Add(Words(fact.Value, "equipment-tooltip__stat-value"));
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

        // Never taller than the screen. It only depends on the screen, so it can start no loop.
        private void LimitTooltipHeight()
        {
            if (equipmentTooltip == null) return;
            float host = equipmentTooltipHost.contentRect.height;
            if (!float.IsFinite(host) || host <= 0) return;
            // A low screen needs its room for the words: the picture is smaller there (Comfort.uss).
            equipmentTooltip.EnableInClassList("equipment-tooltip--low", host < LowScreenLines || GameSettings.TextPercent >= 125);
            var most = new StyleLength(Mathf.Max(120f, GameSettings.TextPercent > 100 ? host - 16f : Mathf.Min(800f, host - 16f)));
            if (equipmentTooltip.style.maxHeight != most) equipmentTooltip.style.maxHeight = most;
        }

        private void PositionEquipmentTooltip()
        {
            if (equipmentTooltip?.style.display != DisplayStyle.Flex || itemHover?.Anchor == null) return;
            Vector2 size = equipmentTooltip.layout.size, host = equipmentTooltipHost.contentRect.size;
            if (!float.IsFinite(host.x) || !float.IsFinite(size.x) || size.x < 1f) return; // its size comes in a moment, with the layout
            var at = itemHover.Anchor.ClassListContains(CursorTooltipAnchor)
                ? ItemCardPlace.BesideMouse(equipmentTooltipHost.WorldToLocal(itemHover.Point), size, host, ref tooltipLeftOfMouse)
                : ItemCardPlace.Beside(equipmentTooltipHost.WorldToLocal(itemHover.Place), size, host);
            at.x = Mathf.Max(at.x, Mathf.Min(CardsBegin, host.x - size.x));
            var now = equipmentTooltip.style.translate.value;
            if (now.x.value != at.x || now.y.value != at.y) equipmentTooltip.style.translate = new Translate(at.x, at.y);
        }

        // Newly generated stat rows and source chips can intercept hits independently of their parent.
        private static void IgnoreTooltipPicking(VisualElement node)
        {
            node.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < node.hierarchy.childCount; i++) IgnoreTooltipPicking(node.hierarchy[i]);
        }

        /// <summary>For whatever opens over the page: the card is gone until the mouse moves again.</summary>
        private void HideEquipmentTooltip()
        {
            if (itemHover != null) itemHover.Close();
            else CloseEquipmentTooltip();
        }

        private void CloseEquipmentTooltip()
        {
            if (equipmentTooltip != null) equipmentTooltip.style.display = DisplayStyle.None;
            WatchCardCount(null);
        }

        // How many the player has stands in every item card and counts on while it is open. Nothing listens while no card is.
        private Label cardCount;
        private VisualElement cardFoot;
        private ItemDefinition cardCountItem;
        private GameSession cardCountOf;

        private void ShowCardCount(ItemDefinition item)
        {
            WatchCardCount(currentSession);
            cardCountItem = item;
            RefreshCardCount();
        }

        private void WatchCardCount(GameSession session)
        {
            if (cardCountOf == session) return;
            if (cardCountOf != null)
            {
                cardCountOf.Inventory.Changed -= OnCardCountChanged;
                cardCountOf.Equipment.Changed -= OnCardGearChanged;
            }
            cardCountOf = session;
            if (session == null) return;
            session.Inventory.Changed += OnCardCountChanged;
            session.Equipment.Changed += OnCardGearChanged;
        }

        private void OnCardCountChanged(string itemId, long count) { if (itemId == cardCountItem?.Id) RefreshCardCount(); }
        private void OnCardGearChanged(string skillId) => RefreshCardCount();
        private void RefreshCardCount() { cardCount.text = cardCountOf != null ? CountText(cardCountOf, cardCountItem) : ""; }

        /// <summary>What the bank holds, and the piece that is worn, which is not in it. Arrows, bait and potions stay in the bank while they are in their slot.</summary>
        internal static string CountText(GameSession session, ItemDefinition item)
        {
            long have = session.Inventory.Count(item.Id);
            bool worn = item.IsEquipment && !item.IsAmmo && !item.IsBait && session.Equipment.Wears(item.Id);
            return have == 0 ? worn ? "You wear one" : "You have none" : $"You have {have:N0}{(worn ? " and you wear one" : "")}";
        }

        private ItemDefinition WornIn(EquipmentSlot slot) =>
            selected == null || equipment == null ? null : database?.FindItem(equipment.GetItemId(selected.Id, slot));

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
            bool sidePanelShown = IsShown(craftingPanels);
            equipmentDrawer.style.right = sidePanelShown ? 330 : 0;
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
                    var card = new EquipmentCard { Button = button, Icon = icon, Look = new GearSlot(button, icon) };
                    button.RegisterCallback<PointerEnterEvent>(_ =>
                    {
                        hoveredSlot = slot;
                        equipmentInfo.text = card.Info;
                    });
                    button.RegisterCallback<PointerLeaveEvent>(_ =>
                    {
                        hoveredSlot = null;
                        equipmentInfo.text = EquipmentHint;
                    });
                    RegisterItemTooltip(button, () => WornIn(slot));
                    line.Add(button);
                    equipmentCards[slot] = card;
                }
                doll.Add(line);
            }
            equipmentList.Add(doll);
            workDoll = doll;
            doll.RegisterCallback<GeometryChangedEvent>(_ => FitWorkGear());
            equipmentInfo = new Label(EquipmentHint) { name = "equipment-info" };
            equipmentInfo.AddToClassList("equipment-doll__info");
            equipmentList.Add(equipmentInfo);
        }

        // The window has two columns: the slots at the left, the tip, the sets and the buttons beside them (Clear.uss). So all of it is seen at every size of
        // text, and nothing scrolls. It begins under the buttons of the page. Only on a page lower than those of all usual screens the slots give way, down to
        // the size they had before their pictures filled them. A phone keeps its one narrow column.
        internal const float SmallestWorkSlot = 68f;
        private const float WorkSlotGap = 6f, WorkGearTop = 64f;
        private VisualElement workDoll;
        private (float across, float letters, string told) workWordsOf;
        private float workWords;

        private void FitWorkGear()
        {
            if (equipmentDrawer?.parent is not { } page || workDoll?.panel == null || !(workDoll.layout.height > 0f)) return;
            var cells = workDoll.Children().SelectMany(row => row.Children());
            if (phoneLayout)
            {
                equipmentDrawer.style.top = equipmentDrawer.style.minHeight = equipmentList.style.top = StyleKeyword.Null;
                foreach (var cell in cells) cell.style.width = cell.style.height = StyleKeyword.Null;
                return;
            }
            float from = WorkGearTop;
            foreach (var above in new[] { equipmentToggle, skillMasteryButton, bonusButton, nextGoalButton })
                if (above != null && IsShown(above) && above.worldBound.xMax > equipmentDrawer.worldBound.xMin && above.worldBound.xMin < equipmentDrawer.worldBound.xMax)
                    from = Mathf.Max(from, page.WorldToLocal(above.worldBound.max).y + ((skillDetail as ScrollView)?.scrollOffset.y ?? 0f) + 2f);
            // The line under the slots tells about the one under the mouse: there is room for the longest, so the window keeps its size on the way over them.
            // Measured only when something else is told: that was a third of the time it takes to open the window.
            float across = equipmentList.contentRect.width;
            var measuredNow = (across, equipmentInfo.resolvedStyle.fontSize, string.Join("|", equipmentCards.Values.Select(card => card.Info)));
            if (measuredNow != workWordsOf)
            {
                workWordsOf = measuredNow;
                workWords = equipmentCards.Values.Max(card => equipmentInfo.MeasureTextSize(card.Info ?? "", across, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined).y);
            }
            float words = Mathf.Max(workWords, equipmentInfo.layout.height);
            float top = equipmentDrawer.Q(className: "equipment-drawer__header").layout.yMax + 8f, rest = words + 2f + equipmentDrawer.resolvedStyle.paddingBottom;
            int rows = workDoll.childCount;
            float size = (page.layout.height - from - top - rest) / rows - WorkSlotGap;
            size = Mathf.Floor(Mathf.Clamp(size, SmallestWorkSlot, across / 3f - WorkSlotGap) + .3f); // a width in whole pixels may miss a little
            float high = top + rows * (size + WorkSlotGap) + rest;
            if (Differs(equipmentDrawer.style.top, from)) equipmentDrawer.style.top = from;
            if (Differs(equipmentList.style.top, top)) equipmentList.style.top = top;
            if (Differs(equipmentDrawer.style.minHeight, high)) equipmentDrawer.style.minHeight = high;
            foreach (var cell in cells)
                if (Differs(cell.style.height, size)) cell.style.width = cell.style.height = size;

            static bool Differs(StyleLength now, float wanted) => now.keyword != StyleKeyword.Undefined || Mathf.Abs(now.value.value - wanted) > .5f;
        }

        private Texture2D EmptyPlace(EquipmentSlot slot, string skill, bool combat = false, bool shield = false) => !phoneLayout ? EquipmentSlotIcons.Chalk(slot, skill, combat, shield)
            : shield ? EquipmentSlotIcons.Shield : EquipmentSlotIcons.For(slot, combat);

        private const string EquipmentHint = "Click a slot to choose gear from your bank.";

        private void OpenSkillEquipmentPicker(EquipmentSlot slot)
        {
            if (selected == null || database == null || inventory == null || IsCombatSkill(selected.Id)
                || skillEquipmentModal == null) return;
            HideEquipmentTooltip();
            skillEquipmentPickerSlot = slot;
            skillEquipmentTitle.text = phoneLayout ? $"{selected.DisplayName} {PickerSlotName(slot)}" : GearPick.Title(slot);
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
            var rows = new List<KeptRows.Row>();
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
                int levelOrder = a.Item.GearLevel.CompareTo(b.Item.GearLevel);
                return levelOrder != 0 ? levelOrder : string.Compare(a.Item.DisplayName, b.Item.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            string equippedNow = equipment?.GetItemId(selected.Id, slot);
            var worn = !string.IsNullOrEmpty(equippedNow) ? database.FindItem(equippedNow) : null;
            skillEquipmentCaption.text = !phoneLayout ? "" // what is worn stands beside the choices
                : worn != null ? $"You wear {worn.DisplayName} ({BonusText(worn)}). Each choice shows what changes."
                : "You wear nothing here. Click a piece to put it on.";
            ShowWornBesideChoices(slot, worn);
            if (candidates.Count == 0)
            {
                string none = EquipmentCompare.EmptyText(PickerSlotName(slot), false, null);
                rows.Add(new KeptRows.Row("empty", none, () => (Words(none, "skill-equipment-empty"), null)));
            }
            string query = skillEquipmentSearch?.value?.Trim() ?? string.Empty;
            int level = playerSkills.GetLevel(selected.Id);
            int shown = 0;
            foreach (var candidate in candidates)
            {
                var item = candidate.Item;
                if (!string.IsNullOrEmpty(query) && item.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown++;
                skillEquipmentCounts[item.Id] = candidate.Count;
                rows.Add(new KeptRows.Row(item.Id, $"{selected.Id} {slot} {equippedNow} {level >= item.RequiredSkillLevel} {equipment?.WearsOnOtherFinger(selected.Id, slot, item.Id)}",
                    () => SkillEquipmentChoice(item, worn, slot, level)));
            }
            skillEquipmentRows.Show(skillEquipmentPickerItems, rows);
            // A search is of use from two shelves on.
            if (skillEquipmentSearch?.parent is { } tools) SetDisplay(tools, phoneLayout || candidates.Count > MostWithoutSearch);

            if (skillEquipmentCount != null)
                skillEquipmentCount.text = $"{shown} {(shown == 1 ? "item" : "items")} in bank";
            string equippedId = equipment?.GetItemId(selected.Id, slot);
            if (skillEquipmentUnequip != null) Allow(skillEquipmentUnequip, string.IsNullOrEmpty(equippedId) ? "Nothing is equipped here." : null);
        }

        private const int MostWithoutSearch = 8;

        /// <summary>What is worn stands at the left of the choices with the button that takes it off. On a phone that button stays below the list.</summary>
        private void ShowWornBesideChoices(EquipmentSlot slot, ItemDefinition worn)
        {
            var body = skillEquipmentPickerItems.parent;
            if (skillEquipmentUnequip == null || body == null) return;
            var foot = skillEquipmentModal.Q(className: "skill-equipment-modal__footer");
            skillEquipmentUnequip.text = phoneLayout ? "Unequip" : "Take it off";
            skillEquipmentUnequip.EnableInClassList("word-button", !phoneLayout);
            if (phoneLayout) { if (skillEquipmentUnequip.parent != foot) foot?.Add(skillEquipmentUnequip); return; }
            if (body.Q<GearPick>() is not { } wornNow) body.Insert(0, wornNow = new GearPick());
            wornNow.Show(worn, slot, EmptyPlace(slot, selected.Id), worn == null ? "" : BonusText(worn), skillEquipmentUnequip);
        }

        // Every change in the bank looks at the list again. The rows stay and only get new counts, so a click is never lost.
        private readonly KeptRows skillEquipmentRows = new();
        private readonly Dictionary<string, long> skillEquipmentCounts = new();

        private (VisualElement, Action) SkillEquipmentChoice(ItemDefinition item, ItemDefinition worn, EquipmentSlot slot, int level)
        {
            bool other = equipment?.WearsOnOtherFinger(selected.Id, slot, item.Id) == true;
            var choice = new Button(() => EquipFromSkillEquipmentPicker(item));
            choice.AddToClassList("skill-equipment-choice");
            var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            GearPicture.ShowSmall(icon, item.Icon);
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
            var change = new Label(other ? GearLook.SameRingText : item == worn ? "Worn now" : GearLook.Difference(worn, item));
            change.AddToClassList("skill-equipment-choice__change");
            if (!other && item != worn && GearLook.IsUpgrade(worn, item)) change.AddToClassList("skill-equipment-choice__change--up");
            details.Add(name);
            details.Add(info);
            details.Add(phoneLayout ? change : GearPick.InLines(change));
            if (item.RequiredSkillLevel > level) details.Add(GearPick.Needs($"{(phoneLayout ? "Needs" : "Requires")} {selected.DisplayName} level {item.RequiredSkillLevel}"));
            var count = new Label();
            count.AddToClassList("skill-equipment-choice__count");
            choice.Add(icon);
            choice.Add(details);
            choice.Add(count);
            RegisterItemTooltip(choice, item);
            choice.tooltip = item.RequiredSkillLevel > level
                ? $"{(phoneLayout ? "Needs" : "Requires")} {selected.DisplayName} level {item.RequiredSkillLevel}"
                : other ? GearLook.SameRingText : $"Equip {item.DisplayName}";
            choice.SetEnabled(!other && item.RequiredSkillLevel <= level);
            return (choice, () =>
            {
                count.text = $"×{skillEquipmentCounts[item.Id]}";
                count.EnableInClassList("gear-pick__one", skillEquipmentCounts[item.Id] == 1);
            });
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
                    : equipment.WearsOnOtherFinger(selected.Id, slot, item.Id) ? GearLook.SameRingText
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
            var wornNow = equipmentCards.Keys.Select(WornIn).ToList();
            foreach (var (slot, card) in equipmentCards)
            {
                string currentId = equipment.GetItemId(selected.Id, slot);
                var current = database.FindItem(currentId);
                ItemDefinition preview = null;
                foreach (var item in selected.EquipmentItems)
                    if (item != null && item.EquipmentSlot == slot) { preview = item; break; }
                GearPicture.Show(card.Icon, current != null ? current.Icon : EmptyPlace(slot, selected.Id), GearEffects.LivesWorn(current, wornNow));
                card.Button.EnableInClassList("equipment-doll__slot--filled", current != null);
                GearLook.Mark(card.Button, current);
                card.Look.Say(current != null ? CombatPanel.SlotWord(current.DisplayName) : PickerSlotName(slot), empty: current == null,
                    left: current != null && current.IsBait ? inventory.Count(current.Id) : null);
                card.Info = current != null && current.IsBait
                    ? $"Bait: {current.DisplayName} · {inventory.Count(current.Id):N0} left (one per cast)\n{BonusText(current)}"
                    : current != null
                    ? $"{SlotName(slot)}: {current.DisplayName}\n{BonusText(current)}"
                    : preview != null
                        ? $"{SlotName(slot)}: empty\nSet piece: {preview.DisplayName} · requires {(phoneLayout ? "" : database.Get(preview.EquipmentSkillId) is { } wearer ? wearer.DisplayName + " " : "")}level {preview.RequiredSkillLevel}"
                        : slot == EquipmentSlot.Bait
                            ? "Bait: none (optional)\nCook bait in Cooking (Bait tab) from worms and raw meat"
                            : $"{SlotName(slot)}: empty\nFind or craft gear for this slot";
                card.Button.tooltip = current != null ? $"{current.DisplayName} · click to choose gear or unequip" : $"{SlotName(slot)} · click to choose gear from your bank";
            }
            if (equipmentInfo != null)
                equipmentInfo.text = hoveredSlot is { } shown && equipmentCards.TryGetValue(shown, out var hovered) ? hovered.Info : EquipmentHint;
            int xp = equipment.SkillXpBonusPercent(selected.Id, database);
            int speed = equipment.ActionSpeedBonusPercent(selected.Id, database);
            int yield = equipment.YieldBonusPercent(selected.Id, database);
            RefreshWornSets();
            var worn = new List<string>();
            if (xp > 0) worn.Add($"+{xp}% XP");
            if (speed > 0) worn.Add(selected.Id == Cauldrons.SkillId ? $"your own brewing {speed}% faster" : $"{speed}% faster");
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
