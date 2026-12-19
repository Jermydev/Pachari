using System.Collections.Generic;
using Pachari.Online;
using Steamworks;
using UnityEngine;

namespace Pachari.Steam
{
    /// <summary>
    /// Achievements, the line friends see, and the Steam Deck's keyboard, over Steam. SteamLobbyService starts and
    /// stops Steam; this only joins in if that worked. Achievement names, the friends' texts and the cloud rules are set
    /// on the Steamworks page of Pachari's own app: docs/steam_setup.md. On Valve's test app (480) Steam does not know
    /// them, says no, and the game carries on.
    /// </summary>
    public sealed class SteamPlatform : MonoBehaviour, IPlatformService
    {
        private SteamLobbyService steam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (OnlineServices.Lobby is not SteamLobbyService lobby || lobby.State == LobbyState.Offline) return;
            // On the same object, so it goes when Steam goes.
            var platform = lobby.gameObject.AddComponent<SteamPlatform>();
            platform.steam = lobby;
            PlatformServices.Register(platform);
        }

        public bool IsReady => this != null && steam != null && steam.State != LobbyState.Offline;

        // Steam fetches the player's achievements before it starts the game, so they can be read and set straight away.
        public bool HasAchievement(string id) => IsReady && SteamUserStats.GetAchievement(id, out bool earned) && earned;

        public bool GiveAchievement(string id) => IsReady && SteamUserStats.SetAchievement(id);

        public bool SendAchievements() => IsReady && SteamUserStats.StoreStats();

        public void ShowStatus(string text, IReadOnlyDictionary<string, string> values)
        {
            if (!IsReady) return;
            foreach (var pair in values) SteamFriends.SetRichPresence(pair.Key, Short(pair.Value));
            SteamFriends.SetRichPresence("steam_display", text);
        }

        public void ClearStatus() { if (IsReady) SteamFriends.ClearRichPresence(); }

        // Steam takes up to 256 bytes a value.
        private static string Short(string value) => value.Length > 60 ? value.Substring(0, 60) : value;

        public bool IsHandheld => IsReady && (SteamUtils.GetSteamHardwareDefaultConfig() == ESteamHardwareDefaultConfig.k_ESteamHardwareDefaultConfigSteamDeck
            || SteamUtils.IsRunningOnSteamHardware() == ESteamHardwareType.k_ESteamHardwareTypeSteamDeck);

        // Works on the Deck and in Big Picture mode; elsewhere Steam answers false and the player has a keyboard.
        public bool OpenKeyboard(RectInt field) => IsReady && SteamUtils.ShowFloatingGamepadTextInput(
            EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeSingleLine, field.x, field.y, field.width, field.height);

        public void CloseKeyboard() { if (IsReady) SteamUtils.DismissFloatingGamepadTextInput(); }
    }
}
