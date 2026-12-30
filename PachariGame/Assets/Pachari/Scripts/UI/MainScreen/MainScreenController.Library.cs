using System;
using System.Linq;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        private VisualElement libraryPanel;

        private void AddLibrary(VisualElement host)
        {
            host.Q("library-research")?.RemoveFromHierarchy();
            host.Q("library-panel")?.RemoveFromHierarchy();
            var open = new Button { text = "Item library", name = "library-research", tooltip = "Read about every item: where it comes from and what it is for" };
            open.AddToClassList("button");
            host.Q(className: "town__header").Add(open);
            var panel = libraryPanel = new VisualElement { name = "library-panel" };
            panel.AddToClassList("archives");
            host.Add(panel);
            panel.style.display = DisplayStyle.None;
            
            var bar = new VisualElement();
            bar.AddToClassList("archives-row");
            panel.Add(bar);
            bar.Add(new Label("ITEM LIBRARY"));
            var search = new TextField { name = "library-search" };
            search.style.flexGrow = 1;
            bar.Add(search);
            var history = new Stack<ItemDefinition>();
            var back = new Button { text = "Last item", tooltip = "Back to the item you read before" };
            var close = new Button { text = "Close" };
            foreach (var b in new[] {back,close}) { b.AddToClassList("button"); bar.Add(b); }
            search.textEdition.placeholder = "Search items";
            var body = new VisualElement();
            body.AddToClassList("archives-row");
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            panel.Add(body);
            var list = new ScrollView();
            list.style.width = Length.Percent(33);
            list.style.flexShrink = 0;
            body.Add(list);
            var page = new ScrollView();
            page.style.flexGrow = 1;
            page.style.minWidth = 0;
            page.style.flexBasis = 0;
            body.Add(page);
            ItemDefinition current = null;
            ItemDefinition[] items = null;
            int offset = 0;
            void Text(string value, bool title = false)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                var label = new Label(value);
                label.AddToClassList(title ? "archives-title" : "archives-copy");
                page.Add(label);
            }
            Button Link(ItemDefinition item)
            {
                var button = new Button(() => Read(item)) { text = item.DisplayName };
                button.AddToClassList("archives-link");
                var icon = new Image { image = item.Icon, pickingMode = PickingMode.Ignore };
                GearPicture.ShowSmall(icon, item.Icon);
                button.Insert(0, icon);
                RegisterItemTooltip(button, item);
                return button;
            }
            // A recipe line: what it is, then its ingredients and results as buttons that open that entry.
            VisualElement RecipeRow(string header, List<(int quantity, ItemDefinition item, string name)> inputs, List<(int quantity, ItemDefinition item, string name)> outputs)
            {
                var box = new VisualElement();
                box.AddToClassList("archives-copy");
                box.Add(new Label(header));
                var row = new VisualElement();
                row.AddToClassList("archives-recipe");
                void Mark(string sign)
                {
                    var label = new Label(sign);
                    label.AddToClassList("archives-recipe__sign");
                    row.Add(label);
                }
                void Chips(List<(int quantity, ItemDefinition item, string name)> list)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) Mark("+");
                        var entry = list[i];
                        var chip = new Button(() => Read(entry.item)) { text = $"{entry.quantity} × {entry.name}" };
                        chip.AddToClassList("archives-chip");
                        if (entry.item != null)
                        {
                            chip.AddToClassList("archives-chip--picture");
                            chip.Add(ItemChip.Picture(entry.item));
                            RegisterItemTooltip(chip, entry.item);
                        }
                        // The entry already open is shown but needs no click.
                        if (entry.item == current) { chip.AddToClassList("archives-chip--here"); chip.tooltip = "This is the page you are reading"; }
                        row.Add(chip);
                    }
                }
                if (inputs.Count > 0) { Chips(inputs); Mark("→"); }
                Chips(outputs);
                box.Add(row);
                return box;
            }
            void Read(ItemDefinition item, bool remember = true)
            {
                if (remember && current != null && current != item) history.Push(current);
                current = item;
                back.SetEnabled(history.Count > 0);
                page.Clear();
                page.scrollOffset = UnityEngine.Vector2.zero;
                var portrait = new Image();
                GearPicture.Show(portrait, item.Icon);
                portrait.style.width = portrait.style.height = 64;
                portrait.style.marginLeft = portrait.style.marginTop = 8; // its light reaches over its edge
                page.Add(portrait);
                Text(item.DisplayName, true);
                Text((string.IsNullOrEmpty(item.Rarity) ? "" : item.Rarity + "  ·  ") + $"Sells for {SellsFor(item):N0} gold  ·  {currentSession.Inventory.Count(item.Id):N0} in bank");
                Text(StoryText(item));
                var stats = ItemCatalog.Stats(item);
                if (stats != "None") Text(stats);
                if (item.IsEquipment) Text($"{database.Get(item.EquipmentSkillId)?.DisplayName ?? "Any skill"}  ·  {PickerSlotName(item.EquipmentSlot)}  ·  {(item.RequiredSkillLevel > 1 ? $"needs {(item.WearStyle != null ? item.WearStyleName + " " : "")}level {item.RequiredSkillLevel}" : "no level needed")}");
                var offer = ShopCatalog.FindOffer(item.Id, database);
                if (offer != null) Text($"In the Shop: {offer.UnitsPerPurchase} for {offer.GoldCost:N0} gold");
                var links = new HashSet<ItemDefinition>();
                var uses = database.Skills.SelectMany(sk => sk.Actions)
                    .Where(a => a.Ingredients.Any(i => i.Accepts(item)))
                    .Select(a => a.Skill.DisplayName).Distinct().ToArray();
                // What a material is for is said beside its own words, too: those only tell a story.
                if (uses.Length > 0) Text($"{item.DisplayName} is a material used in {string.Join(", ", uses)}.");
                else if (string.IsNullOrWhiteSpace(item.Description))
                {
                    if (item.IsChest) Text($"Open it in your bank: there {(item.ChestRolls == 1 ? "is 1 find" : $"are {item.ChestRolls} finds")} inside.");
                    else if (item.IsBait) Text(item.BaitEffectText);
                    else if (item.IsFishingRod) Text($"Tier {item.ToolTier} fishing rod. Base bite time {item.BiteSeconds:0.##} seconds.");
                    else if (!item.IsEquipment && stats == "None") Text("No recipe needs this item.");
                }
                foreach(var chest in items)
                foreach(var drop in chest.ChestLoot)
                    if(drop.item == item) { Text($"In {WithArticle(chest.DisplayName)}: {drop.chancePercent}% per find"); links.Add(chest); }
                foreach(var drop in item.ChestLoot.OrderByDescending(x=>x.chancePercent))
                    if(drop.item != null) { Text($"{drop.item.DisplayName}   ×{drop.minimum}–{drop.maximum}   {drop.chancePercent}%"); links.Add(drop.item); }
                if(database.DungeonForChest(item.Id) is { } dungeon)
                    foreach(var drop in dungeon.ChestDrops.OrderByDescending(x=>x.ChancePercent))
                        if(drop.Item != null) { Text($"{drop.Item.DisplayName}   {drop.ChancePercent}%"); links.Add(drop.Item); }
                Text("Where it comes from and what it makes",true);
                foreach (var skill in database.Skills)
                foreach (var a in skill.Actions)
                {
                    string source = $"{skill.DisplayName} Lv {a.RequiredLevel}  ·  {a.DisplayName}";
                    foreach (var drop in a.ChanceDrops)
                        if (drop.item == item) Text($"{source}   {drop.chancePercent}%   ×{drop.Minimum}–{drop.Maximum}");
                    foreach (var table in a.RodTables)
                    for (int i=0;i<table.catches.Count;i++)
                        if (table.catches[i].item == item)
                            Text($"{source}   Rod tier {table.rodTier}   {CatchOdds.Percent(table.catches,i,null):0.###}% before bait");
                    if (a.Item != item && !a.Ingredients.Any(x=>x.Accepts(item)) && !a.Byproducts.Any(x=>x.item==item)) continue;
                    // The recipe's item names are links: click one to open that entry.
                    page.Add(RecipeRow($"{source}  ·  {a.Duration:0.##}s  ·  {a.Xp:N0} XP",
                        a.Ingredients.Where(x => x.item != null).Select(x => (x.quantity, x.item, x.burns ? x.DisplayName + " to burn" : x.DisplayName)).ToList(),
                        (a.Item != null ? new[] { (a.Quantity, a.Item, a.Item.DisplayName) } : new (int, ItemDefinition, string)[0])
                            .Concat(a.Byproducts.Where(x => x.item != null).Select(x => (x.quantity, x.item, x.item.DisplayName))).ToList()));
                    links.Add(a.Item);
                    foreach(var x in a.Ingredients) links.Add(x.item);
                    foreach(var x in a.Byproducts) links.Add(x.item);
                }
                foreach(var area in database.CombatAreas)
                foreach(var e in area.Enemies)
                    if(e.Drops.Any(d=>d.Item==item)) Text($"{area.DisplayName}   /   {e.DisplayName}   Lv {e.Level}");
                foreach(var q in currentSession.Quests.Definitions)
                foreach(var reward in currentSession.Quests.GetResolvedRewards(q))
                    if(reward.item==item) Text($"Act {q.ActNumber}   /   {(currentSession.Quests.IsAhead(q) ? "A later quest" : q.Title)}   ×{reward.quantity}");
                foreach(var section in ItemCatalog.GetProvenance(item,database))
                {
                    // These two are shown as buttons below, like the recipes.
                    if(section.Title=="Crafted from this" || section.Title=="Produced by skills") continue;
                    var lines=section.Lines.Where(x=>!x.StartsWith("Skill mastery bonuses") && !x.StartsWith("No ") && !x.StartsWith("Not currently")).ToArray();
                    if(lines.Length==0) continue;
                    Text(section.Title,true);
                    Text(string.Join("\n",lines));
                }
                AddLibraryLinkSections(page, item, x => Read(x), () => panel.style.display = DisplayStyle.None);
                links.Remove(null); links.Remove(item);
                if(links.Count>0) Text("Related items",true);
                foreach(var link in links.OrderBy(x=>x.DisplayName)) page.Add(Link(link));
            }
            void Results()
            {
                list.Clear();
                list.scrollOffset=UnityEngine.Vector2.zero;
                var matches=items.Where(x=>x.DisplayName.IndexOf(search.value.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                list.Add(new Label(matches.Length == 1 ? "1 item" : $"{matches.Length} items"));
                if(offset>0) list.Add(new Button(()=>{offset-=40;Results();}){text="Previous 40"});
                foreach(var item in matches.Skip(offset).Take(40)) list.Add(Link(item));
                if(offset+40<matches.Length) list.Add(new Button(()=>{offset+=40;Results();}){text="Next 40"});
            }
            search.RegisterValueChangedCallback(_=>{offset=0;Results();});
            back.clicked+=()=>{if(history.Count>0)Read(history.Pop(),false);};
            close.clicked+=()=>panel.style.display=DisplayStyle.None;
            void Open(ItemDefinition first)
            {
                items=database.AllItems.OrderBy(x=>x.DisplayName).ToArray();
                history.Clear();current=null;offset=0;
                search.SetValueWithoutNotify("");
                panel.style.display=DisplayStyle.Flex;
                Results();
                if(items.Length>0)Read(first??items[0]);
            }
            open.clicked+=()=>{Open(database.FindItem("pine_logs"));search.Focus();};
            readInLibrary=Open;
        }
    }
}