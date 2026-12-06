using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Builds the combat grounds and multi-wave dungeon views without touching Camp.</summary>
    public sealed class CombatPanel
    {
        private readonly VisualElement combatTabs;
        private readonly Button combatTabButton;
        private readonly Button dungeonTabButton;
        private readonly VisualElement combatView;
        private readonly VisualElement dungeonView;
        private readonly VisualElement chestModal;
        private readonly VisualElement chestRewards;
        private readonly Label chestTitle;
        private readonly Label chestDescription;
        private readonly Button chestOpen;
        private CombatManager combat;
        private SkillDatabase database;
        private DropdownField combatStyle;
        private DropdownField dungeonStyle;
        private readonly List<BattleCard> battles = new();
        private readonly List<CombatEnemyDefinition> enemies = new();
        private readonly List<CombatAreaDefinition> areas = new();
        private bool previousChestReady;
        private int previousEnemyHealth = -1;
        private CombatEnemyDefinition previousEnemy;
        private float hitPulse;

        private sealed class BattleCard
        {
            public VisualElement Root;
            public Image Portrait;
            public Label Name;
            public Label Detail;
            public Label Message;
            public VisualElement EnemyFill;
            public VisualElement PlayerFill;
            public Label EnemyHealth;
            public Label PlayerHealth;
            public Button Stop;
        }

        public CombatPanel(VisualElement combatTabs, Button combatTabButton, Button dungeonTabButton,
            VisualElement combatView, VisualElement dungeonView, VisualElement chestModal)
        {
            this.combatTabs = combatTabs;
            this.combatTabButton = combatTabButton;
            this.dungeonTabButton = dungeonTabButton;
            this.combatView = combatView;
            this.dungeonView = dungeonView;
            this.chestModal = chestModal;
            chestRewards = chestModal?.Q("dungeon-chest-rewards");
            chestTitle = chestModal?.Q<Label>("dungeon-chest-title");
            chestDescription = chestModal?.Q<Label>("dungeon-chest-description");
            chestOpen = chestModal?.Q<Button>("dungeon-chest-open");
            this.combatTabs.style.display = DisplayStyle.None;
            this.combatView.style.display = DisplayStyle.None;
            this.dungeonView.style.display = DisplayStyle.None;
            this.chestModal.style.display = DisplayStyle.None;
            this.combatTabButton.clicked += ShowCombat;
            this.dungeonTabButton.clicked += ShowDungeons;
            chestOpen.clicked += OpenChest;
            chestModal.Q<Button>("dungeon-chest-close").clicked += CloseChest;
        }

        public void Bind(CombatManager manager, SkillDatabase skillDatabase)
        {
            if (combat != null) combat.Changed -= RefreshState;
            combat = manager;
            database = skillDatabase;
            if (combat != null) combat.Changed += RefreshState;
            BuildCombatView();
            BuildDungeonView();
            RefreshState();
        }

        public void Unbind()
        {
            if (combat != null) combat.Changed -= RefreshState;
            combat = null;
            previousChestReady = false;
            chestModal.style.display = DisplayStyle.None;
        }

        public void Hide()
        {
            combatTabs.style.display = DisplayStyle.None;
            combatView.style.display = DisplayStyle.None;
            dungeonView.style.display = DisplayStyle.None;
            chestModal.style.display = DisplayStyle.None;
        }

        public void ShowCombat()
        {
            combatTabs.style.display = DisplayStyle.Flex;
            combatView.style.display = DisplayStyle.Flex;
            dungeonView.style.display = DisplayStyle.None;
            combatTabButton.EnableInClassList("combat-panel-tab--active", true);
            dungeonTabButton.EnableInClassList("combat-panel-tab--active", false);
            RefreshState();
        }

        public void ShowDungeons()
        {
            combatTabs.style.display = DisplayStyle.Flex;
            combatView.style.display = DisplayStyle.None;
            dungeonView.style.display = DisplayStyle.Flex;
            combatTabButton.EnableInClassList("combat-panel-tab--active", false);
            dungeonTabButton.EnableInClassList("combat-panel-tab--active", true);
            RefreshState();
            if (combat?.DungeonChestReady == true && combat.ChestOpened == false)
                chestModal.style.display = DisplayStyle.Flex;
        }

        public void ShowForSkill(string skillId)
        {
            int styleIndex = skillId == "ranged" ? 1 : skillId == "magic" ? 2 : 0;
            if (combatStyle != null) combatStyle.index = styleIndex;
            if (dungeonStyle != null) dungeonStyle.index = styleIndex;
            ShowCombat();
        }

        public void UpdateAnimation(float time, float deltaTime)
        {
            if (hitPulse > 0) hitPulse = Mathf.Max(0, hitPulse - deltaTime);
            // Called every frame: only move the portraits while one is on screen, so the panel
            // isn't repainted on every other screen of the game.
            bool shown = combat?.CurrentEnemy != null && combatTabs.style.display == DisplayStyle.Flex;
            if (!shown) return;
            float breath = (Mathf.Sin(time * 2.7f) + 1f) * .5f;
            float hit = hitPulse > 0 ? hitPulse * 1.6f : 0;
            foreach (var battle in battles)
                if (battle.Portrait != null)
                    battle.Portrait.style.scale = new Scale(new Vector2(1f + breath * .026f + hit * .035f, 1f + breath * .026f - hit * .06f));
        }

        private void BuildCombatView()
        {
            battles.Clear();
            areas.Clear();
            enemies.Clear();
            previousEnemy = null;
            previousEnemyHealth = -1;
            combatView.Clear();
            if (database.CombatBackdrop != null) combatView.style.backgroundImage = new StyleBackground(database.CombatBackdrop);
            var head = Header("COMBAT GROUNDS", "Choose a region, study each creature's armor and ward, then exploit its weakness.");
            combatStyle = MakeStylePicker();
            head.Add(combatStyle);
            combatView.Add(head);
            AddBattleCard(combatView, "combat");
            var selectionHint = new Label("ENCOUNTERS · Enemy drops enter your bank automatically");
            selectionHint.AddToClassList("encounter-kicker");
            combatView.Add(selectionHint);

            foreach (var area in database.CombatAreas)
            {
                if (area == null) continue;
                areas.Add(area);
                var region = new VisualElement();
                region.AddToClassList("combat-region");
                var regionHead = new VisualElement();
                regionHead.AddToClassList("combat-region__header");
                var title = new Label(area.DisplayName);
                title.AddToClassList("combat-region__title");
                var level = new Label($"COMBAT LV {area.RequiredLevel}+ ");
                level.AddToClassList("combat-region__level");
                regionHead.Add(title);
                regionHead.Add(level);
                region.Add(regionHead);
                var description = new Label(area.Description);
                description.AddToClassList("combat-region__description");
                region.Add(description);
                var row = new VisualElement();
                row.AddToClassList("enemy-grid");
                foreach (var enemy in area.Enemies)
                {
                    if (enemy == null) continue;
                    enemies.Add(enemy);
                    row.Add(CreateEnemyCard(enemy, () => combat.StartAreaCombat(area, enemy, SelectedStyle(combatStyle))));
                }
                region.Add(row);
                combatView.Add(region);
            }
        }

        private void BuildDungeonView()
        {
            dungeonView.Clear();
            if (database.DungeonBackdrop != null) dungeonView.style.backgroundImage = new StyleBackground(database.DungeonBackdrop);
            var head = Header("DUNGEON DESCENT", "Clear every wave to reveal a sealed cache. The cache rolls its rewards only when opened.");
            dungeonStyle = MakeStylePicker();
            head.Add(dungeonStyle);
            dungeonView.Add(head);
            AddBattleCard(dungeonView, "dungeon");

            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                var card = new VisualElement();
                card.AddToClassList("dungeon-card");
                var top = new VisualElement();
                top.AddToClassList("dungeon-card__header");
                var title = new Label(dungeon.DisplayName);
                title.AddToClassList("dungeon-card__title");
                var level = new Label($"RECOMMENDED COMBAT LV {dungeon.RecommendedLevel}");
                level.AddToClassList("combat-region__level");
                top.Add(title);
                top.Add(level);
                card.Add(top);
                var description = new Label(dungeon.Description);
                description.AddToClassList("combat-region__description");
                card.Add(description);
                var waveList = new VisualElement();
                waveList.AddToClassList("dungeon-waves");
                int waveIndex = 0;
                foreach (var wave in dungeon.Waves)
                {
                    waveIndex++;
                    var waveRow = new VisualElement();
                    waveRow.AddToClassList("dungeon-wave");
                    var image = new Image { image = wave?.Enemy?.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    image.AddToClassList("dungeon-wave__icon");
                    var waveText = new VisualElement();
                    var waveName = new Label($"WAVE {waveIndex}  ·  {wave?.Count ?? 0} × {wave?.Enemy?.DisplayName ?? "Unknown"}");
                    waveName.AddToClassList("dungeon-wave__name");
                    var waveInfo = new Label(wave?.Enemy == null ? "" : $"Lv {wave.Enemy.Level} · {wave.Enemy.MaximumHealth} HP · weak to {DamageLabel(wave.Enemy.Weakness)}");
                    waveInfo.AddToClassList("dungeon-wave__info");
                    waveText.Add(waveName);
                    waveText.Add(waveInfo);
                    waveRow.Add(image);
                    waveRow.Add(waveText);
                    waveList.Add(waveRow);
                }
                card.Add(waveList);
                var chestPreview = new VisualElement();
                chestPreview.AddToClassList("dungeon-preview");
                var chestHeading = new Label("SEALED CHEST · POSSIBLE REWARDS");
                chestHeading.AddToClassList("encounter-kicker");
                chestPreview.Add(chestHeading);
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item != null) chestPreview.Add(CreateDropChip(drop));
                card.Add(chestPreview);
                var start = new Button(() => combat.StartDungeon(dungeon, SelectedStyle(dungeonStyle))) { text = "Enter Dungeon" };
                start.AddToClassList("button");
                start.AddToClassList("button--primary");
                start.AddToClassList("dungeon-start");
                card.Add(start);
                dungeonView.Add(card);
            }
        }

        private VisualElement CreateEnemyCard(CombatEnemyDefinition enemy, System.Action fight)
        {
            var card = new VisualElement();
            card.AddToClassList("enemy-card");
            var portraitFrame = new VisualElement();
            portraitFrame.AddToClassList("enemy-card__portrait-frame");
            var portrait = new Image { image = enemy.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("enemy-card__portrait");
            portraitFrame.Add(portrait);
            var title = new Label(enemy.DisplayName);
            title.AddToClassList("enemy-card__title");
            if (enemy.IsBoss) title.AddToClassList("enemy-card__title--boss");
            var identity = new Label($"LEVEL {enemy.Level}  ·  {enemy.MaximumHealth} HP");
            identity.AddToClassList("enemy-card__identity");
            var defence = new Label($"ARMOUR {enemy.Armour}  ·  MAGIC WARD {enemy.MagicWard}");
            defence.AddToClassList("enemy-card__stats");
            var attack = new Label($"ATTACK {DamageLabel(enemy.AttackType)}  ·  {enemy.AttackDamage} power");
            attack.AddToClassList("enemy-card__stats");
            var matchup = new Label($"WEAK TO  {DamageLabel(enemy.Weakness)}     RESISTS  {DamageLabel(enemy.Resistance)}");
            matchup.AddToClassList("enemy-card__matchup");
            var drops = new VisualElement();
            drops.AddToClassList("enemy-card__drops");
            foreach (var drop in enemy.Drops)
                if (drop?.Item != null) drops.Add(CreateDropChip(drop));
            var button = new Button(fight) { text = "Fight" };
            button.AddToClassList("button");
            button.AddToClassList("button--primary");
            button.AddToClassList("enemy-card__fight");
            card.Add(portraitFrame);
            card.Add(title);
            card.Add(identity);
            card.Add(defence);
            card.Add(attack);
            card.Add(matchup);
            card.Add(drops);
            card.Add(button);
            return card;
        }

        private void AddBattleCard(VisualElement parent, string kind)
        {
            var root = new VisualElement();
            root.AddToClassList("battle-card");
            var portrait = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            portrait.AddToClassList("battle-card__portrait");
            var content = new VisualElement();
            content.AddToClassList("battle-card__content");
            var name = new Label("Choose an encounter");
            name.AddToClassList("battle-card__title");
            var detail = new Label("Enemy status appears here when combat starts.");
            detail.AddToClassList("battle-card__detail");
            var enemyHealth = new Label("Enemy 0 / 0");
            enemyHealth.AddToClassList("battle-card__health-label");
            var enemyBar = MakeBar("battle-card__enemy-bar", "battle-card__enemy-fill", out var enemyFill);
            var playerHealth = new Label("Vitality 0 / 0");
            playerHealth.AddToClassList("battle-card__health-label");
            var playerBar = MakeBar("battle-card__player-bar", "battle-card__player-fill", out var playerFill);
            var message = new Label("Choose an area and enemy to begin.");
            message.AddToClassList("battle-card__message");
            var stop = new Button(() => combat?.Stop()) { text = "Pause" };
            stop.AddToClassList("button");
            stop.AddToClassList("battle-card__stop");
            content.Add(name);
            content.Add(detail);
            content.Add(enemyHealth);
            content.Add(enemyBar);
            content.Add(playerHealth);
            content.Add(playerBar);
            content.Add(message);
            content.Add(stop);
            root.Add(portrait);
            root.Add(content);
            parent.Add(root);
            battles.Add(new BattleCard { Root = root, Portrait = portrait, Name = name, Detail = detail, Message = message,
                EnemyHealth = enemyHealth, PlayerHealth = playerHealth, EnemyFill = enemyFill, PlayerFill = playerFill, Stop = stop });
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
            return chip;
        }

        private VisualElement Header(string title, string description)
        {
            var header = new VisualElement();
            header.AddToClassList("encounter-header");
            var heading = new Label(title);
            heading.AddToClassList("encounter-header__title");
            var body = new Label(description);
            body.AddToClassList("encounter-header__description");
            header.Add(heading);
            header.Add(body);
            return header;
        }

        private DropdownField MakeStylePicker()
        {
            var field = new DropdownField();
            field.AddToClassList("combat-style");
            field.label = "Fighting style";
            field.choices = new List<string> { "Melee", "Ranged", "Magic" };
            field.index = 0;
            return field;
        }

        private static VisualElement MakeBar(string rootClass, string fillClass, out VisualElement fill)
        {
            var bar = new VisualElement();
            bar.AddToClassList(rootClass);
            fill = new VisualElement();
            fill.AddToClassList(fillClass);
            bar.Add(fill);
            return bar;
        }

        private static string SelectedStyle(DropdownField field) => field?.index == 1 ? "ranged" : field?.index == 2 ? "magic" : "melee";
        private static string DamageLabel(CombatDamageType type) => type == CombatDamageType.Neutral ? "NONE" : type.ToString().ToUpperInvariant();

        private void RefreshState()
        {
            if (combat == null) return;
            if (combat.CurrentEnemy != previousEnemy || (previousEnemyHealth >= 0 && combat.EnemyHealth < previousEnemyHealth)) hitPulse = .34f;
            previousEnemy = combat.CurrentEnemy;
            previousEnemyHealth = combat.EnemyHealth;
            foreach (var battle in battles)
            {
                bool present = combat.CurrentEnemy != null;
                battle.Root.style.display = present ? DisplayStyle.Flex : DisplayStyle.None;
                var icon = combat.CurrentEnemy?.Icon;
                if (battle.Portrait.image != icon) battle.Portrait.image = icon;
                battle.Name.text = combat.CurrentEnemy == null ? "" : $"{combat.CurrentEnemy.DisplayName}  ·  Lv {combat.CurrentEnemy.Level}";
                bool dungeon = combat.DungeonWaveCount > 0;
                battle.Detail.text = combat.CurrentEnemy == null ? "" : dungeon
                    ? $"{combat.ActiveLocationName}  ·  Wave {combat.DungeonWave}/{combat.DungeonWaveCount}  ·  {combat.EnemiesLeftInWave} enemy/enemies left"
                    : $"{combat.ActiveLocationName}  ·  {DamageLabel(combat.CurrentEnemy.AttackType)} attack  ·  armour {combat.CurrentEnemy.Armour} / ward {combat.CurrentEnemy.MagicWard}";
                battle.EnemyHealth.text = combat.CurrentEnemy == null ? "" : $"Enemy {Mathf.Max(0, combat.EnemyHealth)} / {combat.EnemyMaximumHealth} HP";
                battle.PlayerHealth.text = $"Vitality {combat.PlayerHealth} / {combat.PlayerMaximumHealth}";
                battle.EnemyFill.style.width = Length.Percent(combat.EnemyMaximumHealth <= 0 ? 0 : 100f * Mathf.Clamp01(combat.EnemyHealth / (float)combat.EnemyMaximumHealth));
                battle.PlayerFill.style.width = Length.Percent(combat.PlayerMaximumHealth <= 0 ? 0 : 100f * Mathf.Clamp01(combat.PlayerHealth / (float)combat.PlayerMaximumHealth));
                battle.Message.text = combat.LastMessage;
                battle.Stop.text = combat.IsActive ? "Pause" : "Fight";
                battle.Stop.SetEnabled(combat.IsActive);
            }
            if (combat.DungeonChestReady && !previousChestReady)
            {
                chestModal.style.display = DisplayStyle.Flex;
                chestTitle.text = "Hobgoblin Camp · Reward Cache";
            }
            previousChestReady = combat.DungeonChestReady;
            RefreshChest();
        }

        private void RefreshChest()
        {
            if (combat == null || chestRewards == null) return;
            if (!combat.DungeonChestReady && !combat.ChestOpened) return;
            bool revealed = combat.ChestRewards.Count > 0;
            chestRewards.Clear();
            if (revealed)
            {
                foreach (var reward in combat.ChestRewards)
                {
                    if (reward.item == null) continue;
                    var row = new VisualElement();
                    row.AddToClassList("chest-reward");
                    var icon = new Image { image = reward.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("chest-reward__icon");
                    var name = new Label($"{reward.item.DisplayName}  × {reward.quantity}");
                    name.AddToClassList("chest-reward__name");
                    row.Add(icon);
                    row.Add(name);
                    chestRewards.Add(row);
                }
            }
            else
            {
                var dungeon = database.Dungeons.FirstOrDefault(d => d != null && d.Id == "hobgoblin_camp");
                if (dungeon != null)
                    foreach (var drop in dungeon.ChestDrops)
                        if (drop?.Item != null) chestRewards.Add(CreateDropChip(drop));
            }
            chestDescription.text = combat.ChestOpened
                ? "Chest opened. Rewards were added to your bank."
                : revealed ? $"{combat.LastMessage}\nThe rolled contents are shown above."
                : "The final wave is defeated. Open the chest to roll its possible loot.";
            chestOpen.text = combat.ChestOpened ? "Rewards collected" : revealed ? "Collect rewards" : "Open chest";
            chestOpen.SetEnabled(!combat.ChestOpened);
        }

        private void OpenChest()
        {
            if (combat == null) return;
            combat.TryOpenDungeonChest();
        }

        private void CloseChest()
        {
            if (combat?.ChestOpened == true) combat.CloseDungeonChest();
            chestModal.style.display = DisplayStyle.None;
        }
    }
}
