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
    /// <summary>The bar at the bottom that shows what the work brought in and used up.</summary>
    public partial class MainScreenController
    {
        private VisualElement resourceChangeBar, resourceChangeItems, resourceChangeRow;
        private readonly Dictionary<string, ActionResourceDelta> pendingResourceChanges = new(StringComparer.Ordinal);
        private Label resourceChangeTitle;
        private string pendingResourceTitle;
        private int pendingResourceCompletions;
        private float resourceChangeFlushTimer;
        private bool resourceChangesDirty;
        private const float ResourceChangeRefreshInterval = 1.25f;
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
            lastActionParts.Clear();
            lastActionShort = 0;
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
                row.RegisterCallback<GeometryChangedEvent>(_ => FitLastAction());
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
                    lastActionParts.Add((row, loss, loss.text, $"−{pair.Change.Consumed:N0}"));
                    row.Add(loss);
                }
                if (pair.Change.Gained > 0)
                {
                    var gain = new Label($"+{pair.Change.Gained:N0} {name}");
                    gain.AddToClassList("resource-change-entry__gain");
                    lastActionParts.Add((row, gain, gain.text, $"+{pair.Change.Gained:N0}"));
                    row.Add(gain);
                    if (inventory != null)
                    {
                        var banked = new Label($"{inventory.Count(pair.Id):N0} in bank");
                        banked.AddToClassList("resource-change-entry__bank");
                        lastActionParts.Add((row, banked, banked.text, null));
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

        // The words of the last action: all of them, and the short form with only the number (none for "in bank").
        private readonly List<(VisualElement Entry, Label Label, string Full, string Short)> lastActionParts = new();
        private int lastActionShort; // 0: everything, 1: without "in bank", 2: only pictures and numbers
        private float lastActionBarWidth;
        private const float LastActionGap = 4f;

        /// <summary>
        /// With little room the last action gives way, not the time to the goal: first "in bank" goes, then the names. What is missing
        /// stands on the hover card. Only ever shorter; the next action and a new width of the bar begin with everything again.
        /// </summary>
        private void FitLastAction()
        {
            if (phoneLayout || lastActionShort >= 2 || forecastEta?.parent == null || !IsForecastShown || !IsShown(resourceChangeRow)) return;
            Rect time = forecastEta.parent.worldBound, row = resourceChangeRow.worldBound;
            if (!(time.width > 0f) || !(row.width > 0f) || time.xMax + NameLacks() + LastActionGap <= row.xMin) return;
            bool hasBank = lastActionParts.Any(p => p.Short == null);
            ShortenLastAction(lastActionShort == 0 && hasBank ? 1 : 2);
        }

        // How much wider the name of the running action would like to be: squeezed, its second line lies on the one below.
        private float NameLacks()
        {
            if (forecastCurrentAction?.parent is not { } box || !(box.layout.width > 0f)) return 0f;
            float text = forecastCurrentAction.MeasureTextSize(forecastCurrentAction.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            float full = Mathf.Min(box.resolvedStyle.maxWidth.value, box.layout.width - forecastCurrentAction.contentRect.width + text);
            return Mathf.Max(0f, full - box.layout.width);
        }

        private void ShortenLastAction(int step)
        {
            lastActionShort = step;
            foreach (var (entry, label, full, brief) in lastActionParts)
            {
                if (brief == null) SetDisplay(label, step == 0);
                else label.text = step < 2 ? full : brief;
                entry.tooltip = step == 0 ? null : string.Join("\n", lastActionParts.Where(p => p.Entry == entry).Select(p => p.Full));
            }
        }

        private void FitLastActionTo(float barWidth)
        {
            if (Mathf.Abs(barWidth - lastActionBarWidth) < 1f) return;
            lastActionBarWidth = barWidth;
            if (lastActionShort > 0) ShortenLastAction(0); // its new size leads to FitLastAction
            else FitLastAction();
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
    }
}
