using System;
using System.Collections.Generic;
using System.Linq;

namespace Pachari.Game
{
    /// <summary>
    /// Picking a role for raids and dungeons together. Each player picks their own and it is kept with their profile; the
    /// host only keeps the list for everyone to see and writes it into the fight when that starts.
    /// </summary>
    public sealed partial class Raids
    {
        // The host's book. The host's own role is in Role.
        private readonly Dictionary<ulong, string> roles = new();

        /// <summary>The role this player picked, by its id; empty for none.</summary>
        public string Role { get; private set; } = "";

        /// <summary>Picks a role, or none with an empty id. In a fight it counts from the next one on.</summary>
        public void UseRole(string roleId)
        {
            roleId = GroupRoles.Known(roleId);
            if (roleId == Role) return;
            Role = roleId;
            if (DecidesHere) RefreshBoard(); else TellRole();
            Changed?.Invoke();
        }

        private void TellRole() => Send?.Invoke(hostId, "role", new RaidRoleMessage { role = Role });

        /// <summary>The role on the board for a player of the camp; the player's own at once, before the host has answered.</summary>
        public string PickedRole(string player) => player == LocalKey ? Role : RoleOf(player);

        private string RoleOf(string player) => GroupRoles.Known(Board.roles.Find(r => r?.player == player)?.role);

        /// <summary>What the roles of these players would come to.</summary>
        public GroupBoost GroupWith(IEnumerable<string> players) => GroupRoles.Of(players.Select(PickedRole));

        /// <summary>What the roles in this fight come to.</summary>
        public static GroupBoost GroupOf(RaidFightLine fight) => GroupRoles.Of(fight.fighters.Select(f => f.role));

        // The host --------------------------------------------------------------------------------

        public void HearRole(ulong from, RaidRoleMessage message)
        {
            if (!IsHost || from == localId || !members.ContainsKey(from) || message == null) return;
            string role = GroupRoles.Known(message.role);
            if (role == RoleHere(from)) return;
            if (role.Length > 0) roles[from] = role; else roles.Remove(from);
            RefreshBoard();
            Changed?.Invoke();
        }

        private string RoleHere(ulong player) => player == localId ? Role : roles.TryGetValue(player, out string role) ? role : "";

        private List<RaidRoleLine> RoleLines() => IsHost
            ? members.Keys.Select(id => new RaidRoleLine { player = id.ToString(), role = RoleHere(id) }).Where(r => r.role.Length > 0).ToList()
            : new List<RaidRoleLine>();
    }
}
