using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Picking a role before a raid or a dungeon together, and showing the roles of the others.</summary>
    public sealed partial class RaidView
    {
        private readonly VisualElement roleBox = Box("raid__group");
        private readonly Label roleText = Text("raid__copy party-own__role");
        private readonly List<Button> roleButtons = new();
        private readonly Label fightRoles = Text("raid__copy");

        private void BuildRoles(VisualElement parent)
        {
            parent.Add(roleBox);
            var line = Add(roleBox, Box("raid-supply__line party-own__next"));
            Add(line, Text("raid__caption")).text = "YOUR ROLE";
            Add(line, Text("party-own__hint party-own__hint--quiet")).text = "A small bonus. You can win without it.";
            var buttons = Add(roleBox, Box("raid-styles"));
            foreach (var role in GroupRoles.All)
            {
                // A second click gives the role back.
                var button = MakeButton(role.Name, () => { raids.UseRole(raids.Role == role.Id ? "" : role.Id); Refresh(); }, "raid-role-" + role.Id, "raid-styles__button");
                button.tooltip = role.Text;
                roleButtons.Add(button);
                buttons.Add(button);
            }
            roleBox.Add(roleText);
        }

        /// <summary>The giant has no roles: players come and go there all weekend.</summary>
        private void RefreshRoles(bool shown)
        {
            Show(roleBox, shown);
            if (!shown) return;
            for (int i = 0; i < roleButtons.Count; i++) roleButtons[i].EnableInClassList("raid-styles__button--on", GroupRoles.All[i].Id == raids.Role);
            roleText.text = RoleLine(raids.Role, raids.GroupWith(raids.Members.Keys.Select(id => id.ToString())));
        }

        /// <summary>What the player's role does, and what all roles of the camp come to when there is more than that.</summary>
        internal static string RoleLine(string role, GroupBoost group)
        {
            string own = GroupRoles.Find(role)?.Text ?? "Pick what you do for the group. Three different roles help the most.";
            return group.IsNone || group.Text == GroupRoles.Of(new[] { role }).Text ? own : $"{own}\nYour group: {group.Text}.";
        }

        private static string RoleName(string id) => GroupRoles.Find(id)?.Name ?? "";
    }
}
