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

        private DamageTypePicker typePicker;
        private DamageSigns cardSigns;
        private Label cardWhy, cardTaken;
        private Button cardBest;

        private void BuildTypes()
        {
            gearRow.parent.Q("damage-type")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            gearRow.parent.Insert(gearRow.parent.IndexOf(gearRow) + 1, typePicker = new DamageTypePicker());
        }

        // Below the outlook of the chosen enemy: its signs, one line why, what that means for the player, and the button.
        private void AddWeakSpots(CombatEnemyDefinition enemy)
        {
            enemyDetails.Add(cardSigns = new DamageSigns(type => combat?.ChooseType(type)));
            shownSigns = default; // the new ones are empty, also for the enemy that was there before
            enemyDetails.Add(cardWhy = Text(enemy.Spot.Why, "enemy-card__stats"));
            enemyDetails.Add(cardMatchup = Text("", "enemy-card__matchup"));
            enemyDetails.Add(cardBest = BestButton("enemy-best", () => cardTaken.text = TakeBest?.Invoke(selectedCombatSkill, enemy, null)));
            enemyDetails.Add(cardTaken = Text("", "enemy-card__stats"));
        }

        private void RefreshWeakSpots(CombatEnemyDefinition enemy)
        {
            string style = selectedCombatSkill;
            var mine = combat.DamageTypeOf(style);
            string needed = string.Join("|", enemy.WeakTo.Select(type => combat.NeededFor(style, type)));
            var look = (enemy, style, mine, needed);
            if (!look.Equals(shownSigns)) { cardSigns.Show(enemy.Spot, style, mine, type => combat.NeededFor(style, type)); shownSigns = look; }
            var (words, good) = combat.MatchupText(enemy, style);
            cardMatchup.text = words;
            SetDisplay(cardMatchup, words.Length > 0);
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
