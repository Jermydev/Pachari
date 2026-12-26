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
        /// <summary>The mage wants to choose an element.</summary>
        public event System.Action ElementWanted;
        /// <summary>"Take my best" for one enemy or for a whole dungeon, as this class: takes it and says what came of it.</summary>
        public System.Func<string, CombatEnemyDefinition, DungeonDefinition, string> TakeBest;
        /// <summary>The enemy that is fought or looked at, for the window with the elements.</summary>
        public CombatEnemyDefinition ShownEnemy => combat?.CurrentEnemy ?? (enemyCard?.panel != null && enemiesView.style.display != DisplayStyle.None ? chosenEnemy : null);

        private DamageTypePicker typePicker;
        private DamageSigns cardSigns;
        private Label cardWhy, cardTaken;
        private Button cardBest;

        private void BuildTypes()
        {
            gearRow.parent.Q("damage-type")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            gearRow.parent.Insert(gearRow.parent.IndexOf(gearRow) + 1, typePicker = new DamageTypePicker(() => ElementWanted?.Invoke()));
        }

        // Below the outlook of the chosen enemy: its signs, one line why, what that means for the player, and the button.
        private void AddWeakSpots(CombatEnemyDefinition enemy)
        {
            enemyDetails.Add(cardSigns = new DamageSigns(type => combat?.ChooseType(type)));
            enemyDetails.Add(cardWhy = Text(WeakSpots.WhyOf(enemy.Id), "enemy-card__stats"));
            enemyDetails.Add(cardMatchup = Text("", "enemy-card__matchup"));
            enemyDetails.Add(cardBest = BestButton("enemy-best", () => cardTaken.text = TakeBest?.Invoke(selectedCombatSkill, enemy, null)));
            enemyDetails.Add(cardTaken = Text("", "enemy-card__stats"));
        }

        private void RefreshWeakSpots(CombatEnemyDefinition enemy)
        {
            string style = selectedCombatSkill;
            var mine = combat.DamageTypeOf(style);
            var look = (enemy, style, mine);
            if (!look.Equals(shownSigns)) { cardSigns.Show(enemy.WeakTo, style, mine); shownSigns = look; }
            var (words, good) = MatchupText(enemy, style);
            cardMatchup.text = words;
            SetDisplay(cardMatchup, words.Length > 0);
            cardMatchup.EnableInClassList("enemy-card__matchup--good", good);
            SetDisplay(cardWhy, cardWhy.text.Length > 0);
            SetDisplay(cardTaken, cardTaken.text.Length > 0);
        }
        private (CombatEnemyDefinition enemy, string style, CombatDamageType mine) shownSigns;

        /// <summary>What the kinds of damage mean for this player: the right one, or that a better one is there and nothing is lost without it.</summary>
        private (string text, bool good) MatchupText(CombatEnemyDefinition enemy, string style) =>
            combat.WeakBonus(enemy, style) > 0 ? (DamageWords.Right(style, combat.DamageTypeOf(style), enemy.WeakTo), true)
            : combat.BetterType(enemy, style) is { } better ? (DamageWords.Better(style, better), false) : ("", false);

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

        private readonly List<Label> dungeonKinds = new(), dungeonTaken = new();

        private void AddBestForDungeon(VisualElement card, DungeonDefinition dungeon)
        {
            var kind = Text("", "dungeon-kind");
            var taken = Text("", "dungeon-kind");
            dungeonKinds.Add(kind);
            dungeonTaken.Add(taken);
            card.Add(kind);
            card.Add(BestButton("dungeon-best", () => taken.text = TakeBest?.Invoke(selectedCombatSkill, null, dungeon)));
            card.Add(taken);
        }

        private void RefreshBestForDungeon(int index, DungeonDefinition dungeon)
        {
            dungeonKinds[index].text = combat.BestTypeText(dungeon, selectedCombatSkill);
            SetDisplay(dungeonKinds[index], dungeonKinds[index].text.Length > 0);
            SetDisplay(dungeonTaken[index], dungeonTaken[index].text.Length > 0);
        }
    }
}
