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
        private readonly SupplyText stagePace;
        private readonly Label stageBlock;
        private readonly Button stanceButton;
        private readonly Label stageRespawn;
        private readonly Label enemyEmptyHint;
        private readonly Button stageRun;
        private readonly VisualElement encounterModal;
        private readonly VisualElement equipmentModal;
        private readonly ScrollView equipmentPickerItems;
        private readonly Label equipmentPickerTitle;
        private readonly Label equipmentPickerCaption;
        private readonly Button encounterOpenButton;
        private readonly Button encounterCloseButton;
        private readonly Button equipmentCloseButton;

        private readonly VisualElement combatView;
        private readonly VisualElement dungeonView;
        private ScrollView dungeonDetails, dungeonPicker;
        private int selectedDungeon;
        private readonly VisualElement deathModal;
        private readonly Label deathDescription;
        private readonly Button deathClose;
        private CombatManager combat;
        private SkillDatabase database;
        private string selectedCombatSkill = "melee";
        private readonly List<CombatAreaDefinition> areas = new();

        private int builtForNames = -1;   // and which bosses the player knew by their real name then
        private int builtForLevel = -1;   // combat level the area and dungeon lists were built for
        private readonly List<DungeonDefinition> dungeonChoices = new();
        /// <summary>The player wants to see the health potions of the shop.</summary>
        public event System.Action PotionsWanted;
        /// <summary>The player went into a dungeon, which goes on by itself from now on.</summary>
        public event System.Action DungeonEntered;
        private bool isTryingOut; // the card of the selected dungeon is asked again with every picture
        private readonly BossRuleCard enemyRule = new();

        private int selectedAreaIndex;
        private int previousEnemyHealth = -1;
        private CombatEnemyDefinition previousEnemy;
        private float hitPulse;
        private const float FlinchSeconds = .3f;
        private const float BlockDuration = .52f;
        private float blockRemaining;
        private int shownRespawn = int.MinValue;   // what the respawn label last said (see UpdateAnimation)
        // Combat and bank events only mark the panel dirty; it is redrawn at most once a frame.
        private bool refreshQueued;
        private CombatEnemyDefinition shownDetailsEnemy;
        private SecondForm shownDetailsForm;
        private Label enemyAttackStat, hitChanceStat;
        private EnemyPanel stagePanel;
        private bool shownOnPhone;
        private BarrierBar healthBar;
        public event System.Action<ItemDefinition> ItemClicked;
        public event System.Action ItemHoverEnded;

        public CombatPanel(VisualElement root)
        {
            combatStage = root.Q("combat-stage");
            combatStage.Q("combat-classes")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            ClassStrip.AddToClassList("combat-classes");
            combatStage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                bool narrow = evt.newRect.width < NarrowStage;
                if (evt.newRect.width <= 0f) return; // a hidden page has no width, and does not have to be laid out for a narrow one
                if (evt.target != combatStage || narrow == combatStage.ClassListContains("combat-stage--narrow")) return;
                combatStage.EnableInClassList("combat-stage--narrow", narrow);
            });
            ClassStrip.pickingMode = PickingMode.Ignore;
            combatStage.Add(ClassStrip); // the three stand on the board with the gear, so they are drawn after it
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
            playerPortrait.parent.RegisterCallback<GeometryChangedEvent>(evt => SizeFigures(evt.newRect));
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
            stagePace = new SupplyText("supply-text--wide");
            foreach (var cls in stageMessage.GetClasses()) stagePace.AddToClassList(cls);
            // Under the place name at the top, so it never sits on the message at the bottom.
            stagePace.style.bottom = StyleKeyword.Auto;
            stagePace.style.top = 30;
            stagePace.AddToClassList("combat-scene__pace");
            stageMessage.parent.Insert(stageMessage.parent.IndexOf(stageMessage) + 1, stagePace);
            if (stageLocation != null && !OnPhone())
            {
                // The name lies in a holder that has its place and its greatest width, so the shade behind it is only as long as the words. (A greatest width in percent on the name itself is
                // measured wrongly while it is as wide as its words.)
                var place = stageLocation.parent;
                if (!place.ClassListContains("combat-scene__place"))
                {
                    place = new VisualElement { pickingMode = PickingMode.Ignore };
                    place.AddToClassList("combat-scene__place");
                    stageLocation.parent.Add(place);
                    place.Add(stageLocation);
                }
                place.PlaceInFront(stagePace); // or the shade behind those words makes it dark
            }
            BuildChoice();
            stageBlock = root.Q<Label>("combat-stage-block");
            root.Q("combat-stance")?.RemoveFromHierarchy(); // the screen can be set up again on the same root
            stanceButton = new Button(() => combat?.ToggleStance(combat.CurrentEnemy != null ? combat.ActiveSkillId : selectedCombatSkill));
            stanceButton.name = "combat-stance";
            stanceButton.AddToClassList("button");
            stageBlock.parent.Add(stanceButton);
            stageRespawn = root.Q<Label>("combat-stage-respawn");
            enemyEmptyHint = root.Q<Label>("combat-stage-enemy-empty");
            stageRun = root.Q<Button>("combat-stage-run");
            encounterModal = root.Q("encounter-modal");
            equipmentModal = root.Q("combat-equipment-modal");
            equipmentPickerItems = root.Q<ScrollView>("combat-equipment-picker-items");
            equipmentPickerTitle = root.Q<Label>("combat-equipment-title");
            equipmentPickerCaption = root.Q<Label>("combat-equipment-caption");
            encounterOpenButton = root.Q<Button>("combat-stage-open-encounters");
            encounterCloseButton = root.Q<Button>("encounter-modal-close");
            equipmentCloseButton = root.Q<Button>("combat-equipment-close");

            combatView = root.Q("combat-view");
            dungeonView = root.Q("dungeon-view");
            deathModal = root.Q("death-modal");
            deathDescription = deathModal?.Q<Label>("death-description");
            deathClose = deathModal?.Q<Button>("death-close");
            BuildGearFoot();
            this.combatStage.style.display = DisplayStyle.None;
            this.combatView.style.display = DisplayStyle.None;
            this.dungeonView.style.display = DisplayStyle.None;
            this.encounterModal.style.display = DisplayStyle.None;
            this.equipmentModal.style.display = DisplayStyle.None;
            this.deathModal.style.display = DisplayStyle.None;
            this.encounterOpenButton.clicked += () => OpenList(shownList);
            this.encounterCloseButton.clicked += HideEncounters;
            this.equipmentCloseButton.clicked += HideEquipmentPicker;
            this.equipmentModal.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == this.equipmentModal) HideEquipmentPicker();
            });
            this.stageRun.clicked += RunAway;
            deathClose.clicked += () =>
            {
                combat?.Respawn();
                this.deathModal.style.display = DisplayStyle.None;
            };
        }

        /// <summary>The place on top of the page for the three classes and Defense (MainScreenController.Combat.cs).</summary>
        public VisualElement ClassStrip { get; } = new() { name = "combat-classes" };
        /// <summary>Under the level of Defense: the health, and when it is whole again.</summary>
        public Label HealthLine { get; } = new() { name = "combat-health-line", pickingMode = PickingMode.Ignore };

        private const float NarrowStage = 1400f, EnemyFactsHeight = 176f;

        // Both characters stand on the same floor. Leave room for the attack
        // frames, the combat log and the opposite character on narrow screens.
        private void SizeFigures(Rect scene)
        {
            if (float.IsNaN(scene.width)) return;
            float half = scene.width * .5f;
            playerPortrait.parent.EnableInClassList("combat-scene--narrow", scene.width < 700f);
            // On a computer what one knows about the enemy stands above it. For a boss that is more, so there both are a little smaller.
            stageRespawn.style.top = isBossShown && EnemyFacts is { } box ? box.layout.yMax + 4 : StyleKeyword.Null;
            float least = isBossShown && EnemyFacts is { } facts && facts.layout.yMax is var ends && ends > scene.height * .4f ? Mathf.Clamp(1 - ends / scene.height, .55f, .7f) : .7f;
            float high = OnPhone() ? scene.height : Mathf.Max(scene.height * least, isBossShown ? 0 : scene.height - EnemyFactsHeight);
            float size = Mathf.Min(half * .98f, high * 1.055f);
            float inset = (half - size) * .5f;
            playerPortrait.style.width = playerPortrait.style.height = size;
            playerPortrait.style.left = inset;
            enemyAt = size > 0 ? (half / size + .5f) * 64f - 6f : 0f; // in squares of the figure
            float foeSize = Mathf.Min(half * .95f, high * .95f);
            enemyPortrait.style.width = enemyPortrait.style.height = foeSize;
            enemyPortrait.style.right = (half - foeSize) * .5f;
        }
        private bool isBossShown;

        /// <summary>The line under the Defense level. What the health does between two fights is added by the part that knows it.</summary>
        private void RefreshHealthLine()
        {
            string line = combat.PlayerHealth < combat.PlayerMaximumHealth ? $"{combat.PlayerHealth:N0} of {combat.PlayerMaximumHealth:N0} health" : $"{combat.PlayerHealth:N0} health";
            string note = "";
            AddHealthNote(ref note);
            HealthLine.text = note.Length > 0 ? $"{line}\n{note}" : line; // the potion and when it is drunk are told by its slot
        }

        partial void AddHealthNote(ref string note);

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
            startProblem = false;
            chosenEnemy = null;
            BuildCombatView();
            BuildDungeonView();
            if (combat != null) GoToLastFight();
            RefreshState();
        }

        public void Unbind()
        {
            if (combat != null) { combat.Changed -= QueueRefresh; combat.Died -= ShowDeathModal; combat.AttackBlocked -= OnAttackBlocked; }
            combat = null;
            BindEffects(null);
            refreshQueued = areCardsTryingOut = isTryingOut = false; // what was being tried out was for the fighter who left
            pace.Forget();
            Hide();
        }

        public void Hide()
        {
            placeAhead.LetGo();
            combatStage.style.display = DisplayStyle.None;
            skillDetail.style.display = DisplayStyle.Flex;
            skillForecast.style.display = DisplayStyle.Flex;
            encounterModal.style.display = DisplayStyle.None;
            equipmentModal.style.display = DisplayStyle.None;
            ItemHoverEnded?.Invoke();
            deathModal.style.display = DisplayStyle.None;
        }

        public void ShowCombat() => OpenList(FightList.Places);
        public void ShowDungeons() => OpenList(FightList.Dungeons);

        public bool IsDeathShown => deathModal != null && deathModal.style.display == DisplayStyle.Flex;

        /// <summary>Closes the gear picker or the battle window, whichever is on top. False when neither is open.</summary>
        public bool CloseTopWindow()
        {
            if (equipmentModal.style.display == DisplayStyle.Flex) { HideEquipmentPicker(); ItemHoverEnded?.Invoke(); }
            else if (encounterModal.style.display == DisplayStyle.Flex) HideEncounters();
            else return false;
            return true;
        }

        /// <summary>Opens this place, also a closed one, and at this enemy when one is named.</summary>
        public void ShowArea(string areaId, string enemyId = null)
        {
            int index = areas.FindIndex(a => a.Id == areaId);
            if (index < 0) { ShowCombat(); return; }
            if (combat != null) PlaceChoice(); // a fight that has just ended opens the lists at its own enemy, so that comes first
            chosenEnemy = areas[index].Enemies.FirstOrDefault(e => e != null && e.Id == enemyId) ?? chosenEnemy;
            SelectArea(index);
            lookedUp = true;
            OpenList(FightList.Enemies);
            if (enemyRows.FirstOrDefault(r => r.Enemy.Id == enemyId)?.Root is not { } row) return;
            row.AddToClassList("enemy-row--wanted");
            ScrollToChoice(enemyList, row);
            row.schedule.Execute(() => row.RemoveFromClassList("enemy-row--wanted")).StartingIn(4000);
        }

        /// <summary>For the tips: the tile of a place, the row of an enemy in it, or the button Fight when that one is chosen. Null while none of them is on the screen.</summary>
        public VisualElement WayTo(string areaId, string enemyId)
        {
            if (!ChoiceOnStage) return null;
            if (shownList == FightList.Dungeons) return dungeonView.Q("dungeons-back");
            if (shownList == FightList.Enemies) return ShownArea?.Id != areaId ? enemiesView.Q("enemies-back")
                : chosenEnemy?.Id == enemyId ? fightButton : enemyRows.FirstOrDefault(r => r.Enemy.Id == enemyId)?.Root;
            return placesView.Q("place-" + areaId);
        }

        /// <summary>Where a controller begins in the list that is open: the chosen enemy, dungeon or place.</summary>
        public VisualElement NextSpot => shownList switch
        {
            FightList.Enemies => enemyRows.FirstOrDefault(r => r.Enemy == chosenEnemy)?.Root,
            FightList.Dungeons => selectedDungeon < dungeonCards.Count ? dungeonCards[selectedDungeon].Tab : null,
            _ => selectedAreaIndex < placeTiles.Count ? placeTiles[selectedAreaIndex].Root : null,
        };

        /// <summary>What to do next on the page, for the bar at the bottom.</summary>
        public string NextClick => shownList switch
        {
            FightList.Enemies => "Press Fight to start.", FightList.Dungeons => "Pick a dungeon.", _ => "Pick a place.",
        };

        /// <summary>Opens the dungeon list on this dungeon.</summary>
        public void ShowDungeon(string dungeonId)
        {
            ShowDungeons();
            int index = dungeonChoices.FindIndex(d => d.Id == dungeonId);
            if (index < 0) return;
            SelectDungeon(index);
            ScrollToChoice(dungeonPicker, dungeonCards[index].Tab);
        }

        public void ShowForSkill(string skillId)
        {
            string style = skillId == "ranged" || skillId == "magic" ? skillId : "melee";
            if (style != selectedCombatSkill) lookedUp = false;
            selectedCombatSkill = style;
            combatStage.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.None;
            skillForecast.style.display = DisplayStyle.None;
            encounterModal.style.display = DisplayStyle.None;
            equipmentModal.style.display = DisplayStyle.None;
            ItemHoverEnded?.Invoke();
            startProblem = false;
            RefreshState();
            // The page opens on the place of the last fight, also when that stands far down.
            if (ChoiceOnStage && shownList == FightList.Places && placeTiles.Count > 0) ScrollToChoice(placeList, placeTiles[LastArea()].Root);
        }

        private void HideEncounters() => encounterModal.style.display = DisplayStyle.None;

        private void RunAway()
        {
            combat?.Stop();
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
            if (areCardsTryingOut && (IsWindowOpen || ChoiceOnStage) && shownList == FightList.Enemies) RefreshSafety();
            if (isTryingOut && (IsWindowOpen || ChoiceOnStage) && selectedDungeon < dungeonCards.Count) ShowWhatToBring(dungeonCards[selectedDungeon], true);
            if (blockRemaining > 0) blockRemaining = Mathf.Max(0, blockRemaining - deltaTime);
            if (hitPulse > 0) hitPulse = Mathf.Max(0, hitPulse - deltaTime);
            // Called every frame: only move the portraits while one is on screen, so the panel
            // isn't repainted on every other screen of the game.
            if (combatStage.style.display == DisplayStyle.Flex) ShowMoves();
            stanceButton.EnableInClassList("stance--wanted", IsStageShown && combat?.IsActive == true && effects?.Moves?.IsToAnswer == true);
            bool shown = combat?.CurrentEnemy != null && combatStage.style.display == DisplayStyle.Flex;
            if (!shown) return;
            if (pace.IsWaiting) RefreshPace(combat.CurrentEnemy, combat.ActiveSkillId); else ShowSupplies(); // one after the other: both take their time after new gear
            if (stageRespawn != null)
            {
                // Only touch the label when what it says changes (once a second while counting down):
                // a new string every frame is garbage, and each text change re-lays out the stage.
                bool defeated = combat.IsEnemyDefeated;
                int respawn = !defeated ? -2 : combat.IsEnemyRespawning ? Mathf.CeilToInt(combat.EnemyRespawnSecondsRemaining) : -1;
                if (respawn != shownRespawn)
                {
                    shownRespawn = respawn;
                    stageRespawn.style.display = defeated ? DisplayStyle.Flex : DisplayStyle.None;
                    if (defeated)
                        stageRespawn.text = respawn >= 0 ? $"Beaten! The next {(combat.IsBetweenRuns ? "run begins" : "one comes")} in {respawn}s" : "Beaten! The dungeon is cleared";
                }
            }
            bool moves = animate && GameSettings.FightEffects;
            MoveFighter(time, deltaTime, moves);
            float breath = animate && !combat.IsEnemyDefeated ? (Mathf.Sin(time * 2.7f) + 1f) * .5f : 0f;
            float hit = moves ? Mathf.Clamp01(hitPulse / FlinchSeconds) : 0f;
            float recoil = Flinch(1f - hit);
            enemyPortrait.style.translate = new Translate(14f * recoil, -3f * recoil);
            float grown = formChange?.Grown ?? 1f;
            enemyPortrait.style.scale = new Scale(new Vector2(grown * (1f + breath * .024f + recoil * .05f), grown * (1f + breath * .018f - recoil * .06f)));
            enemyPortrait.tintColor = combat.IsEnemyDefeated ? new Color(.45f, .47f, .45f, .8f)
                : Color.Lerp(combat.IsGolden ? GoldenTint : new Color(.96f, .93f, .91f), new Color(1f, .52f, .34f), hit * hit);
            ShowGolden(time, animate);
        }

        // The enemy is thrown back at once when it is hit, and comes back slowly. 0 to 1.
        private static float Flinch(float part) => part < .15f ? part / .15f : (1f - part) * (1f - part) / .7225f;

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
            else if (combat.EnemyHealth < previousEnemyHealth) hitPulse = FlinchSeconds;
            previousEnemy = combat.CurrentEnemy;
            previousEnemyHealth = combat.EnemyHealth;
            PlaceChoice();
            RefreshCombatStage();
            if (!IsWindowOpen && !ChoiceOnStage) return; // nobody sees the lists of fights now
            if (shownList == FightList.Places) RefreshPlaces();
            else if (shownList == FightList.Enemies) RefreshEnemies();
            else RefreshDungeonGates();
        }

        // The number and the bar on the card of the fight.
        private void ShowPlayerHealth(string style)
        {
            shownHealth = combat.PlayerHealth;
            playerHealth.text = $"{shownHealth:N0} / {combat.PlayerMaximumHealth:N0} HP";
            healthBar.Set(shownHealth, combat.PlayerMaximumHealth, combat.BarrierNow(style), combat.MaximumBarrierFor(style), combat.DrinksBelow);
        }

        private int shownHealth;
        private string paceWords = "", shownPaceWords;
        private IReadOnlyList<Supply> shownSupplies;
        private (ItemDefinition potion, ItemDefinition ammo) shownNext; // their pictures stand beside the times

        private readonly FightLine<string> pace = new();

        private void RefreshPace(CombatEnemyDefinition enemy, string style)
        {
            string words = "";
            if (enemy == null || !combat.IsActive) pace.Forget();
            else if (!pace.Read(combat, Time.unscaledTimeAsDouble, () => PaceText(style))) return;
            else words = pace.Shown;
            if (enemy != null && !combat.IsDead && !combat.CanBeCrushedHere && combat.NoArmourNote(style) is { Length: > 0 } bare) words += (words.Length > 0 ? "\n" : "") + bare;
            paceWords = words;
            ShowSupplies(); // written once, with the times below it: a text that changes twice is laid out twice
        }

        // How long the potions and the arrows last runs down every second, also when nothing else changes.
        private void ShowSupplies()
        {
            var supplies = combat?.IsActive == true ? combat.SuppliesNow : null;
            var next = combat?.IsActive == true ? (combat.NextPotion, combat.AmmoInUse) : default;
            if (supplies == shownSupplies && paceWords == shownPaceWords && next == shownNext) return; // the same list as long as nothing in it changes
            (shownSupplies, shownPaceWords, shownNext) = (supplies, paceWords, next);
            stagePace.Show(paceWords, supplies, combat, combat?.ActiveSkillId);
            int rows = (paceWords.Length > 0 ? paceWords.Split('\n').Length : 0) + (supplies?.Count > 0 ? 1 : 0);
            stagePace.parent.EnableInClassList("combat-scene--many-words", rows > 2); // the warning of a boss stands below them
            SetDisplay(stagePace, rows > 0);
        }

        private void RefreshCombatStage()
        {
            var enemy = combat.CurrentEnemy;
            bool hasEnemy = enemy != null;
            playerPortrait.parent.EnableInClassList("combat-scene--engaged", hasEnemy);
            string style = hasEnemy ? combat.ActiveSkillId : selectedCombatSkill;
            playerName.text = $"{CombatManager.StyleName(style)}, level {combat.StyleLevel(style)}";
            // The small slots have no room for words, so the kind that is drunk now is named here too.
            potionCaption.text = $"You drink a potion at {combat.DrinksBelow:N0} HP{(combat.NextPotion is { } next ? $" · now {next.DisplayName}" : "")}";
            RefreshHealthLine();
            potionCaption.tooltip = $"At {combat.AutoPotionPercent}% of your health or below, when there is a potion in the potion slot.";
            healthBar ??= new BarrierBar(playerHealthFill, "combat-health-card__fill", potionThreshold);
            ShowPlayerHealth(style);
            playerHealthFill.parent.tooltip = BarrierBar.Text(combat.BarrierNow(style), combat.MaximumBarrierFor(style)) + $"With a potion in the slot, you drink when your health falls to {combat.DrinksBelow:N0}." +
                (combat.NextPotionMilestone > 0 ? $" From Defense {combat.NextPotionMilestone} on, you drink a little sooner." : " That is as early as Defense can make it.");
            enemyName.text = !hasEnemy ? "No enemy yet" : combat.IsGolden ? $"Golden {enemy.DisplayName}, level {enemy.Level}. 10 times the gold" : $"{EnemyShownName}, level {enemy.Level}";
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
            RefreshPace(enemy, style);
            stageBlock.text = $"{combat.EquippedGuardFor(style)} defense" + (gearFootOnBoard == true ? "\n" : " · ") + (style == "ranged" ? $"Evasion {combat.EvasionFor(style)}%"
                : style == "magic" ? $"Barrier {combat.MaximumBarrierFor(style):N0} HP" : $"Block {combat.BlockChanceFor(style)}%");
            stageBlock.tooltip = $"Defense makes every hit smaller. {ClassDefence.Explain(style)}";
            stanceButton.text = $"Stance: {GuardRules.Name(style, combat.StanceOf(style))}";
            Signs.PutOn(stanceButton, Signs.Of(style, combat.StanceOf(style)));
            stanceButton.tooltip = StanceHelp(style);
            stageRun.tooltip = combat.RunAwayText;
            stageRun.SetEnabled(combat.IsActive);
            stageRun.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            stageLocation.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            // "Fighting ..." stands in the bar below already. On a computer only news come into the painting.
            bool isNews = !string.IsNullOrEmpty(combat.LastMessage) && (OnPhone() || !combat.LastMessage.StartsWith("Fighting ", System.StringComparison.Ordinal));
            stageMessage.style.display = isNews ? DisplayStyle.Flex : DisplayStyle.None;
            if (!hasEnemy && stageRespawn != null)
            {
                stageRespawn.style.display = DisplayStyle.None;
                shownRespawn = -2;
            }
            DressFigure(style);
            playerPortrait.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            if (combat.Form == null) formChange?.Stop();
            fightAhead.Ask(combat.ActiveDungeon);
            enemyPortrait.image = hasEnemy ? EnemyShownPicture : null;
            enemyPortrait.style.display = hasEnemy ? DisplayStyle.Flex : DisplayStyle.None;
            enemyPortrait.style.scale = new Scale(new Vector2(1f, 1f));
            enemyPortrait.tintColor = hasEnemy && combat.IsEnemyDefeated ? new Color(.45f, .47f, .45f, .8f) : combat.IsGolden ? GoldenTint : new Color(.96f, .93f, .91f);
            enemyEmptyHint.style.display = hasEnemy ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshEquipmentSlots(selectedCombatSkill);
            typePicker.Refresh(combat, style);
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

        private void RefreshEnemyDetails(CombatEnemyDefinition enemy)
        {
            // In a dungeon the rule of its boss stands here from the first wave on: there is still time to get ready.
            if (enemyRule.parent == null) enemyStatRows.parent.Insert(enemyStatRows.parent.IndexOf(enemyStatRows), enemyRule);
            enemyRule.Show(enemy == null ? null : combat.DungeonRule, combat.ActiveSkillId, combat, database);
            bool phone = OnPhone();
            if (enemy != null && !phone) (stagePanel ??= new EnemyPanel(typePicker.ToggleWheel)).Show(combat, enemy, combat.ActiveSkillId);
            // Only the numbers can change: the rest is rebuilt when the enemy changes.
            if (enemy != null && enemy == shownDetailsEnemy && ShownForm == shownDetailsForm && phone == shownOnPhone)
            {
                if (enemyAttackStat != null) enemyAttackStat.text = AttackStatText(enemy);
                if (hitChanceStat != null) hitChanceStat.text = HitChanceText(enemy);
                return;
            }
            shownOnPhone = phone;
            shownDetailsEnemy = enemy;
            shownDetailsForm = ShownForm;
            enemyAttackStat = hitChanceStat = null;
            enemyStatRows.Clear();
            enemyDropRows.Clear();
            if (enemy == null) return;
            // Its level and health stand above its picture already.
            if (!phone) enemyStatRows.Add(stagePanel);
            else
            {
                enemyAttackStat = AddEnemyStat("Hits you for", AttackStatText(enemy), "attack");
                AddEnemyStat("Armor", enemy.Armour.ToString(), "quiet");
                AddEnemyStat("Magic ward", enemy.MagicWard.ToString(), "quiet");
                if (enemy.Spot.Element is { } element) AddEnemyStat("Element", DamageWords.Name(element), "element");
                AddEnemyStat("Weak to", MonsterBook.WeaknessText(enemy), "weak").parent.tooltip = $"{DamageWords.WeakTo(enemy.Spot)} {enemy.Spot.Why}".Trim();
                if (enemy.Spot.CanBeMissed)
                {
                    AddEnemyStat("Resists", MonsterBook.ResistsText(enemy), "resists").parent.tooltip = $"{DamageWords.ElementAndDodge(enemy.Spot)} {enemy.Spot.WhyWrong}".Trim();
                    hitChanceStat = AddEnemyStat("You hit", HitChanceText(enemy), "chance");
                }
            }
            var moves = shownDetailsForm?.Moves ?? BossMoves.Of(enemy.Id);
            isBossShown = !phone && (moves.Count > 0 || combat.DungeonRule != null);
            playerPortrait.parent.EnableInClassList("combat-scene--boss", isBossShown); // its box is closer together, so that all of it is seen at once
            SizeFigures(playerPortrait.parent.layout);
            foreach (var move in moves)
            {
                var row = AddEnemyStat(phone ? "Boss move" : move == moves[0] ? "Moves" : "", move.Name, "move").parent;
                row.tooltip = $"{move.Name}: {move.Text}";
                if (Signs.Of(move) is { } sign) row.Insert(1, Signs.Picture(sign, "combat-stat-row__sign"));
            }
            var xp = AddEnemyStat("XP a win", enemy.ExperienceReward.ToString("N0"), "xp").parent;
            if (!phone) enemyDropRows.Add(xp); // on one line with what it leaves behind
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

        private string HitChanceText(CombatEnemyDefinition enemy) => $"{combat.HitChance(enemy, combat.ActiveSkillId)}%";

        private Label AddEnemyStat(string name, string value, string kind)
        {
            var row = new VisualElement();
            row.AddToClassList("combat-stat-row");
            row.AddToClassList("combat-stat-row--" + kind);
            var nameLabel = new Label(name);
            nameLabel.AddToClassList("combat-stat-row__name");
            var valueLabel = new Label(value);
            valueLabel.AddToClassList("combat-stat-row__value");
            row.Add(nameLabel);
            row.Add(valueLabel);
            enemyStatRows.Add(row);
            return valueLabel;
        }

        /// <summary>What a locked place asks for: green what the player has already, red only what is missing.</summary>
        private static string NeedsText(string level, bool levelMet, string gate) =>
            $"<color={(levelMet ? "#9ed788" : "#ff9186")}>{level}</color>" + (gate.Length > 0 ? $"\n<color=#ff9186>{gate}</color>" : "");

        /// <summary>What an hour brings at the pace of now, and what is wrong. A fight that is lost in a moment has only the warning.</summary>
        private string PaceText(string style)
        {
            string warning = combat.SurvivalText;
            // Two lines of about the same length: one long one would run into the special attacks.
            if (combat.CanBeCrushedHere) return warning.Replace("weak. ", "weak.\n");
            if (combat.PotionTooWeak) return warning.Replace("at any time. ", "at any time.\n");
            if (combat.IsLostSoon) return warning;
            string kills = Wins(combat.WinsAtThisPace), xp = $"{combat.XpAtThisPace(style):N0} {CombatManager.StyleName(style)} XP";
            bool learnsDefence = combat.StanceOf(style) != Stance.Attack;
            return OneOrTwoLines($"About {kills}{(learnsDefence ? "," : " and")} {xp}{(learnsDefence ? $" and {combat.XpAtThisPace("defence"):N0} Defense XP" : "")} an hour.", warning);
        }

        /// <summary>So many letters fit into one line between the special attacks and the other side.</summary>
        internal const int PaceLetters = 100;
        internal static string OneOrTwoLines(string first, string second) => first.Length == 0 || second.Length == 0 ? first + second : first + (first.Length + second.Length >= PaceLetters ? "\n" : " ") + second;

        internal static string Wins(double count) => Mathf.RoundToInt((float)count) is var whole && whole == 1 ? "1 win" : $"{whole:N0} wins";


        private void ShowDeathModal(long xpLost, string skillId)
        {
            if (deathDescription != null)
                deathDescription.text = $"{combat.CurrentEnemy?.DisplayName ?? "The enemy"} was too strong.\n" + (xpLost > 0 ? $"You lost {xpLost:N0} {CombatManager.StyleName(skillId)} XP" : "You lost no XP") +
                    (combat.LastDeathItemId == null ? ". You kept all your gear." : $" and your {database.FindItem(combat.LastDeathItemId)?.DisplayName ?? combat.LastDeathItemId}.") +
                    (combat.WasCrushed ? "\n" + CombatManager.CrushedText : combat.RuleAdvice.Length > 0 ? "\n" + combat.RuleAdvice : "") + "\n" + CombatManager.AfterFallText;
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
