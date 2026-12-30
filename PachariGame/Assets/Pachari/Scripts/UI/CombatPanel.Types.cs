using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>The kinds of damage on the combat page: the choice under the gear, the signs on the card of an enemy, and "Take my best".</summary>
    public sealed partial class CombatPanel
    {
        /// <summary>"Take my best" for one enemy or for a whole dungeon, as this class: takes it and says what came of it.</summary>
        public System.Func<string, CombatEnemyDefinition, DungeonDefinition, string> TakeBest;

        /// <summary>A weapon, a shield, points or an element chosen in a fight count from now on: told with the part of the page that changed.</summary>
        public System.Action<VisualElement> Settled;

        private DamageTypePicker typePicker;
        private DamageSigns cardSigns;
        private Label cardWhy, cardTaken;
        private EnemyPanel cardPanel;
        // Whoever stands on the page now: the enemy of the fight, or the one that is chosen for it.
        private WeakSpot FoeOnPage => (IsOnPage(stagePanel) ? shownDetailsEnemy : IsOnPage(cardPanel) ? chosenEnemy : null)?.Spot;
        private static bool IsOnPage(VisualElement part) => part?.panel != null && LivelyTouches.IsShown(part);

        private void BuildTypes()
        {
            gearRow.parent.Q("damage-type")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            gearRow.parent.Insert(gearRow.parent.IndexOf(gearRow) + 1, typePicker = new DamageTypePicker { Foe = () => FoeOnPage, Settled = part => Settled?.Invoke(part) });
        }

        // Below the outlook of the chosen enemy: its signs, one line why, what that means for the player, and the button.
        private void AddWeakSpots(CombatEnemyDefinition enemy)
        {
            var weak = Box("enemy-card__weak");
            if (!enemy.Spot.CanBeMissed) weak.Add(Text("Weak to", "enemy-card__weak-to")); // else the signs say it themselves, and what is wrong
            weak.Add(cardSigns = new DamageSigns(type => combat?.ChooseType(type)));
            shownSigns = default; // the new ones are empty, also for the enemy that was there before
            weak.Add(cardWhy = Text(enemy.Spot.Why, "enemy-card__stats"));
            weak.EnableInClassList("enemy-card__weak--none", enemy.WeakTo.Count == 0);
            enemyDetails.Add(weak);
            enemyDetails.Add(cardPanel = new EnemyPanel(typePicker.ToggleWheel, type => combat?.ChooseType(type))); // the computer has this instead of the lines
            enemyDetails.Add(cardMatchup = Text("", "enemy-card__matchup"));
            cardBest = BestButton("enemy-best", () => cardTaken.text = TakeBest?.Invoke(selectedCombatSkill, enemy, null));
            enemyDetails.Add(cardTaken = Text("", "enemy-card__stats"));
        }

        private void RefreshWeakSpots(CombatEnemyDefinition enemy)
        {
            string style = selectedCombatSkill;
            var mine = combat.DamageTypeOf(style);
            if (!OnPhone()) cardPanel.Show(combat, enemy, style);
            string needed = string.Join("|", enemy.WeakTo.Select(type => combat.NeededFor(style, type)));
            var look = (enemy, style, mine, needed);
            if (!look.Equals(shownSigns)) { cardSigns.Show(enemy.Spot, style, mine, type => combat.NeededFor(style, type)); shownSigns = look; }
            var (words, good) = combat.MatchupText(enemy, style);
            cardMatchup.text = words;
            SetDisplay(cardMatchup, words.Length > 0 && OnPhone());
            cardMatchup.EnableInClassList("enemy-card__matchup--good", good);
            cardMatchup.EnableInClassList("enemy-card__matchup--bad", combat.MatchOf(enemy, style) == TypeMatch.Wrong);
            SetDisplay(cardWhy, cardWhy.text.Length > 0);
            SetDisplay(cardTaken, cardTaken.text.Length > 0);
        }
        private (CombatEnemyDefinition enemy, string style, CombatDamageType mine, string needed) shownSigns;

        private Button BestButton(string name, System.Action take)
        {
            var button = new Button { text = "Take my best", name = name, tooltip = "The weapon from your bank that does the most damage here, with the right points or element." };
            button.AddToClassList("button");
            button.AddToClassList("take-best");
            button.clicked += () =>
            {
                if (combat == null) return;
                take();
                Refresh();
            };
            return button;
        }

        // ---- A whole dungeon ----

        private void RefreshBestForDungeon(DungeonCard card)
        {
            card.Kind.text = combat.BestTypeText(card.Dungeon, selectedCombatSkill);
            SetDisplay(card.Kind, card.Kind.text.Length > 0);
            SetDisplay(card.Taken, card.Taken.text.Length > 0);
        }
    }
}
