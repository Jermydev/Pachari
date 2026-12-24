using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The item window: where an item comes from and what it is used for, every line with the page it happens on. It opens over
    /// the page from the bank, from an item's name in a recipe, a quest or a list, and with a right click wherever an item
    /// shows its details. The facts are in ItemRoutes.
    /// </summary>
    public partial class MainScreenController
    {
        private const int RoutesShown = 6;

        private VisualElement itemInfoWindow;
        private readonly Stack<ItemDefinition> itemInfoBack = new();
        private ItemDefinition itemInfoNow, tooltipItem;
        private bool IsItemInfoOpen => itemInfoWindow != null;

        private void SetupItemInfo(VisualElement root)
        {
            root.UnregisterCallback<PointerDownEvent>(OnItemRightClick, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(OnItemRightClick, TrickleDown.TrickleDown);
            if (equipmentTooltip != null && equipmentTooltip.Q(className: "tooltip-more") == null)
                equipmentTooltip.Add(tooltipMore = Words("", "tooltip-more"));
        }

        private Label tooltipMore;

        /// <summary>What a right click does where the mouse is: in the bank it opens the item's menu. A controller has none, and neither has a finger.</summary>
        private void RefreshTooltipMore(VisualElement over)
        {
            if (tooltipMore == null) return;
            SetDisplay(tooltipMore, pad?.Active != true && !phoneLayout);
            tooltipMore.text = bank != null && bank.Visible && bank.ItemAt(over) != null ? "Right click: move it to a tab, where it comes from" : "Right click: where it comes from and what it is for";
        }

        private void OnItemRightClick(PointerDownEvent e)
        {
            if (e.button != 1 || tooltipItem == null || !IsShown(equipmentTooltip) || currentSession == null) return;
            var item = tooltipItem;
            e.StopPropagation();
            if (bank != null && bank.Visible && bank.ItemAt(e.target as VisualElement) is { } inBank) { bank.AskMove(inBank); return; }
            ShowItemInfo(item);
        }

        /// <summary>A click on this opens the item's window. For names and pictures that have no click of their own.</summary>
        private void MakeItemLink(VisualElement element, ItemDefinition item)
        {
            if (element == null || item == null) return;
            element.AddToClassList(UiFeel.ItemLinkClass);
            element.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); ShowItemInfo(item); });
        }

        private void CloseItemInfo()
        {
            itemInfoWindow?.RemoveFromHierarchy();
            itemInfoWindow = null;
            itemInfoNow = null;
            itemInfoBack.Clear();
        }

        private void ShowItemInfo(ItemDefinition item, bool goingBack = false)
        {
            if (item == null || uiRoot == null || currentSession == null) return;
            HideEquipmentTooltip();
            if (itemInfoNow != null && itemInfoNow != item && !goingBack) itemInfoBack.Push(itemInfoNow);
            itemInfoNow = item;
            itemInfoWindow?.RemoveFromHierarchy();
            var shade = itemInfoWindow = RecordElement(uiRoot, new VisualElement { name = "item-window" }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseItemInfo(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("item-window");

            var header = RecordElement(panel, new VisualElement(), "header");
            var picture = new Image { image = ItemImage(item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("item-window__picture");
            header.Add(picture);
            var names = Div("item-window__names");
            var title = Words(item.DisplayName, "item-window__name");
            GearLook.MarkName(title, item);
            GearLook.Mark(panel, item);
            names.Add(title);
            long have = currentSession.Inventory.Count(item.Id);
            var facts = new[] { item.Rarity, $"{have:N0} in your bank", item.BaseValue > 0 ? $"worth {item.BaseValue:N0} gold" : "" };
            names.Add(Words(string.Join("   ·   ", facts.Where(f => !string.IsNullOrWhiteSpace(f))), "item-window__facts"));
            header.Add(names);
            if (itemInfoBack.Count > 0) RecordButton(header, "Back", () => ShowItemInfo(itemInfoBack.Pop(), true)).name = "item-window-back";
            RecordButton(header, "Close", CloseItemInfo).name = "item-window-close";

            var list = RecordElement(panel, new ScrollView(ScrollViewMode.Vertical), "list");
            list.AddToClassList("item-window__list");
            if (item.GearRarity != GearRarity.None) AddGearLines(list, item);
            else
            {
                if (ItemUseText(item) is { Length: > 0 } about && !about.StartsWith("Material:")) list.Add(Words(about, "item-window__text"));
                if (ItemCatalog.Stats(item) is { Length: > 0 } stats && stats != "None") list.Add(Words(stats, "item-window__text"));
            }
            AddRoutes(list, "Where it comes from", ItemRoutes.Sources(currentSession, database, item), "Nothing gives this now. It may come from an event or an old version.");
            AddRoutes(list, "What it is for", ItemRoutes.Uses(currentSession, database, item), "Nothing needs it. Sell it for gold.");
            var inside = database.DungeonForChest(item.Id) is { } dungeon
                ? dungeon.ChestDrops.Where(d => d?.Item != null).Select(d => (d.Item, chance: (double)d.ChancePercent))
                : item.ChestLoot.Where(d => d.item != null).Select(d => (d.item, chance: (double)d.chancePercent));
            var finds = inside.OrderByDescending(f => f.chance).Select(f => new ItemRoute { Text = f.Item1.DisplayName, Note = $"{f.chance:0.##}% chance", Icon = f.Item1.Icon, Item = f.Item1 }).ToList();
            finds.InsertRange(0, ItemRoutes.GearInside(database, item)); // the exciting part first
            if (finds.Count > 0) AddRoutes(list, "What is in it", finds, "");
        }

        // A special piece: who wears it, what it does, and how far its set is.
        private void AddGearLines(VisualElement list, ItemDefinition item)
        {
            if (StoryText(item) is { Length: > 0 } words) list.Add(Words(words, "item-window__text"));
            list.Add(Words($"{GearPerks.SlotWord(item.EquipmentSlot)} for {GearOwnerName(item)}" + (item.RequiredSkillLevel > 1 ? $", {(item.WearStyle != null ? item.WearStyleName + " " : "")}level {item.RequiredSkillLevel}" : ", any level"), "item-window__text"));
            foreach (var part in GearPerks.Of(item)) list.Add(Words(GearPerks.Sentence(part.perk, part.amount, item.EquipmentSkillId), "item-window__perk"));
            if (SkillSets.Of(item) is not { } set) return;
            int worn = set.CountWorn(equipment, database);
            list.Add(Words($"{set.Name} set: {set.Progress(worn)}", "item-window__set"));
            foreach (var (pieces, bonus) in set.Steps)
            {
                var step = Words($"{pieces} pieces: {SkillSet.BonusText(bonus, set.SkillId)}", "item-window__step");
                step.EnableInClassList("item-window__step--active", worn >= pieces);
                list.Add(step);
            }
        }

        private void AddRoutes(VisualElement list, string title, List<ItemRoute> routes, string none)
        {
            RecordLabel(list, title, "section");
            if (routes.Count == 0) { RecordLabel(list, none, "empty"); return; }
            var rest = Div();
            for (int i = 0; i < routes.Count; i++) (i < RoutesShown ? list : rest).Add(RouteRow(routes[i]));
            if (rest.childCount == 0) return;
            SetDisplay(rest, false);
            var more = RecordButton(list, $"Show {rest.childCount} more", null);
            more.clicked += () => { SetDisplay(rest, true); more.RemoveFromHierarchy(); };
            list.Add(rest);
        }

        private VisualElement RouteRow(ItemRoute route)
        {
            var row = new Button(() =>
            {
                if (route.Item != null) ShowItemInfo(route.Item);
                else if (route.Link != null) { CloseWelcome(); OpenFound(route.Link); } // closes this window too, and the welcome window under it
            });
            row.AddToClassList("records-row");
            row.AddToClassList("item-route");
            row.EnableInClassList("item-route--locked", !route.Open);
            row.SetEnabled(route.Item != null || route.Link != null);
            var picture = new Image { image = route.Icon != null ? route.Icon : PictureOfLink(route.Link), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("item-route__picture");
            row.Add(picture);
            var text = Words(route.Text, "item-route__text");
            if (route.Item != null) GearLook.MarkName(text, route.Item); else if (route.Rarity != GearRarity.None) text.AddToClassList(GearLook.ClassOf(route.Rarity));
            if (route.Rarity != GearRarity.None) text.AddToClassList("gear-name");
            row.Add(text);
            row.Add(Words(route.Open ? route.Note : $"{route.Note} (not yet)", "item-route__note"));
            if (route.Item != null || route.Link != null) row.Add(Words(route.Item != null ? "Look" : "Go", "item-route__go"));
            return row;
        }

        private Texture2D PictureOfLink(SearchEntry link) => link == null ? null : link.Group switch
        {
            SearchGroup.Shop => shopIcon, SearchGroup.Town => townIcon, SearchGroup.Quests => questIcon,
            SearchGroup.Dungeons => Resources.Load<Texture2D>("Pachari/Party/nav_party"),
            SearchGroup.Pages when link.Id == "bank" => bankIcon,
            SearchGroup.Pages when link.Id == "party" => Resources.Load<Texture2D>("Pachari/Party/nav_party"),
            SearchGroup.Pages => database.Get("melee")?.Icon,
            _ => null,
        };
    }
}
