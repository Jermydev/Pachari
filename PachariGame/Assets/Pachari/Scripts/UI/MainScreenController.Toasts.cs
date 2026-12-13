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
    /// <summary>The item toasts that pop up when items reach the bank.</summary>
    public partial class MainScreenController
    {
        private const float ItemToastLifetime = 3.4f;

        private bool UseCornerPickupStack => ambientShownFor is "mining" or "woodcutting";

        // Use the space above the entire animation, not the bounds of a single pose.
        // Coordinate in the overlay parent's units so window resizing and panel scaling agree.
        private void PositionItemToasts()
        {
            if (itemToastStack?.parent == null) return;
            bool working = ambientShownFor != null && !UseCornerPickupStack;
            bool drawer = working && equipmentDrawer.style.display == DisplayStyle.Flex;
            itemToastStack.EnableInClassList("item-toast-stack--working", working);
            itemToastStack.EnableInClassList("item-toast-stack--beside-loadout", drawer);
            if (!working)
            {
                itemToastStack.style.bottom = StyleKeyword.Null;
                itemToastStack.style.right = StyleKeyword.Null;
                itemToastStack.style.maxWidth = StyleKeyword.Null;
                return;
            }

            var overlay = itemToastStack.parent.worldBound;
            var stage = actionActorStage.worldBound;
            if (stage.height <= 0 || float.IsNaN(stage.yMin)) return;
            float rightEdge = stage.xMax;
            float bottomEdge = stage.yMin;
            if (drawer)
            {
                // The drawer shrinks the worker but leaves its outer stage unchanged.
                rightEdge = Mathf.Min(rightEdge, equipmentDrawer.worldBound.xMin - 8f);
                bottomEdge = Mathf.Max(stage.yMin, actionActorImage.worldBound.yMin);
            }
            itemToastStack.style.maxWidth = Mathf.Max(drawer ? 194f : 388f, Mathf.Floor(rightEdge - stage.xMin));
            itemToastStack.style.right = Mathf.Ceil(overlay.xMax - rightEdge);
            itemToastStack.style.bottom = Mathf.Ceil(overlay.yMax - bottomEdge + 10f);
        }

        private void OnItemAdded(string itemId, long amount, long newCount)
        {
            if (!GameSettings.ItemNotifications) return;
            var item = database?.FindItem(itemId);
            if (itemToastStack == null || item == null || amount <= 0) return;
            // While a skill is being worked on desktop, its outputs are listed in the bottom bar
            // (with the bank total) instead of popping up over the scene.
            if (!phoneLayout && ambientShownFor != null && !UseCornerPickupStack && IsCurrentActionOutput(itemId)) return;

            float now = Time.unscaledTime;
            if (itemToasts.TryGetValue(itemId, out var existing))
            {
                existing.AmountGained += amount;
                existing.Gain.text = $"+{existing.AmountGained:N0} {item.DisplayName}";
                existing.BankCount.text = $"{newCount:N0} in Bank";
                existing.ExpiresAt = now + ItemToastLifetime;
                existing.RemoveAt = 0f;
                existing.Root.RemoveFromClassList("item-toast--leaving");
                existing.Root.AddToClassList("item-toast--visible");
                // A quick bump each time more of the same item arrives.
                existing.Root.AddToClassList("item-toast--bump");
                existing.Root.schedule.Execute(() => existing.Root.RemoveFromClassList("item-toast--bump")).StartingIn(130);
                return;
            }

            while (itemToastOrder.Count >= 4) DismissItemToast(itemToastOrder[0]);

            var toast = new VisualElement();
            toast.AddToClassList("item-toast");
            toast.pickingMode = PickingMode.Ignore;

            var iconFrame = new VisualElement();
            iconFrame.pickingMode = PickingMode.Ignore;
            iconFrame.AddToClassList("item-toast__icon-frame");
            var picture = ItemImage(item);
            if (picture != null)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("item-toast__icon");
                iconFrame.Add(icon);
            }
            else
            {
                string initial = string.IsNullOrWhiteSpace(item.DisplayName) ? "·" : item.DisplayName.Substring(0, 1).ToUpperInvariant();
                var fallback = new Label(initial);
                fallback.pickingMode = PickingMode.Ignore;
                fallback.AddToClassList("item-toast__icon-fallback");
                iconFrame.Add(fallback);
            }

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("item-toast__content");
            var gain = new Label($"+{amount:N0} {item.DisplayName}");
            gain.pickingMode = PickingMode.Ignore;
            gain.AddToClassList("item-toast__gain");
            var bankCount = new Label($"{newCount:N0} in Bank");
            bankCount.pickingMode = PickingMode.Ignore;
            bankCount.AddToClassList("item-toast__bank-count");
            content.Add(gain);
            content.Add(bankCount);
            var timerTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            timerTrack.AddToClassList("item-toast__timer");
            var timer = new VisualElement { pickingMode = PickingMode.Ignore };
            timer.AddToClassList("item-toast__timer-fill");
            timerTrack.Add(timer);
            toast.Add(iconFrame);
            toast.Add(content);
            toast.Add(timerTrack);
            itemToastStack.Add(toast);
            var state = new ItemToastState
            {
                ItemId = itemId,
                Root = toast,
                Gain = gain,
                BankCount = bankCount,
                AmountGained = amount,
                ExpiresAt = now + ItemToastLifetime,
                Timer = timer
            };
            itemToasts[itemId] = state;
            itemToastOrder.Add(state);
            // Added a frame later so the slide-in transition has a starting point to run from.
            toast.schedule.Execute(() => toast.AddToClassList("item-toast--visible")).StartingIn(16);
        }

        private void UpdateItemToasts()
        {
            if (itemToastOrder.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = itemToastOrder.Count - 1; i >= 0; i--)
            {
                var toast = itemToastOrder[i];
                if (toast.Timer != null)
                    toast.Timer.style.width = Length.Percent(Mathf.Clamp01((toast.ExpiresAt - now) / ItemToastLifetime) * 100f);
                if (toast.RemoveAt > 0f)
                {
                    if (now >= toast.RemoveAt) DismissItemToast(toast);
                }
                else if (now >= toast.ExpiresAt)
                {
                    toast.Root.AddToClassList("item-toast--leaving");
                    toast.RemoveAt = now + 0.26f;
                }
            }
        }

        private bool IsCurrentActionOutput(string itemId)
        {
            var action = runner?.Current;
            if (action == null) return false;
            if (action.Item != null && action.Item.Id == itemId) return true;
            if (action.CatchesFromTool)
                foreach (var output in runner.OutputsOf(action))
                    if (output.Id == itemId) return true;
            if (action.Byproducts == null) return false;
            foreach (var drop in action.Byproducts)
                if (drop.item != null && drop.item.Id == itemId) return true;
            return false;
        }

        private void DismissItemToast(ItemToastState toast)
        {
            if (toast == null) return;
            if (itemToasts.TryGetValue(toast.ItemId, out var current) && current == toast)
                itemToasts.Remove(toast.ItemId);
            itemToastOrder.Remove(toast);
            toast.Root?.RemoveFromHierarchy();
        }

        private void ClearItemToasts()
        {
            foreach (var toast in itemToastOrder) toast.Root?.RemoveFromHierarchy();
            itemToasts.Clear();
            itemToastOrder.Clear();
            itemToastStack?.Clear();
        }
    }
}
