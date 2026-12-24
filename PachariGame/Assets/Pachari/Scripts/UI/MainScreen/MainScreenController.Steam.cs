using Pachari.Game;
using Pachari.Localization;
using Pachari.Online;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Settings > "Show friends what I am doing". Only there when the game runs through Steam.</summary>
    public partial class MainScreenController
    {
        private Toggle friendStatusToggle;

        private void SetupSteam(VisualElement root)
        {
            var neighbour = root.Q<Toggle>("settings-item-notifications");
            if (neighbour != null && root.Q("settings-friend-status") == null)
            {
                friendStatusToggle = new Toggle { name = "settings-friend-status", tooltip = "Steam friends see your skill, fight or raid under your name" };
                friendStatusToggle.AddToClassList("settings-panel__toggle");
                neighbour.parent.Insert(neighbour.parent.IndexOf(neighbour) + 1, friendStatusToggle);
                friendStatusToggle.RegisterValueChangedCallback(change =>
                {
                    GameSettings.FriendStatus = change.newValue;
                    game?.RefreshFriendStatus();
                });
            }
            PlatformServices.Registered -= RefreshSteamSettings;
            PlatformServices.Registered += RefreshSteamSettings;
            RefreshSteamSettings();
        }

        private void RefreshSteamSettings()
        {
            if (friendStatusToggle == null) return;
            friendStatusToggle.label = PachariLocalization.Get("settings.friend_status", "Show friends what I am doing");
            friendStatusToggle.SetValueWithoutNotify(GameSettings.FriendStatus);
            SetDisplay(friendStatusToggle, PlatformServices.Current.IsReady);
        }

        private void UnbindSteam() => PlatformServices.Registered -= RefreshSteamSettings;
    }
}
