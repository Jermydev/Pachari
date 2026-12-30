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
        private Label craftingSelectedName, craftingSelectedSummary, craftingSelectedStatus;
        private Label craftingActiveName, craftingActiveSkill, craftingActiveStatus, craftingProgressTime;
        private Image craftingSelectedIcon, craftingActiveIcon;
        private VisualElement craftingProgressFill;
        private Button craftingCreateButton, craftingStopButton;
        private VisualElement craftingUiRoot;
        private SkillAction selectedCraftingRecipe;
        private readonly Dictionary<string, string> selectedCraftingRecipeIds = new(StringComparer.Ordinal);

        private void InitializeCraftingUi(VisualElement root)
        {
            stationTabs = root.Q("station-tabs");
            stationKinds = root.Q("station-kinds");
            armorSetTabs = root.Q("armor-set-tabs");
            craftingPanels = root.Q("crafting-panels");
            craftingActivePanel = root.Q("crafting-active-panel");
            craftingInputs = root.Q("crafting-inputs");
            craftingOutputs = root.Q("crafting-outputs");
            craftingSelectedIcon = root.Q<Image>("crafting-selected-icon");
            RegisterItemTooltip(craftingSelectedIcon?.parent, () => craftingSelectedItem); // the picture and the words beside it
            craftingSelectedName = root.Q<Label>("crafting-selected-name");
            craftingSelectedSummary = root.Q<Label>("crafting-selected-summary");
            craftingSelectedStatus = root.Q<Label>("crafting-selected-status");
            craftingActiveIcon = root.Q<Image>("crafting-active-icon");
            RegisterItemTooltip(craftingActiveIcon?.parent, () => craftingActiveItem);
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
            resourceChangeBar?.RegisterCallback<GeometryChangedEvent>(e => FitLastActionTo(e.newRect.width));
            forecastEta?.parent?.RegisterCallback<GeometryChangedEvent>(_ => FitLastAction());
            if (craftingCreateButton != null) craftingCreateButton.clicked += StartSelectedCraftingRecipe;
            if (craftingStopButton != null) craftingStopButton.clicked += () => runner?.Stop();
        }

        // What cannot be made yet stands there as a shadow: one sees that something is to come, not what it is.
        private static VisualElement ClosedPicture(SkillAction recipe)
        {
            var frame = Div("action-card__icon-frame");
            var shadow = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            GearPicture.ShowSmall(shadow, recipe.Item?.Icon, lives: false);
            shadow.AddToClassList("action-card__icon");
            shadow.AddToClassList("action-card__shadow");
            frame.Add(shadow);
            return frame;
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
            SetDisplay(craftingPanels, !HasBench);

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
            categories = categories.OrderBy(category => PlaceOfKind(category.Name)).ToList();

            // Categories sit in a row of tabs above the recipes, as in Woodworking and Cooking. Armor
            // (Smithing, Leatherworking, Weaving) is one of those tabs; picking it shows a second row with
            // one tile per armor set, each with the level it unlocks at.
            SetDisplay(stationTabs, true);
            stationTabs.EnableInClassList("station-tabs--tight", categories.Any(c => c.Name == SkillAction.SmokerCategory)); // one tab more than the row was made for
            ClearTabGroups();
            armorSetTabs.Clear();
            SetDisplay(armorSetTabs, false);
            var openers = new List<(List<SkillAction> Recipes, Action Open)>();

            void Highlight(VisualElement row, VisualElement chosen)
            {
                foreach (var child in row.Children())
                    child.EnableInClassList(TabChosen, child == chosen);
            }

            void ShowRecipes(List<SkillAction> group, bool armour, List<ArmorSet> sets = null)
            {
                actionList.EnableInClassList("armor-recipes", armour);
                actionList.EnableInClassList(SquaresClass, HasSquares);
                actionList.EnableInClassList("actions--shelves", HasBench);
                actionList.EnableInClassList("actions--armor", HasBench && sets != null);
                craftingPanels.EnableInClassList("armor-panel", armour);
                cards.Clear();
                actionList.Clear();
                shownProgress = -1;
                // The pieces of an armor set always stay together.
                int low = FoldLowCards(armour ? new List<SkillAction>() : group, sets);
                ArmorSet shownSet = null;
                foreach (var recipe in sets == null ? group.OrderBy(r => r.RequiredLevel) : (IEnumerable<SkillAction>)group)
                {
                    if (foldedCards.Contains(recipe)) continue;
                    if (sets?.First(s => s.Pieces.Contains(recipe)) is { } set && set != shownSet) actionList.Add(ArmorSetHead(shownSet = set));
                    if (recipe.IsUnlocked(playerSkills)) { var card = CreateCard(recipe); card.userData = recipe; actionList.Add(card); }
                    else
                    {
                        var hidden = new Button(() => SelectCraftingRecipe(recipe));
                        var heading = new VisualElement { pickingMode = PickingMode.Ignore };
                        heading.AddToClassList("action-card__heading");
                        var mark = new Label("?") { pickingMode = PickingMode.Ignore };
                        mark.AddToClassList("action-card__mystery-mark");
                        var level = new Label(HasSquares ? $"Level {recipe.RequiredLevel}" : $"Unlocks at level {recipe.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                        level.AddToClassList("action-card__mystery-level");
                        heading.Add(mark);
                        heading.Add(level);
                        if (HasBench) heading.Insert(0, ClosedPicture(recipe));
                        hidden.Add(heading);
                        hidden.userData = recipe;
                        hidden.AddToClassList("action-card");
                        hidden.AddToClassList("action-card--mystery");
                        actionList.Add(hidden);
                    }
                }
                AddLowCardsLine(low);
                MarkSquares();
                SelectCraftingRecipe(group.Contains(selectedCraftingRecipe) && !foldedCards.Contains(selectedCraftingRecipe) ? selectedCraftingRecipe
                    : sets != null ? ArmorToShow(sets) : group.First(r => !foldedCards.Contains(r)));
                FitCardsToWidth(actionList);
                if (skillDetail is ScrollView scroll) scroll.scrollOffset = Vector2.zero;
                if (sets != null) ShowChosenArmor();
            }

            foreach (var category in categories)
            {
                if (category.Name != "Armor")
                {
                    var group = category.Recipes;
                    var face = group.OrderBy(a => a.RequiredLevel).First();
                    var tab = StationTab(category.Name, category.Name == SkillAction.SmokerCategory && Resources.Load<Texture2D>(SmokerPicture) is { } smoker ? smoker
                        : face.IsUnlocked(playerSkills) ? face.Item?.Icon : selected.Icon);
                    tab.tooltip = $"{group.Count(a => a.IsUnlocked(playerSkills))} / {group.Count} recipes unlocked";
                    void OpenCategory()
                    {
                        MarkStationTab(tab);
                        SetDisplay(armorSetTabs, false);
                        ShowRecipes(group.OrderBy(a => a.RequiredLevel).ToList(), false);
                    }
                    tab.clicked += OpenCategory;
                    AddStationTab(category.Name, tab, OpenCategory);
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
                    var tile = StationTab(name, unlocked ? (body.IsUnlocked(playerSkills) ? body : first).Item?.Icon : selected.Icon, "armor-tier");
                    if (unlocked && SmithingArmourSet.ForPiece(body.Item.Id) != null) RegisterItemTooltip(tile, first.Item);
                    tile.EnableInClassList("armor-tier--locked", !unlocked);
                    var gate = new Label($"Lv {first.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                    gate.AddToClassList("armor-tier__level");
                    tile.Add(gate);
                    tile.tooltip = unlocked
                        ? $"{name} · {selected.DisplayName} {first.RequiredLevel} · {pieces.Sum(p => p.Item.CombatGuard)} defense in all"
                        : $"Unlocks at {selected.DisplayName} level {first.RequiredLevel}";
                    armorSetTabs.Add(tile);
                    sets.Add((tile, pieces, first));
                }
                if (sets.Count == 0) continue;

                // The Armor tab shows the best set the player can make.
                var best = sets.LastOrDefault(s => s.Body.IsUnlocked(playerSkills));
                if (best.Tile == null) best = sets[0];
                var armorTab = StationTab("Armor", best.Body.IsUnlocked(playerSkills) ? best.Body.Item?.Icon : selected.Icon);
                armorTab.tooltip = $"{sets.Count(s => s.Body.IsUnlocked(playerSkills))} / {sets.Count} armor sets unlocked";
                stationTabs.Add(armorTab);
                if (!AllCardsLarge)
                {
                    // All sets below each other as squares, each behind its name, like everything else that is made.
                    var rows = sets.Select(s => new ArmorSet { Name = s.Tile.Q<Label>(className: "station-tab__name").text, About = s.Tile.tooltip, Pieces = s.Pieces }).ToList();
                    armorSetTabs.Clear();
                    var all = rows.SelectMany(r => r.Pieces).ToList();
                    void OpenArmor()
                    {
                        MarkStationTab(armorTab);
                        SetDisplay(armorSetTabs, false);
                        ShowRecipes(all, false, rows);
                    }
                    armorTab.clicked += OpenArmor;
                    openers.Add((all, OpenArmor));
                    continue;
                }
                foreach (var entry in sets)
                {
                    var (tile, pieces, _) = entry;
                    void OpenSet()
                    {
                        MarkStationTab(armorTab);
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
                    var shown = sets.FirstOrDefault(s => s.Tile.ClassListContains(TabChosen));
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

        // A link or the search asked for this one: the page opens with it, whatever is being made.
        private SkillAction wantedRecipe;

        // First the recipe that was asked for, then the one the player is looking at (a new level draws the list again), then the running one.
        private void RestoreSelectedCraftingRecipe(List<SkillAction> recipes)
        {
            var shown = wantedRecipe ?? selectedCraftingRecipe;
            wantedRecipe = null;
            selectedCraftingRecipe = recipes.Contains(shown) ? shown : null;
            if (recipes.Count == 0) return;
            if (selectedCraftingRecipe == null && runner?.Current != null && runner.Current.Skill == selected)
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
            if (action.Category == "Armor") lastArmor[selected.Id] = action.Id;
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
            willLastAt = 0f; // something changed: what was worked out just before may be wrong now, and nothing would put it right
            RefreshCauldrons();
            if (!IsCraftingSkill(selected))
            {
                SetDisplay(craftingPanels, false);
                return;
            }
            SetDisplay(craftingPanels, !HasBench);
            RefreshBenchStop();
            if (selectedCraftingRecipe == null)
            {
                GearPicture.Show(craftingSelectedIcon, null);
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
                GearPicture.Show(craftingSelectedIcon, BenchInUse ? action.Item?.Icon : null, lives: false);
                craftingSelectedIcon.EnableInClassList("bench__closed", BenchInUse);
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
            GearPicture.Show(craftingSelectedIcon, firstOutput != null ? firstOutput.Icon : null);
            craftingSelectedIcon.RemoveFromClassList("bench__closed");
            craftingSelectedItem = firstOutput;
            craftingSelectedName.text = primaryOutput != null ? primaryOutput.DisplayName : action.DisplayName;
            GearLook.MarkName(craftingSelectedName, primaryOutput);

            long outputQuantity = primaryOutput != null ? runner.OutputQuantityFor(action, action.Quantity) : 0;
            string summary = $"Takes {ActionTime(runner.DurationFor(action))} · +{runner.ExperienceFor(action):N0} XP";
            if (primaryOutput != null)
            {
                summary += $" · worth {SellsFor(primaryOutput, outputQuantity):N0} gold"; // how many it makes stands under MAKES
                if (ItemRoutes.UsedInLine(database, primaryOutput) is { Length: > 0 } uses) summary += "\n" + uses;
            }
            if (action.Category == "Armor" && primaryOutput != null)
                summary += $"\n{ClassDefence.ArmourText(primaryOutput)} · needs {primaryOutput.WearStyleName} {primaryOutput.RequiredSkillLevel} to wear";
            var armourSet = SmithingArmourSet.ForPiece(primaryOutput?.Id);
            if (armourSet != null) summary += $"\n{armourSet.Name} set ({armourSet.CountWorn(equipment)}/4 worn) · {armourSet.Effect}";
            craftingSelectedSummary.text = BenchInUse ? BenchText(action, primaryOutput, outputQuantity, armourSet) : summary;
            craftingSelectedSummary.tooltip = XpBonusText.Tooltip(action.Xp, runner.ExperienceFor(action), currentSession?.XpBonusSources(action.Skill.Id));
            SetTooltipNote(craftingSelectedSummary, XpBonusText.Parts(runner.ExperienceFor(action) != action.Xp ? currentSession?.XpBonusSources(action.Skill.Id) : null));

            var rows = new List<KeptRows.Row>();
            if (action.Ingredients.Count == 0) rows.Add(CraftingNote("No materials required."));
            else
                foreach (var ingredient in action.Ingredients)
                    if (ingredient.item != null)
                        AddCraftingItemRow(rows, ingredient.item, ingredient.quantity,
                            database != null ? database.Count(inventory, ingredient) : inventory.Count(ingredient.item.Id), true, ingredient.fishTier, LevelsFor(ingredient), ingredient.burns);
            craftingInputRows.Show(craftingInputs, rows);

            rows.Clear();
            if (primaryOutput != null)
                AddCraftingItemRow(rows, primaryOutput, (int)Math.Min(int.MaxValue, outputQuantity),
                    inventory.Count(primaryOutput.Id), false);
            foreach (var drop in action.Byproducts)
                if (drop.item != null)
                {
                    long quantity = runner.OutputQuantityFor(action, Math.Max(1, drop.quantity));
                    AddCraftingItemRow(rows, drop.item, (int)Math.Min(int.MaxValue, quantity),
                        inventory.Count(drop.item.Id), false);
                }
            if (primaryOutput == null && action.Byproducts.Count == 0) rows.Add(CraftingNote("No item output."));
            craftingOutputRows.Show(craftingOutputs, rows);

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
            // On the bench the button and the bar say that it can be made and is made.
            if (BenchInUse && unlocked && hasTool && hasMaterials && (hasRoom || making)) craftingSelectedStatus.text = WillLastLine(action) is { } lasts ? lasts + "." : "";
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

        internal const string SmokerPicture = "Pachari/Smoker/smoker";

        // While something is made the counts change with every round. The rows stay and only get new numbers, so a click on one is never lost.
        private readonly KeptRows craftingInputRows = new(), craftingOutputRows = new();
        private readonly Dictionary<string, long> craftingOwned = new();

        private void AddCraftingItemRow(List<KeptRows.Row> rows, ItemDefinition item, int quantity, long owned, bool input, int fishTier = 0, string levels = "", bool burns = false)
        {
            string id = $"{(input ? "in" : "out")} {rows.Count}";
            craftingOwned[id] = owned;
            rows.Add(new KeptRows.Row(id, $"{item.Id} {quantity} {fishTier} {burns} {levels}", () => MakeCraftingItemRow(id, item, quantity, input, fishTier, levels, burns)));
        }

        private (VisualElement, Action) MakeCraftingItemRow(string id, ItemDefinition item, int quantity, bool input, int fishTier, string levels, bool burns)
        {
            var row = new VisualElement();
            row.AddToClassList("crafting-item-row");
            var icon = new Image { image = ItemImage(item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("crafting-item-row__icon");
            var details = new VisualElement();
            details.AddToClassList("crafting-item-row__details");
            var name = new Label(fishTier > 0 ? new RecipeIngredient(item, quantity, fishTier).DisplayName : burns ? RecipeIngredient.Fuel(item, quantity).CardText : item.DisplayName);
            name.AddToClassList("crafting-item-row__name");
            GearLook.MarkName(name, item);
            var amount = new Label();
            amount.AddToClassList("crafting-item-row__amount");
            details.Add(name);
            details.Add(amount);
            if (levels.Length > 0) details.Add(Words(levels, "crafting-item-row__levels"));
            row.Add(icon);
            row.Add(details);
            RegisterItemTooltip(row, item);
            MakeItemLink(row, item);
            return (row, () =>
            {
                long owned = craftingOwned[id];
                row.EnableInClassList("crafting-item-row--missing", input && owned < quantity);
                if (BenchInUse && input)
                {
                    amount.text = $"{owned:N0} / {quantity:N0}";
                    amount.tooltip = $"Each one {(burns ? "burns" : "uses")} {quantity:N0}. You have {owned:N0}.";
                    return;
                }
                amount.text = burns ? $"You have {owned:N0}" : input ? $"Needs {quantity:N0} · You have {owned:N0}" : $"Makes {quantity:N0} · You have {owned:N0}";
            });
        }

        private static KeptRows.Row CraftingNote(string message) => new("note", message, () => (Words(message, "crafting-panel__note"), null));

        // What the panel says now: its words are only made again when a number in them changes, not in every frame.
        private (SkillAction action, int tenths, int percent, float duration) shownCrafting;

        private void UpdateCraftingProgress()
        {
            var current = runner?.Current;
            bool active = current != null && IsCraftingSkill(current.Skill);
            // The panel above already shows the picked recipe while it is made; this one is for work on another recipe of the page.
            // Work of another skill stands in the bar at the bottom.
            SetDisplay(craftingActivePanel, active && current != selectedCraftingRecipe && (phoneLayout || current.Skill == selected));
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
            // Only a phone has room for it.
            craftingActivePanel.tooltip = craftingActiveStatus.resolvedStyle.display == DisplayStyle.None ? craftingActiveStatus.text : "";
            // How far it is stands in the bar above it; with larger letters there is no room to say it again.
            craftingProgressTime.text = LettersLarger > 0f && !phoneLayout ? $"{remaining:0.0}s left" : $"{remaining:0.0}s left of {ActionTime(duration)} · {progress:P0} complete";
            craftingStopButton?.SetEnabled(true);
        }

        private void ResetCraftingUi()
        {
            skillScrolls.Clear();
            scrolledSkillId = null;
            selectedCraftingRecipe = null;
            selectedCraftingRecipeIds.Clear();
            lastArmor.Clear();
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
