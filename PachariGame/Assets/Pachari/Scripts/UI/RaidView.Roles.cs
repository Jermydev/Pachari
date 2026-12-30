using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>Picking a role before a raid or a dungeon together, and showing the roles of the others.</summary>
    public sealed partial class RaidView
    {
        private readonly VisualElement roleBox = Box("raid__group party-own__roles");
        private readonly Label roleText = Text("raid__copy party-own__role");
        private readonly List<Button> roleButtons = new();
        private readonly Label roleHint = Text("party-own__hint party-own__hint--quiet");
        private readonly Label fightRoles = Text("raid__copy");

        private void BuildRoles(VisualElement parent)
        {
            parent.Add(roleBox);
            var line = Add(roleBox, Box("raid-supply__line party-own__next"));
            Caption(line, "Your role").tooltip = "A small bonus. You can win without it.";
            Add(line, roleHint).text = "A small bonus. You can win without it.";
            var buttons = Add(roleBox, Box("raid-styles"));
            foreach (var role in GroupRoles.All)
            {
                // A second click gives the role back.
                var button = MakeButton($"{role.Name}\n{role.Short}", () => { raids.UseRole(raids.Role == role.Id ? "" : role.Id); Refresh(); }, "raid-role-" + role.Id, "raid-styles__button raid-styles__button--role");
                button.tooltip = role.Text;
                roleButtons.Add(button);
                buttons.Add(button);
            }
            roleBox.Add(roleText);
        }

        /// <summary>The giant has no roles: players come and go there all weekend.</summary>
        private void RefreshRoles(bool shown)
        {
            SetDisplay(roleBox, shown);
            if (!shown) return;
            for (int i = 0; i < roleButtons.Count; i++) roleButtons[i].EnableInClassList("raid-styles__button--on", GroupRoles.All[i].Id == raids.Role);
            roleText.text = RoleLine(raids.GroupWith(raids.Members.Keys.Select(id => id.ToString())));
            roleBox.tooltip = roleText.resolvedStyle.display == DisplayStyle.None ? roleText.text : null; // left out where there is little room
        }

        /// <summary>What all roles of the camp come to.</summary>
        internal static string RoleLine(GroupBoost group) =>
            group.IsNone ? "It helps everyone. Three different roles help the most." : $"If you all go, each gets: {group.Text}";

        private static string RoleName(string id) => GroupRoles.Find(id)?.Name ?? "";
    }
}
