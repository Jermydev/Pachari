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
        private Button notificationsButton;
        private VisualElement notificationsPanel;
        private ScrollView notificationsList;
        private bool notificationsDirty;
        private float notificationsRefreshedAt;

        private bool IsNotificationsOpen => notificationsPanel != null && notificationsPanel.ClassListContains("notifications-panel--open");

        private void SetUpNotifications(VisualElement root)
        {
            notificationsButton = root.Q<Button>("notifications-button");
            notificationsPanel = root.Q("notifications-panel");
            notificationsList = root.Q<ScrollView>("notifications-list");
            if (notificationsButton != null) notificationsButton.clicked += () => SetNotificationsOpen(!IsNotificationsOpen);
            notifications.Changed -= OnNotificationsChanged;
            notifications.Changed += OnNotificationsChanged;
        }

        private void SetNotificationsOpen(bool open)
        {
            if (notificationsPanel == null) return;
            notificationsPanel.EnableInClassList("notifications-panel--open", open);
            notificationsButton?.EnableInClassList("header__notifications--open", open);
            if (!open) return;
            PlaceUnder(notificationsPanel, notificationsButton);
            SetSoundPanelOpen(false);
            SetDebugSkillsOpen(false);
            SetCompletionOpen(false);
            RefreshNotifications();
        }

        private void OnNotificationsChanged() => notificationsDirty = true;

        /// <summary>While the list is open it follows new pop-ups, a couple of times a second at most.</summary>
        private void UpdateNotifications()
        {
            if (!notificationsDirty || !IsNotificationsOpen) return;
            if (Time.unscaledTime - notificationsRefreshedAt < NotificationRefreshSeconds) return;
            RefreshNotifications();
        }

        private void RefreshNotifications()
        {
            if (notificationsList == null) return;
            notificationsDirty = false;
            notificationsRefreshedAt = Time.unscaledTime;
            notificationsList.Clear();
            if (notifications.Entries.Count == 0)
            {
                var none = new Label("Nothing yet. Items you gain and messages you get will be listed here.");
                none.AddToClassList("notifications-panel__empty");
                notificationsList.Add(none);
                return;
            }
            foreach (var entry in notifications.Entries) notificationsList.Add(NotificationRow(entry));
        }

        private VisualElement NotificationRow(NotificationLog.Entry entry)
        {
            var row = new VisualElement();
            row.AddToClassList("notification-row");
            var picture = entry.ItemId != null ? ItemImage(database?.FindItem(entry.ItemId)) : null;
            if (picture != null)
            {
                var icon = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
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
            return row;
        }
    }
}
