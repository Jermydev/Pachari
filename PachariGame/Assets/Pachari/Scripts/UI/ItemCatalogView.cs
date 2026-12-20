using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Debug item catalogue, opened from the header's Debug button: a tile per skill (plus Combat,
    /// Shop and anything found nowhere else); a tile opens that category's items with their icons,
    /// and an item opens a pop-up with its description, stats and value.
    /// </summary>
    public class ItemCatalogView
    {
        private readonly VisualElement root;
        private readonly Label title, intro;
        private readonly Button backButton;
        private readonly ScrollView list;
        private readonly VisualElement popup;
        private readonly Image popupIcon;
        private readonly Label popupName, popupMeta, popupDescription, popupStats, popupValue;

        private Inventory inventory;
        private ItemDefinition selectedItem;
        private readonly Label grantStatus;
        private readonly Button grant;
        private SkillDatabase database;
        private Texture2D shopIcon;
        private List<CatalogCategory> categories;
        private CatalogCategory open;

        public event Action<ItemDefinition, VisualElement> ItemHovered;
        public event Action ItemHoverEnded;

        public ItemCatalogView(VisualElement root)
        {
            this.root = root;
            root.Clear();

            var header = new VisualElement();
            header.AddToClassList("side-view__header");
            var heading = new VisualElement();
            title = new Label("Item catalogue");
            title.AddToClassList("detail__name");
            intro = new Label();
            intro.AddToClassList("side-view__intro");
            heading.Add(title);
            heading.Add(intro);
            header.Add(heading);
            backButton = new Button(ShowCategories) { text = "All categories" };
            backButton.AddToClassList("button");
            header.Add(backButton);
            root.Add(header);

            list = new ScrollView();
            list.AddToClassList("side-view__list");
            root.Add(list);

            // Pop-up: a dimmed layer over the catalogue with a card in the middle. Clicking the
            // dimmed area or Close dismisses it.
            popup = new VisualElement();
            popup.AddToClassList("catalog-popup");
            popup.RegisterCallback<ClickEvent>(evt => { if (evt.target == popup) ClosePopup(); });
            var card = new VisualElement();
            card.AddToClassList("catalog-popup__card");
            var head = new VisualElement();
            head.AddToClassList("catalog-popup__head");
            popupIcon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            popupIcon.AddToClassList("catalog-popup__icon");
            var names = new VisualElement();
            names.AddToClassList("catalog-popup__names");
            popupName = new Label();
            popupName.AddToClassList("catalog-popup__name");
            popupMeta = new Label();
            popupMeta.AddToClassList("catalog-popup__meta");
            names.Add(popupName);
            names.Add(popupMeta);
            head.Add(popupIcon);
            head.Add(names);
            card.Add(head);
            card.Add(Heading("DESCRIPTION"));
            popupDescription = Text(card);
            card.Add(Heading("STATS"));
            popupStats = Text(card);
            card.Add(Heading("VALUE"));
            popupValue = new Label();
            popupValue.AddToClassList("catalog-popup__value");
            card.Add(popupValue);
            grant = new Button(GrantSelectedItem) { name = "debug-grant-item", text = "Give me 1" };
            grant.AddToClassList("button");
            card.Add(grant);
            grantStatus = Text(card);
            var close = new Button(ClosePopup) { text = "Close" };
            close.AddToClassList("button");
            close.AddToClassList("catalog-popup__close");
            card.Add(close);
            popup.Add(card);
            root.Add(popup);
            ClosePopup();
        }

        private static Label Heading(string text)
        {
            var label = new Label(text);
            label.AddToClassList("catalog-popup__heading");
            return label;
        }

        private static Label Text(VisualElement parent)
        {
            var label = new Label();
            label.AddToClassList("catalog-popup__text");
            parent.Add(label);
            return label;
        }

        public bool Visible
        {
            get => root.style.display != DisplayStyle.None;
            set
            {
                root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                if (value) ShowCategories();
                else ClosePopup();
            }
        }

        public void Bind(SkillDatabase newDatabase, Texture2D newShopIcon, Inventory bank)
        {
            ClosePopup();
            inventory = bank;
            database = newDatabase;
            shopIcon = newShopIcon;
            categories = null;
        }

        private void ShowCategories()
        {
            ClosePopup();
            open = null;
            categories ??= ItemCatalog.Build(database, shopIcon);
            int total = 0;
            var seen = new HashSet<ItemDefinition>();
            foreach (var c in categories)
                foreach (var item in c.Items)
                    if (seen.Add(item)) total++;
            title.text = "Item catalogue";
            intro.text = $"{total} items  ·  Browse by source or equipment. Check Needs review before removing assets.";
            backButton.style.display = DisplayStyle.None;
            list.Clear();
            list.scrollOffset = Vector2.zero;

            var grid = new VisualElement();
            grid.AddToClassList("catalog-categories");
            foreach (var category in categories)
            {
                var tile = new VisualElement();
                tile.AddToClassList("catalog-category");
                if (category.Key == ItemCatalog.ReviewKey) tile.AddToClassList("catalog-review");
                if (category.Group is { } group) tile.AddToClassList(GroupClass(group));
                if (category.Icon != null)
                {
                    var icon = new Image { image = category.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("catalog-category__icon");
                    tile.Add(icon);
                }
                else
                {
                    var letter = new Label(category.Title.Substring(0, 1));
                    letter.AddToClassList("catalog-category__letter");
                    tile.Add(letter);
                }
                var name = new Label(category.Title);
                name.AddToClassList("catalog-category__name");
                tile.Add(name);
                var count = new Label($"{category.Count} items");
                count.AddToClassList("catalog-category__count");
                tile.Add(count);
                var target = category;
                tile.RegisterCallback<ClickEvent>(_ => ShowCategory(target));
                grid.Add(tile);
            }
            list.Add(grid);
        }

        private void ShowCategory(CatalogCategory category)
        {
            ClosePopup();
            open = category;
            title.text = category.Title;
            intro.text = category.Key switch
            {
                ItemCatalog.CombatKey => "Monster drops and dungeon rewards. Wearable drops are under Equipment.",
                ItemCatalog.ShopKey => "Everything the Wayfarer's Supply Shop sells, with its price.",
                ItemCatalog.OtherKey => "Quest rewards and additional chest loot.",
                ItemCatalog.EquipmentKey => "All wearable items grouped by skill, then slot and level.",
                ItemCatalog.ReviewKey => "No known source or missing registration. Check references and saves before removal.",
                _ => $"{category.Title} outputs and bonus drops. Wearable items are under Equipment.",
            };
            backButton.style.display = DisplayStyle.Flex;
            list.Clear();
            list.scrollOffset = Vector2.zero;
            foreach (var section in category.Sections)
            {
                var heading = new Label($"{section.Title.ToUpperInvariant()}  ·  {section.Entries.Count}");
                heading.AddToClassList("section-title");
                heading.AddToClassList("catalog-section__title");
                list.Add(heading);
                var grid = new VisualElement();
                grid.AddToClassList("bank__grid");
                foreach (var entry in section.Entries) grid.Add(CreateTile(entry));
                list.Add(grid);
            }
        }

        private VisualElement CreateTile(CatalogEntry entry)
        {
            var item = entry.Item;
            var tile = new VisualElement();
            tile.AddToClassList("bank-slot");
            tile.AddToClassList("catalog-slot");
            GearLook.Mark(tile, item);
            var group = GroupFor(item);
            if (group != null) tile.AddToClassList(GroupClass(group.Value));
            var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("bank-slot__icon");
            tile.Add(icon);
            var name = new Label(item.DisplayName);
            name.AddToClassList("bank-slot__name");
            GearLook.FitName(tile, name);
            tile.Add(name);
            var note = new Label(entry.Note);
            note.AddToClassList("bank-slot__count");
            note.AddToClassList("catalog-slot__note");
            tile.Add(note);
            tile.tooltip = item.DisplayName;
            tile.RegisterCallback<ClickEvent>(_ => OpenPopup(entry));
            tile.RegisterCallback<PointerEnterEvent>(_ => ItemHovered?.Invoke(item, tile), TrickleDown.TrickleDown);
            tile.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
            return tile;
        }

        private void OpenPopup(CatalogEntry entry)
        {
            ItemHoverEnded?.Invoke();
            var item = entry.Item;
            selectedItem = item;
            grantStatus.text = "";
            popupIcon.image = item.Icon;
            GearLook.MarkName(popupName, item);
            popupName.text = item.DisplayName;
            string kind = item.IsForAnySkill ? "Ring · any skill"
                : item.IsEquipment ? $"{item.EquipmentSlot} · {database?.Get(item.EquipmentSkillId)?.DisplayName}" : "Item";
            popupMeta.text = $"{kind}  ·  id: {item.Id}" + (item.Icon == null ? "  ·  NO ICON" :
                item.Icon.width != 32 || item.Icon.height != 32 ? $"  ·  icon {item.Icon.width}x{item.Icon.height}" : "");
            bool registered = database.FindItem(item.Id) == item;
            grant.SetEnabled(registered);
            popupDescription.text = ItemCatalog.Describe(item, database);
            if (open?.Key == ItemCatalog.ReviewKey)
            {
                popupDescription.text = registered ? "No source found in the scanned tables. Check scripted rewards and existing saves." :
                    "Outside the database or duplicate ID. Grant disabled.";
#if UNITY_EDITOR
                popupDescription.text += "\n" + UnityEditor.AssetDatabase.GetAssetPath(item);
#endif
            }
            popupStats.text = ItemCatalog.Stats(item);
            popupValue.text = item.BaseValue > 0 ? $"{item.BaseValue:N0} gold each" : "No sale value";
            if (entry.Offer != null)
                popupValue.text += $"  ·  shop: {entry.Offer.UnitsPerPurchase} for {entry.Offer.GoldCost:N0} gold";
            popup.style.display = DisplayStyle.Flex;
        }

        private void GrantSelectedItem()
        {
            if (selectedItem == null || inventory == null) return;
            grantStatus.text = inventory.Add(selectedItem.Id, 1)
                ? $"{selectedItem.DisplayName} added · {inventory.Count(selectedItem.Id):N0} in bank"
                : "Bank full. Free a slot to add this item.";
        }

        private void ClosePopup()
        {
            selectedItem = null;
            popup.style.display = DisplayStyle.None;
        }

        private SkillGroup? GroupFor(ItemDefinition item)
        {
            if (database == null) return open?.Group;
            if (item.IsEquipment && database.Get(item.EquipmentSkillId) is { } owner) return owner.Group;
            var source = database.FindSourceAction(item.Id);
            if (source?.Skill != null) return source.Skill.Group;
            return open?.Group;
        }

        private static string GroupClass(SkillGroup group) => group switch
        {
            SkillGroup.Gathering => "bank-slot--gathering",
            SkillGroup.Crafting => "bank-slot--crafting",
            _ => "bank-slot--combat",
        };
    }
}
