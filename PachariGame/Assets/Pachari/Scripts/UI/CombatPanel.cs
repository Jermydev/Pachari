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
    public sealed partial class CombatPanel
    {
        private readonly VisualElement combatStage;
        private readonly VisualElement skillDetail;
        private readonly VisualElement skillForecast;
        private readonly VisualElement combatEquipmentSlots;
        private readonly Label combatEquipmentHeading;
        private readonly VisualElement enemyStatRows;
        private readonly VisualElement enemyDropRows;
        private readonly Image playerPortrait;
        private readonly Image enemyPortrait;
        private readonly Label playerName;
        private readonly Label playerHealth;
        private readonly VisualElement playerHealthFill;
        private readonly VisualElement potionThreshold;
        private readonly Label potionCaption;
        private readonly Label enemyName;
        private readonly Label enemyHealth;
        private readonly VisualElement enemyHealthFill;
        private readonly Label stageLocation;
        private readonly Label stageMessage;
        // The pace estimate under the message: defeats and XP an hour, and how long the player would last.
        private readonly Label stagePace;
        private readonly Label stageBlock;
        private readonly Button stanceButton;
        private readonly Label stageRespawn;
        private readonly Label enemyEmptyHint;
        private readonly Button stagePause;
        private readonly VisualElement encounterModal;
        private readonly VisualElement equipmentModal;
        private readonly ScrollView equipmentPickerItems;
        private readonly Label equipmentPickerTitle;
        private readonly Label equipmentPickerCaption;
        private readonly Button encounterOpenButton;
        private readonly Button encounterCloseButton;
        private readonly Button equipmentCloseButton;
        private readonly VisualElement combatTabs;
        private readonly Button combatTabButton;
        private readonly Button dungeonTabButton;
        private readonly VisualElement combatView;
        private readonly VisualElement dungeonView;
        private readonly List<Button> dungeonTabs = new();
        private ScrollView dungeonDetails, dungeonPicker;
        private int selectedDungeon;
        private readonly VisualElement deathModal;
        private readonly Label deathDescription;
        private readonly Button deathClose;
        private CombatManager combat;
        private SkillDatabase database;
        private string selectedCombatSkill = "melee";
        private readonly List<CombatAreaDefinition> areas = new();
        private readonly List<Button> areaChoices = new();
        private int builtForNames = -1;   // and which bosses the player knew by their real name then
        private int builtForLevel = -1;   // combat level the area and dungeon lists were built for
        private readonly List<Button> dungeonStartButtons = new();
        private readonly List<DungeonDefinition> dungeonChoices = new();
        private readonly List<Label> dungeonLevelLabels = new();   // one per dungeon card, in dungeonChoices order
        private readonly List<BossRuleCard> dungeonRules = new();  // the same
        private readonly List<Label> dungeonBrings = new();  // the same
        private readonly List<Button> dungeonPotions = new(); // the same: the way to the shop when potions are the weak point
        /// <summary>The player wants to see the health potions of the shop.</summary>
        public event System.Action PotionsWanted;
        private bool isTryingOut; // the card of the selected dungeon is asked again with every picture
        private readonly BossRuleCard enemyRule = new();
        private Label areaLevelLabel;
        private readonly List<EnemyCardEntry> enemyCards = new();
        private ScrollView areaPicker;
        private ScrollView enemyBrowser;
        private int selectedAreaIndex;
        private EquipmentSlot pickerSlot;
        private int previousEnemyHealth = -1;
        private CombatEnemyDefinition previousEnemy;
        private Texture2D[] playerPoses;
        private float hitPulse;
        private const float BlockDuration = .52f;
        private float blockRemaining;
        private Texture2D[] guardPoses;
        private int shownRespawn = int.MinValue;   // what the respawn label last said (see UpdateAnimation)
        // Combat and bank events only mark the panel dirty; it is redrawn at most once a frame.
        private bool refreshQueued;
        // What the slot buttons and the enemy card last showed, so they are only rebuilt on change.
        private string shownSlotsKey;
        private CombatEnemyDefinition shownDetailsEnemy;
        private SecondForm shownDetailsForm;
        private Label enemyAttackStat;
        private BarrierBar healthBar;
        private static readonly EquipmentSlot[] CombatSlots =
            { EquipmentSlot.Helmet, EquipmentSlot.Chest, EquipmentSlot.Legs, EquipmentSlot.Boots, EquipmentSlot.Tool, EquipmentSlot.Accessory,
              EquipmentSlot.Ring1, EquipmentSlot.Ring2, EquipmentSlot.Charm, EquipmentSlot.Potion };
        // Reserve empty cells to arrange equipment like a body silhouette: head, torso, legs, feet.
        private static readonly EquipmentSlot?[] CombatSlotLayout =
        {
            null, EquipmentSlot.Helmet, null,
            EquipmentSlot.Ring1, EquipmentSlot.Charm, EquipmentSlot.Accessory,
            EquipmentSlot.Tool, EquipmentSlot.Chest, null, // see OffHandCell
            EquipmentSlot.Potion, EquipmentSlot.Legs, EquipmentSlot.Ring2,
            null, EquipmentSlot.Boots, null // see AmmoCell
        };

        // Beside the chest, the other hand: a knight's shield (which uses the Defence tool loadout), a mage's spell book, or
        // "Both hands" for a staff, a greatsword or a bow. An archer's ammo is at the bottom right.
        private const int OffHandCell = 8, AmmoCell = 14;

        /// <summary>The fifteen cells of a fighter's gear, three beside each other: which slot each is, or the shield; neither is an empty cell.</summary>
        internal static IEnumerable<(EquipmentSlot? slot, bool shield)> CellsFor(string style) => CombatSlotLayout.Select((_, i) => CellAt(i, style));

        private static (EquipmentSlot? slot, bool shield) CellAt(int i, string style) =>
            (i == AmmoCell && style == "ranged" ? EquipmentSlot.Ammo : i == OffHandCell && style == "magic" ? EquipmentSlot.Book : CombatSlotLayout[i], i == OffHandCell && style == "melee");
        public event System.Action<ItemDefinition, VisualElement> ItemHovered;
        public event System.Action<ItemDefinition> ItemClicked;
        public event System.Action ItemHoverEnded;

        private sealed class EnemyCardEntry
        {
            public VisualElement Root;
            public CombatAreaDefinition Area;
            public CombatEnemyDefinition Enemy;
            public Label Gate, Attack, Matchup, Map;
            public Button Fight;
        }

        public CombatPanel(VisualElement root)
        {
            combatStage = root.Q("combat-stage");
            skillDetail = root.Q("skill-detail");
            skillForecast = root.Q("skill-forecast");
            combatEquipmentHeading = root.Q<Label>("combat-equipment-heading");
            combatEquipmentSlots = root.Q("combat-equipment-slots");
            combatEquipmentSlots.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float h = evt.newRect.height;
                combatEquipmentSlots.EnableInClassList("combat-equipment-slots--compact", h > 0 && h < 506);
                combatEquipmentSlots.EnableInClassList("combat-equipment-slots--small", h > 0 && h < 345);
            });
            enemyStatRows = root.Q("combat-stage-enemy-stats");
            enemyDropRows = root.Q("combat-stage-enemy-drops");
            playerPortrait = root.Q<Image>("combat-stage-player-portrait");
            enemyPortrait = root.Q<Image>("combat-stage-enemy-portrait");
            playerPortrait.tintColor = new Color(.96f, .91f, .88f);
            // Both characters stand on the same floor. Leave room for the attack
            // frames, the combat log and the opposite character on narrow screens.
            playerPortrait.parent.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float half = evt.newRect.width * .5f;
                playerPortrait.parent.EnableInClassList("combat-scene--narrow", evt.newRect.width < 700f);
                float size = Mathf.Min(half * .98f, evt.newRect.height * 1.055f);
                float inset = (half - size) * .5f;
                playerPortrait.style.width = playerPortrait.style.height = size;
                playerPortrait.style.left = inset;
                float foeSize = Mathf.Min(half * .95f, evt.newRect.height * .915f);
                enemyPortrait.style.width = enemyPortrait.style.height = foeSize;
                enemyPortrait.style.right = (half - foeSize) * .5f;
            });
            playerName = root.Q<Label>("combat-stage-player-name");
            playerHealth = root.Q<Label>("combat-stage-player-health");
            playerHealthFill = root.Q("combat-stage-player-fill");
            potionThreshold = root.Q("combat-potion-threshold");
            potionCaption = root.Q<Label>("combat-potion-caption");
            enemyName = root.Q<Label>("combat-stage-enemy-name");
            enemyHealth = root.Q<Label>("combat-stage-enemy-health");
            enemyHealthFill = root.Q("combat-stage-enemy-fill");
            stageLocation = root.Q<Label>("combat-stage-location");
            stageMessage = root.Q<Label>("combat-stage-message");
            stagePace = new Label { pickingMode = PickingMode.Ignore };
            foreach (var cls in stageMessage.GetClasses()) stagePace.AddToClassList(cls);
            // Under the place name at the top, so it never sits on the message at the bottom.
            stagePace.style.bottom = StyleKeyword.Auto;
            stagePace.style.top = 30;
            stagePace.AddToClassList("combat-scene__pace");
            stageMessage.parent.Insert(stageMessage.parent.IndexOf(stageMessage) + 1, stagePace);
            BuildChoice();
            stageBlock = root.Q<Label>("combat-stage-block");
            stanceButton = new Button(() => combat?.ToggleStance(combat.CurrentEnemy != null ? combat.ActiveSkillId : selectedCombatSkill));
            stanceButton.AddToClassList("button");
            stageBlock.parent.Add(stanceButton);
            stageRespawn = root.Q<Label>("combat-stage-respawn");
            enemyEmptyHint = root.Q<Label>("combat-stage-enemy-empty");
            stagePause = root.Q<Button>("combat-stage-pause");
            encounterModal = root.Q("encounter-modal");
            equipmentModal = root.Q("combat-equipment-modal");
            equipmentPickerItems = root.Q<ScrollView>("combat-equipment-picker-items");
            equipmentPickerTitle = root.Q<Label>("combat-equipment-title");
            equipmentPickerCaption = root.Q<Label>("combat-equipment-caption");
            encounterOpenButton = root.Q<Button>("combat-stage-open-encounters");
            encounterCloseButton = root.Q<Button>("encounter-modal-close");
            equipmentCloseButton = root.Q<Button>("combat-equipment-close");
            combatTabs = root.Q("combat-panel-tabs");
            combatTabButton = root.Q<Button>("combat-areas-tab");
            dungeonTabButton = root.Q<Button>("combat-dungeons-tab");
            combatView = root.Q("combat-view");
            dungeonView = root.Q("dungeon-view");
            deathModal = root.Q("death-modal");
            deathDescription = deathModal?.Q<Label>("death-description");
            deathClose = deathModal?.Q<Button>("death-close");
            this.combatTabs.style.display = DisplayStyle.None;
            this.combatStage.style.display = DisplayStyle.None;
            this.combatView.style.display = DisplayStyle.None;
            this.dungeonView.style.display = DisplayStyle.None;
            this.encounterModal.style.display = DisplayStyle.None;
            this.equipmentModal.style.display = DisplayStyle.None;
            this.deathModal.style.display = DisplayStyle.None;
            this.combatTabButton.clicked += ShowCombat;
            this.dungeonTabButton.clicked += ShowDungeons;
            this.encounterOpenButton.clicked += () => OpenList(choosingDungeons);
            this.encounterCloseButton.clicked += HideEncounters;
            this.equipmentCloseButton.clicked += HideEquipmentPicker;
            this.equipmentModal.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == this.equipmentModal) HideEquipmentPicker();
            });
            this.stagePause.clicked += ToggleCombat;
            deathClose.clicked += () =>
            {
                combat?.Respawn();
                this.deathModal.style.display = DisplayStyle.None;
            };
        }

        /// <summary>Other ways into a dungeon: the Endless Tower and going together (MainScreenController.Tower.cs).</summary>
        public VisualElement DungeonExtras { get; } = new();
        /// <summary>The dungeon list is open, on the page or in the window.</summary>
        public bool IsChoosingDungeon => (IsWindowOpen || IsStageShown && ChoiceOnStage) && dungeonView.style.display == DisplayStyle.Flex;

        public void Bind(CombatManager manager, SkillDatabase skillDatabase)
        {
            if (combat != null) { combat.Changed -= QueueRefresh; combat.Died -= ShowDeathModal; combat.AttackBlocked -= OnAttackBlocked; }
            combat = manager;
            BindEffects(manager);
            blockRemaining = 0;
            database = skillDatabase;
            if (combat != null) { combat.Changed += QueueRefresh; combat.Died += ShowDeathModal; combat.AttackBlocked += OnAttackBlocked; }
            shownSlotsKey = null;
            shownDetailsEnemy = null;
            selectedAreaIndex = 0;
            areaPicked = choosingDungeons = startProblem = false;
            BuildCombatView();
            BuildDungeonView();
            RefreshState();
        }

        public void Unbind()
        {
            if (combat != null) { combat.Changed -= QueueRefresh; combat.Died -= ShowDeathModal; combat.AttackBlocked -= OnAttackBlocked; }
            combat = null;
            BindEffects(null);
            refreshQueued = false;
            Hide();
        }

        public void Hide()
        {
            combatStage.style.display = DisplayStyle.None;
            skillDetail.style.display = DisplayStyle.Flex;
            skillForecast.style.display = DisplayStyle.Flex;
            encounterModal.style.display = DisplayStyle.None;
            equipmentModal.style.display = DisplayStyle.None;
            ItemHoverEnded?.Invoke();
            deathModal.style.display = DisplayStyle.None;
        }

        public void ShowCombat() => OpenList(false);
        public void ShowDungeons() => OpenList(true);

        public bool IsDeathShown => deathModal != null && deathModal.style.display == DisplayStyle.Flex;

        /// <summary>Closes the gear picker or the battle window, whichever is on top. False when neither is open.</summary>
        public bool CloseTopWindow()
        {
            if (equipmentModal.style.display == DisplayStyle.Flex) { HideEquipmentPicker(); ItemHoverEnded?.Invoke(); }
            else if (encounterModal.style.display == DisplayStyle.Flex) HideEncounters();
            else return false;
            return true;
        }

        /// <summary>Opens the area list on this area, and at this enemy when one is named.</summary>
        public void ShowArea(string areaId, string enemyId = null)
        {
            areaPicked = true;
            ShowCombat();
            int index = areas.FindIndex(a => a.Id == areaId);
            SelectArea(index);
            if (index >= 0) ScrollToChoice(areaPicker, areaChoices[index]);
            if (enemyCards.FirstOrDefault(c => c.Enemy.Id == enemyId)?.Root is not { } card) return;
            card.AddToClassList("enemy-card--wanted");
            card.schedule.Execute(() => card.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(card)).StartingIn(60);
            card.schedule.Execute(() => card.RemoveFromClassList("enemy-card--wanted")).StartingIn(4000);
        }

        /// <summary>Opens the dungeon list on this dungeon.</summary>
        public void ShowDungeon(string dungeonId)
        {
            ShowDungeons();
            int index = dungeonChoices.FindIndex(d => d.Id == dungeonId);
            if (index < 0) return;
            SelectDungeon(index);
            ScrollToChoice(dungeonPicker, dungeonTabs[index]);
        }

        public void ShowForSkill(string skillId)
        {
            selectedCombatSkill = skillId == "ranged" || skillId == "magic" ? skillId : "melee";
            combatStage.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.None;
            skillForecast.style.display = DisplayStyle.None;
            encounterModal.style.display = DisplayStyle.None;
            equipmentModal.style.display = DisplayStyle.None;
            ItemHoverEnded?.Invoke();
            startProblem = false;
            RefreshState();
            // The page opens on the chosen area, also when that stands far down the list.
            if (ChoiceOnStage && !choosingDungeons && selectedAreaIndex < areaChoices.Count) ScrollToChoice(areaPicker, areaChoices[selectedAreaIndex]);
        }

        private void HideEncounters() => encounterModal.style.display = DisplayStyle.None;

        private void HideEquipmentPicker() => equipmentModal.style.display = DisplayStyle.None;

        private void ToggleCombat()
        {
            if (combat == null || combat.CurrentEnemy == null || combat.IsDead) return;
            if (combat.IsActive) combat.Stop(); else combat.Resume();
        }

        /// <summary>Asks for a redraw on the next frame. Many bank and combat events can land in one frame.</summary>
        public void Refresh() => QueueRefresh();

        private void QueueRefresh() => refreshQueued = true;

        private void OnAttackBlocked()
        {
            if (combatStage.style.display == DisplayStyle.Flex) blockRemaining = BlockDuration;
        }

        public void UpdateAnimation(float time, float deltaTime, bool animate = true)
        {
            cardPatience = CombatManager.PatienceMilliseconds;
            // While another page is open nothing is redrawn: showing this one redraws it anyway.
            if (refreshQueued && (combatStage.style.display == DisplayStyle.Flex || encounterModal.style.display == DisplayStyle.Flex))
            {
                refreshQueued = false;
                RefreshState();
            }
            if (areCardsTryingOut && (IsWindowOpen || ChoiceOnStage)) GoOnWithCards();
            if (isTryingOut && (IsWindowOpen || ChoiceOnStage) && selectedDungeon < dungeonBrings.Count) ShowWhatToBring(dungeonBrings[selectedDungeon], dungeonChoices[selectedDungeon], true);
            if (blockRemaining > 0) blockRemaining = Mathf.Max(0, blockRemaining - deltaTime);
            if (hitPulse > 0) hitPulse = Mathf.Max(0, hitPulse - deltaTime);
            // Called every frame: only move the portraits while one is on screen, so the panel
            // isn't repainted on every other screen of the game.
            if (combatStage.style.display == DisplayStyle.Flex) ShowMoves();
            bool shown = combat?.CurrentEnemy != null && combatStage.style.display == DisplayStyle.Flex;
            if (!shown) return;
            if (stageRespawn != null)
            {
                // Only touch the label when what it says changes (once a second while counting down):
                // a new string every frame is garbage, and each text change re-lays out the stage.
                bool defeated = combat.IsEnemyDefeated;
                int respawn = !defeated ? -2 : !combat.IsActive && combat.IsEnemyRespawning ? -3 : combat.IsEnemyRespawning ? Mathf.CeilToInt(combat.EnemyRespawnSecondsRemaining) : -1;
                if (respawn != shownRespawn)
                {
                    shownRespawn = respawn;
                    stageRespawn.style.display = defeated ? DisplayStyle.Flex : DisplayStyle.None;
                    if (defeated)
                        stageRespawn.text = respawn >= 0 ? $"Beaten! The next {(combat.IsBetweenRuns ? "run begins" : "one comes")} in {respawn}s" : respawn == -3 ? "Beaten! Press Resume Fight to go on" : "Beaten! The dungeon is cleared";
                }
            }
            if (playerPoses != null && playerPortrait != null)
            {
                bool moving = animate && combat.IsActive && !combat.IsEnemyDefeated;
                bool guarding = moving && blockRemaining > 0 && HasGuardPose;
                var sequence = guarding ? (guardPoses ??= SkillPoses.Load("defence")) : playerPoses;
                float progress = guarding ? 1f - blockRemaining / BlockDuration : combat.AttackProgress;
                int pose = moving ? Mathf.Min(3, (int)(progress * 4)) : 0;
                if (playerPortrait.image != sequence[pose]) playerPortrait.image = sequence[pose];
                PlaceWorn(pose);
            }
            float breath = animate && !combat.IsEnemyDefeated ? (Mathf.Sin(time * 2.7f) + 1f) * .5f : 0f;
            float hit = animate ? Mathf.Clamp01(hitPulse / .24f) : 0f;
            float recoil = Mathf.Sin(hit * Mathf.PI) * hit;
            float guard = animate ? Mathf.Clamp01(blockRemaining / BlockDuration) : 0f;
            playerPortrait.tintColor = effects.Flash(Color.Lerp(new Color(.96f, .91f, .88f), new Color(.54f, .88f, 1f), guard * guard), deltaTime);
            MoveDodge(deltaTime);
            playerPortrait.style.scale = new Scale(new Vector2(1f + breath * .018f, 1f - breath * .018f));
            enemyPortrait.style.translate = new Translate(9f * recoil, -3f * recoil);
            float grown = formChange?.Grown ?? 1f;
            enemyPortrait.style.scale = new Scale(new Vector2(grown * (1f + breath * .024f + recoil * .05f), grown * (1f + breath * .018f - recoil * .06f)));
            enemyPortrait.tintColor = combat.IsEnemyDefeated ? new Color(.45f, .47f, .45f, .8f)
                : Color.Lerp(combat.IsGolden ? GoldenTint : new Color(.96f, .93f, .91f), new Color(1f, .52f, .34f), hit * hit);
            ShowGolden(time, animate);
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

        private void BuildDungeonView()
        {
            dungeonView.Clear();
            dungeonChoices.Clear();
            dungeonLevelLabels.Clear();
            dungeonRules.Clear();
            dungeonBrings.Clear();
            dungeonPotions.Clear();
            dungeonStartButtons.Clear();
            if (database.DungeonBackdrop != null) dungeonView.style.backgroundImage = new StyleBackground(database.DungeonBackdrop);
            dungeonView.Add(DungeonExtras);

            dungeonTabs.Clear();
            var layout = new VisualElement();
            layout.AddToClassList("combat-browser-layout");
            var picker = dungeonPicker = new ScrollView(ScrollViewMode.Vertical);
            picker.AddToClassList("combat-area-picker");
            dungeonDetails = new ScrollView(ScrollViewMode.Vertical);
            dungeonDetails.AddToClassList("combat-enemy-browser");
            layout.Add(picker);
            layout.Add(dungeonDetails);
            dungeonView.Add(layout);
            foreach (var dungeon in database.Dungeons)
            {
                if (dungeon == null) continue;
                var card = new VisualElement();
                card.AddToClassList("dungeon-card");
                var top = new VisualElement();
                top.AddToClassList("dungeon-card__header");
                var title = new Label(dungeon.DisplayName);
                title.AddToClassList("dungeon-card__title");
                var level = new Label(DungeonLevelText(dungeon));
                dungeonLevelLabels.Add(level);
                level.AddToClassList("combat-region__level");
                top.Add(title);
                top.Add(level);
                card.Add(top);
                var start = new Button(() =>
                {
                    if (combat != null && combat.StartDungeon(dungeon, selectedCombatSkill)) HideEncounters(); else ShowStartProblem();
                }) { text = "Enter Dungeon" };
                start.AddToClassList("button");
                start.AddToClassList("button--primary");
                start.AddToClassList("dungeon-start");
                card.Add(start);
                // Before everything that has to be scrolled to: how safe it is belongs to the click.
                var bring = new Label { name = "dungeon-bring" };
                bring.AddToClassList("dungeon-bring");
                dungeonBrings.Add(bring);
                card.Add(bring);
                var potions = new Button(() => PotionsWanted?.Invoke()) { text = "Get potions", name = "dungeon-potions" };
                potions.AddToClassList("button");
                potions.style.alignSelf = Align.FlexStart;
                potions.style.display = DisplayStyle.None;
                dungeonPotions.Add(potions);
                card.Add(potions);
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
                    waveText.style.flexShrink = 1;
                    waveText.style.minWidth = 0;
                    var waveName = new Label($"{(wave?.Enemy?.IsBoss == true && waveIndex == dungeon.Waves.Count ? "BOSS" : $"WAVE {waveIndex}")}  ·  {wave?.Count ?? 0} × {wave?.Enemy?.DisplayName ?? "Unknown"}");
                    waveName.AddToClassList("dungeon-wave__name");
                    var waveInfo = new Label(wave?.Enemy == null ? "" : $"Lv {wave.Enemy.Level} · {wave.Enemy.MaximumHealth:N0} HP · weak to {DamageLabel(wave.Enemy.Weakness)}");
                    waveInfo.AddToClassList("dungeon-wave__info");
                    if (wave?.Enemy != null && !StoryNames.IsHidden(wave.Enemy.Id) && BossMoves.Of(wave.Enemy.Id) is { Count: > 0 } moves)
                        waveRow.tooltip = "Its moves:\n" + string.Join("\n", moves.Select(m => $"{m.Name}: {m.Text}"));
                    waveText.Add(waveName);
                    waveText.Add(waveInfo);
                    waveRow.Add(image);
                    waveRow.Add(waveText);
                    waveList.Add(waveRow);
                }
                card.Add(waveList);
                var rule = new BossRuleCard();
                dungeonRules.Add(rule);
                card.Add(rule);
                var chestPreview = new VisualElement();
                chestPreview.AddToClassList("dungeon-preview");
                var chestHeading = new Label($"{dungeon.Chest?.DisplayName ?? "Sealed chest"}  ·  you get one of these");
                chestHeading.AddToClassList("encounter-kicker");
                chestPreview.Add(chestHeading);
                foreach (var drop in dungeon.ChestDrops)
                    if (drop?.Item != null) chestPreview.Add(CreateDropChip(drop));
                card.Add(chestPreview);
                dungeonChoices.Add(dungeon);
                dungeonStartButtons.Add(start);
                int index = dungeonTabs.Count;
                var tab = new Button(() => SelectDungeon(index));
                tab.AddToClassList("combat-area-choice");
                tab.AddToClassList("dungeon-tab");
                picker.Add(tab);
                dungeonTabs.Add(tab);
                dungeonDetails.Add(card);
            }
            SelectDungeon(selectedDungeon);
        }

        private void SelectDungeon(int index)
        {
            if (dungeonTabs.Count == 0) return;
            selectedDungeon = Mathf.Clamp(index, 0, dungeonTabs.Count - 1);
            dungeonDetails.scrollOffset = Vector2.zero;
            dungeonView.style.backgroundImage = DungeonScenes.Style(DungeonScenes.Of(dungeonChoices[selectedDungeon].Id) ?? database.DungeonBackdrop);
            RefreshDungeonGates();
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
            chip.RegisterCallback<PointerEnterEvent>(_ => ItemHovered?.Invoke(drop.Item, chip), TrickleDown.TrickleDown);
            chip.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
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

        // A new combat level may reveal the next area or dungeon, and the story may have told the real name of a boss.
        private void BuildNewLists()
        {
            if (combat == null || combat.CombatLevel == builtForLevel && StoryNames.Known == builtForNames) return;
            BuildCombatView();
            BuildDungeonView();
        }

        private void RefreshState()
        {
            if (combat == null) return;
            BuildNewLists();
            if (combat.CurrentEnemy != previousEnemy || combat.EnemyHealth > previousEnemyHealth) hitPulse = 0f;
            else if (combat.EnemyHealth < previousEnemyHealth) hitPulse = .24f;
            previousEnemy = combat.CurrentEnemy;
            previousEnemyHealth = combat.EnemyHealth;
            PlaceChoice();
            RefreshCombatStage();
            if (!IsWindowOpen && !ChoiceOnStage) return; // nobody sees the lists of fights now
            RefreshAreaGates();
            RefreshDungeonGates();
        }

        private void RefreshCombatStage()
        {
            var enemy = combat.CurrentEnemy;
            bool hasEnemy = enemy != null;
            playerPortrait.parent.EnableInClassList("combat-scene--engaged", hasEnemy);
            string style = hasEnemy ? combat.ActiveSkillId : selectedCombatSkill;
            playerName.text = $"{ItemDefinition.ClassName(style)} · {CombatManager.StyleName(style)} Lv {combat.StyleLevel(style)}";
            playerHealth.text = $"{combat.PlayerHealth:N0} / {combat.PlayerMaximumHealth:N0} HP";
            // The small slots have no room for words, so the kind that is drunk now is named here too.
            potionCaption.text = $"Drinks a potion by itself at {combat.DrinksBelow:N0} HP{(combat.NextPotion is { } next ? $" · now {next.DisplayName}" : "")}";
            potionCaption.tooltip = $"At {combat.AutoPotionPercent}% of your health or below, when there is a potion in the potion slot.";
            healthBar ??= new BarrierBar(playerHealthFill, "combat-health-card__fill", potionThreshold);
            healthBar.Set(combat.PlayerHealth, combat.PlayerMaximumHealth, combat.BarrierNow(style), combat.MaximumBarrierFor(style), combat.DrinksBelow);
            playerHealthFill.parent.tooltip = BarrierBar.Text(combat.BarrierNow(style), combat.MaximumBarrierFor(style)) + $"Auto-heal at {combat.DrinksBelow:N0} HP or below with an equipped potion in stock." +
                (combat.NextPotionMilestone > 0 ? $" Next: +{CombatManager.PotionMilestoneBonus} percentage points at Defense {combat.NextPotionMilestone}." : " All Defense potion milestones reached.");
            enemyName.text = !hasEnemy ? "No enemy yet" : combat.IsGolden ? $"Golden {enemy.DisplayName} · Lv {enemy.Level} · 10 times the gold" : $"{EnemyShownName} · Lv {enemy.Level}";
            enemyName.EnableInClassList("enemy-name--golden", combat.IsGolden);
            enemyHealth.text = hasEnemy ? $"{Mathf.Max(0, combat.EnemyHealth):N0} / {combat.EnemyMaximumHealth:N0} HP" : "";
            // The gold button is for the next step: choosing a fight, and not any more while one goes on.
            encounterOpenButton.text = hasEnemy ? "Change fight" : "Choose a fight";
            encounterOpenButton.EnableInClassList("button--primary", !hasEnemy);
            enemyStatRows.parent.style.visibility = hasEnemy ? Visibility.Visible : Visibility.Hidden; // an empty sheet says nothing
            enemyHealthFill.style.width = Length.Percent(combat.EnemyMaximumHealth <= 0 ? 0 : 100f * Mathf.Clamp01(combat.EnemyHealth / (float)combat.EnemyMaximumHealth));
            stageLocation.text = hasEnemy
                ? combat.DungeonWaveCount > 0 ? $"{combat.ActiveLocationName} · Wave {combat.DungeonWave}/{combat.DungeonWaveCount} · {combat.EnemiesLeftInWave} left" : combat.ActiveLocationName + ContractText()
                : string.Empty;
            stageMessage.text = combat.LastMessage;
            stagePace.text = hasEnemy && combat.IsActive ? PaceText(style)
                : hasEnemy && !combat.IsDead && combat.CanBeCrushedHere ? CombatManager.CrushingText : string.Empty; // also before "Resume Fight" is pressed
            if (hasEnemy && !combat.IsDead && !combat.CanBeCrushedHere && combat.NoArmourNote(style) is { Length: > 0 } bare)
                stagePace.text += (stagePace.text.Length > 0 ? "\n" : "") + bare;
            stagePace.style.display = string.IsNullOrEmpty(stagePace.text) ? DisplayStyle.None : DisplayStyle.Flex;
            stageBlock.text = $"Defense {combat.EquippedGuardFor(style)} · " + (style == "ranged" ? $"Evasion {combat.EvasionFor(style)}%"
                : style == "magic" ? $"Barrier {combat.MaximumBarrierFor(style):N0} HP" : $"Block {combat.BlockChanceFor(style)}%");
            stageBlock.tooltip = $"Defense makes every hit smaller. {ClassDefence.Explain(style)}";
            stanceButton.text = $"Stance: {GuardRules.Name(style, combat.StanceOf(style))}";
            stanceButton.tooltip = StanceHelp(style);
            stagePause.text = combat.IsActive ? "Pause Fight" : "Resume Fight";
            stagePause.SetEnabled(hasEnemy && !combat.IsDead);
            stagePause.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            stageLocation.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            stageMessage.style.display = !string.IsNullOrEmpty(combat.LastMessage) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasEnemy && stageRespawn != null)
            {
                stageRespawn.style.display = DisplayStyle.None;
                shownRespawn = -2;
            }
            DressFigure(style);
            playerPortrait.image = hasEnemy ? playerPoses[0] : null;
            playerPortrait.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            if (combat.Form == null) formChange?.Stop();
            enemyPortrait.image = hasEnemy ? EnemyShownPicture : null;
            enemyPortrait.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            enemyPortrait.style.scale = new Scale(new Vector2(1f, 1f));
            enemyPortrait.tintColor = hasEnemy && combat.IsEnemyDefeated ? new Color(.45f, .47f, .45f, .8f) : combat.IsGolden ? GoldenTint : new Color(.96f, .93f, .91f);
            enemyEmptyHint.style.display = hasEnemy ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshEquipmentSlots(selectedCombatSkill);
            RefreshEnemyDetails(enemy);
        }

        // What the stance of now does, and in a line each what the other two do.
        private string StanceHelp(string style)
        {
            int defence = combat.DefenceLevel;
            var now = combat.StanceOf(style);
            string text = $"{GuardRules.Name(style, now)}: {GuardRules.Text(style, now, defence)}";
            if (now != Stance.Attack && defence >= GuardRules.StrikesBackFrom) text += " Sometimes you strike back at once.";
            foreach (var other in new[] { Stance.Attack, Stance.Guard, Stance.HeavyBlows })
                if (other != now)
                    text += $"\n\n{GuardRules.Name(style, other)}{(other == Stance.HeavyBlows && !combat.CanGuardHeavyBlows ? $" (from Defense {GuardRules.HeavyBlowsFrom})" : "")}: {GuardRules.Text(style, other, defence)}";
            return text;
        }

        private void RefreshEquipmentSlots(string style)
        {
            // The buttons only change with the style, the gear and the potion count: rebuild them then.
            var key = new System.Text.StringBuilder(style);
            key.Append('|').Append(combat.GetEquippedItemId("defence", EquipmentSlot.Tool));
            foreach (var slot in CombatSlots)
                key.Append('|').Append(combat.GetEquippedItemId(CombatManager.EquipmentOwner(slot, style), slot));
            string potionId = combat.GetEquippedItemId("combat", EquipmentSlot.Potion);
            if (!string.IsNullOrEmpty(potionId)) key.Append('#').Append(combat.GetItemCount(potionId)).Append(combat.NextPotion?.Id).Append(combat.OtherPotionsHeld);
            key.Append('|').Append(combat.GetEquippedItemId("magic", EquipmentSlot.Book));
            string ammoId = combat.GetEquippedItemId("ranged", EquipmentSlot.Ammo);
            if (!string.IsNullOrEmpty(ammoId)) key.Append("~").Append(ammoId).Append(combat.GetItemCount(ammoId));
            string slotsKey = key.Append('/').Append(combat.AutoPotionPercent).ToString();
            if (slotsKey == shownSlotsKey) return;
            shownSlotsKey = slotsKey;
            var set = combat.SetFor(style);
            combatEquipmentHeading.text = set == null
                ? $"{ItemDefinition.ClassName(style).ToUpperInvariant()} EQUIPMENT"
                : $"{set.Name.ToUpperInvariant()}  4/4";
            combatEquipmentHeading.tooltip = set == null ? "" : $"{set.Name} set · {set.Effect}";

            ItemHoverEnded?.Invoke();
            combatEquipmentSlots.Clear();
            for (int i = 0; i < CombatSlotLayout.Length; i++)
            {
                if (i == OffHandCell && (style == "ranged" || combat.BothHandsTaken(style))) { combatEquipmentSlots.Add(BothHandsCell(style)); continue; }
                var (position, shield) = CellAt(i, style);
                if (!position.HasValue && !shield)
                {
                    var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
                    spacer.AddToClassList("combat-equipment-spacer");
                    combatEquipmentSlots.Add(spacer);
                    continue;
                }

                var slot = position ?? EquipmentSlot.Tool;
                string slotLabel = shield ? "Shield" : SlotName(slot);
                string owner = shield ? "defence" : CombatManager.EquipmentOwner(slot, style);
                var item = database?.FindItem(combat.GetEquippedItemId(owner, slot));
                var worn = item;
                if (slot == EquipmentSlot.Potion) item = combat.NextPotion ?? item; // the kind in the slot is used up: this one is drunk now
                var button = new Button(() => OpenEquipmentPicker(slot, shield));
                button.AddToClassList("combat-equipment-slot");
                GearLook.Mark(button, item);
                if (slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo) button.AddToClassList("combat-equipment-slot--potion");
                long count = item != null && (slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo) ? combat.GetItemCount(item.Id) : 0;
                button.tooltip = item != null
                    ? slot == EquipmentSlot.Potion ? PotionTip(item, worn, count)
                    : slot == EquipmentSlot.Ammo ? $"{item.DisplayName} · {count:N0} left · {AmmoText(item)} · without any the bow still shoots · click to change" : $"{item.DisplayName} · click to change"
                    : slot == EquipmentSlot.Ammo ? NoAmmoText : $"Choose a {slotLabel} from your bank";
                var marker = shield ? Resources.Load<Texture2D>("Pachari/EquipmentSlots/shield") : EquipmentSlotIcons.For(slot, combat: true);
                var icon = new Image { image = item?.Icon ?? marker, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("combat-equipment-slot__icon");
                if (item == null) icon.AddToClassList("combat-equipment-slot__icon--empty");
                // Which kind is drunk now: when the kind in the slot is used up it is another one.
                var slotName = new Label(slot == EquipmentSlot.Potion && item != null ? (item != worn ? "Now: " : "") + PotionKind(item) : slotLabel);
                slotName.AddToClassList("combat-equipment-slot__name");
                var itemName = new Label(item != null
                    ? slot == EquipmentSlot.Potion ? $"{count:N0}\nin bank" : slot == EquipmentSlot.Ammo ? $"{count:N0}\nleft" : SlotItemName(item.DisplayName, false)
                    : slot == EquipmentSlot.Ammo ? "Optional" : "Empty");
                itemName.AddToClassList("combat-equipment-slot__item");
                button.Add(icon);
                button.Add(slotName);
                button.Add(itemName);
                // Two lines hold the name. Where there is room for one only, its first word says enough: the slot is named above it.
                bool isCount = slot == EquipmentSlot.Potion || slot == EquipmentSlot.Ammo;
                var shortName = new Label(item != null && !isCount ? SlotItemName(item.DisplayName, true) : item != null ? $"{count:N0}" : itemName.text);
                shortName.AddToClassList("combat-equipment-slot__item");
                shortName.AddToClassList("combat-equipment-slot__item--short");
                button.Add(shortName);
                button.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (item != null) ItemHovered?.Invoke(item, button);
                }, TrickleDown.TrickleDown);
                button.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
                combatEquipmentSlots.Add(button);
            }
        }

        /// <summary>The other hand's place while the weapon needs both: shown as taken, with the weapon itself faded.</summary>
        private VisualElement BothHandsCell(string style)
        {
            var weapon = database?.FindItem(combat.GetEquippedItemId(style, EquipmentSlot.Tool));
            var cell = new VisualElement { tooltip = style == "magic" ? "A staff needs both hands. Wear a wand to hold a spell book here." : style == "melee" ? "A greatsword needs both hands. Wear a sword or a spear to hold a shield here." : "A bow or crossbow needs both hands." };
            cell.AddToClassList("combat-equipment-slot");
            cell.AddToClassList("combat-equipment-slot--taken");
            var icon = new Image { image = weapon?.Icon ?? EquipmentSlotIcons.For(EquipmentSlot.Tool, combat: true), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("combat-equipment-slot__icon");
            icon.AddToClassList("combat-equipment-slot__icon--empty");
            cell.Add(icon);
            var name = new Label("Both hands") { pickingMode = PickingMode.Ignore };
            name.AddToClassList("combat-equipment-slot__name");
            cell.Add(name);
            return cell;
        }

        /// <summary>A gear name that fits its slot: the first and last word on a line each, or only the first. The whole name shows on hover.</summary>
        public static string SlotItemName(string name, bool oneWord)
        {
            // "Ring of the Dragon Hoard" is "Dragon Hoard" there, and "Eye of the Storm" keeps all of its words.
            int of = name.IndexOf(" of ", System.StringComparison.Ordinal);
            if (of > 0)
            {
                string rest = name.Substring(of + 4), bare = rest.StartsWith("the ", System.StringComparison.Ordinal) ? rest.Substring(4) : rest;
                if (bare.Contains(' ')) name = bare;
                else return oneWord ? bare : $"{name.Substring(0, of + 3)}\n{rest}";
            }
            var words = name.Split(' ');
            return words.Length == 1 || oneWord ? words[0] : $"{words[0]}\n{words[^1]}";
        }

        private void RefreshEnemyDetails(CombatEnemyDefinition enemy)
        {
            // In a dungeon the rule of its boss stands here from the first wave on: there is still time to get ready.
            if (enemyRule.parent == null) enemyStatRows.parent.Insert(enemyStatRows.parent.IndexOf(enemyStatRows), enemyRule);
            enemyRule.Show(enemy == null ? null : combat.DungeonRule, combat.ActiveSkillId, combat, database);
            // Only how hard it hits can change: the card is rebuilt when the enemy changes.
            if (enemy != null && enemy == shownDetailsEnemy && ShownForm == shownDetailsForm && enemyAttackStat != null)
            {
                enemyAttackStat.text = AttackStatText(enemy);
                return;
            }
            shownDetailsEnemy = enemy;
            shownDetailsForm = ShownForm;
            enemyAttackStat = null;
            enemyStatRows.Clear();
            enemyDropRows.Clear();
            if (enemy == null) return;
            // Its level and health stand above its picture already.
            enemyAttackStat = AddEnemyStat("ATTACK", AttackStatText(enemy));
            AddEnemyStat("ARMOR", enemy.Armour.ToString());
            AddEnemyStat("MAGIC WARD", enemy.MagicWard.ToString());
            AddEnemyStat("WEAK TO", DamageLabel(enemy.Weakness));
            AddEnemyStat("RESISTS", DamageLabel(enemy.Resistance));
            foreach (var move in shownDetailsForm?.Moves ?? BossMoves.Of(enemy.Id)) AddEnemyStat("BOSS MOVE", move.Name).parent.tooltip = $"{move.Name}: {move.Text}";
            AddEnemyStat("XP REWARD", enemy.ExperienceReward.ToString("N0"));
            if (enemy.Drops != null)
                foreach (var drop in enemy.Drops)
                    if (drop?.Item != null) enemyDropRows.Add(CreateDropChip(drop));
            if (enemy.Drops != null && enemy.Drops.Count > 0) return;
            // Dungeon enemies drop nothing themselves: the last one guards the chest.
            var guarded = database?.Dungeons.FirstOrDefault(d => d?.Chest != null && d.Waves.Count > 0 && d.Waves[d.Waves.Count - 1].Enemy?.Id == enemy.Id)?.Chest;
            if (guarded != null) { enemyDropRows.Add(CreateDropChip(new CombatDropDefinition(guarded, 100, 1, 1))); return; }
            var none = new Label("No regular drops");
            none.AddToClassList("combat-panel-caption");
            enemyDropRows.Add(none);
        }

        private Label AddEnemyStat(string name, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("combat-stat-row");
            var nameLabel = new Label(name);
            nameLabel.AddToClassList("combat-stat-row__name");
            var valueLabel = new Label(value);
            valueLabel.AddToClassList("combat-stat-row__value");
            row.Add(nameLabel);
            row.Add(valueLabel);
            enemyStatRows.Add(row);
            return valueLabel;
        }

        /// <summary>"Large" for a Large Health Potion; the whole name for healing food.</summary>
        internal static string PotionKind(ItemDefinition potion) => potion.DisplayName.Replace(" Health Potion", "");

        private string PotionTip(ItemDefinition now, ItemDefinition worn, long count)
        {
            string first = now != worn ? $"Your {worn.DisplayName}s are used up. Now {now.DisplayName}" : now.DisplayName;
            long others = combat.OtherPotionsHeld - (now != worn ? count : 0);
            return $"{first} · {count:N0} in bank{(others > 0 ? $", then {others:N0} others" : "")} · auto-heals at {combat.AutoPotionPercent}% HP · click to change";
        }

        // Under the potions to choose from: what happens when the chosen kind runs out.
        private VisualElement OtherPotionsSwitch()
        {
            var box = new VisualElement();
            var others = new Toggle("Then use my other health potions") { value = combat.OtherPotions, name = "other-potions" };
            others.tooltip = "When these run out the fight goes on with your other health potions: weaker ones first, then stronger ones. One that is too weak for the enemy comes last. "
                + "Locked ones are kept. In areas and dungeons you fight alone, also while you are away.";
            others.AddToClassList("combat-other-potions");
            others.RegisterValueChangedCallback(e => combat.UseOtherPotions(e.newValue));
            box.Add(others);
            var where = new Label("Only in fights and dungeons you do alone. Raids, group dungeons and the tower use only the kind in the slot.");
            where.AddToClassList("combat-other-potions__where");
            box.Add(where);
            return box;
        }

        private void OpenEquipmentPicker(EquipmentSlot slot, bool shield = false)
        {
            if (combat == null || database == null) return;
            ItemHoverEnded?.Invoke();
            pickerSlot = slot;
            string style = selectedCombatSkill;
            string owner = shield ? "defence" : CombatManager.EquipmentOwner(slot, style);
            string slotLabel = shield ? "Shield" : SlotName(slot);
            equipmentPickerTitle.text = ItemDefinition.IsBodyArmour(slot)
                ? $"{ItemDefinition.ClassName(style)} · {slotLabel}" : $"Choose {slotLabel}";
            equipmentPickerCaption.text = $"Showing {slotLabel.ToLowerInvariant()} items in your bank for {StyleLabel(shield ? "melee" : owner)}.";
            equipmentPickerItems.Clear();
            var candidates = slot == EquipmentSlot.Potion
                ? database.HealingItems.Where(item => item != null && combat.GetItemCount(item.Id) > 0)
                    .OrderBy(item => item.HealingAmount).ThenBy(item => item.DisplayName).ToList()
                : database.WearableBy(owner).Where(item => item != null && item.Fits(owner, slot) && (!shield || item.EquipmentSkillId == "defence") && combat.GetItemCount(item.Id) > 0)
                    .OrderByDescending(item => item.GearRarity).ThenBy(item => item.RequiredSkillLevel).ThenBy(item => item.DisplayName).ToList();
            if (candidates.Count == 0)
            {
                var empty = new Label(EquipmentCompare.EmptyText(slotLabel, slot == EquipmentSlot.Potion, null));
                empty.AddToClassList("combat-equipment-empty");
                equipmentPickerItems.Add(empty);
            }
            string equippedId = combat.GetEquippedItemId(owner, slot);
            var wornItem = string.IsNullOrEmpty(equippedId) ? null : database.FindItem(equippedId);
            if (wornItem != null) equipmentPickerCaption.text = $"You wear {wornItem.DisplayName}. Each choice shows what changes.";
            // Always shown so the picker looks the same each time; greyed out when nothing is worn.
            {
                var clear = new Button(() =>
                {
                    if (combat.TryUnequipItem(owner, slot)) HideEquipmentPicker();
                    else equipmentPickerCaption.text = combat.LastMessage;
                }) { text = slot == EquipmentSlot.Potion ? "Unequip potion · disable auto-heal" : $"Unequip {slotLabel}" };
                clear.AddToClassList("button");
                clear.AddToClassList("combat-equipment-choice__clear");
                MainScreenController.Allow(clear, string.IsNullOrEmpty(equippedId) ? "Nothing is equipped here." : null);
                if (slot == EquipmentSlot.Potion) equipmentPickerItems.Add(OtherPotionsSwitch());
                equipmentPickerItems.Add(clear);
            }
            foreach (var item in candidates)
            {
                var choice = new Button(() =>
                {
                    if (combat.TryEquipItem(owner, pickerSlot, item)) HideEquipmentPicker();
                    else equipmentPickerCaption.text = combat.LastMessage;
                });
                choice.AddToClassList("combat-equipment-choice");
                GearLook.Mark(choice, item);
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("combat-equipment-choice__icon");
                var details = new VisualElement();
                details.AddToClassList("combat-equipment-choice__details");
                var name = new Label(item.DisplayName);
                name.AddToClassList("combat-equipment-choice__name");
                var info = new Label(EquipmentInfo(item));
                info.AddToClassList("combat-equipment-choice__info");
                Label change = null;
                if (slot != EquipmentSlot.Potion)
                {
                    change = new Label(item == wornItem ? "Worn now" : GearLook.Difference(wornItem, item));
                    change.AddToClassList("combat-equipment-choice__change");
                    // One piece breaks a whole set that is worn: that is said, and it is only green when it is worth it all the same.
                    if (item != wornItem && ItemDefinition.IsBodyArmour(slot) && combat.SetFor(owner) is { } set) change.text += $"\nYou lose your {set.Name} set: {set.Effect}";
                    if (item != wornItem && GearLook.IsUpgrade(wornItem, item) && combat.BetterSetThan(owner, item) == null) change.AddToClassList("combat-equipment-choice__change--up");
                }
                details.Add(name);
                details.Add(info);
                if (change != null) details.Add(change);
                var count = new Label(slot == EquipmentSlot.Potion
                    ? $"×{combat.GetItemCount(item.Id)} · heals {item.HealingAmount} HP"
                    : $"×{combat.GetItemCount(item.Id)}");
                count.AddToClassList("combat-equipment-choice__count");
                choice.Add(icon);
                choice.Add(details);
                choice.Add(count);
                choice.RegisterCallback<PointerEnterEvent>(_ => ItemHovered?.Invoke(item, choice), TrickleDown.TrickleDown);
                choice.RegisterCallback<PointerLeaveEvent>(_ => ItemHoverEnded?.Invoke());
                choice.SetEnabled(slot == EquipmentSlot.Potion || combat.EquipLevel(owner, item) >= item.RequiredSkillLevel);
                equipmentPickerItems.Add(choice);
            }
            equipmentModal.style.display = DisplayStyle.Flex;
            equipmentModal.BringToFront();
        }

        /// <summary>What ammo does, in a few words: the damage it adds, which weapon it suits and how long it lasts.</summary>
        public static string AmmoText(ItemDefinition ammo) =>
            $"+{ammo.AmmoDamagePercent}% damage with {(ammo.IsBoltAmmo ? "a crossbow" : "a bow")} · one lasts {CombatManager.ShotsPerAmmo} shots";

        /// <summary>On the empty ammo slot: nobody has to have arrows.</summary>
        public const string NoAmmoText = "Your bow shoots without arrows too. Arrows or bolts from your bank add damage.";

        private static string EquipmentInfo(ItemDefinition item)
        {
            var parts = new List<string> { item.WearStyle == null ? $"Needs level {item.RequiredSkillLevel}"
                : $"{ItemDefinition.ClassName(item.WearStyle)} · {item.WearStyleName} level {item.RequiredSkillLevel}" };
            if (item.GearRarity != GearRarity.None) parts.Insert(0, item.Rarity);
            if (item.SkillXpBonusPercent > 0) parts.Add($"+{item.SkillXpBonusPercent}% XP");
            if (item.ActionSpeedBonusPercent > 0) parts.Add($"+{item.ActionSpeedBonusPercent}% speed");
            if (item.YieldBonusPercent > 0) parts.Add($"{item.YieldBonusPercent}% more items");
            if (item.CombatPower > 0) parts.Add($"{item.CombatPower} power");
            if (item.IsCrossbow) parts.Add("slower, harder shots");
            else if (MageWeapons.ShortText(item) is { Length: > 0 } hands) parts.Add(hands);
            if (item.IsAmmo) parts.Add(AmmoText(item));
            if (item.CombatGuard > 0) parts.Add($"{item.CombatGuard} defense");
            if (ClassDefence.TextOf(item) is { Length: > 0 } own) parts.Add(own);
            if (item.HealingAmount > 0) parts.Add($"heals {item.HealingAmount} HP per potion");
            foreach (var perk in item.GearPerks) parts.Add(GearPerks.Describe(perk.perk, perk.amount, item.EquipmentSkillId));
            return string.Join(" · ", parts);
        }


        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => "Weapon", EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2", EquipmentSlot.Book => "Spell book",
            _ => slot.ToString(),
        };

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

        private void RefreshDungeonGates()
        {
            for (int i = 0; i < dungeonStartButtons.Count && i < dungeonChoices.Count; i++)
            {
                var dungeon = dungeonChoices[i];
                bool levelMet = combat != null && combat.CanEnter(dungeon.RecommendedLevel, selectedCombatSkill);
                bool unlocked = levelMet && combat.Gate(dungeon.Id).Length == 0;
                var tab = dungeonTabs[i];
                bool selected = i == selectedDungeon;
                var gate = (combat?.Gate(dungeon.Id) ?? "").Replace(" · ", "\n"); // one thing to do on each line
                string level = levelMet ? "" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
                var status = unlocked ? $"<color=#9ed788>Level {dungeon.RecommendedLevel} and up</color>"
                    : $"<color=#ff9186>{level}{(level.Length > 0 && gate.Length > 0 ? "\n" : "")}{gate}</color>";
                tab.text = $"{dungeon.DisplayName}\n{status}";
                tab.EnableInClassList("dungeon-tab--locked", !unlocked);
                tab.EnableInClassList("combat-area-choice--selected", selected);
                dungeonStartButtons[i].parent.style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
                dungeonStartButtons[i].parent.EnableInClassList("dungeon-card--locked", !unlocked);
                dungeonStartButtons[i].SetEnabled(unlocked);
                dungeonRules[i].Show(BossRules.ToShow(dungeon, combat), selectedCombatSkill, combat, database);
                if (selected) ShowWhatToBring(dungeonBrings[i], dungeon, unlocked);
                if (i < dungeonLevelLabels.Count)
                    dungeonLevelLabels[i].text = unlocked ? DungeonLevelText(dungeon) : NeedsText(DungeonLevelText(dungeon), levelMet, gate);
                dungeonStartButtons[i].text = unlocked ? "Enter the dungeon" : levelMet ? "Locked" : $"Needs {CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel}";
            }
        }

        /// <summary>Under "Enter the dungeon": how well prepared the player is, in words, and the way to the shop when it is the potions.</summary>
        private void ShowWhatToBring(Label line, DungeonDefinition dungeon, bool unlocked)
        {
            line.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
            var toShop = dungeonPotions[dungeonBrings.IndexOf(line)];
            toShop.style.display = DisplayStyle.None;
            isTryingOut = false;
            if (!unlocked) return;
            var (text, ready) = combat.WhatToBringSoon(dungeon, selectedCombatSkill, out bool known);
            isTryingOut = !known;
            line.text = text;
            line.EnableInClassList("dungeon-bring--bad", !ready);
            if (known && !ready && combat.LacksPotions(dungeon, selectedCombatSkill)) toShop.style.display = DisplayStyle.Flex;
        }

        /// <summary>What a locked place asks for: green what the player has already, red only what is missing.</summary>
        private static string NeedsText(string level, bool levelMet, string gate) =>
            $"<color={(levelMet ? "#9ed788" : "#ff9186")}>{level}</color>" + (gate.Length > 0 ? $"\n<color=#ff9186>{gate}</color>" : "");

        private string AreaLevelText(CombatAreaDefinition area) => $"{CombatManager.StyleName(selectedCombatSkill)} level {area.RequiredLevel} and up";
        private string DungeonLevelText(DungeonDefinition dungeon) => $"{CombatManager.StyleName(selectedCombatSkill)} level {dungeon.RecommendedLevel} and up";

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

        /// <summary>The pace estimate: per hour when the fight can be held, otherwise what you get before you fall.</summary>
        private string PaceText(string style)
        {
            string kills = Wins(combat.EstimatedKillsPerHour), xp = $"{combat.EstimatedXpPerHour(style):N0} {CombatManager.StyleName(style)} XP";
            bool learnsDefence = combat.StanceOf(style) != Stance.Attack;
            // Two lines of about the same length: one long one would run into the special attacks.
            if (combat.CanBeCrushedHere) return CombatManager.CrushingText.Replace("weak. ", "weak.\n") + BeforeFallNow;
            if (combat.PotionTooWeak)
                return combat.SurvivalText.Replace("at any time. ", "at any time.\n") + BeforeFallNow;
            return double.IsInfinity(combat.EstimatedSecondsToFall) || combat.EstimatedSecondsToFall >= 3600
                ? OneOrTwoLines($"About {kills}{(learnsDefence ? "," : " and")} {xp}{(learnsDefence ? $" and {combat.EstimatedXpPerHour("defence"):N0} Defense XP" : "")} an hour.", combat.SurvivalText)
                : OneOrTwoLines(combat.SurvivalText, $"That is about {kills} and {xp}.");
        }

        /// <summary>So many letters fit into one line between the special attacks and the other side.</summary>
        internal const int PaceLetters = 100;
        internal static string OneOrTwoLines(string first, string second) => first + (first.Length + second.Length >= PaceLetters ? "\n" : " ") + second;

        internal static string Wins(double count) => Mathf.RoundToInt((float)count) is var whole && whole == 1 ? "1 win" : $"{whole:N0} wins";

        /// <summary>Weak and strong sides of an enemy, told for the way the player fights: above 0 they hit harder, below 0 weaker.</summary>
        private static (string text, int good) MatchupText(CombatEnemyDefinition enemy, string style)
        {
            string name = CombatManager.StyleName(style);
            if (string.Equals(enemy.Weakness.ToString(), style, System.StringComparison.OrdinalIgnoreCase)) return ($"Weak to {name}: your hits do more", 1);
            string weak = enemy.Weakness == CombatDamageType.Neutral ? "" : $"  ·  weak to {enemy.Weakness}";
            if (string.Equals(enemy.Resistance.ToString(), style, System.StringComparison.OrdinalIgnoreCase)) return ($"Resists {name}: your hits do less{weak}", -1);
            return (weak.Length > 0 ? $"Weak to {enemy.Weakness}" + (enemy.Resistance == CombatDamageType.Neutral ? "" : $"  ·  resists {enemy.Resistance}") : "", 0);
        }

        private static string StyleLabel(string skillId) => skillId == "ranged" ? "RANGED" : skillId == "magic" ? "MAGIC" : "MELEE";

        private void ShowDeathModal(long xpLost, string skillId)
        {
            if (deathDescription != null)
                deathDescription.text = $"{combat.CurrentEnemy?.DisplayName ?? "The enemy"} was too strong.\n" + (xpLost > 0 ? $"You lost {xpLost:N0} {CombatManager.StyleName(skillId)} XP" : "You lost no XP") +
                    (combat.LastDeathItemId == null ? ". You kept all your gear." : $" and your {database.FindItem(combat.LastDeathItemId)?.DisplayName ?? combat.LastDeathItemId}.") +
                    (combat.WasCrushed ? "\n" + CombatManager.CrushedText : combat.RuleAdvice.Length > 0 ? "\n" + combat.RuleAdvice : "");
            if (combat.WasCrushed && IsStageShown) ShowCrushedLater(combat);
            else deathModal.style.display = DisplayStyle.Flex;
        }

        private const long CrushedShownMs = 1100;

        /// <summary>A crushing blow is seen first: the window would cover its number.</summary>
        private void ShowCrushedLater(CombatManager fallen) => deathModal.schedule.Execute(() =>
        {
            if (combat == fallen && fallen.IsDead) deathModal.style.display = DisplayStyle.Flex;
        }).StartingIn(CrushedShownMs);
    }
}
