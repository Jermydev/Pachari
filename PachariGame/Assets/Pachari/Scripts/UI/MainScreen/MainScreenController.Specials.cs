using System.Linq;
using Pachari.Game;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Choosing the two special attacks of each fighting style.</summary>
    public partial class MainScreenController
    {
        private VisualElement specialsBody;
        private string specialsStyle;
        private bool specialsBig;

        private void ShowSpecials() => ShowSpecials(combatPanel?.ShownStyle, currentSession?.Combat.Special.IsBig() == true);

        private void ShowSpecials(string style, bool big)
        {
            if (uiRoot == null || currentSession == null) return;
            specialsStyle = SpecialAttacks.Of(style).Count > 0 ? style : "melee";
            specialsBig = big && currentSession.Combat.Specials.HasSecondSet;
            var panel = OpenFightWindow("specials-window", "Special attacks", "specials");
            RecordLabel(panel, "Bring two. They charge while you fight and go off by themselves, in dungeons too, and even while the game is closed.", "note").AddToClassList("fights-window__note");
            panel.Add(specialsBody = Div("specials"));
            DrawSpecials();
        }

        private void DrawSpecials()
        {
            var loadout = currentSession.Combat.Specials;
            specialsBody.Clear();
            var tabs = Div("fights-tabs");
            foreach (string style in RaidFighter.Styles)
            {
                string chosen = style;
                var tab = SmallButton(CombatManager.StyleName(style), () => { specialsStyle = chosen; DrawSpecials(); });
                tab.name = "specials-" + style;
                tab.EnableInClassList("records-selected", style == specialsStyle);
                tabs.Add(tab);
            }
            if (loadout.HasSecondSet)
                foreach (bool big in new[] { false, true })
                {
                    bool chosen = big;
                    var tab = SmallButton(big ? "Dungeons, raids and the tower" : "Places to fight", () => { specialsBig = chosen; DrawSpecials(); });
                    tab.name = big ? "specials-set-big" : "specials-set-areas";
                    tab.AddToClassList(big ? "fights-tabs__last" : "fights-tabs__gap");
                    tab.EnableInClassList("records-selected", big == specialsBig);
                    tabs.Add(tab);
                }
            specialsBody.Add(tabs);

            var (first, second) = loadout.For(specialsStyle, specialsBig);
            var cards = Div("specials__cards");
            foreach (var attack in SpecialAttacks.Of(specialsStyle)) cards.Add(SpecialCard(loadout, attack, attack == first ? 0 : attack == second ? 1 : -1, new[] { first, second }));
            specialsBody.Add(cards);

            var foot = Div("specials__foot");
            bool own = loadout.IsChosen(specialsStyle, specialsBig);
            foot.Add(Words(own ? "You chose these two yourself." : "Until you choose, the game picks the two newest that are good in any fight.", "specials__hint"));
            var usual = SmallButton("Let the game pick", () => { loadout.UseUsual(specialsStyle, specialsBig); DrawSpecials(); });
            usual.name = "specials-usual";
            usual.AddToClassList("word-button");
            usual.SetEnabled(own);
            foot.Add(usual);
            specialsBody.Add(foot);
        }

        private VisualElement SpecialCard(SpecialLoadout loadout, SpecialAttack attack, int slot, SpecialAttack[] brought)
        {
            bool open = loadout.IsOpen(attack);
            var card = Div("special-card");
            card.EnableInClassList("special-card--on", slot >= 0);
            card.EnableInClassList("special-card--closed", !open);
            var picture = new Image { image = Resources.Load<Texture2D>(attack.Picture), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("special-card__picture");
            card.Add(picture);
            var words = Div("special-card__words");
            words.Add(Words(attack.Name, "special-card__name"));
            words.Add(Words(attack.Text, "special-card__text"));
            words.Add(Words($"{(phoneLayout ? "Ready every" : "Every")} {attack.ChargeSeconds} seconds", "special-card__charge"));
            card.Add(words);
            var side = Div("special-card__side");
            if (!open) side.Add(Words(phoneLayout ? $"Opens at {CombatManager.StyleName(attack.Style)} level {attack.Level}" : $"Requires {CombatManager.StyleName(attack.Style)} level {attack.Level}", "special-card__level"));
            else
            {
                bool swaps = !phoneLayout && slot < 0 && brought.All(b => b != null);
                if (swaps) side.Add(Words("Take it instead of", "special-card__instead"));
                for (int i = 0; i < SpecialAttacks.Slots; i++)
                {
                    int at = i;
                    var pick = SmallButton(PickText(slot, i, brought[i]), () =>
                    {
                        loadout.Choose(specialsStyle, specialsBig, at, slot == at ? null : attack);
                        DrawSpecials();
                        specialsBody.Q<Button>($"special-{attack.Id}-{at + 1}")?.Focus();
                    });
                    pick.name = $"special-{attack.Id}-{i + 1}";
                    pick.tooltip = slot == i ? "Click to take it out" : $"Put {attack.Name} in slot {i + 1}";
                    pick.EnableInClassList("records-selected", slot == i);
                    // On a computer one that is brought can be taken out, and another goes into the free slot, or in place of one of the two.
                    int free = System.Array.IndexOf(brought, null);
                    pick.EnableInClassList("special-card__move", slot >= 0 ? slot != i : free >= 0 && free != i);
                    side.Add(pick);
                }
            }
            card.Add(side);
            return card;
        }

        private string PickText(int slot, int at, SpecialAttack there) => phoneLayout ? slot == at ? $"In slot {at + 1}" : $"Slot {at + 1}"
            : slot == at ? "Take it out" : there != null ? there.Name : "Take it along";
    }
}
