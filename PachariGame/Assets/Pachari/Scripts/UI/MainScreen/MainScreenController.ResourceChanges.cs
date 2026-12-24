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
    }
}
