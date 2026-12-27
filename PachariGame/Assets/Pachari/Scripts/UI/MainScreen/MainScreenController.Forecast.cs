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
    /// <summary>The forecast strip: XP and output rates and time to a goal level for the running skill.</summary>
    public partial class MainScreenController
    {
        private void BuildSkillForecast()
        {
            if (selected == null || forecastActionPicker == null || forecastTargetPicker == null) return;
            updatingForecastPickers = true;
            forecastActions.Clear();
            bool farmingSkill = selected.Id == "farming";
            bool combatSkill = IsCombatSkill(selected.Id);
            forecastActionPicker.style.display = DisplayStyle.None;

            if (!farmingSkill && !combatSkill)
            {
                foreach (var action in selected.Actions)
                    if (action != null && action.IsUnlocked(playerSkills)) forecastActions.Add(action);

                forecastActionPicker.choices = forecastActions.Count > 0
                    ? forecastActions.Select(a => $"{a.DisplayName} · {a.Duration:0.#}s").ToList()
                    : new List<string> { "No unlocked actions" };
                forecastActionPicker.SetEnabled(forecastActions.Count > 0);
                if (forecastActions.Count > 0)
                {
                    SkillAction preferred = runner?.Current != null && runner.Current.Skill.Id == selected.Id
                        ? runner.Current
                        : null;
                    if (preferred == null && forecastActionBySkill.TryGetValue(selected.Id, out string savedActionId))
                        preferred = forecastActions.FirstOrDefault(a => a.Id == savedActionId);
                    if (preferred == null) preferred = forecastActions[0];
                    forecastActionBySkill[selected.Id] = preferred.Id;
                    forecastActionPicker.index = forecastActions.IndexOf(preferred);
                }
                else forecastActionPicker.index = 0;
            }
            else
            {
                forecastActionPicker.choices = new List<string>();
                forecastActionPicker.SetEnabled(false);
            }

            // The level list never changes: it is built once and shared, not rebuilt per skill.
            if (forecastGoalLevels.Count == 0)
                for (int level = 2; level <= XpTable.MaxLevel; level++) forecastGoalLevels.Add(level);
            if (forecastTargetPicker.choices != GoalLevelChoices) forecastTargetPicker.choices = GoalLevelChoices;
            int currentLevel = playerSkills.GetLevel(selected.Id);
            // A goal that has been reached moves on to the next ten levels; a maxed skill has none left.
            forecastGoalBySkill.TryGetValue(selected.Id, out int goalLevel);
            goalLevel = Mathf.Clamp(ForecastGoal.NextOnOpen(goalLevel, currentLevel), 2, XpTable.MaxLevel);
            forecastGoalBySkill[selected.Id] = goalLevel;
            forecastTargetPicker.index = forecastGoalLevels.IndexOf(goalLevel);
            forecastTargetPicker.SetEnabled(currentLevel < XpTable.MaxLevel);
            updatingForecastPickers = false;
            RefreshSkillForecast();
        }

        private void OnForecastActionChanged()
        {
            if (updatingForecastPickers || selected == null) return;
            int index = forecastActionPicker.index;
            if (index < 0 || index >= forecastActions.Count) return;
            forecastActionBySkill[selected.Id] = forecastActions[index].Id;
            RefreshSkillForecast();
        }

        private void OnForecastTargetChanged()
        {
            if (updatingForecastPickers || selected == null) return;
            int index = forecastTargetPicker.index;
            if (index < 0 || index >= forecastGoalLevels.Count) return;
            forecastGoalBySkill[selected.Id] = forecastGoalLevels[index];
            RefreshSkillForecast();
        }

        private void SetForecastAction(SkillAction action)
        {
            if (action == null || selected == null || action.Skill == null || action.Skill.Id != selected.Id) return;
            int index = forecastActions.IndexOf(action);
            if (index < 0) return;
            forecastActionBySkill[selected.Id] = action.Id;
            if (forecastActionPicker.index != index) forecastActionPicker.index = index;
            QueueForecastRefresh();
        }

        private readonly Dictionary<string, (ItemDefinition item, double rate)> forecastOutputs = new();
        private readonly List<(ItemDefinition item, double rate)> sortedForecastOutputs = new();

        private void RefreshSkillForecast()
        {
            forecastDirty = false;
            // Hidden while the skill is idle: it is redrawn when it next appears.
            if (selected == null || playerSkills == null || forecastOutputList == null || !IsForecastShown) return;
            var outputs = forecastOutputs;
            outputs.Clear();
            double xpPerHour = 0, fullFieldXpPerHour = 0;
            string bestCropName = null;
            string method = "";

            if (selected.Id == "farming")
            {
                int xpBonus = Mathf.Clamp((equipment?.SkillXpBonusPercent("farming", database) ?? 0) +
                    (currentSession?.ExtraXpBonusPercent("farming") ?? 0), 0, 100);
                int yieldBonus = Mathf.Clamp((equipment?.YieldBonusPercent("farming", database) ?? 0) +
                    (currentSession?.ExtraYieldBonusPercent("farming") ?? 0), 0, 100);
                int plantedPlots = 0;
                for (int i = 0; farming != null && i < farming.PlotCount; i++)
                {
                    var plot = farming.GetPlot(i);
                    if (string.IsNullOrEmpty(plot.cropId)) continue;
                    var crop = farming.GetCrop(plot.cropId);
                    if (crop?.ProduceItem == null) continue;
                    plantedPlots++;
                    double hours = TimeSpan.FromTicks(plot.growthDurationTicks > 0 ? plot.growthDurationTicks : farming.GrowthTicks(crop)).TotalHours
                        / (currentSession?.CropGrowthRate ?? 1);
                    if (hours <= 0) continue;
                    xpPerHour += crop.Xp * (100.0 + xpBonus) / 100.0 / hours;
                    double producePerHarvest = crop.HarvestQuantity * (100.0 + yieldBonus) / 100.0;
                    AddForecastOutput(outputs, crop.ProduceItem, producePerHarvest / hours);
                    if (crop.SeedItem != null && crop.SeedReturn > 0)
                        AddForecastOutput(outputs, crop.SeedItem, crop.SeedReturn / hours);
                }
                var bestCrop = farming?.BestCropFor(playerSkills.GetLevel("farming"));
                if (bestCrop != null)
                {
                    bestCropName = bestCrop.DisplayName;
                    double bestHours = TimeSpan.FromTicks(farming.GrowthTicks(bestCrop)).TotalHours / (currentSession?.CropGrowthRate ?? 1);
                    if (bestHours > 0) fullFieldXpPerHour = farming.UnlockedPlotCount * bestCrop.Xp * (100.0 + xpBonus) / 100.0 / bestHours;
                }
                method = plantedPlots > 0
                    ? $"What your {plantedPlots} planted plot{(plantedPlots == 1 ? " gives" : "s give")} while the bank has room."
                    : "Plant a crop to see its XP and harvest per hour.";
            }
            else if (IsCombatSkill(selected.Id))
            {
                if (combat?.IsActive == true && combat.CurrentEnemy != null)
                {
                    xpPerHour = combat.EstimatedXpPerHour(selected.Id);
                    bool dungeon = combat.DungeonWaveCount > 0;
                    method = dungeon
                        ? $"About what {ItemCatalog.InText(combat.CurrentEnemy.DisplayName)} gives. The reward chest comes on top."
                        : $"About what {ItemCatalog.InText(combat.CurrentEnemy.DisplayName)} gives with the gear you wear.";
                    method += " " + combat.SurvivalText;
                    // Dungeon enemies drop what their card lists too, on top of the chest.
                    if (combat.EstimatedKillsPerHour > 0)
                        foreach (var drop in combat.CurrentEnemy.Drops)
                            if (drop?.Item != null)
                                AddForecastOutput(outputs, drop.Item, combat.EstimatedKillsPerHour * drop.ChancePercent / 100.0
                                    * (drop.MinimumQuantity + drop.MaximumQuantity) / 2.0);
                    if (xpPerHour <= 0)
                        method = $"You are not training {selected.DisplayName} in this fight.";
                }
                else method = "Start a fight to see its XP and items per hour.";
            }
            else
            {
                SkillAction action = null;
                if (forecastActionBySkill.TryGetValue(selected.Id, out string actionId))
                    action = forecastActions.FirstOrDefault(a => a.Id == actionId);
                if (action == null && forecastActionPicker.index >= 0 && forecastActionPicker.index < forecastActions.Count)
                    action = forecastActions[forecastActionPicker.index];

                if (action != null)
                {
                    int speedBonus = Mathf.Clamp((equipment?.ActionSpeedBonusPercent(selected.Id, database) ?? 0) +
                        (currentSession?.ExtraActionSpeedBonusPercent(selected.Id) ?? 0), 0, 80);
                    int xpBonus = (equipment?.SkillXpBonusPercent(selected.Id, database) ?? 0) +
                        (currentSession?.ExtraXpBonusPercent(selected.Id) ?? 0);
                    int yieldBonus = (equipment?.YieldBonusPercent(selected.Id, database) ?? 0) +
                        (currentSession?.ExtraYieldBonusPercent(selected.Id) ?? 0);
                    // A fishing cast earns whatever it catches: the rod's average per cast, with the bait on.
                    var catchTool = runner?.CatchToolFor(action);
                    var bait = runner?.BaitFor(action);
                    double baseDuration = action.CatchesFromTool ? CatchOdds.BiteSeconds(catchTool, bait, action.Duration) : action.Duration;
                    double seconds = Math.Max(0.1, baseDuration * (1.0 - speedBonus / 100.0));
                    var catchTable = runner?.CatchTableFor(action);
                    double baseXp = action.CatchesFromTool ? CatchOdds.ExpectedXp(catchTable, bait) : action.Xp;
                    double xpPerCompletion = action.CatchesFromTool
                        ? baseXp * (100.0 + xpBonus) / 100.0
                        : Math.Round(baseXp * (100.0 + xpBonus) / 100.0, MidpointRounding.AwayFromZero);
                    xpPerHour = xpPerCompletion * 3600.0 / seconds;
                    if (catchTable != null)
                        for (int i = 0; i < catchTable.Count; i++)
                            if (catchTable[i].item != null)
                                AddForecastOutput(outputs, catchTable[i].item, CatchOdds.Percent(catchTable, i, bait) / 100.0 * (100.0 + yieldBonus) / 100.0 * 3600.0 / seconds);
                    foreach (var drop in action.ChanceDrops)
                        if (drop.item != null)
                            AddForecastOutput(outputs, drop.item, (drop.Minimum + drop.Maximum) * 0.5 * drop.chancePercent / 100.0 * 3600.0 / seconds);
                    if (action.Item != null)
                        AddForecastOutput(outputs, action.Item, action.Quantity * (100.0 + yieldBonus) / 100.0 * 3600.0 / seconds);
                    foreach (var drop in action.Byproducts)
                        if (drop.item != null)
                            AddForecastOutput(outputs, drop.item, Math.Max(1, drop.quantity) * (100.0 + yieldBonus) / 100.0 * 3600.0 / seconds);
                    method = $"{action.DisplayName} · {seconds:0.#}s each, with the gear you wear.";
                }
                else method = "Nothing is open in this skill yet.";
            }

            if (selected.Id == "farming")
                forecastCurrentAction.text = "Your plots";
            else if (IsCombatSkill(selected.Id))
                forecastCurrentAction.text = combat?.CurrentEnemy != null
                    ? $"Fighting {ItemCatalog.InText(combat.EnemyName)}"
                    : selected.DisplayName;
            else
            {
                SkillAction running = runner?.Current;
                forecastCurrentAction.text = running?.Skill?.Id == selected.Id ? running.DisplayName : selected.DisplayName;
            }
            forecastXpRate.text = xpPerHour > 0 ? $"{FormatForecastRate(xpPerHour)} XP / hr" : "— XP / hr";
            int goalLevel = forecastTargetPicker.index >= 0 && forecastTargetPicker.index < forecastGoalLevels.Count
                ? forecastGoalLevels[forecastTargetPicker.index]
                : XpTable.MaxLevel;
            // A goal the level has passed moves on by itself, so an old goal never lingers on screen.
            int movedGoal = ForecastGoal.Next(goalLevel, playerSkills.GetLevel(selected.Id));
            if (movedGoal != goalLevel)
            {
                goalLevel = movedGoal;
                forecastGoalBySkill[selected.Id] = goalLevel;
                updatingForecastPickers = true;
                forecastTargetPicker.index = forecastGoalLevels.IndexOf(goalLevel);
                updatingForecastPickers = false;
            }
            long currentXp = playerSkills.GetXp(selected.Id);
            long targetXp = XpTable.XpForLevel(goalLevel);
            long xpRemaining = Math.Max(0, targetXp - currentXp);
            string etaDetail = null;
            string doneText = ForecastGoal.DoneText(playerSkills.GetLevel(selected.Id), goalLevel, xpRemaining);
            if (doneText != null)
                forecastEta.text = doneText;
            else if (xpPerHour <= 0)
                forecastEta.text = selected.Id == "farming" ? "Plant a crop to estimate" : "Start an activity to estimate";
            else if (selected.Id == "farming" && bestCropName != null)
                forecastEta.text = ForecastGoal.FarmingEta(xpRemaining, xpPerHour, fullFieldXpPerHour, bestCropName, farming.UnlockedPlotCount, goalLevel, out etaDetail);
            else
                forecastEta.text = $"~{FormatForecastDuration(xpRemaining * 3600.0 / xpPerHour)} to level {goalLevel}";
            forecastEta.tooltip = etaDetail ?? "";
            forecastMethod.text = method;
            RefreshLevelPin(goalLevel);
            RefreshWillLast();

            // Rows are kept and refilled, not rebuilt: this runs every second while a skill works.
            sortedForecastOutputs.Clear();
            sortedForecastOutputs.AddRange(outputs.Values);
            // What comes most often first: where the bar is short, only rare things are left out.
            sortedForecastOutputs.Sort((a, b) => a.rate != b.rate ? b.rate.CompareTo(a.rate) : string.CompareOrdinal(a.item.DisplayName, b.item.DisplayName));
            for (int i = 0; i < sortedForecastOutputs.Count; i++)
            {
                if (i == forecastRows.Count) forecastRows.Add(CreateForecastRow());
                FillForecastRow(forecastRows[i], sortedForecastOutputs[i].item, sortedForecastOutputs[i].rate);
            }
            for (int i = sortedForecastOutputs.Count; i < forecastRows.Count; i++)
                SetDisplay(forecastRows[i].Root, false);
            if (forecastEmpty == null)
            {
                forecastEmpty = new Label("No item output expected at this rate.");
                forecastEmpty.AddToClassList("skill-forecast__empty");
                forecastOutputList.Add(forecastEmpty);
            }
            SetDisplay(forecastEmpty, sortedForecastOutputs.Count == 0);
            FitForecastRows();
        }

        private Label forecastMore;

        /// <summary>
        /// An entry of the list is there as a whole or not at all: "+3 more" stands for those that have no room, and names them. They only
        /// turn invisible, so nothing moves and the room is measured once.
        /// </summary>
        private void FitForecastRows()
        {
            if (forecastMore == null)
            {
                forecastMore = new Label { name = "forecast-more" };
                forecastMore.AddToClassList("skill-forecast__more");
                forecastOutputList.Add(forecastMore);
                forecastOutputList.RegisterCallback<GeometryChangedEvent>(_ => FitForecastRows());
            }
            int count = Math.Min(sortedForecastOutputs.Count, forecastRows.Count);
            float room = forecastOutputList.contentRect.width;
            var ends = forecastRows.Take(count).Select(r => r.Root.layout.xMax).ToList();
            int fits = float.IsNaN(room) || ends.Any(float.IsNaN) ? count : ForecastGoal.HowManyFit(ends, room, ForecastMoreWidth);
            for (int i = 0; i < count; i++) forecastRows[i].Root.style.visibility = i < fits ? StyleKeyword.Null : Visibility.Hidden;
            SetDisplay(forecastMore, fits < count);
            if (fits == count) return;
            forecastMore.style.left = fits == 0 ? 0 : ends[fits - 1] + 6;
            forecastMore.text = $"+{count - fits} more";
            forecastMore.tooltip = string.Join("\n", sortedForecastOutputs.Skip(fits).Select(o => $"{o.item.DisplayName}: {FormatForecastRate(o.rate)} / hr"));
        }

        private const float ForecastMoreWidth = 78;

        private static List<string> BuildGoalLevelChoices()
        {
            var choices = new List<string>();
            for (int level = 2; level <= XpTable.MaxLevel; level++) choices.Add($"Level {level}");
            return choices;
        }

        private static void AddForecastOutput(Dictionary<string, (ItemDefinition item, double rate)> outputs,
            ItemDefinition item, double rate)
        {
            if (item == null || rate <= 0) return;
            if (outputs.TryGetValue(item.Id, out var existing))
                outputs[item.Id] = (item, existing.rate + rate);
            else outputs[item.Id] = (item, rate);
        }

        private ForecastRow CreateForecastRow()
        {
            var row = new ForecastRow
            {
                Root = new VisualElement(),
                Icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore },
                Fallback = new Label(),
                Name = new Label(),
                Rate = new Label(),
            };
            row.Root.AddToClassList("skill-forecast__item");
            row.Root.RegisterCallback<GeometryChangedEvent>(_ => FitForecastRows()); // a new number can make it wider
            row.Icon.AddToClassList("skill-forecast__item-icon");
            row.Fallback.AddToClassList("skill-forecast__item-fallback");
            var text = new VisualElement();
            text.AddToClassList("skill-forecast__item-details");
            row.Name.AddToClassList("skill-forecast__item-name");
            row.Rate.AddToClassList("skill-forecast__item-rate");
            text.Add(row.Name);
            text.Add(row.Rate);
            row.Root.Add(row.Icon);
            row.Root.Add(row.Fallback);
            row.Root.Add(text);
            // Before the "no output" label, so that label stays last.
            if (forecastEmpty != null) forecastOutputList.Insert(forecastOutputList.IndexOf(forecastEmpty), row.Root);
            else forecastOutputList.Add(row.Root);
            return row;
        }

        private void FillForecastRow(ForecastRow row, ItemDefinition item, double rate)
        {
            SetDisplay(row.Root, true);
            if (row.Item != item)
            {
                row.Item = item;
                RegisterItemTooltip(row.Root, item);
            }
            var picture = ItemImage(item);
            bool hasIcon = picture != null;
            if (row.Icon.image != picture) row.Icon.image = picture;
            SetDisplay(row.Icon, hasIcon);
            SetDisplay(row.Fallback, !hasIcon);
            if (!hasIcon) row.Fallback.text = string.IsNullOrEmpty(item.DisplayName) ? "?" : item.DisplayName.Substring(0, 1);
            row.Name.text = item.DisplayName;
            row.Rate.text = $"{FormatForecastRate(rate)} / hr";
        }

        private static string FormatForecastRate(double rate)
        {
            if (rate < 0.1) return "<0.1";
            if (GameSettings.CompactNumbers && rate >= 1_000_000) return $"{rate / 1_000_000.0:0.##}M";
            if (GameSettings.CompactNumbers && rate >= 1_000) return $"{rate / 1_000.0:0.##}K";
            return rate < 10 ? rate.ToString("0.0") : rate.ToString("N0");
        }

        private static string FormatForecastDuration(double seconds) => ForecastGoal.Duration(seconds);
    }
}
