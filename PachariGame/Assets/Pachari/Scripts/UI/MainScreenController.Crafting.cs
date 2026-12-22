using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class MainScreenController
    {
        // The items shown in the crafting panel's big icons, for their tooltips.
        private ItemDefinition craftingSelectedItem, craftingActiveItem;
        private VisualElement craftingPanels, craftingActivePanel, craftingInputs, craftingOutputs;
        private VisualElement resourceChangeBar, resourceChangeItems, resourceChangeRow;
        private readonly Dictionary<string, ActionResourceDelta> pendingResourceChanges = new(StringComparer.Ordinal);
        private Label craftingSelectedName, craftingSelectedSummary, craftingSelectedStatus;
        private Label craftingActiveName, craftingActiveSkill, craftingActiveStatus, craftingProgressTime;
        private Label resourceChangeTitle;
        private Image craftingSelectedIcon, craftingActiveIcon;
        private VisualElement craftingProgressFill;
        private string pendingResourceTitle;
        private int pendingResourceCompletions;
        private float resourceChangeFlushTimer;
        private bool resourceChangesDirty;
        private const float ResourceChangeRefreshInterval = 1.25f;
        private Button craftingCreateButton, craftingStopButton;
        private VisualElement craftingUiRoot;
        private SkillAction selectedCraftingRecipe;
        private readonly Dictionary<string, string> selectedCraftingRecipeIds = new(StringComparer.Ordinal);

        private void InitializeCraftingUi(VisualElement root)
        {
            stationTabs = root.Q("station-tabs");
            armorSetTabs = root.Q("armor-set-tabs");
            craftingPanels = root.Q("crafting-panels");
            craftingActivePanel = root.Q("crafting-active-panel");
            craftingInputs = root.Q("crafting-inputs");
            craftingOutputs = root.Q("crafting-outputs");
            craftingSelectedIcon = root.Q<Image>("crafting-selected-icon");
            RegisterItemTooltip(craftingSelectedIcon, () => craftingSelectedItem);
            RegisterItemTooltip(craftingSelectedSummary, () => craftingSelectedItem);
            craftingSelectedName = root.Q<Label>("crafting-selected-name");
            craftingSelectedSummary = root.Q<Label>("crafting-selected-summary");
            craftingSelectedStatus = root.Q<Label>("crafting-selected-status");
            craftingActiveIcon = root.Q<Image>("crafting-active-icon");
            RegisterItemTooltip(craftingActiveIcon, () => craftingActiveItem);
            craftingActiveName = root.Q<Label>("crafting-active-name");
            craftingActiveSkill = root.Q<Label>("crafting-active-skill");
            craftingActiveStatus = root.Q<Label>("crafting-active-status");
            craftingProgressFill = root.Q("crafting-progress-fill");
            craftingProgressTime = root.Q<Label>("crafting-progress-time");
            craftingCreateButton = root.Q<Button>("crafting-create");
            craftingStopButton = root.Q<Button>("crafting-stop");
            resourceChangeBar = root.Q("resource-change-bar");
            resourceChangeItems = root.Q("resource-change-items");
            resourceChangeRow = root.Q("resource-change-row");
            resourceChangeTitle = root.Q<Label>("resource-change-title");

            if (craftingUiRoot == root) return;
            craftingUiRoot = root;
            if (craftingCreateButton != null) craftingCreateButton.clicked += StartSelectedCraftingRecipe;
            if (craftingStopButton != null) craftingStopButton.clicked += () => runner?.Stop();
        }

        private static bool IsCraftingSkill(SkillDefinition skill) => skill != null && skill.Group == SkillGroup.Crafting;

        private VisualElement stationTabs;
        private VisualElement armorSetTabs;

        /// <summary>Only build tiles for the chosen category. The active job is independent of browsing.</summary>
        private void BuildCraftingRecipeList()
        {
            actionTabs?.Clear();
            if (actionTabs != null) actionTabs.style.display = DisplayStyle.None;
            actionList.Clear();
            SetDisplay(craftingPanels, true);

            var recipes = selected.Actions.Where(action => action != null).Concat(currentSession.Secrets.KnownOf(selected)).ToList();
            if (selected.Id == "smithing")
                recipes = recipes.OrderBy(a => a.Category switch
                {
                    "Smelting" => 0,
                    SkillAction.GlasswareCategory => 1,
                    "Arrowheads" => 2,
                    "Bolt Heads" => 3,
                    _ => 4
                }).ToList();
            RestoreSelectedCraftingRecipe(recipes);
            if (recipes.Count == 0)
            {
                actionsEmpty.text = "No recipes are available for this skill yet.";
                actionsEmpty.style.display = DisplayStyle.Flex;
                if (actionsHint != null) actionsHint.style.display = DisplayStyle.None;
                RefreshCraftingPanels();
                return;
            }

            var categories = new List<(string Name, List<SkillAction> Recipes)>();
            foreach (var recipe in recipes)
            {
                string name = string.IsNullOrWhiteSpace(recipe.Category) ? "Recipes" : recipe.Category;
                int index = categories.FindIndex(category => string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                {
                    categories.Add((name, new List<SkillAction> { recipe }));
                }
                else categories[index].Recipes.Add(recipe);
            }

            // Categories sit in a row of tabs above the recipes, as in Woodworking and Cooking. Armor
            // (Smithing, Leatherworking, Weaving) is one of those tabs; picking it shows a second row with
            // one tile per armor set, each with the level it unlocks at.
            SetDisplay(stationTabs, true);
            armorSetTabs.Clear();
            SetDisplay(armorSetTabs, false);
            var openers = new List<(List<SkillAction> Recipes, Action Open)>();

            void Highlight(VisualElement row, VisualElement chosen)
            {
                foreach (var child in row.Children())
                    child.EnableInClassList("station-tab--selected", child == chosen);
            }

            void ShowRecipes(List<SkillAction> group, bool armour)
            {
                actionList.EnableInClassList("armor-recipes", armour);
                craftingPanels.EnableInClassList("armor-panel", armour);
                cards.Clear();
                actionList.Clear();
                shownProgress = -1;
                // An armor set is one tile already, so its pieces always stay together.
                int low = FoldLowCards(armour ? new List<SkillAction>() : group);
                foreach (var recipe in group.OrderBy(r => r.RequiredLevel))
                {
                    if (foldedCards.Contains(recipe)) continue;
                    if (recipe.IsUnlocked(playerSkills)) actionList.Add(CreateCard(recipe));
                    else
                    {
                        var hidden = new Button(() => SelectCraftingRecipe(recipe));
                        var heading = new VisualElement { pickingMode = PickingMode.Ignore };
                        heading.AddToClassList("action-card__heading");
                        var mark = new Label("?") { pickingMode = PickingMode.Ignore };
                        mark.AddToClassList("action-card__mystery-mark");
                        var level = new Label($"Unlocks at level {recipe.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                        level.AddToClassList("action-card__mystery-level");
                        heading.Add(mark);
                        heading.Add(level);
                        hidden.Add(heading);
                        hidden.AddToClassList("action-card");
                        hidden.AddToClassList("action-card--mystery");
                        actionList.Add(hidden);
                    }
                }
                AddLowCardsLine(low);
                SelectCraftingRecipe(group.Contains(selectedCraftingRecipe) && !foldedCards.Contains(selectedCraftingRecipe) ? selectedCraftingRecipe : group.First(r => !foldedCards.Contains(r)));
                FitCardsToWidth(actionList);
                if (skillDetail is ScrollView scroll) scroll.scrollOffset = Vector2.zero;
            }

            Button Tab(string name, Texture2D art, string extraClass = null)
            {
                var button = new Button();
                button.AddToClassList("station-tab");
                if (extraClass != null) button.AddToClassList(extraClass);
                var icon = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("station-tab__art");
                button.Add(icon);
                var label = new Label(name) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("station-tab__name");
                button.Add(label);
                return button;
            }

            foreach (var category in categories)
            {
                if (category.Name != "Armor")
                {
                    var group = category.Recipes;
                    var face = group.OrderBy(a => a.RequiredLevel).First();
                    var tab = Tab(category.Name, face.IsUnlocked(playerSkills) ? face.Item?.Icon : selected.Icon);
                    tab.tooltip = $"{group.Count(a => a.IsUnlocked(playerSkills))} / {group.Count} recipes unlocked";
                    void OpenCategory()
                    {
                        Highlight(stationTabs, tab);
                        SetDisplay(armorSetTabs, false);
                        ShowRecipes(group.OrderBy(a => a.RequiredLevel).ToList(), false);
                    }
                    tab.clicked += OpenCategory;
                    stationTabs.Add(tab);
                    openers.Add((group, OpenCategory));
                    continue;
                }

                // One tile per armor set: the chest piece's art, the material's name, the level.
                var sets = new List<(Button Tile, List<SkillAction> Pieces, SkillAction Body)>();
                foreach (var set in category.Recipes.GroupBy(a => a.Item.RequiredSkillLevel).OrderBy(g => g.Min(a => a.RequiredLevel)))
                {
                    var pieces = set.OrderBy(a => a.RequiredLevel).ThenBy(a => a.Item.EquipmentSlot).ToList();
                    var body = pieces.FirstOrDefault(p => p.Item.EquipmentSlot == EquipmentSlot.Chest) ?? pieces[0];
                    string name = body.Ingredients.FirstOrDefault().item?.DisplayName ?? body.Item.DisplayName;
                    foreach (var suffix in new[] { " Bar", " Leather", " Cloth" })
                        if (name.EndsWith(suffix, StringComparison.Ordinal)) name = name.Substring(0, name.Length - suffix.Length);
                    var first = pieces[0];
                    bool unlocked = first.IsUnlocked(playerSkills);
                    var tile = Tab(name, unlocked ? (body.IsUnlocked(playerSkills) ? body : first).Item?.Icon : selected.Icon, "armor-tier");
                    if (unlocked && SmithingArmourSet.ForPiece(body.Item.Id) != null) RegisterItemTooltip(tile, first.Item);
                    tile.EnableInClassList("armor-tier--locked", !unlocked);
                    var gate = new Label($"Lv {first.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                    gate.AddToClassList("armor-tier__level");
                    tile.Add(gate);
                    tile.tooltip = unlocked
                        ? $"{name} · {selected.DisplayName} {first.RequiredLevel} · {pieces.Sum(p => p.Item.CombatGuard)} defence in all"
                        : $"Unlocks at {selected.DisplayName} level {first.RequiredLevel}";
                    armorSetTabs.Add(tile);
                    sets.Add((tile, pieces, first));
                }
                if (sets.Count == 0) continue;

                // The Armor tab shows the best set the player can make.
                var best = sets.LastOrDefault(s => s.Body.IsUnlocked(playerSkills));
                if (best.Tile == null) best = sets[0];
                var armorTab = Tab("Armor", best.Body.IsUnlocked(playerSkills) ? best.Body.Item?.Icon : selected.Icon);
                armorTab.tooltip = $"{sets.Count(s => s.Body.IsUnlocked(playerSkills))} / {sets.Count} armor sets unlocked";
                stationTabs.Add(armorTab);
                foreach (var entry in sets)
                {
                    var (tile, pieces, _) = entry;
                    void OpenSet()
                    {
                        Highlight(stationTabs, armorTab);
                        SetDisplay(armorSetTabs, true);
                        Highlight(armorSetTabs, tile);
                        ShowRecipes(pieces, true);
                    }
                    tile.clicked += OpenSet;
                    openers.Add((pieces, OpenSet));
                }
                // Picking Armor reopens the set looked at last, or the best one unlocked.
                armorTab.clicked += () =>
                {
                    var shown = sets.FirstOrDefault(s => s.Tile.ClassListContains("station-tab--selected"));
                    var target = shown.Tile != null ? shown : sets.FirstOrDefault(s => s.Pieces.Contains(selectedCraftingRecipe));
                    if (target.Tile == null) target = best;
                    openers.First(o => o.Recipes == target.Pieces).Open();
                };
            }

            // Open the category (or armor set) holding the recipe picked last time.
            (openers.FirstOrDefault(o => o.Recipes.Contains(selectedCraftingRecipe)).Open ?? openers.FirstOrDefault().Open)?.Invoke();
            SetDisplay(actionsEmpty, false);
            SetDisplay(actionsHint, false);
        }

        private void RestoreSelectedCraftingRecipe(List<SkillAction> recipes)
        {
            selectedCraftingRecipe = null;
            if (recipes.Count == 0) return;
            if (runner?.Current != null && runner.Current.Skill == selected)
                selectedCraftingRecipe = runner.Current;
            if (selectedCraftingRecipe == null && selectedCraftingRecipeIds.TryGetValue(selected.Id, out var recipeId))
                selectedCraftingRecipe = recipes.FirstOrDefault(action => action.Id == recipeId && action.IsUnlocked(playerSkills));
            if (selectedCraftingRecipe == null)
            {
                // The first look goes to the best thing the player can make now, not to the first recipe of the game.
                selectedCraftingRecipe = recipes.Where(action => action.Category == recipes[0].Category && action.IsUnlocked(playerSkills))
                    .OrderByDescending(action => runner != null && runner.HasMaterials(action)).ThenByDescending(action => action.RequiredLevel).FirstOrDefault()
                    ?? recipes.FirstOrDefault(action => action.IsUnlocked(playerSkills)) ?? recipes[0];
            }
            selectedCraftingRecipeIds[selected.Id] = selectedCraftingRecipe.Id;
        }

        private void SelectCraftingRecipe(SkillAction action)
        {
            if (!IsCraftingSkill(selected) || action == null || action.Skill != selected) return;
            selectedCraftingRecipe = action;
            selectedCraftingRecipeIds[selected.Id] = action.Id;
            // Browsing another station must not change the rates for work still in progress.
            if (runner?.Current == null) SetForecastAction(action.IsUnlocked(playerSkills) ? action : null);
            RefreshCards();
            RefreshCraftingPanels();
        }

        /// <summary>"You need more Cotton first: Herbalism, level 5." or "You need fine fish first: Misty Falls in Fishing."</summary>
        internal static string MissingText(RecipeIngredient need, ItemPlace place, bool hasSome)
        {
            if (need.item == null) return "You need more materials first.";
            string what = need.IsAnyFish ? (hasSome ? "more " : "") + $"{RecipeIngredient.TierName(need.fishTier)} fish" : $"more {need.DisplayName}";
            return $"You need {what} first" + (place != null ? $": {place.Beside(need.item)}." : ".");
        }

        /// <summary>
        /// The material to get next for a recipe and where it is found: the first one the player can get now, else the first one a
        /// skill gives at a later level. An empty one when nothing is missing.
        /// </summary>
        internal static (RecipeIngredient need, ItemPlace place) NextMissing(GameSession session, SkillDatabase database, SkillAction action)
        {
            var missing = action.Ingredients.Where(i => i.item != null && database.Count(session.Inventory, i) < i.quantity)
                .Select(i => (need: i, place: ItemPlaces.Find(session, database, i))).ToList();
            foreach (var found in missing) if (found.place?.Open == true) return found;
            foreach (var found in missing) if (found.place?.Link?.Group == SearchGroup.Skills) return found;
            return missing.FirstOrDefault();
        }

        // The material the selected recipe still needs and the page the button opens for it.
        private (ItemDefinition item, SearchEntry link, string button)? missingMaterial;

        // "Get Cotton" where the player can get it now; else to the skill that gives it later.
        private string GetButtonText(RecipeIngredient need, ItemPlace place) =>
            !place.Open ? $"Go to {database.Get(place.Link.Id)?.DisplayName}" : need.IsAnyFish ? $"Get {RecipeIngredient.TierName(need.fishTier)} fish" : $"Get {need.item.DisplayName}";

        private void StartSelectedCraftingRecipe()
        {
            var action = selectedCraftingRecipe;
            if (action == null || runner == null) return;
            if (runner.Current == action)
            {
                runner.Stop();
                return;
            }
            if (missingMaterial is { link: not null } missing)
            {
                bool idle = runner.Current == null && !currentSession.Combat.IsActive; // work that runs is never stopped by this
                if (!idle || !GatherFor(missing.item, action)) OpenFound(missing.link);
                return;
            }
            if (!action.IsUnlocked(playerSkills))
            {
                craftingSelectedStatus.text = $"Needs {action.Skill.DisplayName} level {action.RequiredLevel}.";
                return;
            }
            if (!runner.HasTool(action))
            {
                craftingSelectedStatus.text = $"Equip {ToolNeeded(action)} to make this.";
                return;
            }
            if (!runner.HasMaterials(action))
            {
                string locked = runner.LockedMaterial(action);
                craftingSelectedStatus.text = locked != null ? TradeRules.LockedMessage(locked) : $"Missing materials: {FormatIngredients(action, true)}.";
                return;
            }
            if (!runner.HasRoomFor(action))
            {
                craftingSelectedStatus.text = "Your bank is full. Make room before crafting.";
                return;
            }
            if (!runner.TryStart(action))
            {
                RefreshCraftingPanels();
                return;
            }
            SetForecastAction(action);
        }


        private void RefreshCraftingPanels()
        {
            RefreshCauldrons();
            if (!IsCraftingSkill(selected))
            {
                SetDisplay(craftingPanels, false);
                return;
            }
            SetDisplay(craftingPanels, true);
            if (selectedCraftingRecipe == null)
            {
                craftingSelectedIcon.image = null;
                craftingSelectedName.text = "Select a recipe";
                GearLook.MarkName(craftingSelectedName, null);
                craftingSelectedSummary.text = "Choose a recipe to see its materials and rewards.";
                craftingSelectedStatus.text = "Select a recipe to begin.";
                craftingInputs.Clear();
                craftingOutputs.Clear();
                missingMaterial = null;
                craftingCreateButton.SetEnabled(false);
                craftingCreateButton.text = "Make";
                UpdateCraftingProgress();
                return;
            }

            var action = selectedCraftingRecipe;
            if (!action.IsUnlocked(playerSkills))
            {
                craftingSelectedIcon.image = null;
                craftingSelectedItem = null;
                craftingSelectedName.text = "???";
                GearLook.MarkName(craftingSelectedName, null);
                craftingSelectedSummary.text = $"Unlocks at {action.Skill.DisplayName} level {action.RequiredLevel}.";
                craftingSelectedStatus.text = string.Empty;
                craftingInputs.Clear();
                craftingOutputs.Clear();
                missingMaterial = null;
                craftingCreateButton.text = "Locked";
                craftingCreateButton.SetEnabled(false);
                UpdateCraftingProgress();
                return;
            }
            ItemDefinition primaryOutput = action.Item;
            ItemDefinition firstOutput = primaryOutput ?? action.Byproducts.FirstOrDefault(drop => drop.item != null).item;
            craftingSelectedIcon.image = firstOutput != null ? firstOutput.Icon : null;
            craftingSelectedItem = firstOutput;
            craftingSelectedName.text = primaryOutput != null ? primaryOutput.DisplayName : action.DisplayName;
            GearLook.MarkName(craftingSelectedName, primaryOutput);

            long outputQuantity = primaryOutput != null ? runner.OutputQuantityFor(action, action.Quantity) : 0;
            string summary = $"Takes {ActionTime(runner.DurationFor(action))} · +{runner.ExperienceFor(action):N0} XP";
            if (primaryOutput != null)
            {
                summary += $" · worth {primaryOutput.BaseValue * outputQuantity:N0} gold"; // how many it makes stands under MAKES
                if (ItemRoutes.UsedInLine(database, primaryOutput) is { Length: > 0 } uses) summary += "\n" + uses;
            }
            if (action.Category == "Armor" && primaryOutput != null)
                summary += $"\n{ClassDefence.ArmourText(primaryOutput)} · needs {primaryOutput.WearStyleName} {primaryOutput.RequiredSkillLevel} to wear";
            var armourSet = SmithingArmourSet.ForPiece(primaryOutput?.Id);
            if (armourSet != null) summary += $"\n{armourSet.Name} set ({armourSet.CountWorn(equipment)}/4 worn) · {armourSet.Effect}";
            craftingSelectedSummary.text = summary;
            craftingSelectedSummary.tooltip = XpBonusText.Tooltip(action.Xp, runner.ExperienceFor(action), currentSession?.XpBonusSources(action.Skill.Id));
            SetTooltipNote(craftingSelectedSummary, XpBonusText.Parts(runner.ExperienceFor(action) != action.Xp ? currentSession?.XpBonusSources(action.Skill.Id) : null));

            craftingInputs.Clear();
            if (action.Ingredients.Count == 0) AddCraftingNote(craftingInputs, "No materials required.");
            else
                foreach (var ingredient in action.Ingredients)
                    if (ingredient.item != null)
                        AddCraftingItemRow(craftingInputs, ingredient.item, ingredient.quantity,
                            database != null ? database.Count(inventory, ingredient) : inventory.Count(ingredient.item.Id), true, ingredient.fishTier, LevelsFor(ingredient));

            craftingOutputs.Clear();
            if (primaryOutput != null)
                AddCraftingItemRow(craftingOutputs, primaryOutput, (int)Math.Min(int.MaxValue, outputQuantity),
                    inventory.Count(primaryOutput.Id), false);
            foreach (var drop in action.Byproducts)
                if (drop.item != null)
                {
                    long quantity = runner.OutputQuantityFor(action, Math.Max(1, drop.quantity));
                    AddCraftingItemRow(craftingOutputs, drop.item, (int)Math.Min(int.MaxValue, quantity),
                        inventory.Count(drop.item.Id), false);
                }
            if (primaryOutput == null && action.Byproducts.Count == 0) AddCraftingNote(craftingOutputs, "No item output.");

            bool unlocked = action.IsUnlocked(playerSkills);
            bool hasTool = runner.HasTool(action);
            bool hasMaterials = runner.HasMaterials(action);
            bool hasRoom = runner.HasRoomFor(action);
            var next = hasMaterials || currentSession == null ? default : NextMissing(currentSession, database, action);
            if (!unlocked) craftingSelectedStatus.text = $"Needs {action.Skill.DisplayName} level {action.RequiredLevel}.";
            else if (!hasTool) craftingSelectedStatus.text = $"Needs {ToolNeeded(action)}.";
            else if (!hasMaterials) craftingSelectedStatus.text = MissingText(next.need, next.place, next.need.item != null && database.Count(inventory, next.need) > 0);
            else if (!hasRoom) craftingSelectedStatus.text = "Your bank is full. Make room before crafting.";
            else craftingSelectedStatus.text = "Ready to make." + (WillLastLine(action) is { } last ? " " + last + "." : "");
            bool making = runner.Current == action;
            if (making) craftingSelectedStatus.text = "Making one after another." + (WillLastLine(action) is { } left ? " " + left + "." : "");
            // Without the materials the button takes the player to the first one that is missing.
            missingMaterial = making || !unlocked || !hasTool || hasMaterials || runner.LockedMaterial(action) != null || next.place == null || !next.place.Open && next.place.Link?.Group != SearchGroup.Skills ? null
                : (next.need.item, next.place.Link, GetButtonText(next.need, next.place));
            craftingCreateButton.SetEnabled(making || missingMaterial?.link != null || (unlocked && hasTool && hasMaterials && hasRoom));
            craftingCreateButton.text = making ? "Stop" : missingMaterial?.link != null ? missingMaterial.Value.button : action.Skill.Id == Cauldrons.SkillId ? "Brew by hand" : "Make";
            craftingCreateButton.EnableInClassList("button--primary", !making);
            UpdateCraftingProgress();
        }

        // The levels that are missing for a material: "Needs Smithing 52", and "Coal needs Mining 10" for what it is made from.
        private string LevelsFor(RecipeIngredient need) => currentSession == null ? "" : string.Join("\n",
            QuestGoods.MissingFor(currentSession, database, need).Select(l => l.item == need.item ? $"Needs {l.skill.DisplayName} {l.level}" : QuestBoardWords.Needs(l.item, l.skill, l.level)));

        private void AddCraftingItemRow(VisualElement container, ItemDefinition item, int quantity, long owned, bool input, int fishTier = 0, string levels = "")
        {
            var row = new VisualElement();
            row.AddToClassList("crafting-item-row");
            bool missing = input && owned < quantity;
            row.EnableInClassList("crafting-item-row--missing", missing);
            var icon = new Image { image = ItemImage(item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("crafting-item-row__icon");
            var details = new VisualElement();
            details.AddToClassList("crafting-item-row__details");
            var name = new Label(fishTier > 0 ? new RecipeIngredient(item, quantity, fishTier).DisplayName : item.DisplayName);
            name.AddToClassList("crafting-item-row__name");
            GearLook.MarkName(name, item);
            var quantityText = input ? $"Needs {quantity:N0} · You have {owned:N0}" : $"Makes {quantity:N0} · You have {owned:N0}";
            var amount = new Label(quantityText);
            amount.AddToClassList("crafting-item-row__amount");
            details.Add(name);
            details.Add(amount);
            if (levels.Length > 0) details.Add(Words(levels, "crafting-item-row__levels"));
            row.Add(icon);
            row.Add(details);
            RegisterItemTooltip(row, item);
            MakeItemLink(row, item);
            container.Add(row);
        }

        private static void AddCraftingNote(VisualElement container, string message)
        {
            var note = new Label(message);
            note.AddToClassList("crafting-panel__note");
            container.Add(note);
        }

        // What the panel says now: its words are only made again when a number in them changes, not in every frame.
        private (SkillAction action, int tenths, int percent, float duration) shownCrafting;

        private void UpdateCraftingProgress()
        {
            var current = runner?.Current;
            bool active = current != null && IsCraftingSkill(current.Skill);
            // The panel above already shows the picked recipe while it is made; this one is for work on another recipe.
            SetDisplay(craftingActivePanel, active && current != selectedCraftingRecipe);
            if (!active)
            {
                craftingActiveItem = null;
                shownCrafting = default;
                craftingStopButton?.SetEnabled(false);
                return;
            }

            float duration = runner.CurrentDuration, remaining = Mathf.Max(0, duration - (float)runner.Elapsed), progress = runner.Progress;
            SetMovingFill(craftingProgressFill, progress);
            var now = (current, Mathf.RoundToInt(remaining * 10f), Mathf.RoundToInt(progress * 100f), duration);
            if (now == shownCrafting) return;
            shownCrafting = now;

            ItemDefinition output = current.Item ?? current.Byproducts.FirstOrDefault(drop => drop.item != null).item;
            craftingActiveIcon.image = output != null ? output.Icon : null;
            craftingActiveItem = output;
            craftingActiveName.text = output != null ? output.DisplayName : current.DisplayName;
            craftingActiveSkill.text = current.Skill.DisplayName;
            craftingActiveStatus.text = "Making one after another." + (WillLastLine(current) is { } last ? "\n" + last : "");
            craftingProgressTime.text = $"{remaining:0.0}s left of {ActionTime(duration)} · {progress:P0} complete";
            craftingStopButton?.SetEnabled(true);
        }

        private void OnActionResourcesChanged(SkillAction action, int completions,
            IReadOnlyDictionary<string, ActionResourceDelta> changes)
        {
            if (action == null || changes == null || changes.Count == 0 || resourceChangeItems == null) return;
            string title = $"{action.Skill.DisplayName} · {action.DisplayName}";
            if (pendingResourceChanges.Count > 0 && !string.Equals(pendingResourceTitle, title, StringComparison.Ordinal))
                FlushActionResourceChanges();
            pendingResourceTitle = title;
            pendingResourceCompletions += completions;
            foreach (var pair in changes)
            {
                pendingResourceChanges.TryGetValue(pair.Key, out var current);
                pendingResourceChanges[pair.Key] = new ActionResourceDelta(
                    current.Consumed + pair.Value.Consumed, current.Gained + pair.Value.Gained);
            }
            resourceChangesDirty = true;
            if (resourceChangeFlushTimer >= ResourceChangeRefreshInterval || resourceChangeItems.childCount == 0)
                FlushActionResourceChanges();
        }

        private void TickResourceChangeTracker(float deltaSeconds)
        {
            resourceChangeFlushTimer += deltaSeconds;
            if (resourceChangesDirty && resourceChangeFlushTimer >= ResourceChangeRefreshInterval)
                FlushActionResourceChanges();
        }

        private void FlushActionResourceChanges()
        {
            resourceChangeItems.Clear();
            if (resourceChangeTitle != null)
            {
                resourceChangeTitle.text = pendingResourceCompletions > 1
                    ? $"{pendingResourceTitle} · {pendingResourceCompletions} actions"
                    : pendingResourceTitle ?? "LAST ACTION";
            }
            foreach (var pair in pendingResourceChanges
                         .Select(change => (Change: change.Value, Item: database?.FindItem(change.Key), Id: change.Key))
                         .OrderBy(change => change.Item?.DisplayName ?? change.Id, StringComparer.OrdinalIgnoreCase))
            {
                var row = new VisualElement();
                row.AddToClassList("resource-change-entry");
                var picture = ItemImage(pair.Item);
                if (picture != null)
                {
                    var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("resource-change-entry__icon");
                    row.Add(icon);
                }
                string name = pair.Item?.DisplayName ?? pair.Id;
                if (pair.Change.Consumed > 0)
                {
                    var loss = new Label($"−{pair.Change.Consumed:N0} {name}");
                    loss.AddToClassList("resource-change-entry__loss");
                    row.Add(loss);
                }
                if (pair.Change.Gained > 0)
                {
                    var gain = new Label($"+{pair.Change.Gained:N0} {name}");
                    gain.AddToClassList("resource-change-entry__gain");
                    row.Add(gain);
                    if (inventory != null)
                    {
                        var banked = new Label($"{inventory.Count(pair.Id):N0} in bank");
                        banked.AddToClassList("resource-change-entry__bank");
                        row.Add(banked);
                    }
                }
                resourceChangeItems.Add(row);
                if (picture != null && pair.Change.Gained > 0) lively?.Pop(row[0]);
            }
            RefreshBottomBarVisibility();
            pendingResourceChanges.Clear();
            pendingResourceCompletions = 0;
            resourceChangesDirty = false;
            resourceChangeFlushTimer = 0;
            pendingResourceTitle = null;
        }

        private void RefreshBottomBarVisibility()
        {
            // Phones skip the "last action" row: the item pop-ups already show what each action gave.
            bool hasResourceChanges = !phoneLayout && resourceChangeItems != null && resourceChangeItems.childCount > 0 && runner?.Current != null
                && currentSession?.Raids.IsFighting != true && currentSession?.Tower.IsRunning != true; // the work waits while one of these goes on
            if (resourceChangeRow != null) SetDisplay(resourceChangeRow, hasResourceChanges);
            resourceChangeRow?.EnableInClassList("resource-change-bar__row--alone", !IsForecastShown);
            // On a computer the bar is always there and always as high, so the page never moves (NowBar).
            resourceChangeBar?.EnableInClassList("resource-change-bar--steady", !phoneLayout);
            if (resourceChangeBar != null) SetDisplay(resourceChangeBar, !phoneLayout || IsForecastShown);
        }

        private void ResetCraftingUi()
        {
            skillScrolls.Clear();
            scrolledSkillId = null;
            selectedCraftingRecipe = null;
            selectedCraftingRecipeIds.Clear();
            resourceChangeItems?.Clear();
            pendingResourceChanges.Clear();
            pendingResourceCompletions = 0;
            resourceChangesDirty = false;
            resourceChangeFlushTimer = 0;
            SetDisplay(resourceChangeRow, false);
            SetDisplay(craftingPanels, false);
            SetDisplay(resourceChangeBar, false);
        }
    }
}
