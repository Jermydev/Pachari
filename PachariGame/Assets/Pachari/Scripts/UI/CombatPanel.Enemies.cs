using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// The enemies of one place with one word on how safe each is, all about the chosen one, and one button to fight it. On the computer they stand side by
    /// side on a ledge, and the chosen one large below them; on a phone they are a list with a card beside it.
    /// </summary>
    public sealed partial class CombatPanel
    {
        private sealed class EnemyRow
        {
            public Button Root;
            public CombatEnemyDefinition Enemy;
            public Label Safety;
        }

        private readonly List<EnemyRow> enemyRows = new();
        private CombatEnemyDefinition chosenEnemy;
        private Label placeName, placeLevel, placeText;
        private ScrollView enemyList, enemyDetails;
        private VisualElement enemyCard, enemyStand, enemyGo;
        private Image placeMap, cardPicture;
        private Label cardFacts;
        private Button cardBest;
        private SupplyText cardOutlook;
        private Label cardAttack, cardMatchup, cardMap, cardGate;
        private Button fightButton;
        private double cardPatience; // milliseconds left in this picture
        private bool areCardsTryingOut;

        private CombatAreaDefinition ShownArea => areas.Count > 0 ? areas[Mathf.Clamp(selectedAreaIndex, 0, areas.Count - 1)] : null;

        private void BuildEnemies()
        {
            var head = Box("enemies__head");
            head.Add(placeMap = new Image { pickingMode = PickingMode.Ignore });
            placeMap.AddToClassList("enemies__map");
            placeMap.Add(Pin());
            head.Add(BackToPlaces("enemies-back"));
            head.Add(placeName = Text("", "combat-region__title"));
            head.Add(placeLevel = Text("", "combat-region__level"));
            head.Add(placeText = Text("", "combat-region__description"));
            enemiesView.Add(head);
            var body = Box("enemies__body");
            body.Add(enemyList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            enemyList.AddToClassList("enemies__list");
            body.Add(enemyCard = Box("enemy-card", "enemy-card--chosen"));
            enemyCard.Add(enemyStand = Box("enemy-card__stand"));
            var side = Box("enemy-card__side");
            enemyCard.Add(side);
            side.Add(enemyDetails = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            enemyDetails.AddToClassList("enemy-card__details");
            fightButton = new Button(StartChosen) { name = "enemy-fight" };
            foreach (string look in new[] { "button", "button--primary", "enemy-card__fight" }) fightButton.AddToClassList(look);
            side.Add(enemyGo = Box("enemy-card__go", PadNavigator.FootClass));
            enemyGo.Add(fightButton);
            SoftShade.Behind(body);
            enemiesView.Add(body);
            BuildRows();
        }

        private Button BackToPlaces(string name)
        {
            var back = new Button(ShowCombat) { text = "All places", name = name };
            foreach (string look in new[] { "button", "word-button", "back-to-places" }) back.AddToClassList(look);
            return back;
        }

        private void NameTheWayBack(bool phone)
        {
            foreach (var view in new[] { combatView, dungeonView })
                if (view.Q<Button>(className: "back-to-places") is { } back) back.text = phone ? "<  All places" : "All places";
        }

        private void LayGround(string place)
        {
            if (OnPhone()) place = null;
            Grounds.Lay(enemyList, place, 66f, 150f, fromBottom: false);
            Grounds.Lay(enemyStand, place, 86f, 62f, fromBottom: true, forOne: true);
            enemyList.verticalScrollerVisibility = place == null ? ScrollerVisibility.Auto : ScrollerVisibility.Hidden; // side by side, they never need it
        }

        // The rows of the place that is open.
        private void BuildRows()
        {
            enemyList.Clear();
            enemyRows.Clear();
            enemyList.scrollOffset = Vector2.zero;
            if (ShownArea is not { } area) return;
            placeName.text = area.DisplayName;
            PlacePictures.Show(placeMap, area.Id);
            LayGround(area.Id);
            placeText.text = area.Description;
            foreach (var enemy in area.Enemies)
            {
                if (enemy == null) continue;
                var row = new Button { name = "enemy-row-" + enemy.Id };
                row.AddToClassList("enemy-row");
                row.RegisterCallback<ClickEvent>(e => { ChooseEnemy(enemy); if (e.clickCount == 2) StartChosen(); });
                row.RegisterCallback<NavigationSubmitEvent>(_ => ChooseEnemy(enemy));
                var picture = new Image { image = enemy.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                picture.AddToClassList("enemy-row__picture");
                Grounds.Stand(picture, OnPhone() ? null : enemy.Id);
                var words = Box("enemy-row__words");
                words.pickingMode = PickingMode.Ignore;
                var name = Text(enemy.DisplayName, "enemy-row__name");
                name.EnableInClassList("enemy-row__name--boss", enemy.IsBoss);
                words.Add(name);
                words.Add(Text($"Level {enemy.Level}", "enemy-row__level"));
                var safety = Text("", "enemy-row__safety");
                row.Add(picture);
                row.Add(words);
                row.Add(safety);
                enemyList.Add(row);
                enemyRows.Add(new EnemyRow { Root = row, Enemy = enemy, Safety = safety });
            }
            if (enemyRows.All(r => r.Enemy != chosenEnemy)) chosenEnemy = EnemyThatFits();
            BuildCard();
        }

        /// <summary>The one fought last here, or else the first of the place.</summary>
        private CombatEnemyDefinition EnemyThatFits() =>
            enemyRows.FirstOrDefault(r => r.Enemy == combat?.LastFight.enemy)?.Enemy ?? enemyRows.FirstOrDefault()?.Enemy;

        private void ChooseEnemy(CombatEnemyDefinition enemy)
        {
            if (enemy == null || chosenEnemy == enemy) return;
            chosenEnemy = enemy;
            BuildCard();
            RefreshEnemies();
        }

        // With a double click on a place the second click lands on what comes up under the mouse, and that can be the button to fight.
        private const float SecondClick = .3f;
        private float secondClickUntil;

        private void StartChosen()
        {
            if (Time.realtimeSinceStartup < secondClickUntil) return;
            if (combat != null && chosenEnemy != null && ShownArea is { } area && combat.StartAreaCombat(area, chosenEnemy, selectedCombatSkill)) HideEncounters();
            else ShowStartProblem();
        }

        // All that never changes about the chosen enemy; the rest comes with RefreshEnemies.
        private void BuildCard()
        {
            enemyDetails.Clear();
            enemyDetails.scrollOffset = Vector2.zero;
            cardPicture?.RemoveFromHierarchy();
            cardBest?.RemoveFromHierarchy();
            SetDisplay(enemyCard, chosenEnemy != null);
            if (chosenEnemy is not { } enemy) return;
            cardPicture = new Image { image = enemy.Picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            cardPicture.AddToClassList("enemy-card__portrait");
            Grounds.Stand(cardPicture, OnPhone() ? null : enemy.Id);
            var title = Text(enemy.DisplayName, "enemy-card__title");
            title.EnableInClassList("enemy-card__title--boss", enemy.IsBoss);
            var head = Box("enemy-card__head"); // on the computer what lasts how long stands beside the name
            enemyDetails.Add(head);
            head.Add(title);
            enemyDetails.Add(Text($"Level {enemy.Level}", "enemy-card__identity"));
            (OnPhone() ? enemyDetails : head).Add(cardOutlook = new SupplyText("enemy-card__outlook"));
            enemyDetails.Add(cardAttack = Text("", "enemy-card__stats", "enemy-card__attack"));
            AddWeakSpots(enemy);
            enemyDetails.Add(cardFacts = Text($"{enemy.MaximumHealth:N0} health, {enemy.Armour} armor, {enemy.MagicWard} magic ward{(enemy.Spot.CanBeMissed ? $", dodges {enemy.Spot.Dodge}%" : "")}", "enemy-card__stats"));
            cardFacts.AddToClassList("enemy-card__facts");
            enemyDetails.Add(cardMap = Text("", "dungeon-map-hint"));
            enemyDetails.Add(cardGate = Text("", "enemy-card__gate"));
            var drops = Box("enemy-card__drops");
            foreach (var drop in enemy.Drops)
                if (drop?.Item != null) drops.Add(CreateDropChip(drop));
            if (drops.childCount > 0) enemyDetails.Add(Text("Can drop", "enemy-card__leaves"));
            enemyDetails.Add(drops);
            PlaceCard();
        }

        /// <summary>On the computer the chosen enemy stands beside its words and "Take my best" beside "Fight". On a phone all of it is one list.</summary>
        private void PlaceCard()
        {
            if (cardPicture == null) return;
            bool phone = OnPhone();
            if ((cardPicture.parent == enemyStand) != phone && cardPicture.parent != null) return;
            if (phone) enemyDetails.Insert(0, cardPicture); else enemyStand.Add(cardPicture);
            if (phone) enemyDetails.Insert(enemyDetails.IndexOf(cardTaken), cardBest); else enemyGo.Insert(0, cardBest);
        }

        private void RefreshEnemies()
        {
            if (combat == null || ShownArea is not { } area) return;
            placeLevel.text = $"{CombatManager.StyleName(selectedCombatSkill)} level {area.RequiredLevel} and up";
            string gate = combat.Gate(area.Id);
            foreach (var row in enemyRows)
            {
                row.Root.EnableInClassList("enemy-row--selected", row.Enemy == chosenEnemy);
                row.Root.EnableInClassList("enemy-row--locked", !IsLevelMet(area, row.Enemy) || gate.Length > 0);
            }
            if (chosenEnemy is { } enemy)
            {
                bool levelMet = IsLevelMet(area, enemy), unlocked = levelMet && gate.Length == 0;
                fightButton.SetEnabled(unlocked);
                // The button itself says what is missing; a line for it only when that is more than a level.
                fightButton.text = unlocked ? "Fight" : levelMet ? "Closed" : $"{GateWord} {CombatManager.StyleName(selectedCombatSkill)} level {LevelFor(area, enemy)}";
                cardGate.text = unlocked || !levelMet ? "" : gate;
                SetDisplay(cardGate, cardGate.text.Length > 0);
                cardMap.text = combat.MapHint(enemy) ?? "";
                SetDisplay(cardMap, cardMap.text.Length > 0);
                string with = DamageWords.Of(enemy.AttackType);
                cardAttack.text = $"Hits you for {combat.IncomingDamageFrom(enemy, selectedCombatSkill)}{(with.Length > 0 ? $" with {with}" : "")}.";
                RefreshWeakSpots(enemy);
            }
            RefreshSafety();
        }

        private static int LevelFor(CombatAreaDefinition area, CombatEnemyDefinition enemy) => Mathf.Max(area.RequiredLevel, enemy.Level);
        private bool IsLevelMet(CombatAreaDefinition area, CombatEnemyDefinition enemy) => combat.CanEnter(LevelFor(area, enemy), selectedCombatSkill);

        // How safe each is can take a moment to work out. All of a picture share the time, the chosen one first; the rest comes with the next pictures.
        private void RefreshSafety()
        {
            areCardsTryingOut = false;
            if (chosenEnemy != null && cardOutlook != null)
            {
                var outlook = Outlook(chosenEnemy);
                cardOutlook.Show(outlook?.text ?? CombatManager.TryingOutText, outlook?.supplies, combat, selectedCombatSkill);
                foreach (var word in SafetyWords) cardOutlook.EnableInClassList("safety--" + word.look, outlook?.word == word.safety);
            }
            foreach (var row in enemyRows)
            {
                var outlook = Outlook(row.Enemy);
                // Below its level the fight cannot be started, so that is what the row says; how safe it would be stands on the card.
                bool levelMet = ShownArea is not { } area || IsLevelMet(area, row.Enemy);
                row.Safety.text = !levelMet ? OnPhone() ? $"Needs level {LevelFor(ShownArea, row.Enemy)}" : $"Requires {CombatManager.StyleName(selectedCombatSkill)} level {LevelFor(ShownArea, row.Enemy)}" : outlook is { } known ? SafetyWords[(int)known.word].text : "...";
                foreach (var word in SafetyWords) row.Safety.EnableInClassList("safety--" + word.look, levelMet && outlook?.word == word.safety);
            }
        }

        private static readonly (FightSafety safety, string text, string look)[] SafetyWords =
            { (FightSafety.Calm, "Calm", "calm"), (FightSafety.Careful, "Careful", "careful"), (FightSafety.Dangerous, "Dangerous", "dangerous") };

        private (FightSafety word, string text, IReadOnlyList<Supply> supplies)? Outlook(CombatEnemyDefinition enemy)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var outlook = combat.OutlookSoon(enemy, selectedCombatSkill, System.Math.Max(0, cardPatience));
            cardPatience -= watch.Elapsed.TotalMilliseconds;
            areCardsTryingOut |= outlook == null;
            return outlook;
        }

        private VisualElement CreateDropChip(CombatDropDefinition drop, bool withoutName = false)
        {
            var chip = new VisualElement();
            chip.AddToClassList("drop-chip");
            if (withoutName)
            {
                // Only the picture is shown: the name comes under the mouse, and with a controller when it is reached.
                chip.tooltip = drop.Item.DisplayName;
                chip.focusable = true;
                chip.RegisterCallback<NavigationSubmitEvent>(_ => ItemClicked?.Invoke(drop.Item));
            }
            var icon = new Image { image = drop.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("drop-chip__icon");
            GearPicture.ShowSmall(icon, drop.Item.Icon);
            var text = new Label(drop.Item.DisplayName);
            text.AddToClassList("drop-chip__text");
            var chance = new Label($"{drop.ChancePercent}%");
            chance.AddToClassList("drop-chip__chance");
            chip.Add(icon);
            chip.Add(text);
            chip.Add(chance);
            ItemHover.Mark(chip, () => drop.Item);
            chip.AddToClassList(UiFeel.ItemLinkClass);
            chip.RegisterCallback<ClickEvent>(_ => ItemClicked?.Invoke(drop.Item));
            return chip;
        }

        private static string DamageLabel(CombatDamageType type) => DamageWords.Of(type) is { Length: > 0 } word ? word.ToUpperInvariant() : "NONE";

        /// <summary>
        /// What a blow from this enemy really takes off this player, going by the same rules the fight uses
        /// (level gap, armour, shield, stance), not the enemy's raw attack number.
        /// </summary>
        private string AttackStatText(CombatEnemyDefinition enemy) =>
            combat == null ? DamageWords.Of(enemy.AttackType) : $"{combat.IncomingDamageFrom(enemy, ActiveStyleFor(enemy))}{(DamageWords.Of(enemy.AttackType) is { Length: > 0 } word ? $" with {word.ToLowerInvariant()}" : "")}";


        // The style being fought with when a fight is on, otherwise the one chosen on the page.
        private string ActiveStyleFor(CombatEnemyDefinition enemy) => combat != null && combat.CurrentEnemy == enemy ? combat.ActiveSkillId : selectedCombatSkill;
    }
}
