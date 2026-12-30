using System;
using System.Collections.Generic;

namespace Pachari.Game
{
    /// <summary>What a player promises to do for the group in a raid or a dungeon together. It has nothing to do with their fighting style.</summary>
    public sealed class GroupRole
    {
        public readonly string Id, Name, Text;
        /// <summary>What it gives in two or three words, for its button.</summary>
        public readonly string Short;
        internal GroupRole(string id, string name, string brief, string text) { Id = id; Name = name; Short = brief; Text = text; }
    }

    /// <summary>What the roles of one group come to. Without any role: nothing at all.</summary>
    public readonly struct GroupBoost
    {
        /// <summary>Shares: .1 is a tenth less damage taken, a tenth more with the style the enemy is weak to, a shield worth a tenth of its blows.</summary>
        public readonly double Guard, WeakSpot, Shield;
        public GroupBoost(double guard, double weakSpot, double shield) { Guard = guard; WeakSpot = weakSpot; Shield = shield; }
        public bool IsNone => Guard <= 0 && WeakSpot <= 0 && Shield <= 0;

        /// <summary>In one line for the player, such as "10% less damage · 13% on weakness"; empty without a role.</summary>
        public string Text
        {
            get
            {
                var parts = new List<string>();
                if (Guard > 0) parts.Add($"{Guard * 100:0}% less damage");
                if (WeakSpot > 0) parts.Add($"{WeakSpot * 100:0}% on weakness");
                if (Shield > 0) parts.Add($"{Shield * 100:0}% shield");
                return string.Join(" · ", parts);
            }
        }
    }

    /// <summary>
    /// The three roles of a group: a small bonus for everyone, never needed. A role taken twice adds only a little, so three
    /// different ones give the most. They count from the start of the fight to its end, also when that player falls.
    /// </summary>
    public static class GroupRoles
    {
        public const string Protector = "protector", Hunter = "hunter", Warder = "warder";
        /// <summary>The Warder's shield is full again after this long.</summary>
        public const float ShieldSeconds = 20f;
        // One player with the role, two, and three or more.
        private static readonly double[] Worth = { 0, .10, .13, .15 };

        public static readonly IReadOnlyList<GroupRole> All = new[]
        {
            new GroupRole(Protector, "Protector", $"{Worth[1] * 100:0}% less damage", $"Everyone takes {Worth[1] * 100:0}% less damage."),
            new GroupRole(Hunter, "Hunter", $"{Worth[1] * 100:0}% on weakness", $"Everyone does {Worth[1] * 100:0}% more damage in the parts that are weak to what they use."),
            new GroupRole(Warder, "Warder", $"{Worth[1] * 100:0}% shield", $"Everyone gets a shield every {ShieldSeconds:0} seconds. It stops about {Worth[1] * 100:0}% of the damage."),
        };

        /// <summary>The role with this id; null for none and for one that only a newer version knows.</summary>
        public static GroupRole Find(string id)
        {
            foreach (var role in All) if (role.Id == id) return role;
            return null;
        }

        /// <summary>The id if this version knows it, else none.</summary>
        public static string Known(string id) => Find(id)?.Id ?? "";

        public static GroupBoost Of(IEnumerable<string> roles)
        {
            int protectors = 0, hunters = 0, warders = 0;
            foreach (string role in roles ?? Array.Empty<string>())
                if (role == Protector) protectors++;
                else if (role == Hunter) hunters++;
                else if (role == Warder) warders++;
            return new GroupBoost(WorthOf(protectors), WorthOf(hunters), WorthOf(warders));
        }

        private static double WorthOf(int players) => Worth[Math.Min(players, Worth.Length - 1)];
    }
}
