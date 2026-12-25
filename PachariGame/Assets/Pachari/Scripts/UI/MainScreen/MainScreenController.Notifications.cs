using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The Notifications button beside the clock and its drop-down of past pop-ups.</summary>
    public partial class MainScreenController
    {
        private const float NotificationRefreshSeconds = 0.5f;

        private readonly NotificationLog notifications = new();
        private Button notificationsButton, notificationsClear;
        private VisualElement notificationsPanel;
        private ScrollView notificationsList;
        private bool notificationsDirty, notificationsHovered;
        private float notificationsRefreshedAt;

        private bool IsNotificationsOpen => notificationsPanel != null && notificationsPanel.ClassListContains("notifications-panel--open") && !IsFadingOut(notificationsPanel);

        private void SetUpNotifications(VisualElement root)
        {
            notificationsButton = root.Q<Button>("notifications-button");
            notificationsPanel = root.Q("notifications-panel");
            notificationsList = root.Q<ScrollView>("notifications-list");
            notificationsList?.RegisterCallback<PointerEnterEvent>(_ => notificationsHovered = true);
            notificationsList?.RegisterCallback<PointerLeaveEvent>(_ => notificationsHovered = false);
            notificationsClear = root.Q<Button>("notifications-clear");
            if (notificationsClear != null) notificationsClear.clicked += () => { notifications.Clear(); RefreshNotifications(); };
            if (notificationsButton != null) notificationsButton.clicked += () => SetNotificationsOpen(!IsNotificationsOpen);
            notifications.Changed -= OnNotificationsChanged;
            notifications.Changed += OnNotificationsChanged;
        }

        private void SetNotificationsOpen(bool open)
        {
            if (notificationsPanel == null) return;
            FadeMenu(notificationsPanel, open, on => notificationsPanel.EnableInClassList("notifications-panel--open", on));
            notificationsButton?.EnableInClassList("header__notifications--open", open);
            if (!open) return;
            PlaceUnder(notificationsPanel, notificationsButton);
            notificationsHovered = false;
            SetSoundPanelOpen(false);
            SetDebugSkillsOpen(false);
            SetCompletionOpen(false);
            RefreshNotifications();
        }

        private void OnNotificationsChanged() => notificationsDirty = true;

        /// <summary>While the list is open it follows new pop-ups, a couple of times a second at most. It
        /// holds still under the pointer, so a line can't move away from a click on its ×.</summary>
        private void UpdateNotifications()
        {
            if (!notificationsDirty || !IsNotificationsOpen || notificationsHovered) return;
            if (Time.unscaledTime - notificationsRefreshedAt < NotificationRefreshSeconds) return;
            RefreshNotifications();
        }

        private void RefreshNotifications()
        {
            if (notificationsList == null) return;
            notificationsDirty = false;
            notificationsRefreshedAt = Time.unscaledTime;
            notificationsList.Clear();
            notificationsClear?.SetEnabled(notifications.Entries.Count > 0);
            if (notifications.Entries.Count == 0)
            {
                var none = new Label("Nothing yet. Items you gain and messages you get will be listed here.");
                none.AddToClassList("notifications-panel__empty");
                notificationsList.Add(none);
                return;
            }
            foreach (var entry in notifications.Entries) notificationsList.Add(NotificationRow(entry));
        }

        private void RemoveNotification(NotificationLog.Entry entry, VisualElement row)
        {
            notifications.Remove(entry);
            row.RemoveFromHierarchy(); // the other lines stay as they are until the pointer leaves
            if (notifications.Entries.Count == 0) RefreshNotifications();
        }

        private VisualElement NotificationRow(NotificationLog.Entry entry)
        {
            var row = new VisualElement();
            row.AddToClassList("notification-row");
            row.EnableInClassList("notification-row--event", entry.IsEvent);
            var item = entry.ItemId != null ? database?.FindItem(entry.ItemId) : null;
            var picture = ItemImage(item);
            Image icon = null;
            if (picture != null)
            {
                icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("notification-row__icon");
                row.Add(icon);
            }
            string words = entry.ItemId != null ? $"+{entry.Amount:N0} {entry.Text}"
                : entry.Times > 1 ? $"{entry.Text}  (×{entry.Times:N0})" : entry.Text;
            var text = new Label(words);
            text.AddToClassList("notification-row__text");
            text.EnableInClassList("notification-row__text--item", entry.ItemId != null);
            var time = new Label(entry.When.ToString(entry.When.Date == DateTime.Now.Date ? "h:mm tt" : "MMM d, h:mm tt", CultureInfo.InvariantCulture));
            time.AddToClassList("notification-row__time");
            row.Add(text);
            row.Add(time);
            if (item != null) ItemHover.MarkRow(row, () => item, icon, text);
            var remove = new Button(() => RemoveNotification(entry, row)) { text = "×", tooltip = "Remove this one" };
            remove.AddToClassList("notification-row__remove");
            remove.AddToClassList(UiFeel.TakesAway);
            row.Add(remove);
            return row;
        }
    }
}
