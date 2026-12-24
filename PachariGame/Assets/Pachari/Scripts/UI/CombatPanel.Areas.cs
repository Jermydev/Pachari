using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The list of areas and the cards of their enemies.</summary>
    public sealed partial class CombatPanel
    {
        private sealed class EnemyCardEntry
        {
            public VisualElement Root;
            public CombatAreaDefinition Area;
            public CombatEnemyDefinition Enemy;
            public Label Gate, Attack, Matchup, Map;
            public Button Fight;
        }

        private void BuildCombatView()
        {
            areas.Clear();
            areaChoices.Clear();
            builtForLevel = combat?.CombatLevel ?? 1;
            builtForNames = StoryNames.Known;
            previousEnemy = null;
            previousEnemyHealth = -1;
            enemyCards.Clear();
            combatView.Clear();
            if (database.CombatBackdrop != null) combatView.style.backgroundImage = new StyleBackground(database.CombatBackdrop);
            // Each column scrolls independently inside the encounter window.

            areaPicker = new ScrollView(ScrollViewMode.Vertical);
            areaPicker.AddToClassList("combat-area-picker");

            for (int i = 0; i < database.CombatAreas.Count; i++)
            {
                var area = database.CombatAreas[i];
                if (area == null) continue;
                areas.Add(area);
                int areaIndex = areas.Count - 1;
                var button = new Button(() => { areaPicked = true; SelectArea(areaIndex); }) { text = AreaChoiceText(area) };
                button.AddToClassList("combat-area-choice");
                areaChoices.Add(button);
                areaPicker.Add(button);
            }
            var browserLayout = new VisualElement();
            browserLayout.AddToClassList("combat-browser-layout");
            browserLayout.Add(areaPicker);
            enemyBrowser = new ScrollView(ScrollViewMode.Vertical);
            enemyBrowser.AddToClassList("combat-enemy-browser");
            browserLayout.Add(enemyBrowser);
            combatView.Add(browserLayout);
            BuildSelectedArea();
            RefreshAreaGates();
        }

        private EnemyCardEntry CreateEnemyCard(CombatAreaDefinition area, CombatEnemyDefinition enemy)
        {
            var card = new VisualElement();
            card.AddToClassList("enemy-card");
            var portraitFrame = new VisualElement();
            portraitFrame.AddToClassList("enemy-card__portrait-frame");
            var portrait = new Image { image = enemy.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("enemy-card__portrait");
            portraitFrame.Add(portrait);
            var details = new VisualElement();
            details.AddToClassList("enemy-card__details");
            var title = new Label(enemy.DisplayName);
            title.AddToClassList("enemy-card__title");
            if (enemy.IsBoss) title.AddToClassList("enemy-card__title--boss");
            var identity = new Label($"LEVEL {enemy.Level}  ·  {enemy.MaximumHealth:N0} HP");
            identity.AddToClassList("enemy-card__identity");
            var defence = new Label($"ARMOR {enemy.Armour}  ·  MAGIC WARD {enemy.MagicWard}");
            defence.AddToClassList("enemy-card__stats");
            var attack = new Label(AttackText(enemy, selectedCombatSkill));
            attack.AddToClassList("enemy-card__stats");
            var matchup = new Label();
            matchup.AddToClassList("enemy-card__matchup");
            var requirement = new Label();
            requirement.AddToClassList("enemy-card__gate");
            var drops = new VisualElement();
            drops.AddToClassList("enemy-card__drops");
            foreach (var drop in enemy.Drops)
                if (drop?.Item != null) drops.Add(CreateDropChip(drop));
            var button = new Button(() =>
            {
                if (combat != null && combat.StartAreaCombat(area, enemy, selectedCombatSkill)) HideEncounters(); else ShowStartProblem();
            }) { text = "Fight this enemy" };
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("enemy-card__fight");
            details.Add(title);
            details.Add(identity);
            details.Add(defence);
            details.Add(attack);
            details.Add(matchup);
            var map = new Label();
            map.AddToClassList("dungeon-map-hint");
            details.Add(map);
            details.Add(requirement);
            details.Add(drops);
            details.Add(button);
            card.Add(portraitFrame);
            card.Add(details);
            return new EnemyCardEntry { Root = card, Area = area, Enemy = enemy, Gate = requirement, Attack = attack, Matchup = matchup, Map = map, Fight = button };
        }

        private VisualElement CreateDropChip(CombatDropDefinition drop)
        {
            var chip = new VisualElement();
            chip.AddToClassList("drop-chip");
            var icon = new Image { image = drop.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("drop-chip__icon");
            var text = new Label($"{drop.Item.DisplayName} · {drop.ChancePercent}%");
            text.AddToClassList("drop-chip__text");
            chip.Add(icon);
            chip.Add(text);
            ItemHover.Mark(chip, () => drop.Item);
            chip.AddToClassList(UiFeel.ItemLinkClass);
            chip.RegisterCallback<ClickEvent>(_ => ItemClicked?.Invoke(drop.Item));
            return chip;
        }

        private static string DamageLabel(CombatDamageType type) => type == CombatDamageType.Neutral ? "NONE" : type.ToString().ToUpperInvariant();

        /// <summary>
        /// What a blow from this enemy really takes off this player, going by the same rules the fight uses
        /// (level gap, armour, shield, stance), not the enemy's raw attack number.
        /// </summary>
        private string AttackStatText(CombatEnemyDefinition enemy) =>
            combat == null ? DamageLabel(enemy.AttackType) : $"{DamageLabel(enemy.AttackType)} · Hits you for {combat.IncomingDamageFrom(enemy, ActiveStyleFor(enemy))}";

        private string AttackText(CombatEnemyDefinition enemy, string style) =>
            combat == null ? $"ATTACK {DamageLabel(enemy.AttackType)}" : $"ATTACK {DamageLabel(enemy.AttackType)}  ·  Hits you for {combat.IncomingDamageFrom(enemy, style)}" +
                (combat.CanBeCrushed(enemy, style) ? "\n<color=#ff9186>One blow can take all your health: your armor is far too weak</color>"
                : !KnowsOldArmour(enemy, style) ? $"\n{CombatManager.TryingOutText}"
                : combat.IsLostByOldArmour(enemy, style) ? $"\n<color=#ff9186>{CombatManager.OldArmourText}{BeforeFall(combat.WinsBeforeFall(enemy, style))}</color>" : "");

        private double cardPatience; // milliseconds left in this picture
        private bool areCardsTryingOut;

        // All cards of a picture share the time: what is not known by then comes with the next ones.
        private bool KnowsOldArmour(CombatEnemyDefinition enemy, string style)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool known = combat.KnowsOldArmour(enemy, style, cardPatience);
            cardPatience -= watch.Elapsed.TotalMilliseconds;
            areCardsTryingOut |= !known;
            return known;
        }

        private void GoOnWithCards()
        {
            areCardsTryingOut = false;
            foreach (var entry in enemyCards) entry.Attack.text = AttackText(entry.Enemy, selectedCombatSkill);
        }

        // " About 2 wins before you fall."; nothing when that is an hour away or more.
        private static string BeforeFall(double? wins) => wins is not { } count ? "" : count < 1 ? " Less than 1 win before you fall." : $" About {Wins(count)} before you fall.";
        private string BeforeFallNow => BeforeFall(combat.EstimatedSecondsToFall < 3600 ? combat.EstimatedKillsPerHour : null);

        // The style being fought with when a fight is on, otherwise the one chosen on the encounter screen.
        private string ActiveStyleFor(CombatEnemyDefinition enemy) => combat != null && combat.CurrentEnemy == enemy ? combat.ActiveSkillId : selectedCombatSkill;

        private void RefreshEnemyGates()
        {
            foreach (var entry in enemyCards)
            {
                int required = Mathf.Max(entry.Area.RequiredLevel, entry.Enemy.Level);
                bool levelMet = combat != null && combat.CanEnter(required, selectedCombatSkill);
                bool unlocked = levelMet && combat.Gate(entry.Area.Id).Length == 0;
                entry.Fight.SetEnabled(unlocked);
                entry.Map.text = combat?.MapHint(entry.Enemy) ?? "";
                entry.Map.style.display = entry.Map.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                entry.Attack.text = AttackText(entry.Enemy, selectedCombatSkill);
                var (words, good) = MatchupText(entry.Enemy, selectedCombatSkill);
                entry.Matchup.text = words;
                entry.Matchup.EnableInClassList("enemy-card__matchup--good", good > 0);
                entry.Matchup.EnableInClassList("enemy-card__matchup--bad", good < 0);
                // The button itself says what is missing; a line for it only when that is more than a level.
                entry.Fight.text = unlocked ? "Fight" : levelMet ? "Locked" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {required}";
                entry.Gate.text = unlocked || !levelMet ? "" : combat.Gate(entry.Area.Id);
                entry.Gate.style.display = entry.Gate.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void SelectArea(int index)
        {
            if (index < 0 || index >= areas.Count || combat == null) return;
            selectedAreaIndex = index;
            BuildSelectedArea();
            RefreshAreaGates();
        }

        private void BuildSelectedArea()
        {
            if (enemyBrowser == null) return;
            enemyBrowser.scrollOffset = Vector2.zero;
            enemyBrowser.Clear();
            enemyCards.Clear();
            if (areas.Count == 0)
            {
                enemyBrowser.Add(new Label("No combat areas are available yet."));
                return;
            }

            selectedAreaIndex = Mathf.Clamp(selectedAreaIndex, 0, areas.Count - 1);
            var area = areas[selectedAreaIndex];
            var areaHeader = new VisualElement();
            areaHeader.AddToClassList("combat-enemy-browser__header");
            var title = new Label(area.DisplayName);
            title.AddToClassList("combat-region__title");
            var level = areaLevelLabel = new Label(AreaLevelText(area));
            level.AddToClassList("combat-region__level");
            areaHeader.Add(title);
            areaHeader.Add(level);
            enemyBrowser.Add(areaHeader);
            var description = new Label(area.Description);
            description.AddToClassList("combat-region__description");
            enemyBrowser.Add(description);

            var enemyGrid = new VisualElement();
            enemyGrid.AddToClassList("enemy-grid");
            foreach (var enemy in area.Enemies)
            {
                if (enemy == null) continue;
                var entry = CreateEnemyCard(area, enemy);
                entry.Fight.AddToClassList("enemy-card__fight");
                entry.Gate.AddToClassList("enemy-card__gate");
                entry.Root.AddToClassList("enemy-card--featured");
                enemyGrid.Add(entry.Root);
                enemyCards.Add(entry);
            }
            enemyBrowser.Add(enemyGrid);
            RefreshEnemyGates();
        }

        private void RefreshAreaGates()
        {
            for (int i = 0; i < areaChoices.Count && i < areas.Count; i++)
            {
                bool unlocked = combat != null && combat.CanEnter(areas[i].RequiredLevel, selectedCombatSkill) && combat.Gate(areas[i].Id).Length == 0;
                areaChoices[i].text = AreaChoiceText(areas[i]);
                areaChoices[i].SetEnabled(unlocked);
                areaChoices[i].EnableInClassList("combat-area-choice--selected", i == selectedAreaIndex);
                areaChoices[i].EnableInClassList("combat-area-choice--locked", !unlocked);
            }
            if (areaLevelLabel != null && selectedAreaIndex < areas.Count) areaLevelLabel.text = AreaLevelText(areas[selectedAreaIndex]);
            RefreshEnemyGates();
        }

        private string AreaLevelText(CombatAreaDefinition area) => $"{CombatManager.StyleName(selectedCombatSkill)} level {area.RequiredLevel} and up";
        private string AreaChoiceText(CombatAreaDefinition area)
        {
            bool unlocked = combat != null && combat.CanEnter(area.RequiredLevel, selectedCombatSkill) && combat.Gate(area.Id).Length == 0;
            if (unlocked) return $"{area.DisplayName}\n<color=#9ed788>Level {area.RequiredLevel} and up</color>";
            // Only what is still missing, so a met level is not read as a lock.
            bool levelMet = combat != null && combat.CanEnter(area.RequiredLevel, selectedCombatSkill);
            string gate = combat?.Gate(area.Id) ?? "";
            string level = levelMet ? "" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {area.RequiredLevel}";
            return $"{area.DisplayName}\n<color=#ff9186>{level}{(level.Length > 0 && gate.Length > 0 ? "\n" : "")}{gate}</color>";
        }

        /// <summary>Weak and strong sides of an enemy, told for the way the player fights: above 0 they hit harder, below 0 weaker.</summary>
        private static (string text, int good) MatchupText(CombatEnemyDefinition enemy, string style)
        {
            string name = CombatManager.StyleName(style);
            if (string.Equals(enemy.Weakness.ToString(), style, System.StringComparison.OrdinalIgnoreCase)) return ($"Weak to {name}: your hits do more", 1);
            string weak = enemy.Weakness == CombatDamageType.Neutral ? "" : $"  ·  weak to {enemy.Weakness}";
            if (string.Equals(enemy.Resistance.ToString(), style, System.StringComparison.OrdinalIgnoreCase)) return ($"Resists {name}: your hits do less{weak}", -1);
            return (weak.Length > 0 ? $"Weak to {enemy.Weakness}" + (enemy.Resistance == CombatDamageType.Neutral ? "" : $"  ·  resists {enemy.Resistance}") : "", 0);
        }
    }
}
