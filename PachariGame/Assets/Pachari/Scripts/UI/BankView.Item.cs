using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The box of the chosen item: what it is, and what can be done with it, from locking to selling.</summary>
    public sealed partial class BankView
    {
        private string autoSellArmedFor;
        // Lock and sell-automatically: the two marks, as small buttons under the item's details.
        private static Button MarkButton(VisualElement root, string text, string tooltip, Action onClick)
        {
            var actions = root.Q(className: "bank__item-actions");
            var button = new Button(onClick) { text = text, tooltip = tooltip };
            button.AddToClassList("button");
            button.AddToClassList("bank__mark-button");
            actions?.Add(button);
            return button;
        }

        // A small picture on a slot: a padlock drawn from two boxes, or a gold coin. Never takes clicks.
        private static VisualElement NewMark(string className, string name)
        {
            var mark = new VisualElement { pickingMode = PickingMode.Ignore, name = name };
            mark.AddToClassList(className);
            if (className == "bank-slot__lock")
            {
                var shackle = new VisualElement { pickingMode = PickingMode.Ignore };
                shackle.AddToClassList("bank-slot__lock-shackle");
                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("bank-slot__lock-body");
                mark.Add(shackle);
                mark.Add(body);
            }
            else
            {
                var coin = new Label("$") { pickingMode = PickingMode.Ignore };
                coin.AddToClassList("bank-slot__coin");
                mark.Add(coin);
            }
            return mark;
        }

        private void ToggleLock()
        {
            if (inventory == null || selectedItemId == null) return;
            inventory.Marks.SetLocked(selectedItemId, !inventory.IsLocked(selectedItemId));
            autoSellArmedFor = null;
            sellArmedFor = null;
            Refresh();
        }

        private void ToggleAutoSell()
        {
            if (inventory == null || selectedItemId == null || inventory.IsLocked(selectedItemId)) return;
            if (inventory.Marks.IsAutoSell(selectedItemId))
            {
                inventory.Marks.SetAutoSell(selectedItemId, false);
                autoSellArmedFor = null;
                Refresh();
                return;
            }
            // The first time, the player is asked once more: it is easy to switch on by accident.
            if (!Pachari.Game.GameSettings.AutoSellExplained && autoSellArmedFor != selectedItemId)
            {
                string id = selectedItemId;
                autoSellArmedFor = id;
                RefreshSelectedItem();
                root.schedule.Execute(() =>
                {
                    if (autoSellArmedFor != id) return;
                    autoSellArmedFor = null;
                    if (inventory != null) RefreshSelectedItem();
                }).StartingIn(8000);
                return;
            }
            Pachari.Game.GameSettings.AutoSellExplained = true;
            autoSellArmedFor = null;
            inventory.Marks.SetAutoSell(selectedItemId, true);
            Refresh();
        }

        /// <summary>The picture of an item as the bank shows it now; null when it isn't listed.</summary>
        public VisualElement IconOf(string itemId)
        {
            foreach (var view in slotViews) if (view.ItemId == itemId) return view.Icon;
            return null;
        }

        private void RefreshSelectedItem()
        {
            RefreshFoodBuffStatus();
            RefreshTabTools();
            var raidBoss = RaidCatalog.ForShard(selectedItemId);
            var raids = raidBoss != null ? RaidsOf?.Invoke() : null;
            raidGearButton.style.display = raids != null ? DisplayStyle.Flex : DisplayStyle.None;
            raidGear.style.display = raids != null && raidGearOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (raids != null) raidGear.Refresh(raids, database, raidBoss);
            var dungeon = database?.DungeonForChest(selectedItemId);
            var chest = dungeon == null ? database?.FindItem(selectedItemId) : null;
            if (chest != null && !chest.IsChest) chest = null;
            openChestButton.style.display = dungeon == null && chest == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (dungeon != null || chest != null)
            {
                bool ready = dungeon != null ? dungeon.CanOpen(inventory) : chest.CanOpenChest(inventory);
                openChestButton.SetEnabled(ready);
                openChestButton.text = ready ? GearFinds.WorkFindOf(selectedItemId) != null ? "Open one" : "Open one chest" : inventory.Count(selectedItemId) < 1 ? "None left" : "Free a bank slot";
            }
            long unopened = selectedItemId != null ? inventory.Count(selectedItemId) : 0;
            openAllButton.style.display = openChestButton.style.display == DisplayStyle.Flex && unopened > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            openAllButton.SetEnabled(openChestButton.enabledSelf);
            openAllButton.text = $"Open all {Math.Min(unopened, MostOpenedAtOnce):N0}";
            if (lastChestId != null && selectedItemId != null && lastChestId != selectedItemId) lastChestFinds = lastChestId = null;
            if (selectedItemId == null)
            {
                SetIcon(itemIcon, null);
                GearLook.Mark(itemPanel, null);
                if (useFoodButton != null) useFoodButton.style.display = DisplayStyle.None;
                sellPanel.style.display = DisplayStyle.None;
                infoButton.style.display = lockButton.style.display = autoSellButton.style.display = pinButton.style.display = DisplayStyle.None;
                sellArmedFor = null;
                itemName.text = inventory.UsedSlots == 0 ? "Your bank is empty" : "Click an item to use or sell it";
                itemInfo.text = lastChestFinds ?? (inventory.UsedSlots == 0
                    ? "Items you gather are stored here. Each different item uses one slot." : "");
                itemInfo.style.display = itemInfo.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                itemPanel.EnableInClassList("bank__item--none", inventory.UsedSlots > 0 && itemInfo.text.Length == 0); // a phone needs its room
                return;
            }
            itemPanel.RemoveFromClassList("bank__item--none");

            var found = GearFinds.WorkFindOf(selectedItemId);
            var source = database != null && found == null ? database.FindSourceAction(selectedItemId) : null;
            var item = database != null ? database.FindItem(selectedItemId) : null;
            long n = inventory.Count(selectedItemId);
            itemName.text = item != null ? item.DisplayName : selectedItemId;
            GearLook.Mark(itemPanel, item);
            SetIcon(itemIcon, item != null ? ImageFor(item) : null);
            string info = $"You have {n:N0}";
            if (item != null && dungeon == null)
                info += $", {(item.PricedBy > 1 ? "" : "worth ")}{SoldFor(item.PricedBy, item):N0} gold {item.PricedWords}, {SoldFor(n, item):N0} gold in all";
            if (source != null && source.Skill != null)
                info += $"\n{(source.Skill.Group == SkillGroup.Crafting ? "Made with" : "Gathered with")} {source.Skill.DisplayName} ({source.DisplayName}, level {source.RequiredLevel})";
            else if (item != null && item.IsEquipment && database.Get(item.EquipmentSkillId) is { } owner)
                info += $"\nGear for {owner.DisplayName}";
            if (found != null) info += $"\nTurns up in {database?.Get(found.SkillId)?.DisplayName} (level {found.FromLevel} to {found.ToLevel})";
            if (item != null && item.GearRarity != GearRarity.None) info += $"\n{item.Rarity}: {GearLook.Effects(item)}";
            if (item != null && item.HasSkillBuff)
            {
                string skillName = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                info += $"\nMeal bonus: {GameSession.MealBonusText(skillName, item.SkillBuffXpPercent, item.SkillBuffActionSpeedPercent)} · {GameSession.MealMinutesText(item)}";
            }
            if (BrewCatalog.Of(selectedItemId) is { } bottle) info += $"\nWhen you drink it: {bottle.Line}";
            if (raids != null) info += $"\n{RaidCatalog.ShardsForGear} make a piece of {ItemCatalog.InText(raidBoss.Name)}'s gear of your choice.";
            if (dungeon != null) info += $"\n{dungeon.DisplayName} · one reward per chest. Hover for odds.";
            if (chest != null) info += $"\n{(chest.ChestRolls > 1 ? $"{chest.ChestRolls} finds" : "One find")} in each. Hover for odds.";
            if (lastChestFinds != null) info += $"\n{lastChestFinds}";
            if (inventory.IsLocked(selectedItemId)) info += "\nLocked: it is never used up. It cannot be sold, traded, given away, eaten or used for recipes and upgrades. Unlock it first.";
            else if (inventory.Marks.IsAutoSell(selectedItemId)) info += "\nSells automatically: new ones turn into gold when they arrive.";
            itemInfo.text = info;
            itemInfo.style.display = DisplayStyle.Flex;
            var brew = BrewCatalog.Of(selectedItemId);
            bool canUseFood = item != null && (item.HasSkillBuff || brew != null) && n > 0 && useFood != null;
            if (useFoodButton != null)
            {
                useFoodButton.style.display = canUseFood ? DisplayStyle.Flex : DisplayStyle.None;
                if (canUseFood)
                {
                    string skillName = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
                    useFoodButton.text = brew != null ? "Drink" : $"Eat · {skillName} bonus";
                    MainScreenController.Allow(useFoodButton, inventory.IsLocked(selectedItemId) ? "This item is locked. Unlock it first." : null);
                }
            }
            bool locked = inventory.IsLocked(selectedItemId);
            bool canSell = item != null && item.BaseValue > 0 && n > 0 && sellItem != null && !locked;
            RefreshMarkButtons(item, locked);
            sellPanel.style.display = canSell ? DisplayStyle.Flex : DisplayStyle.None;
            if (!canSell || sellArmedFor == null || !sellArmedFor.StartsWith(selectedItemId + ":")) sellArmedFor = null;
            if (canSell) BuildSellChoices(item, n);
        }

        // While work goes on the numbers change every few seconds. The buttons stay and only get new words, so a click is never lost.
        private readonly KeptRows sellButtons = new();
        private readonly Dictionary<string, (long amount, bool all, string words, bool armed)> sellAmounts = new();

        /// <summary>One button per amount, each showing the gold it gives.</summary>
        private void BuildSellChoices(ItemDefinition item, long owned)
        {
            var rows = new List<KeptRows.Row>();
            foreach (var choice in BankListing.SellChoices(owned))
            {
                long amount = choice.Amount;
                if (item.PricedBy > 1 && SoldFor(amount, item) == 0) continue; // too few for a coin
                bool all = amount == owned, armed = sellArmedFor == SellKey(amount, all);
                string gold = SoldFor(amount, item).ToString("N0"), name = choice.Label;
                // Half, All but 1 and All name the number they stand for.
                string label = !char.IsDigit(name[0]) ? $"{name}, {amount:N0}" : name;
                sellAmounts[name] = (amount, all, armed ? $"Click again: sell {amount:N0} for {gold} gold" : owned == 1 ? $"Sell for {gold} gold" : $"{label} for {gold} gold", armed);
                rows.Add(new KeptRows.Row(name, "", () => SellButton(name)));
            }
            sellButtons.Show(sellChoices, rows);
            // Of a single thing there is no amount to type.
            if (sellAmountField.parent is { } typed) typed.style.display = owned > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshTypedSell();
        }

        private (VisualElement, Action) SellButton(string name)
        {
            var button = new Button(() => Sell(sellAmounts[name].amount, sellAmounts[name].all));
            button.AddToClassList("button");
            button.AddToClassList("bank__sell-button");
            return (button, () =>
            {
                button.text = sellAmounts[name].words;
                button.EnableInClassList("bank__sell-button--confirm", sellAmounts[name].armed);
            });
        }

        // The typed amount's button names the gold it gives, and is off while the box has no usable number.
        private void RefreshTypedSell()
        {
            if (inventory == null || selectedItemId == null) return;
            var item = database?.FindItem(selectedItemId);
            long amount = BankListing.ParseAmount(sellAmountField.value, inventory.Count(selectedItemId));
            MainScreenController.Allow(sellTypedButton, amount <= 0 || item == null ? "Type how many to sell in the box first." : SoldFor(amount, item) <= 0 ? "That is too few to bring any gold." : null);
            sellTypedButton.text = amount > 0 && item != null
                ? $"Sell {amount:N0} for {SoldFor(amount, item):N0} gold" : "Sell this many";
        }

        public void RefreshFoodBuffStatus()
        {
            if (foodBuffStatus == null) return;
            string summary = getFoodBuffSummary != null ? getFoodBuffSummary() : GameSession.NoMeal;
            foodBuffStatus.text = summary;
            bool active = !string.IsNullOrEmpty(summary) && summary != GameSession.NoMeal;
            foodBuffStatus.EnableInClassList("bank__food-buff--active", active);
            foodBuffStatus.style.display = active ? DisplayStyle.Flex : DisplayStyle.None; // no line to say there is nothing to say
        }

        private void UseSelectedFood()
        {
            if (selectedItemId == null || useFood == null || !useFood(selectedItemId)) return;
            Refresh();
        }

        // Selling can't be undone, so emptying a stack takes a second click within a few seconds.
        // Smaller amounts go straight through. Choosing another item, or waiting, puts it back.
        private string sellArmedFor;
        private const long SellConfirmMilliseconds = 4000;

        // What the first click asked for. "All" is all there is at the second click: while the work goes on, the number grows in between.
        private string SellKey(long amount, bool all) => $"{selectedItemId}:{(all ? "all" : amount.ToString())}";

        private void Sell(long amount, bool all = false)
        {
            if (inventory == null || selectedItemId == null || sellItem == null || amount < 1 || inventory.IsLocked(selectedItemId)) return;
            long owned = inventory.Count(selectedItemId);
            if (all || amount > owned) amount = owned;
            string key = SellKey(amount, all);
            if (amount == owned && sellArmedFor != key)
            {
                sellArmedFor = key;
                RefreshSelectedItem();
                root.schedule.Execute(() =>
                {
                    if (sellArmedFor != key) return;
                    sellArmedFor = null;
                    if (inventory != null) RefreshSelectedItem();
                }).StartingIn(SellConfirmMilliseconds);
                return;
            }
            sellArmedFor = null;
            if (sellItem(selectedItemId, amount))
            {
                if (inventory.Count(selectedItemId) == 0) selectedItemId = null;
                sellAmountField.SetValueWithoutNotify("");
                Refresh();
            }
            else RefreshSelectedItem();
        }

        // The two mark buttons say what they do right now, and the second asks once more the first time.
        private void RefreshMarkButtons(ItemDefinition item, bool locked)
        {
            bool markable = item != null;
            infoButton.style.display = DisplayStyle.Flex;
            lockButton.style.display = autoSellButton.style.display = markable ? DisplayStyle.Flex : DisplayStyle.None;
            lockButton.text = locked ? "Unlock" : "Lock";
            pinButton.style.display = markable && TogglePin != null ? DisplayStyle.Flex : DisplayStyle.None;
            pinButton.text = IsPinned != null && IsPinned(selectedItemId) ? "Unpin goal" : "Pin goal";
            lockButton.EnableInClassList("bank__mark-button--on", locked);
            bool auto = inventory.Marks.IsAutoSell(selectedItemId);
            // Items worth nothing have nothing to turn into.
            MainScreenController.Allow(autoSellButton, locked ? "This item is locked. Unlock it first." : item == null || item.BaseValue <= 0 ? "This item is worth no gold." : null,
                "Sells every new one as soon as you get it.");
            lockButton.tooltip = locked ? "Lets you sell this item again." : "Keeps this item safe from being sold.";
            autoSellButton.EnableInClassList("bank__mark-button--on", auto);
            autoSellButton.EnableInClassList("bank__sell-button--confirm", autoSellArmedFor == selectedItemId);
            autoSellButton.text = auto ? "Stop selling automatically"
                : autoSellArmedFor == selectedItemId ? $"Click again: new {item.DisplayName} sell at once for {SoldFor(item.PricedBy, item):N0} gold {item.PricedWords}"
                : "Sell automatically";
        }
    }
}
