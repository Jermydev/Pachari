using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The cards of a skill: what can be made or gathered, with its needs, its time and its bar.</summary>
    public partial class MainScreenController
    {
        private readonly Dictionary<SkillAction, ActionCard> cards = new();
        // Skill id -> the action tab last picked there (such as Alchemy's Health Potions).
        private readonly Dictionary<string, string> actionCategoryBySkill = new();
        private float shownProgress = -1f;

        private sealed class ActionCard
        {
            public VisualElement Root;
            public Label Owned;
            public Label CornerCount; // only on a square
            public VisualElement OwnedRow;
            public Label Name;
            public string FullName;
            public Label Lock;
            public VisualElement Materials;
            public List<NeedRow> Needs;
            public VisualElement BarFill;
            public Label Time;
            public (int tenths, float seconds) ShownTime;   // what Time says now, so it is only written again when that changes
            public Label Info;
            public SkillAction Action;
            public bool IsRecipe;    // the box of a recipe: short, everything on it
            public bool IsFront;     // the large one of a gathering page: its numbers in plain words, the bar says how far it is
        }

        private sealed class NeedRow
        {
            public VisualElement Root;
            public Label Have;
            public string ItemId;
            public int FishTier;    // above 0: any raw fish of this tier counts (ItemId is only the one drawn)
            public int Quantity;
            public string Tooltip;
            public bool IsDrop;     // something the action gives, never "missing"
        }

        private void BuildActionCards()
        {
            BuildCauldrons();
            actionList.Clear();
            fishingPanel = null;
            RemoveFishingHeaderWaters();
            stationTabs.Clear();
            armorSetTabs.Clear();
            SetDisplay(armorSetTabs, false);
            actionList.RemoveFromClassList("armor-recipes");
            SetDisplay(stationTabs, false);
            ClearTabGroups();
            cards.Clear();
            shownProgress = -1f; // the new cards' bars are drawn on the next frame
            actionList.EnableInClassList(SquaresClass, HasSquares);
            actionList.RemoveFromClassList("actions--sets");
            actionList.EnableInClassList("actions--places", HasGatherCard);
            actionList.EnableInClassList("actions--tabbed", GatherAreas.Of(selected.Id).Count > 0);
            bool craftingSkill = IsCraftingSkill(selected);
            actionsBrowser?.EnableInClassList("actions-browser--crafting", craftingSkill);
            if (craftingSkill)
            {
                RefreshGatherCard();
                BuildCraftingRecipeList();
                return;
            }
            selectedCraftingRecipe = null;
            SetDisplay(craftingPanels, false);
            if (IsCombatSkill(selected.Id))
            {
                RefreshCards(); // the page of a class shows its fight and no cards (see Select)
                return;
            }
            if (selected.Id == "hunting")
            {
                BuildTrails();
                return;
            }
            if (selected.Actions.Any(a => a != null && a.CatchesFromTool))
            {
                BuildFishingWaters();
                RefreshCards();
                return;
            }
            bool hasActions = false;
            // The next gathering milestones keep their names hidden until unlocked.
            var reached = selected.Actions.Where(a => a != null && !a.IsAhead(playerSkills)).ToList();
            var ahead = selected.Actions.Where(a => a != null && a.IsAhead(playerSkills)).ToList();
            string area = BuildAreaTabs();
            if (area != null)
            {
                reached.RemoveAll(a => GatherAreas.AreaOf(database, a) != area);
                ahead.RemoveAll(a => GatherAreas.AreaOf(database, a) != area);
            }
            var tabNames = selected.Actions.Where(a => a != null).Select(a => a.Category).Distinct().ToList();
            bool tabbed = tabNames.Count > 1 && actionTabs != null;
            string shownCategory = null;
            if (tabbed)
            {
                if (!actionCategoryBySkill.TryGetValue(selected.Id, out shownCategory) || !tabNames.Contains(shownCategory))
                    shownCategory = runner?.Current != null && runner.Current.Skill == selected ? runner.Current.Category : tabNames[0];
                actionTabs.Clear();
                foreach (var category in tabNames)
                {
                    string name = category;
                    var tab = new Button(() => { actionCategoryBySkill[selected.Id] = name; BuildActionCards(); })
                    { text = string.IsNullOrEmpty(name) ? "Other" : name };
                    tab.AddToClassList("shop-category");
                    if (name == shownCategory) tab.AddToClassList("shop-category--selected");
                    actionTabs.Add(tab);
                }
            }
            if (actionTabs != null) actionTabs.style.display = tabbed || area != null ? DisplayStyle.Flex : DisplayStyle.None;
            int low = FoldLowCards(reached.Where(a => !tabbed || a.Category == shownCategory));
            foreach (var action in reached)
            {
                if (tabbed && action.Category != shownCategory || foldedCards.Contains(action)) continue;
                actionList.Add(CreateCard(action));
                hasActions = true;
            }
            hasActions |= AddNextUnlockCard(ahead.Where(a => !tabbed || a.Category == shownCategory));
            AddLowCardsLine(low);
            MarkSquares();
            actionsEmpty.text = "Coming soon.";
            actionsEmpty.style.display = hasActions ? DisplayStyle.None : DisplayStyle.Flex;
            if (actionsHint != null)
            {
                actionsHint.text = "";
                actionsHint.style.display = DisplayStyle.None;
            }
            RefreshCards();
            // Size the new cards now and once laid out: switching skills keeps the list's width, so no
            // geometry change would re-fit them.
            FitCardsToWidth(actionList);
            actionList.schedule.Execute(() => FitCardsToWidth(actionList));
        }

        // Cards are at least this wide; on PC each row stretches its cards to fill the space, so
        // there is no empty strip at the right of the grid. Each card also has a 6px right margin.
        private const float CardMinWidth = 285f;
        // A short row (fewer cards than fit) spreads its cards out, up to this width each.
        private const float CardMaxWidth = 420f;
        private const float CardGap = 10f;

        /// <summary>Sizes the action cards directly inside <paramref name="container"/> so a whole number of
        /// them fills its width. The phone keeps its fixed card width.</summary>
        private void FitCardsToWidth(VisualElement container)
        {
            container.EnableInClassList("actions--wide", !phoneLayout);
            float width = container.contentRect.width;
            if (float.IsNaN(width) || width <= 0f) return;
            if (HasSquares) { LayOutSquares(container, width); return; }
            float minWidth = selected?.Id switch
            {
                "hunting" => 290, "fishing" => 335, "cooking" => 276,
                "leatherworking" => 286, "woodworking" or "runecarving" => 300, _ => CardMinWidth
            };
            int columns = Mathf.Max(1, Mathf.FloorToInt(width / (minWidth + CardGap)));
            if (container.ClassListContains("armor-recipes")) columns = Mathf.Clamp(columns, 1, 2);
            // Fewer cards than columns: use fewer, wider columns so the row reaches the right side.
            int cardCount = container.Children().Count(child => child.ClassListContains("action-card"));
            if (cardCount > 0 && cardCount < columns)
                columns = Mathf.Max(cardCount, Mathf.CeilToInt(width / (CardMaxWidth + CardGap)));
            // Widths are pixel-rounded by UI Toolkit on scaled panels. Keep a small
            // allowance so the last card cannot wrap onto its own row.
            float cardWidth = Mathf.Floor(width / columns - CardGap - 2f);
            foreach (var child in container.Children())
            {
                if (!child.ClassListContains("action-card")) continue;
                var wanted = phoneLayout ? new StyleLength(StyleKeyword.Null) : new StyleLength(cardWidth);
                if (child.style.width != wanted) child.style.width = wanted;
            }
        }

        /// <summary>A hidden card for the lowest-level action not reached yet: its level, never what it is.</summary>
        private bool AddNextUnlockCard(IEnumerable<SkillAction> ahead)
        {
            var upcoming = ahead.Where(a => a != null).ToList();
            if (upcoming.Count == 0) return false;
            if (selected.Id is "woodcutting" or "mining" or "herbalism" or "fishing")
            {
                foreach (var milestone in upcoming.OrderBy(a => a.RequiredLevel).GroupBy(a => a.RequiredLevel).Take(3))
                {
                    var preview = new VisualElement { pickingMode = PickingMode.Ignore };
                    preview.AddToClassList("action-card");
                    preview.AddToClassList("action-card--mystery");
                    GatherLandscape(preview, milestone.First(), true);
                    var caption = new Label(HasSquares ? $"Level {milestone.Key}" : "Undiscovered");
                    caption.AddToClassList("action-card__name");
                    preview.Add(caption);
                    if (!HasSquares) preview.Add(Words($"{(phoneLayout ? "Unlocks at" : "Requires")} {selected.DisplayName} level {milestone.Key}", "action-card__mystery-level"));
                    actionList.Add(preview);
                }
                return true;
            }
            int next = upcoming.Min(a => a.RequiredLevel);
            int count = upcoming.Count(a => a.RequiredLevel == next);
            var card = new VisualElement { tooltip = "Reach this level to find out what it is." };
            card.AddToClassList("action-card");
            card.AddToClassList("action-card--mystery");
            var mark = new Label("?");
            mark.AddToClassList("action-card__mystery-mark");
            var text = new VisualElement();
            text.AddToClassList("action-card__labels");
            var name = new Label(count > 1 ? $"{count} new unlocks" : "Next unlock");
            name.AddToClassList("action-card__name");
            var level = new Label(phoneLayout ? $"Unlocks at level {next}" : $"Requires {selected.DisplayName} level {next}");
            level.AddToClassList("action-card__mystery-level");
            text.Add(name);
            text.Add(level);
            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            heading.Add(mark);
            heading.Add(text);
            card.Add(heading);
            actionList.Add(card);
            return true;
        }

        private VisualElement CreateCard(SkillAction action)
        {
            var card = cards[action] = MakeCard(action, HasSquares);
            card.Root.RegisterCallback<ClickEvent>(_ => OnCardClicked(action));
            return card.Root;
        }

        private ActionCard MakeCard(SkillAction action, bool square, bool front = false)
        {
            var card = new VisualElement { pickingMode = PickingMode.Position };
            card.AddToClassList("action-card");
            RegisterItemTooltip(card, action.Item);

            var top = new VisualElement();
            top.AddToClassList("action-card__top");
            // The name gets the whole row ("Mine Aetherite Ore" collided with a level tag beside it);
            // the level leads the details line, and the output line below names the item.
            // Gathering and crafting cards are named after what they make ("Pine Logs", not "Chop Pine"),
            // the action's own name is the tooltip.
            // An action with several drops (a hunt) is named after itself: "Hunt Chicken", not its leather.
            string cardName = action.Item != null && action.Skill != null && action.Skill.Group != SkillGroup.Combat
                && action.Byproducts.Count == 0 ? action.Item.DisplayName : action.DisplayName;
            // The page says the rest.
            const string hunt = "Hunt ", logs = " Logs";
            if ((square || front) && cardName.StartsWith(hunt, System.StringComparison.Ordinal)) cardName = cardName.Substring(hunt.Length);
            if ((square || front) && HasGatherCard && cardName.EndsWith(logs, System.StringComparison.Ordinal)) cardName = cardName.Substring(0, cardName.Length - logs.Length);
            var name = new Label(cardName) { tooltip = action.DisplayName };
            name.AddToClassList("action-card__name");
            top.Add(name);

            // A cast's XP and catch come from the rod, so its card names the time per cast only.
            var info = new Label(action.CatchesFromTool
                ? "Catch and XP from your rod"
                : CardInfoText(action));
            info.AddToClassList("action-card__info");

            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("action-card__icon-frame");
            var icon = new Image { image = action.Item != null ? action.Item.Icon : null, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            GearPicture.ShowSmall(icon, action.Item?.Icon);
            icon.AddToClassList("action-card__icon");
            icon.style.display = action.Item != null && action.Item.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            iconFrame.Add(icon);
            var labels = new VisualElement();
            labels.AddToClassList("action-card__labels");
            labels.Add(top);
            // The level line, with the banked count (added below) at its right.
            var infoRow = new VisualElement();
            infoRow.AddToClassList("action-card__info-row");
            infoRow.Add(info);
            labels.Add(infoRow);
            // How long one takes for this player, and while it runs, how long is left.
            var time = new Label();
            time.AddToClassList("action-card__time");
            labels.Add(time);
            if (action.Category == "Armor" && action.Item != null)
            {
                string words = ClassDefence.ArmourText(action.Item, "  ·  ");
                // On its box only how much it protects: the panel and its own card say the rest.
                var guard = new Label(square ? "·  " + words.Split("  ·  ")[0] : $"{words}  ·  {action.Item.WearStyleName} {action.Item.RequiredSkillLevel}");
                guard.AddToClassList("armor-guard");
                labels.Add(guard);
            }
            heading.Add(iconFrame);
            heading.Add(labels);

            // What one action uses: a slim row per ingredient, "[icon] 1 × Mint" on the left and how
            // many are in the bank on the right (red when there aren't enough). No caption: the rows
            // read as costs on their own, which keeps crafting cards compact.
            var materials = new VisualElement();
            materials.AddToClassList("action-card__needs");
            bool recipe = square && !HasGatherCard;
            // One or two materials have room for their names. More of them stand beside each other, and their names in the panel and on their own cards.
            materials.EnableInClassList("action-card__needs--many", recipe && action.Ingredients.Count(i => i.item != null) > 2);
            var needs = new List<NeedRow>();
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = ItemImage(ingredient.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                var amount = new Label(recipe && !ingredient.burns ? ingredient.DisplayName : ingredient.CardText);
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                if (recipe) row.Add(have);
                row.Add(amount);
                if (!recipe) row.Add(BankPill(have));
                RegisterItemTooltip(row, ingredient.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = ingredient.item.Id, FishTier = ingredient.fishTier, Quantity = ingredient.quantity,
                    Tooltip = $"Each one {(ingredient.burns ? "burns" : "uses")} {ingredient.quantity} {ingredient.DisplayName}" });
            }

            // What one action gives besides its item, such as a hunt's meat and feathers, in the same
            // row style: "[icon] 1 × Raw Chicken" and how many are in the bank.
            if (!recipe && action.Byproducts.Count > 0)
            {
                var caption = new Label("ALSO GIVES");
                caption.AddToClassList("action-card__needs-caption");
                materials.Add(caption);
            }
            foreach (var drop in action.Byproducts)
            {
                if (drop.item == null || recipe) continue; // the panel says it
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = ItemImage(drop.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                int each = Math.Max(1, drop.quantity);
                var amount = new Label($"{each} × {drop.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankPill(have));
                RegisterItemTooltip(row, drop.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = drop.item.Id, Quantity = each, IsDrop = true,
                    Tooltip = $"Each one also gives {each} {drop.item.DisplayName}" });
            }

            // Lucky finds, such as worms while picking herbs: "[icon] 4% Earthworm" and the bank count.
            if (!recipe && action.ChanceDrops.Count > 0)
            {
                var caption = new Label("SOMETIMES FINDS");
                caption.AddToClassList("action-card__needs-caption");
                materials.Add(caption);
            }
            foreach (var drop in action.ChanceDrops)
            {
                if (drop.item == null || recipe) continue;
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = ItemImage(drop.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                row.AddToClassList("action-card__need--drop");
                string quantity = FindAmount(drop.Minimum, drop.Maximum);
                var amount = new Label($"{drop.chancePercent:0.#}% {quantity}{drop.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankPill(have));
                RegisterItemTooltip(row, drop.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = drop.item.Id, Quantity = 1, IsDrop = true,
                    Tooltip = $"Each time: a {drop.chancePercent:0.#}% chance to find {quantity}{drop.item.DisplayName}" });
            }

            // How many of the item are already in the bank, after the bank symbol.
            var ownedRow = new VisualElement();
            ownedRow.AddToClassList("action-card__owned");
            ownedRow.AddToClassList("action-card__bank-pill");
            ownedRow.Add(BankSymbol());
            var owned = new Label();
            owned.AddToClassList("action-card__owned-count");
            ownedRow.Add(owned);
            var lockLabel = new Label(LevelGate(action));
            lockLabel.AddToClassList("action-card__lock");

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);

            AddScenery(card, action, icon);
            card.Add(heading);
            card.Add(materials);
            if (action.Item != null && action.Item.HasSkillBuff)
            {
                var buff = new Label(recipe ? BuffText(action.Item) : $"Meal bonus: {BuffText(action.Item)}") { tooltip = recipe ? $"Meal bonus: {BuffText(action.Item)}" : "" };
                buff.AddToClassList("action-card__buff");
                card.Add(buff);
            }
            if (!recipe) infoRow.Add(ownedRow); // its corner says it
            // The large one in front of a gathering page says it in full, as everywhere.
            if (front) labels.Add(Words($"Requires {action.Skill.DisplayName} level {action.RequiredLevel}", "gather-card__level"));
            card.Add(lockLabel);
            card.Add(bar);
            Label cornerCount = null;
            // On the ridge the number stands behind the name.
            if (square) (HasGatherCard ? top : card).Add(BankCorner(out cornerCount));

            var made = new ActionCard { Root = card, Name = name, FullName = cardName, Owned = owned, CornerCount = cornerCount, OwnedRow = ownedRow, Materials = materials,
                Needs = needs, Lock = lockLabel, BarFill = fill, Time = time, Info = info, Action = action, IsRecipe = recipe, IsFront = front };
            RefreshCardXp(made);
            RefreshCardTime(action, made);
            return made;
        }

        private string LevelGate(SkillAction action) => phoneLayout ? $"Needs level {action.RequiredLevel}" : $"Requires {action.Skill.DisplayName} level {action.RequiredLevel}";

        private string BuffText(ItemDefinition item)
        {
            string skillName = database?.Get(item.SkillBuffSkillId)?.DisplayName ?? item.SkillBuffSkillId;
            return $"{GameSession.MealBonusText(skillName, item.SkillBuffXpPercent, item.SkillBuffActionSpeedPercent)} · {GameSession.MealMinutesText(item)}";
        }

        /// <summary>The Bank button's chest icon, small, standing for "in your bank".</summary>
        private VisualElement BankSymbol()
        {
            var symbol = new Image { image = SmallPicture.Of(bankIcon), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, tooltip = "In your bank" };
            symbol.AddToClassList("action-card__bank-symbol");
            return symbol;
        }

        /// <summary>"[chest] 20 in bank": a small framed tag so a bank count reads as one, not as a cost.</summary>
        private VisualElement BankPill(Label count)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("action-card__bank-pill");
            pill.Add(BankSymbol());
            pill.Add(count);
            return pill;
        }

        private void OnCardClicked(SkillAction action)
        {
            if (IsCraftingSkill(selected))
            {
                SelectCraftingRecipe(action);
                return;
            }
            if (!action.IsUnlocked(playerSkills)) return;
            SetForecastAction(action);
            if (runner.Current == action) { runner.Stop(); return; }
            if (!runner.HasTool(action)) { OnToolMissing(action); return; }
            if (!runner.HasRoomFor(action)) { OnBankFull(action); return; }
            if (!runner.HasMaterials(action))
            {
                string locked = runner.LockedMaterial(action);
                ShowNotice(locked != null ? TradeRules.LockedMessage(locked) : $"Need {FormatIngredients(action, false)}");
                return;
            }
            runner.TryStart(action);
        }

        private void OnBankFull(SkillAction action)
        {
            string item = action.Item != null ? action.Item.DisplayName : action.DisplayName;
            StoppedBecause($"Bank full: no free slot for {item}");
        }
        private void OnMaterialsMissing(SkillAction action)
        {
            string locked = runner.LockedMaterial(action);
            StoppedBecause(locked != null ? TradeRules.LockedMessage(locked) : $"Out of materials for {action.DisplayName}");
        }
        private void OnToolMissing(SkillAction action) => ShowNotice($"{action.DisplayName} needs {ToolNeeded(action)} in the Tool slot");
        private void OnToolSwapped(SkillAction action) => ShowNotice($"Rod swapped: stopped fishing at {action.DisplayName}. Start again to fish with the new rod.");

        /// <summary>"a Willow Rod or better" for an action that needs a tool tier.</summary>
        private string ToolNeeded(SkillAction action)
        {
            var tool = database?.ToolForTier(action.Skill?.Id, action.RequiredToolTier);
            return tool != null ? $"{WithArticle(tool.DisplayName)} or better" : $"a tier {action.RequiredToolTier} tool";
        }

        private static string WithArticle(string name) => ItemCatalog.WithArticle(name);

        private string FormatIngredients(SkillAction action, bool includeCounts)
        {
            var parts = new List<string>();
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                string amount = includeCounts ? $"{(database != null ? database.Count(inventory, ingredient) : inventory.Count(ingredient.item.Id))}/{ingredient.quantity}" : $"{ingredient.quantity}";
                parts.Add($"{amount} {ingredient.DisplayName}");
            }
            return parts.Count == 0 ? "no materials" : string.Join(" + ", parts);
        }

        /// <summary>"Takes 2.85s  (5% faster)"; "1.2s left of 2.85s" while it runs. The hover box names what makes it faster.</summary>
        /// <summary>"Lv 10  ·  5 XP": the XP is what this player gets, boosts included, as in the crafting side panel.</summary>
        private string CardInfoText(SkillAction action) =>
            $"Lv {action.RequiredLevel}  ·  {(runner != null ? runner.ExperienceFor(action) : action.Xp):N0} XP";

        /// <param name="sources">Where the skill's XP boost comes from. The same for all its cards, so a refresh of many asks only once.</param>
        /// <param name="parts">The words for them, for the same reason.</param>
        private void RefreshCardXp(ActionCard card, List<(string source, int percent)> sources = null, string parts = null)
        {
            if (card?.Info == null || card.Action == null || card.Action.CatchesFromTool || runner == null || currentSession == null) return;
            long boosted = runner.ExperienceFor(card.Action);
            string text = card.IsFront ? $"{boosted:N0} XP" : card.IsRecipe ? $"Level {card.Action.RequiredLevel}  ·  {boosted:N0} XP" : CardInfoText(card.Action);
            if (card.Info.text != text) card.Info.text = text;
            sources ??= currentSession.XpBonusSources(card.Action.Skill.Id);
            parts ??= XpBonusText.Parts(sources);
            card.Info.tooltip = XpBonusText.TooltipWith(card.Action.XpFor(playerSkills), boosted, parts);
            SetTooltipNote(card.Root, boosted != card.Action.XpFor(playerSkills) ? parts : "");
        }

        private void RefreshCardTime(SkillAction action, ActionCard card)
        {
            if (card?.Time == null || runner == null || currentSession == null) return;
            float seconds = runner.DurationFor(action);
            bool running = runner.Current == action && !card.IsFront;
            float left = running ? Mathf.Max(0f, seconds - (float)runner.Elapsed) : 0f;
            var shown = (running ? Mathf.RoundToInt(left * 10f) : -1, seconds);
            if (card.ShownTime == shown) return;
            card.ShownTime = shown;
            string text = card.IsFront ? $"every {ActionTime(seconds)}" : card.IsRecipe ? (action.Category == "Armor" ? "" : "·  ") + (running ? $"{left:0.0}s left" : ActionTime(seconds)) + (action.Quantity > 1 ? $"  ·  ×{action.Quantity}" : "") : running ? $"{left:0.0}s left of {ActionTime(seconds)}" : $"Takes {TimeText(action, seconds)}";
            if (card.IsFront || card.IsRecipe) card.Time.tooltip = TimeText(action, seconds) + (action.Quantity > 1 ? $"\nMakes {action.Quantity} at once." : "");
            if (card.Time.text != text) card.Time.text = text;
        }

        /// <summary>"2.85s  (5% faster)".</summary>
        private static string TimeText(SkillAction action, float seconds) =>
            !action.CatchesFromTool && seconds < action.Duration - 0.004f ? $"{ActionTime(seconds)}  ({(1f - seconds / action.Duration) * 100f:0}% faster)" : ActionTime(seconds);

        private static string ActionTime(float seconds) =>
            seconds >= 60f ? $"{(int)(seconds / 60f)}m {seconds % 60f:0.#}s" : $"{seconds:0.##}s";

        private void RefreshCards()
        {
            if (selected == null) return; // another page is open: choosing a skill builds its cards anew
            RefreshFishingPanel();
            var sources = currentSession?.XpBonusSources(selected.Id);
            string parts = XpBonusText.Parts(sources);
            foreach (var (action, card) in cards) RefreshCard(action, card, sources, parts);
            RefreshGatherCard();
        }

        private void RefreshCard(SkillAction action, ActionCard card, List<(string source, int percent)> sources = null, string parts = null)
        {
            bool unlocked = action.IsUnlocked(playerSkills);
            bool active = runner.Current == action;
            card.Root.EnableInClassList("action-card--locked", !unlocked);
            card.Root.EnableInClassList("action-card--active", active);
            card.Root.EnableInClassList("action-card--selected", IsCraftingSkill(action.Skill) && action == selectedCraftingRecipe);
            // Unlocked by level but missing the tool (a fishing rod): the lock line names the tool.
            bool hasTool = runner.HasTool(action);
            card.Lock.text = unlocked ? $"Needs {ToolNeeded(action)}" : LevelGate(action);
            bool small = IsSmall(card.Root), missing = false;
            card.Lock.style.display = small || unlocked && hasTool ? DisplayStyle.None : DisplayStyle.Flex;
            bool showOwned = action.Item != null && (unlocked || IsCraftingSkill(action.Skill));
            card.OwnedRow.style.display = showOwned ? DisplayStyle.Flex : DisplayStyle.None;
            if (showOwned)
            {
                long banked = inventory.Count(action.Item.Id);
                // Most actions make one; only say how many when it's more.
                card.Owned.text = action.Quantity > 1 ? $"{banked:N0} in bank  ·  makes {action.Quantity}" : $"{banked:N0} in bank";
                card.OwnedRow.tooltip = $"{banked:N0} {action.Item.DisplayName} in your bank";
            }
            card.Materials.style.display = small || card.Needs.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var need in card.Needs)
            {
                long have = need.FishTier > 0 ? database.Count(inventory, new RecipeIngredient(database.FindItem(need.ItemId), need.Quantity, need.FishTier)) : inventory.Count(need.ItemId);
                need.Have.text = card.IsRecipe ? $"{BankView.ShortCount(have)}/{need.Quantity:N0}" : phoneLayout ? $"{have:N0}" : $"{have:N0} in bank"; // on a phone the name needs the room, and the chest says it too
                bool isShort = !need.IsDrop && have < need.Quantity;
                missing |= isShort;
                need.Root.EnableInClassList("action-card__need--missing", isShort);
                need.Root.tooltip = $"{need.Tooltip}. You have {have:N0} in your bank.";
            }
            RefreshSquare(card, unlocked, missing);
            RefreshCardTime(action, card);
            if (action.Skill.Id == selected.Id) RefreshCardXp(card, sources, parts); else RefreshCardXp(card);
            if (!active) SetMovingFill(card.BarFill, 0f);
        }

        /// <summary>
        /// Fills a bar that moves every frame (the action progress bars). The fill keeps its full
        /// width and is scaled from its left edge instead, so each frame only repaints it: a width
        /// change would re-lay out the whole panel 60 times a second. The bar clips the fill.
        /// </summary>
        private static void SetMovingFill(VisualElement fill, float fraction)
        {
            fill.pickingMode = PickingMode.Ignore;
            fill.style.width = Length.Percent(100);
            fill.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50));
            // Never exactly 0: a zero scale can't be inverted for picking. 0.0001 is invisible.
            fill.style.scale = new Scale(new Vector3(Mathf.Clamp(fraction, 0.0001f, 1f), 1f, 1f));
        }
    }
}
