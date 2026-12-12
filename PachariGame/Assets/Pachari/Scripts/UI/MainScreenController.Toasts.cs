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
        private void OnItemAdded(string itemId, long amount, long newCount)
        {
            if (!GameSettings.ItemNotifications) return;
            var item = database?.FindItem(itemId);
            if (itemToastStack == null || item == null || amount <= 0) return;

            float now = Time.unscaledTime;
            if (itemToasts.TryGetValue(itemId, out var existing))
            {
                existing.AmountGained += amount;
                existing.Gain.text = $"+{existing.AmountGained:N0} {item.DisplayName}";
                existing.BankCount.text = $"{newCount:N0} in Bank";
                existing.ExpiresAt = now + 3.4f;
                existing.RemoveAt = 0f;
                existing.Root.RemoveFromClassList("item-toast--leaving");
                existing.Root.AddToClassList("item-toast--visible");
                return;
            }

            while (itemToastOrder.Count >= 4) DismissItemToast(itemToastOrder[0]);

            var toast = new VisualElement();
            toast.AddToClassList("item-toast");
            toast.pickingMode = PickingMode.Ignore;

            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("item-toast__icon-frame");
            if (item.Icon != null)
            {
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("item-toast__icon");
                iconFrame.Add(icon);
            }
            else
            {
                string initial = string.IsNullOrWhiteSpace(item.DisplayName) ? "·" : item.DisplayName.Substring(0, 1).ToUpperInvariant();
                var fallback = new Label(initial);
                fallback.AddToClassList("item-toast__icon-fallback");
                iconFrame.Add(fallback);
            }

            var content = new VisualElement();
            content.AddToClassList("item-toast__content");
            var gain = new Label($"+{amount:N0} {item.DisplayName}");
            gain.AddToClassList("item-toast__gain");
            var bankCount = new Label($"{newCount:N0} in Bank");
            bankCount.AddToClassList("item-toast__bank-count");
            content.Add(gain);
            content.Add(bankCount);
            toast.Add(iconFrame);
            toast.Add(content);
            itemToastStack.Add(toast);
            var state = new ItemToastState
            {
                ItemId = itemId,
                Root = toast,
                Gain = gain,
                BankCount = bankCount,
                AmountGained = amount,
                ExpiresAt = now + 3.4f
            };
            itemToasts[itemId] = state;
            itemToastOrder.Add(state);
            toast.AddToClassList("item-toast--visible");
        }

        private void UpdateItemToasts()
        {
            if (itemToastOrder.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = itemToastOrder.Count - 1; i >= 0; i--)
            {
                var toast = itemToastOrder[i];
                if (toast.RemoveAt > 0f)
                {
                    if (now >= toast.RemoveAt) DismissItemToast(toast);
                }
                else if (now >= toast.ExpiresAt)
                {
                    toast.Root.AddToClassList("item-toast--leaving");
                    toast.RemoveAt = now + 0.22f;
                }
            }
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
