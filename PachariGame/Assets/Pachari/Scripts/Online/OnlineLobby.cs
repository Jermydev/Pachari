using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pachari.Online
{
    /// <summary>A player in the camp lobby.</summary>
    public readonly struct LobbyMember
    {
        public readonly ulong Id;
        public readonly string Name;
        public readonly bool IsHost;
        public readonly bool IsLocal;

        public LobbyMember(ulong id, string name, bool isHost, bool isLocal)
        {
            Id = id;
            Name = name;
            IsHost = isHost;
            IsLocal = isLocal;
        }
    }

    public enum LobbyState
    {
        /// <summary>No online service: offline build, or Steam isn't running.</summary>
        Offline,
        /// <summary>Signed in, not in a lobby.</summary>
        Idle,
        Creating,
        Joining,
        InLobby,
    }

    /// <summary>
    /// The camp lobby (design: no dedicated server; the host opens a lobby of up to 4 on their
    /// current profile and it closes when they leave). The game only talks to this interface;
    /// the Steam build registers a Steam implementation (Pachari.Steam assembly, PC only), and
    /// every other build (Android, or Steam not running) gets <see cref="OfflineLobby"/>.
    /// </summary>
    public interface ILobbyService
    {
        LobbyState State { get; }
        /// <summary>The player's platform name (their Steam name), empty offline.</summary>
        string PlatformName { get; }
        /// <summary>One line for the camp screen about where things stand ("Steam isn't running", "Hosting", ...).</summary>
        string Status { get; }
        /// <summary>The status line tells that something went wrong: the player has to see it.</summary>
        bool IsTrouble => false;
        bool IsHost { get; }
        /// <summary>Everyone in the lobby, host first. Empty when not in one.</summary>
        IReadOnlyList<LobbyMember> Members { get; }

        /// <summary>Raised whenever the state, the members or the status line change.</summary>
        event Action Changed;
        /// <summary>A message from another member: who sent it and its text.</summary>
        event Action<ulong, string> MessageReceived;

        /// <summary>Opens a friends-only lobby with the local player as host, shown under this profile name.</summary>
        void Host(string profileName);
        /// <summary>The name the other members see for the local player (the open profile).</summary>
        void SetProfileName(string profileName);
        void Leave();
        /// <summary>Opens the platform's invite-a-friend window for the current lobby.</summary>
        void OpenInviteDialog();
        /// <summary>That window cannot be shown: how to invite instead, for the player to read. Empty while it can.</summary>
        string InviteAnotherWay => "";
        void SendToAll(string message);
        void SendTo(ulong memberId, string message);
    }

    /// <summary>Where the game finds the lobby service.</summary>
    public static class OnlineServices
    {
        private static ILobbyService lobby;

        public static ILobbyService Lobby => lobby ??= new OfflineLobby();

        /// <summary>Raised when a platform registers its lobby service (screens re-subscribe to it).</summary>
        public static event Action Registered;
        /// <summary>Raised when the player takes an invitation while in a camp: the last moment to tell the old camp something.</summary>
        public static event Action SwitchingCamp;
        public static void BeforeSwitchingCamp() => SwitchingCamp?.Invoke();

        public static void Register(ILobbyService service)
        {
            lobby = service;
            Registered?.Invoke();
        }

        // The editor keeps static fields between plays (domain reload is off): start clean each time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            lobby = null;
            Registered = null;
            SwitchingCamp = null;
        }
    }

    /// <summary>The lobby when there's no online service: solo play only.</summary>
    public sealed class OfflineLobby : ILobbyService
    {
        private readonly string status;

        public OfflineLobby(string status = "Playing together needs the Steam version of Pachari.")
        {
            this.status = status;
        }

        public LobbyState State => LobbyState.Offline;
        public string PlatformName => "";
        public string Status => status;
        public bool IsHost => false;
        public IReadOnlyList<LobbyMember> Members => Array.Empty<LobbyMember>();
        public event Action Changed { add { } remove { } }
        public event Action<ulong, string> MessageReceived { add { } remove { } }
        public void Host(string profileName) { }
        public void SetProfileName(string profileName) { }
        public void Leave() { }
        public void OpenInviteDialog() { }
        public void SendToAll(string message) { }
        public void SendTo(ulong memberId, string message) { }
    }
}
