using System;
using System.Collections.Generic;
using System.Text;
using Pachari.Game;

namespace Pachari.Online
{
    /// <summary>
    /// Lets campmates borrow the host's town for gathering and crafting. The host says which of its buildings
    /// help skills and at what level ("town:library=3,blacksmith=2"); guests hand those levels to their own
    /// <see cref="TownState"/>, which uses the better of the two. Sent now and then (and when the town changes),
    /// and the borrowing ends when the camp does, when the host leaves, or when the host goes quiet.
    /// </summary>
    public sealed class TownShareSync : IDisposable
    {
        public const float RepeatSeconds = 10f;
        public const float QuietSeconds = 35f;
        private const string Prefix = "town:";

        private ILobbyService lobby;
        private TownState town;
        private float sinceSent = RepeatSeconds;
        private float sinceHeard;
        private bool changed;

        public TownShareSync(ILobbyService lobby) => Bind(lobby);

        public void Bind(ILobbyService service)
        {
            Unbind();
            lobby = service;
            if (lobby == null) return;
            lobby.Changed += OnLobbyChanged;
            lobby.MessageReceived += OnMessage;
            OnLobbyChanged();
        }

        public void Dispose()
        {
            SetTown(null);
            Unbind();
        }

        private void Unbind()
        {
            if (lobby == null) return;
            lobby.Changed -= OnLobbyChanged;
            lobby.MessageReceived -= OnMessage;
            lobby = null;
            town?.SetShared(null);
        }

        /// <summary>The open profile's town; null when none is open.</summary>
        public void SetTown(TownState value)
        {
            if (town == value) return;
            if (town != null)
            {
                town.LevelChanged -= OnLevelChanged;
                town.SetShared(null);
            }
            town = value;
            if (town != null) town.LevelChanged += OnLevelChanged;
            changed = true;
        }

        private void OnLevelChanged(string id, int level) => changed = true;

        private bool InCamp => lobby != null && lobby.State == LobbyState.InLobby && lobby.Members.Count >= 2;

        private void OnLobbyChanged()
        {
            // The host's levels are only for guests, and only while there is a camp.
            if (!InCamp || lobby.IsHost) town?.SetShared(null);
            changed = true;
        }

        public void Tick(float deltaSeconds)
        {
            if (town == null || !InCamp) return;
            if (lobby.IsHost)
            {
                sinceSent += deltaSeconds;
                if (sinceSent < (changed ? 1f : RepeatSeconds)) return;
                sinceSent = 0f;
                changed = false;
                lobby.SendToAll(Prefix + Describe(town));
            }
            else if (town.HasShared)
            {
                sinceHeard += deltaSeconds;
                if (sinceHeard > QuietSeconds) town.SetShared(null);
            }
        }

        /// <summary>The host's message: only the buildings that help skills, and only those above level 0.</summary>
        public static string Describe(TownState town)
        {
            var text = new StringBuilder();
            foreach (var building in TownCatalog.Buildings)
            {
                int level = town.GetLevel(building.Id);
                if (level <= 0 || !TownBonuses.IsShared(building.Id)) continue;
                if (text.Length > 0) text.Append(',');
                text.Append(building.Id).Append('=').Append(level);
            }
            return text.ToString();
        }

        /// <summary>Reads a host message into levels; anything that isn't a known building and a level from 1 to 5 is skipped.</summary>
        public static Dictionary<string, int> Parse(string text)
        {
            var levels = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(text)) return levels;
            foreach (string part in text.Split(','))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0) continue;
                string id = part.Substring(0, equals);
                if (TownBonuses.IsShared(id) && int.TryParse(part.Substring(equals + 1), out int level) && level >= 1 && level <= TownCatalog.MaxLevel)
                    levels[id] = level;
            }
            return levels;
        }

        private void OnMessage(ulong from, string text)
        {
            if (town == null || text == null || !text.StartsWith(Prefix, StringComparison.Ordinal)) return;
            if (!InCamp || lobby.IsHost || !IsHost(from)) return;
            sinceHeard = 0f;
            town.SetShared(Parse(text.Substring(Prefix.Length)));
        }

        private bool IsHost(ulong id)
        {
            foreach (var member in lobby.Members) if (member.Id == id) return member.IsHost;
            return false;
        }
    }
}
