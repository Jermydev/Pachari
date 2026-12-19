using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Online
{
    /// <summary>
    /// What the shop the game was started from can do besides the camp lobby: achievements, the line friends see,
    /// and the on-screen keyboard. The game only talks to this interface; the Steam build registers a Steam one
    /// (Pachari.Steam assembly), and everywhere else <see cref="NoPlatform"/> answers and nothing happens.
    /// </summary>
    public interface IPlatformService
    {
        /// <summary>Signed in and able to answer. May turn true later, or false again.</summary>
        bool IsReady { get; }

        bool HasAchievement(string id);
        /// <summary>Marks one as earned. False if the platform does not know it. Sent with the next SendAchievements.</summary>
        bool GiveAchievement(string id);
        /// <summary>Sends what was given. False to try again later.</summary>
        bool SendAchievements();

        /// <summary>The line friends see, as the name of a text on the platform's own page and the values to fill in.</summary>
        void ShowStatus(string text, IReadOnlyDictionary<string, string> values);
        void ClearStatus();

        /// <summary>A Steam Deck or something like it: a small screen, a controller, no keyboard.</summary>
        bool IsHandheld { get; }
        /// <summary>Opens the platform's keyboard beside a text field (in pixels of the game's window, from the top left). False if it has none here.</summary>
        bool OpenKeyboard(RectInt field);
        void CloseKeyboard();
    }

    /// <summary>Where the game finds the platform.</summary>
    public static class PlatformServices
    {
        private static IPlatformService current;
        public static IPlatformService Current => current ??= new NoPlatform();
        public static event Action Registered;

        public static void Register(IPlatformService service)
        {
            current = service;
            Registered?.Invoke();
        }

        // The editor keeps static fields between plays (domain reload is off): start clean each time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            current = null;
            Registered = null;
        }
    }

    /// <summary>The game started without Steam, or on a phone: none of this exists.</summary>
    public sealed class NoPlatform : IPlatformService
    {
        public bool IsReady => false;
        public bool HasAchievement(string id) => false;
        public bool GiveAchievement(string id) => false;
        public bool SendAchievements() => false;
        public void ShowStatus(string text, IReadOnlyDictionary<string, string> values) { }
        public void ClearStatus() { }
        public bool IsHandheld => false;
        public bool OpenKeyboard(RectInt field) => false;
        public void CloseKeyboard() { }
    }
}
