using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Save;
using Pachari.Skills;
using Pachari.Town;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Main screen for the loaded profile: every skill grouped on the left with its level out of 99,
    /// and the selected skill's details, XP bar and actions (e.g. Mine stone, Mine coal) on the right.
    /// Clicking an unlocked action starts it; clicking it again stops it.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public partial class MainScreenController : MonoBehaviour
    {
        [SerializeField] private GameManager game;

        [Header("Camp art (Art/Camp/build_camp.py)")]
        [SerializeField] private CampArt campArt = new();

        [Header("Town art (Art/Town/build_town.py)")]
        [SerializeField] private TownArt townArt = new();

        [Header("Button icons (Art/Icons/build_icons.py)")]
        [SerializeField] private Texture2D campIcon;
        [SerializeField] private Texture2D townIcon;
        [SerializeField] private Texture2D bankIcon;
        [SerializeField] private Texture2D questIcon;
        [SerializeField] private Texture2D shopIcon;

        // State of the loaded profile; null while on profile select.
        private PlayerSkills playerSkills;
        private Inventory inventory;
        private EquipmentLoadout equipment;
        private PassiveFarming farming;
        private ActionRunner runner;
        private CombatManager combat;
        private CombatPanel combatPanel;

        private SkillDatabase database => game != null ? game.Database : null;

        private readonly Dictionary<string, SkillRow> rows = new();
        private readonly Dictionary<SkillAction, ActionCard> cards = new();
        private SkillDefinition selected;

        // The UI tree whose buttons are already hooked up: re-enabling this component must not
        // add the click handlers a second time (each click would then fire twice).
        private VisualElement wiredRoot;
        private VisualElement mainScreen, welcomeModal, skillDetail, skillDetailHost, skillBackdrop;
        private VisualElement equipmentDrawer, skillEquipmentModal, skillEquipmentPickerItems;
        private VisualElement farmingPanel, farmingPlotList, actionsSection, skillForecast, forecastOutputList;
        private Button equipmentToggle;
        private Button skillEquipmentClose, skillEquipmentUnequip;
        private Label skillEquipmentTitle, skillEquipmentCaption, skillEquipmentCount;
        private TextField skillEquipmentSearch;
        private EquipmentSlot? skillEquipmentPickerSlot;
        private Button soundButton, musicButton, sfxButton;
        private Slider musicVolume, sfxVolume;
        private VisualElement soundPanel;
        private BankView bank;
        private ItemCatalogView catalog;
        private Button debugButton;
        private CampView camp;
        private VisualElement campRow;
        private Label campRowCount;
        private bool campPreviewFull;
        private TownView town;
        private VisualElement townRow;
        private Label townRowCount;
        private string localName = "";
        private VisualElement bankRow;
        private Label bankRowCount;
        private VisualElement questRow, shopRow, questView, shopView, questList, shopList, shopCategories;
        private Label questRowCount, shopGold, shopStatus, questActBanner, questBoardStatus;
        private Button questActiveButton, questAllButton, questCompletedButton;
        private QuestJournalView questViewMode = QuestJournalView.Active;
        private Button shopMerchantButton, merchantToastOpen, merchantToastClose, merchantClose, debugSpawnMerchantButton, debugAddGoldButton;
        private VisualElement merchantToast, merchantModal, merchantGoods;
        private VisualElement itemToastStack;
        private readonly Dictionary<string, ItemToastState> itemToasts = new(StringComparer.Ordinal);
        private readonly List<ItemToastState> itemToastOrder = new();
        private Image merchantPortrait, merchantToastPortrait;
        private Label merchantGold, merchantStatus, merchantCountdown;
        private Texture2D merchantPortraitTexture;
        private string shopSelectedCategory;
        private string shopPreferredCategory;
        private Label profileName, welcomeTitle, welcomeBody, goldBalance;
        private Label totalLevel, statusText;
        private VisualElement statusBarFill;
        private VisualElement uiRoot, skillHoverTooltip, skillHoverProgressFill;
        private Image skillHoverIcon;
        private Label skillHoverName, skillHoverLevel, skillHoverRemaining;
        private SkillDefinition hoveredSkill;
        private ScrollView skillList;
        private VisualElement headerNav;   // Camp, Town, Bank, Quests and Shop, beside the title
        private VisualElement detailBadge;
        private Image detailBadgeIcon;
        private Label detailBadgeLetter, detailName, detailGroup, detailDescription;
        private Label equipmentBonuses;
        private VisualElement equipmentList;
        private readonly Dictionary<EquipmentSlot, EquipmentCard> equipmentCards = new();
        private VisualElement actionList;
        private VisualElement actionsBrowser;
        private VisualElement actionTabs;
        // Skill id -> the action tab last picked there (such as Alchemy's Health Potions).
        private readonly Dictionary<string, string> actionCategoryBySkill = new();
        private VisualElement actionActorStage;
        private Image actionActorImage;
        private Label actionsEmpty;
        private Label actionsHint;
        private DropdownField forecastActionPicker, forecastTargetPicker;
        private Label forecastCurrentAction, forecastXpRate, forecastEta, forecastMethod;
        private readonly List<SkillAction> forecastActions = new();
        private readonly List<int> forecastGoalLevels = new();
        private readonly Dictionary<string, string> forecastActionBySkill = new();
        private readonly Dictionary<string, int> forecastGoalBySkill = new();
        private readonly Dictionary<string, Texture2D> actionStampCache = new();
        private GameSession currentSession;
        private float farmingRefreshTimer;
        private float forecastRefreshTimer;
        private float merchantUiTimer;
        private float merchantToastTimer;
        private float foodBuffUiTimer;
        private bool wasMerchantPresent;
        private bool forecastDirty;
        // The skill whose worker is on the scene (null: none). The stage is laid out only when it changes.
        private string ambientShownFor;
        private readonly List<ForecastRow> forecastRows = new();
        private Label forecastEmpty;
        private static readonly List<string> GoalLevelChoices = BuildGoalLevelChoices();

        private sealed class ForecastRow
        {
            public VisualElement Root;
            public Image Icon;
            public Label Fallback, Name, Rate;
            public ItemDefinition Item;
        }
        private bool updatingForecastPickers;
        // One action completion changes the bank several times (ingredients out, output in);
        // the panels that depend on it are refreshed once, on the next frame.
        private bool bankDirty;
        private bool skillEquipmentPickerDirty;
        private bool questsDirty;
        private float shownProgress = -1f;

        private sealed class SkillRow
        {
            public SkillDefinition Skill;
            public VisualElement Root;
            public Label Name, Level;
            public VisualElement BarFill;
            public Label Percent;
        }

        private sealed class EquipmentCard
        {
            public Button Button;
            public Image Icon;
            public string Info;
        }

        // Paper-doll layout of a skill's loadout: head on top, then chest, legs and boots down the
        // middle, the weapon/tool and accessory on the left, the two rings on the right.
        private static readonly EquipmentSlot?[][] EquipmentLayout =
        {
            new EquipmentSlot?[] { null, EquipmentSlot.Helmet, null },
            new EquipmentSlot?[] { EquipmentSlot.Tool, EquipmentSlot.Chest, EquipmentSlot.Ring1 },
            new EquipmentSlot?[] { EquipmentSlot.Accessory, EquipmentSlot.Legs, EquipmentSlot.Ring2 },
            new EquipmentSlot?[] { null, EquipmentSlot.Boots, null },
        };
        private Label equipmentInfo;
        private EquipmentSlot? hoveredSlot;

        private sealed class FarmingPlotCard
        {
            public VisualElement Root;
            public VisualElement Header;
            public VisualElement ArtPanel;
            public VisualElement Soil;
            public VisualElement ProgressTrack;
            public VisualElement ProgressFill;
            public Image ArtImage;
            public Label State;
            public Label ArtName;
            public Label GrowthCaption;
            public Label GrowthTime;
            public Label Heading;
            public Label Status;
            public Label Supplies;
            public DropdownField Crop;
            public Button Plant;
            public List<FarmingCropDefinition> Crops = new();
        }

        private sealed class ActionCard
        {
            public VisualElement Root;
            public Image Icon;
            public Label Owned;
            public VisualElement OwnedRow;
            public Label Lock;
            public VisualElement Materials;
            public List<NeedRow> Needs;
            public VisualElement BarFill;
        }

        private sealed class NeedRow
        {
            public VisualElement Root;
            public Label Have;
            public string ItemId;
            public int Quantity;
            public string Tooltip;
            public bool IsDrop;     // something the action gives, never "missing"
        }

        private sealed class ItemToastState
        {
            public string ItemId;
            public VisualElement Root;
            public Label Gain;
            public Label BankCount;
            public long AmountGained;
            public float ExpiresAt;
            public float RemoveAt;
            public VisualElement Timer;   // thin bar along the bottom that runs down until it leaves
        }

        private void OnEnable()
        {
            if (game == null) game = GetComponent<GameManager>();

            var root = GetComponent<UIDocument>().rootVisualElement;
            uiRoot = root;
            mainScreen = root.Q("main-screen");
            welcomeModal = root.Q("welcome-modal");
            welcomeTitle = root.Q<Label>("welcome-title");
            welcomeBody = root.Q<Label>("welcome-body");
            profileName = root.Q<Label>("profile-name");
            goldBalance = root.Q<Label>("gold-balance");
            clockTime = root.Q<Label>("clock-time");
            clockDate = root.Q<Label>("clock-date");
            totalLevel = root.Q<Label>("total-level");
            statusText = root.Q<Label>("status-text");
            statusBarFill = root.Q("status-bar-fill");
            skillList = root.Q<ScrollView>("skill-list");
            skillHoverTooltip = root.Q("skill-hover-tooltip");
            skillHoverIcon = root.Q<Image>("skill-hover-icon");
            skillHoverName = root.Q<Label>("skill-hover-name");
            skillHoverLevel = root.Q<Label>("skill-hover-level");
            skillHoverRemaining = root.Q<Label>("skill-hover-remaining");
            skillHoverProgressFill = root.Q("skill-hover-progress-fill");
            headerNav = root.Q("header-nav");
            detailBadge = root.Q("detail-badge");
            detailBadgeLetter = root.Q<Label>("detail-badge-letter");
            detailBadgeIcon = root.Q<Image>("detail-badge-icon");
            equipmentBonuses = root.Q<Label>("equipment-bonuses");
            equipmentList = root.Q("equipment-list");
            equipmentDrawer = root.Q("equipment-drawer");
            equipmentToggle = root.Q<Button>("equipment-toggle");
            skillEquipmentModal = root.Q("skill-equipment-modal");
            skillEquipmentTitle = root.Q<Label>("skill-equipment-title");
            skillEquipmentCaption = root.Q<Label>("skill-equipment-caption");
            skillEquipmentCount = root.Q<Label>("skill-equipment-count");
            skillEquipmentSearch = root.Q<TextField>("skill-equipment-search");
            skillEquipmentPickerItems = root.Q("skill-equipment-picker-items");
            skillEquipmentClose = root.Q<Button>("skill-equipment-close");
            skillEquipmentUnequip = root.Q<Button>("skill-equipment-unequip");
            farmingPanel = root.Q("farming-panel");
            farmingPlotList = root.Q("farming-plot-list");
            actionsSection = root.Q("actions-section");
            skillDetailHost = root.Q("skill-detail-host");
            skillBackdrop = root.Q("skill-backdrop");
            skillForecast = root.Q("skill-forecast");
            forecastActionPicker = root.Q<DropdownField>("forecast-action");
            forecastTargetPicker = root.Q<DropdownField>("forecast-target");
            forecastCurrentAction = root.Q<Label>("forecast-current-action");
            forecastXpRate = root.Q<Label>("forecast-xp-rate");
            forecastEta = root.Q<Label>("forecast-eta");
            forecastMethod = root.Q<Label>("forecast-method");
            forecastOutputList = root.Q("forecast-output-list");
            // Output rows are reused between refreshes; start again with a fresh (or re-enabled) tree.
            forecastOutputList?.Clear();
            forecastRows.Clear();
            forecastEmpty = null;
            ambientShownFor = null;
            detailName = root.Q<Label>("detail-name");
            detailGroup = root.Q<Label>("detail-group");
            detailDescription = root.Q<Label>("detail-description");
            actionList = root.Q("action-list");
            actionList.RegisterCallback<GeometryChangedEvent>(_ => FitCardsToWidth(actionList));
            actionsBrowser = root.Q("actions-browser");
            actionTabs = root.Q("action-tabs");
            actionActorStage = root.Q("action-actor-stage");
            actionActorImage = root.Q<Image>("action-actor-image");
            actionActorStage.RegisterCallback<GeometryChangedEvent>(_ => FitWorkerToScene());
            equipmentDrawer.RegisterCallback<GeometryChangedEvent>(_ => FitWorkerToScene());
            if (actionActorImage != null) { actionActorImage.scaleMode = ScaleMode.ScaleToFit; actionActorImage.tintColor = Color.white; }
            questView = root.Q("quest-view");
            questList = root.Q("quest-list");
            questActBanner = root.Q<Label>("quest-act-banner");
            questBoardStatus = root.Q<Label>("quest-board-status");
            questActiveButton = root.Q<Button>("quest-tab-active");
            questAllButton = root.Q<Button>("quest-tab-all");
            questCompletedButton = root.Q<Button>("quest-tab-completed");
            shopView = root.Q("shop-view");
            shopList = root.Q("shop-list");
            shopCategories = root.Q("shop-categories");
            shopGold = root.Q<Label>("shop-gold");
            shopStatus = root.Q<Label>("shop-status");
            shopMerchantButton = root.Q<Button>("shop-merchant-button");
            merchantToast = root.Q("merchant-toast");
            itemToastStack = root.Q("item-toast-stack");
            actionActorStage.RegisterCallback<GeometryChangedEvent>(_ => PositionItemToasts());
            actionActorImage.RegisterCallback<GeometryChangedEvent>(_ => PositionItemToasts());
            skillDetailHost.RegisterCallback<GeometryChangedEvent>(_ => PositionItemToasts());
            equipmentDrawer.RegisterCallback<GeometryChangedEvent>(_ => PositionItemToasts());
            merchantToastOpen = root.Q<Button>("merchant-toast-open");
            merchantToastClose = root.Q<Button>("merchant-toast-close");
            merchantToastPortrait = root.Q<Image>("merchant-toast-portrait");
            merchantModal = root.Q("merchant-modal");
            merchantPortrait = root.Q<Image>("merchant-portrait");
            merchantGold = root.Q<Label>("merchant-gold");
            merchantStatus = root.Q<Label>("merchant-status");
            merchantCountdown = root.Q<Label>("merchant-countdown");
            merchantGoods = root.Q("merchant-goods");
            merchantClose = root.Q<Button>("merchant-close");
            merchantPortraitTexture = Resources.Load<Texture2D>("Pachari/TravelingMerchant");
            if (merchantPortrait != null) merchantPortrait.image = merchantPortraitTexture;
            if (merchantToastPortrait != null) merchantToastPortrait.image = merchantPortraitTexture;
            actionsEmpty = root.Q<Label>("actions-empty");
            actionsHint = root.Q<Label>("actions-hint");
            InitializeCraftingUi(root);
            BuildEquipmentTooltip(root);
            skillDetail = root.Q("skill-detail");
            soundButton = root.Q<Button>("sound-button");
            soundPanel = root.Q("sound-panel");
            musicButton = root.Q<Button>("music-button");
            musicVolume = root.Q<Slider>("music-volume");
            sfxButton = root.Q<Button>("sfx-button");
            sfxVolume = root.Q<Slider>("sfx-volume");
            SetupGameSettingsUi(root);
            SetupSkillExpansionUi(root);
            SetupOnlineUi(root);
            bank = new BankView(root.Q("bank-view")) { Visible = false };
            catalog = new ItemCatalogView(root.Q("catalog-view")) { Visible = false };
            catalog.ItemHovered += ShowEquipmentTooltip;
            catalog.ItemHoverEnded += ScheduleEquipmentTooltipHide;
            debugButton = root.Q<Button>("debug-button");
            // A developer tool: shown in the editor and development builds only.
            if (debugButton != null) SetDisplay(debugButton, Debug.isDebugBuild);
            camp?.Dispose();
            camp = new CampView(root.Q("camp-view"), campArt)
                { Visible = false };
            town?.Dispose();
            town = new TownView(root.Q("town-view"), townArt) { Visible = false };
            town.SelectionChanged += RefreshDebugTools;

            if (wiredRoot != root)
            {
                wiredRoot = root;
                combatPanel = new CombatPanel(root);
                combatPanel.ItemHovered += ShowEquipmentTooltip;
                combatPanel.ItemHoverEnded += ScheduleEquipmentTooltipHide;
                root.Q<Button>("profiles-button").clicked += () => game.ExitToProfiles();
                if (soundButton != null) soundButton.clicked += () => SetSoundPanelOpen(!IsSoundPanelOpen);
                HookGameSettingsUi();
                HookSkillExpansionUi();
                if (debugButton != null) debugButton.clicked += ShowCatalog;
                // Clicking anywhere outside the open sound panel closes it.
                root.RegisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);
                if (musicButton != null) musicButton.clicked += () => MusicPlayer.Muted = !MusicPlayer.Muted;
                if (sfxButton != null) sfxButton.clicked += () => SoundEffects.Muted = !SoundEffects.Muted;
                // Dragging a slider sets the volume; moving it up from silence also unmutes.
                musicVolume?.RegisterValueChangedCallback(e =>
                {
                    MusicPlayer.Volume = e.newValue;
                    if (e.newValue > 0f && MusicPlayer.Muted) MusicPlayer.Muted = false;
                });
                sfxVolume?.RegisterValueChangedCallback(e =>
                {
                    SoundEffects.Volume = e.newValue;
                    if (e.newValue > 0f && SoundEffects.Muted) SoundEffects.Muted = false;
                });
                // Let go of the effects slider: play a sound at the new level as a sample.
                sfxVolume?.RegisterCallback<PointerCaptureOutEvent>(_ => SoundEffects.PlayAction(SampleSkillId));
                root.Q<Button>("welcome-close").clicked += () => welcomeModal.style.display = DisplayStyle.None;
                if (questActiveButton != null) questActiveButton.clicked += () => SetQuestView(QuestJournalView.Active);
                if (questAllButton != null) questAllButton.clicked += () => SetQuestView(QuestJournalView.All);
                if (questCompletedButton != null) questCompletedButton.clicked += () => SetQuestView(QuestJournalView.Completed);
                if (shopMerchantButton != null) shopMerchantButton.clicked += ShowMerchant;
                if (merchantToastOpen != null) merchantToastOpen.clicked += ShowMerchant;
                if (merchantToastClose != null) merchantToastClose.clicked += () => SetDisplay(merchantToast, false);
                if (merchantClose != null) merchantClose.clicked += CloseMerchant;
                equipmentToggle.clicked += ToggleEquipmentDrawer;
                root.Q<Button>("equipment-close").clicked += ToggleEquipmentDrawer;
                if (skillEquipmentClose != null) skillEquipmentClose.clicked += CloseSkillEquipmentPicker;
                if (skillEquipmentUnequip != null) skillEquipmentUnequip.clicked += UnequipFromSkillEquipmentPicker;
                skillEquipmentSearch?.RegisterValueChangedCallback(_ => RefreshSkillEquipmentPicker());
                skillEquipmentModal?.RegisterCallback<PointerDownEvent>(OnSkillEquipmentModalPointerDown);
                forecastActionPicker.RegisterValueChangedCallback(_ => OnForecastActionChanged());
                forecastTargetPicker.RegisterValueChangedCallback(_ => OnForecastTargetChanged());
                SetUpDebugTools(root);
                SetUpPhoneLayout(root);
                // A soft click for anything clickable: buttons, skill rows, action cards and item tiles.
                root.RegisterCallback<ClickEvent>(e =>
                {
                    for (var ve = e.target as VisualElement; ve != null; ve = ve.parent)
                        if (ve is Button || ve.ClassListContains("skill-row") || ve.ClassListContains("action-card")
                            || ve.ClassListContains("bank-slot") || ve.ClassListContains("badge")
                            || ve.ClassListContains("town-building"))
                        {
                            SoundEffects.PlayUi();
                            return;
                        }
                }, TrickleDown.TrickleDown);
            }

            welcomeModal.style.display = DisplayStyle.None;
            SetSoundPanelOpen(false);
            MusicPlayer.MutedChanged += OnMusicMutedChanged;
            OnMusicMutedChanged(MusicPlayer.Muted);
            musicVolume?.SetValueWithoutNotify(MusicPlayer.Volume);
            SoundEffects.MutedChanged += OnSfxMutedChanged;
            OnSfxMutedChanged(SoundEffects.Muted);
            sfxVolume?.SetValueWithoutNotify(SoundEffects.Volume);
            game.SessionStarted += OnSessionStarted;
            game.SessionEnded += OnSessionEnded;

            if (game.Current != null) Bind(game.Current);
            else mainScreen.style.display = DisplayStyle.None;
        }

        private void OnDisable()
        {
            camp?.Dispose();
            camp = null;
            town?.Dispose();
            town = null;
            MusicPlayer.AtCamp = false;
            Unbind();
            UnbindLobby();
            MusicPlayer.MutedChanged -= OnMusicMutedChanged;
            SoundEffects.MutedChanged -= OnSfxMutedChanged;
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= OnSessionEnded;
        }

        private void OnDestroy()
        {
            ClearSettingsHooks();
            PachariLocalization.ClearLabels();
            foreach (var stamp in actionStampCache.Values)
                if (stamp != null) Destroy(stamp);
            actionStampCache.Clear();

        }

        // Header clock: the player's local time with the date under it, redrawn when the minute changes.
        private Label clockTime, clockDate;
        private int clockMinute = -1;

        private void RefreshClock()
        {
            if (clockTime == null) return;
            var now = DateTime.Now;
            int minute = now.Hour * 60 + now.Minute;
            if (minute == clockMinute) return;
            clockMinute = minute;
            clockTime.text = now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
            if (clockDate != null) clockDate.text = now.ToString("ddd, MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void Update()
        {
            UpdatePhoneLayout();
            TickSkillExpansionUi(Time.unscaledDeltaTime);
            RefreshClock();
            UpdateItemToasts();
            TickResourceChangeTracker(Time.unscaledDeltaTime);
            foodBuffUiTimer += Time.unscaledDeltaTime;
            if (foodBuffUiTimer >= 1f)
            {
                foodBuffUiTimer = 0;
                bank?.RefreshFoodBuffStatus();
            }
            if (bankDirty && runner != null)
            {
                bankDirty = false;
                RefreshBankRow();
                RefreshEquipment();
                if (IsFarmingShown) RefreshFarmingPlots();
                RefreshCards();
                RefreshCraftingPanels();
                if (shopView != null && shopView.style.display == DisplayStyle.Flex) RefreshShopView();
                if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
                combatPanel?.Refresh();
            }
            if (skillEquipmentPickerDirty)
            {
                skillEquipmentPickerDirty = false;
                RefreshSkillEquipmentPicker();
            }
            if (questsDirty && currentSession != null)
            {
                questsDirty = false;
                RefreshQuestNavigation();
                if (questView != null && questView.style.display == DisplayStyle.Flex) RefreshQuestView();
            }
            if (runner != null)
            {
                UpdateCraftingProgress();
                // Styles are only touched when the bar moves (each change re-lays out the panel).
                float progress = runner.Progress * 100f;
                if (!Mathf.Approximately(progress, shownProgress))
                {
                    shownProgress = progress;
                    SetMovingFill(statusBarFill, progress / 100f);
                    if (runner.Current != null && cards.TryGetValue(runner.Current, out var card))
                        SetMovingFill(card.BarFill, progress / 100f);
                }
            }
            UpdateAmbientActivity();
            combatPanel?.UpdateAnimation(Time.unscaledTime, Time.unscaledDeltaTime, GameSettings.ActionAnimations);
            if (currentSession?.Merchant != null)
            {
                merchantUiTimer += Time.unscaledDeltaTime;
                if (merchantUiTimer >= 1f)
                {
                    merchantUiTimer = 0;
                    RefreshMerchantCountdown();
                }
            }
            if (merchantToastTimer > 0)
            {
                merchantToastTimer -= Time.unscaledDeltaTime;
                if (merchantToastTimer <= 0) SetDisplay(merchantToast, false);
            }
            if (farming != null && IsFarmingShown)
            {
                farmingRefreshTimer += Time.unscaledDeltaTime;
                if (farmingRefreshTimer >= 1f)
                {
                    farmingRefreshTimer = 0f;
                    RefreshFarmingPlots();
                }
            }
            // The forecast strip only shows while the skill is running. XP and equipment changes
            // mark it dirty: it is redrawn at most four times a second, and once a second otherwise.
            if (selected != null && IsForecastShown)
            {
                forecastRefreshTimer += Time.unscaledDeltaTime;
                if (forecastRefreshTimer >= (forecastDirty ? 0.25f : 1f))
                {
                    forecastRefreshTimer = 0f;
                    RefreshSkillForecast();
                }
            }
        }

        private bool IsForecastShown => skillForecast != null && skillForecast.style.display == DisplayStyle.Flex;

        /// <summary>Asks for a forecast redraw on a coming frame instead of straight away.</summary>
        private void QueueForecastRefresh() => forecastDirty = true;

        // Sound ------------------------------------------------------------------------------

        /// <summary>Skill whose sound plays as a sample when the effects slider is let go.</summary>
        private string SampleSkillId => runner?.Current?.Skill != null ? runner.Current.Skill.Id
            : selected != null ? selected.Id : "mining";

        private bool IsSoundPanelOpen => soundPanel != null && soundPanel.ClassListContains("sound-panel--open");

        private void SetSoundPanelOpen(bool open)
        {
            soundPanel?.EnableInClassList("sound-panel--open", open);
            soundButton?.EnableInClassList("header__sound--open", open);
        }

        private void OnRootPointerDown(PointerDownEvent e)
        {
            if (!IsSoundPanelOpen || e.target is not VisualElement target) return;
            if (soundPanel.Contains(target) || soundButton.Contains(target)) return;
            SetSoundPanelOpen(false);
        }

        private void OnMusicMutedChanged(bool muted) => ShowMuted(musicButton, musicVolume, muted);

        private void OnSfxMutedChanged(bool muted) => ShowMuted(sfxButton, sfxVolume, muted);

        private static void ShowMuted(Button toggle, Slider volume, bool muted)
        {
            if (toggle != null)
            {
                toggle.text = PachariLocalization.Get(muted ? "settings.off" : "settings.on", muted ? "Off" : "On");
                toggle.EnableInClassList("sound-panel__toggle--off", muted);
            }
            volume?.EnableInClassList("sound-panel__volume--off", muted);
        }

        private void OnActionCompleted(SkillAction action, int completions)
        {
            if (action?.Skill != null) SoundEffects.PlayAction(action.Skill.Id);
        }

        // Session -----------------------------------------------------------------------------

        private void OnSessionStarted(GameSession session, OfflineReport report)
        {
            Bind(session);
            if (report != null && report.TimeAway >= TimeSpan.FromMinutes(1))
                ShowWelcome(session, report);
        }

        private void OnSessionEnded()
        {
            OnOnlineSessionEnded();
            Unbind();
            MusicPlayer.AtCamp = false;     // back at the profile list: no camp, no music
            SetSoundPanelOpen(false);
            welcomeModal.style.display = DisplayStyle.None;
            mainScreen.style.display = DisplayStyle.None;
        }

        private void Bind(GameSession session)
        {
            Unbind();
            currentSession = session;
            BindSkillExpansionSession(session);
            playerSkills = session.Skills;
            inventory = session.Inventory;
            equipment = session.Equipment;
            farming = session.Farming;
            runner = session.Runner;
            combat = session.Combat;
            playerSkills.XpChanged += OnXpChanged;
            session.GoldChanged += OnGoldChanged;
            session.FoodBuffChanged += OnFoodBuffChanged;
            session.Quests.Changed += OnQuestJournalChanged;
            inventory.Changed += OnInventoryChanged;
            inventory.ItemAdded += OnItemAdded;
            equipment.Changed += OnEquipmentChanged;
            farming.Changed += OnFarmingChanged;
            runner.CurrentChanged += OnCurrentActionChanged;
            runner.Completed += OnActionCompleted;
            runner.ResourcesChanged += OnActionResourcesChanged;
            runner.BankFull += OnBankFull;
            runner.MaterialsMissing += OnMaterialsMissing;
            runner.ToolMissing += OnToolMissing;
            session.Merchant.Changed += OnMerchantChanged;
            session.Town.LevelChanged += OnTownLevelChanged;
            town?.Bind(session.Town);
            wasMerchantPresent = session.Merchant.IsPresent;
            merchantToastTimer = 0;
            SetDisplay(merchantToast, false);
            SetDisplay(merchantModal, false);
            CloseSkillEquipmentPicker();
            combatPanel?.Bind(session.Combat, database);

            profileName.text = session.ProfileName;
            localName = session.ProfileName;
            campPreviewFull = false;
            OnOnlineSessionStarted();
            RefreshCamp();
            selected = null;
            debugSkill = null;
            RefreshDebugTools();
            bank.Bind(inventory, database, (itemId, quantity) => session.SellItem(itemId, quantity, database),
                itemId => session.ConsumeFood(itemId, database), () => session.FoodBuffSummary(database),
                ShowEquipmentTooltip, ScheduleEquipmentTooltipHide);
            catalog.Bind(database, shopIcon);
            RefreshGold();
            RefreshMerchantView();
            BuildSkillList();
            // Open on the skill that is running, otherwise the first one.
            var start = runner.Current != null ? runner.Current.Skill
                : database != null && database.Skills.Count > 0 ? database.Skills[0] : null;
            if (start != null) Select(start);
            RefreshTotal();
            OnCurrentActionChanged(runner.Current);
            mainScreen.style.display = DisplayStyle.Flex;
        }

        private void Unbind()
        {
            UnbindSkillExpansionSession();
            if (playerSkills != null) playerSkills.XpChanged -= OnXpChanged;
            if (currentSession != null) currentSession.GoldChanged -= OnGoldChanged;
            if (currentSession != null) currentSession.FoodBuffChanged -= OnFoodBuffChanged;
            if (currentSession != null) currentSession.Quests.Changed -= OnQuestJournalChanged;
            if (currentSession != null) currentSession.Merchant.Changed -= OnMerchantChanged;
            if (currentSession != null) currentSession.Town.LevelChanged -= OnTownLevelChanged;
            town?.Unbind();
            if (inventory != null) inventory.Changed -= OnInventoryChanged;
            if (inventory != null) inventory.ItemAdded -= OnItemAdded;
            if (equipment != null) equipment.Changed -= OnEquipmentChanged;
            if (farming != null) farming.Changed -= OnFarmingChanged;
            if (runner != null)
            {
                runner.CurrentChanged -= OnCurrentActionChanged;
                runner.Completed -= OnActionCompleted;
                runner.ResourcesChanged -= OnActionResourcesChanged;
                runner.BankFull -= OnBankFull;
                runner.MaterialsMissing -= OnMaterialsMissing;
                runner.ToolMissing -= OnToolMissing;
            }
            combatPanel?.Unbind();
            CloseSkillEquipmentPicker();
            SetDisplay(merchantToast, false);
            SetDisplay(merchantModal, false);
            ClearItemToasts();
            ResetCraftingUi();
            HideEquipmentTooltip();
            wasMerchantPresent = false;
            merchantToastTimer = 0;
            bank?.Unbind();
            bankDirty = false;
            skillEquipmentPickerDirty = false;
            questsDirty = false;
            playerSkills = null;
            currentSession = null;
            inventory = null;
            equipment = null;
            farming = null;
            runner = null;
            combat = null;
        }

        // Skill list --------------------------------------------------------------------------

        private void BuildSkillList()
        {
            skillList.Clear();
            rows.Clear();
            if (database == null)
            {
                Debug.LogWarning("MainScreenController has no SkillDatabase assigned.", this);
                return;
            }

            // Camp, Town, Bank, Quests and Shop sit in the header beside the title, leaving the left
            // bar to the skills. (Without the header slot they go back to the top of the list.)
            if (headerNav != null)
            {
                headerNav.Clear();
                headerNav.Add(CreateCampRow());
                headerNav.Add(CreateTownRow());
                headerNav.Add(CreateBankRow());
                headerNav.Add(CreateQuestRow());
                headerNav.Add(CreateShopRow());
            }
            else
            {
                var nav = new VisualElement();
                nav.AddToClassList("nav-pair");
                nav.Add(CreateCampRow());
                nav.Add(CreateTownRow());
                skillList.Add(nav);
                var services = new VisualElement();
                services.AddToClassList("nav-pair");
                services.Add(CreateBankRow());
                services.Add(CreateQuestRow());
                services.Add(CreateShopRow());
                skillList.Add(services);
            }

            foreach (SkillGroup group in System.Enum.GetValues(typeof(SkillGroup)))
            {
                bool any = false;
                foreach (var skill in database.Skills)
                {
                    if (skill == null || skill.Group != group) continue;
                    if (!any)
                    {
                        var title = new Label(group.ToString().ToUpperInvariant());
                        title.AddToClassList("group-title");
                        skillList.Add(title);
                        any = true;
                    }
                    skillList.Add(CreateRow(skill));
                }
            }
        }

        private VisualElement CreateRow(SkillDefinition skill)
        {
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.RegisterCallback<PointerEnterEvent>(_ => ShowSkillHoverTooltip(skill, row));
            row.RegisterCallback<PointerLeaveEvent>(_ => HideSkillHoverTooltip(skill));

            row.Add(CreateBadge(skill));

            var text = new VisualElement();
            text.AddToClassList("skill-row__text");
            var top = new VisualElement();
            top.AddToClassList("skill-row__top");
            var name = new Label(skill.DisplayName);
            name.AddToClassList("skill-row__name");
            var level = new Label();
            level.AddToClassList("skill-row__level");
            top.Add(name);
            top.Add(level);

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);
            // The XP bar with the percentage to the next level at its end.
            var barRow = new VisualElement();
            barRow.AddToClassList("skill-row__bar-row");
            var percent = new Label();
            percent.AddToClassList("skill-row__percent");
            barRow.Add(bar);
            barRow.Add(percent);

            text.Add(top);
            text.Add(barRow);
            row.Add(text);

            row.RegisterCallback<ClickEvent>(_ => Select(skill));

            rows[skill.Id] = new SkillRow { Skill = skill, Root = row, Name = name, Level = level, BarFill = fill, Percent = percent };
            RefreshRow(skill);
            return row;
        }

        private static VisualElement CreateBadge(SkillDefinition skill)
        {
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(GroupClass(skill.Group));
            if (skill.Icon != null)
            {
                // Pixel-art icon on a dark tile edged in the group colour, drawn at exactly 1x.
                badge.AddToClassList("badge--icon");
                var icon = new Image { image = skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("badge__icon");
                badge.Add(icon);
                return badge;
            }
            var letter = new Label(Initial(skill));
            letter.AddToClassList("badge__letter");
            badge.Add(letter);
            return badge;
        }

        private VisualElement CreateBankRow()
        {
            bankRow = CreateNavRow("B", "badge--bank", "Bank", bankIcon, out bankRowCount);
            bankRow.AddToClassList("nav-half");
            bankRow.RegisterCallback<ClickEvent>(_ => ShowBank());
            RefreshBankRow();
            return bankRow;
        }

        private VisualElement CreateQuestRow()
        {
            questRow = CreateNavRow("Q", "badge--quests", "Quests", questIcon, out questRowCount);
            questRow.AddToClassList("nav-half");
            questRow.AddToClassList("nav-half--left");
            questRow.RegisterCallback<ClickEvent>(_ => ShowQuests());
            RefreshQuestNavigation();
            return questRow;
        }

        private VisualElement CreateShopRow()
        {
            shopRow = CreateNavRow("S", "badge--shop", "Shop", shopIcon, out _);
            shopRow.AddToClassList("nav-half");
            shopRow.RegisterCallback<ClickEvent>(_ => ShowShop());
            return shopRow;
        }

        private void RefreshQuestNavigation()
        {
            if (questRowCount == null || currentSession == null) return;
            int active = currentSession.Quests.GetActiveOrAvailable().Count();
            int ready = currentSession.Quests.GetReadyToClaim().Count();
            questRowCount.text = ready > 0 ? $"{active} available · {ready} ready" : $"{active} available";
        }

        private void RefreshBankRow()
        {
            if (bankRowCount == null || inventory == null) return;
            bankRowCount.text = $"{inventory.UsedSlots} / {inventory.Capacity}";
            bankRowCount.EnableInClassList("skill-row__level--max", inventory.IsFull);
        }

        private VisualElement CreateCampRow()
        {
            campRow = CreateNavRow("C", "badge--camp", "Camp", campIcon, out campRowCount);
            campRow.AddToClassList("nav-half");
            campRow.AddToClassList("nav-half--left");
            campRow.RegisterCallback<ClickEvent>(_ => ShowCamp());
            RefreshCamp();
            return campRow;
        }

        private VisualElement CreateTownRow()
        {
            townRow = CreateNavRow("T", "badge--town", "Town", townIcon, out townRowCount);
            townRow.AddToClassList("nav-half");
            townRow.AddToClassList("nav-half--left");
            townRow.RegisterCallback<ClickEvent>(_ => ShowTown());
            RefreshTownCount();
            return townRow;
        }

        /// <summary>The Town tile's count: every building's level added up, out of the most there can be.</summary>
        private void RefreshTownCount()
        {
            var state = currentSession?.Town;
            if (townRowCount == null || state == null) return;
            townRowCount.text = $"{state.TotalLevels} / {state.MaxTotalLevels}";
            townRowCount.EnableInClassList("skill-row__level--max", state.TotalLevels >= state.MaxTotalLevels);
        }

        private void OnTownLevelChanged(string buildingId, int level)
        {
            RefreshTownCount();
            RefreshDebugTools();
        }

        /// <summary>A Camp / Bank button: its icon (or a letter if there is none), title and a count.</summary>
        private static VisualElement CreateNavRow(string letterText, string badgeClass, string title, Texture2D icon,
            out Label right)
        {
            // A header tile, top to bottom: the name, a big icon, then its count ("4 active").
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.AddToClassList("nav-tile");
            var name = new Label(title);
            name.AddToClassList("skill-row__name");
            name.AddToClassList("nav-tile__name");
            row.Add(name);
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(badgeClass);
            badge.AddToClassList("nav-tile__badge");
            if (icon != null)
            {
                badge.AddToClassList("badge--icon");
                var image = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.AddToClassList("badge__icon");
                image.AddToClassList("nav-tile__icon");
                badge.Add(image);
            }
            else
            {
                var letter = new Label(letterText);
                letter.AddToClassList("badge__letter");
                badge.Add(letter);
            }
            row.Add(badge);
            right = new Label();
            right.AddToClassList("skill-row__level");
            right.AddToClassList("nav-tile__count");
            row.Add(right);
            // Only the icon takes clicks; a click there bubbles up to the tile's handler.
            row.pickingMode = PickingMode.Ignore;
            name.pickingMode = PickingMode.Ignore;
            right.pickingMode = PickingMode.Ignore;
            badge.tooltip = title;
            return row;
        }

        /// <summary>Who is at the fire: the lobby's members while in one, otherwise just you
        /// (or, from the debug button, you and three pretend players).</summary>
        private void RefreshCamp()
        {
            if (camp == null) return;
            var members = LobbyCampMembers() ?? new List<CampMember> { new(localName, true) };
            if (campPreviewFull && members.Count == 1)
            {
                members.Add(new CampMember("Wren", false));
                members.Add(new CampMember("Bramble", false));
                members.Add(new CampMember("Ashe", false));
            }
            camp.SetMembers(members);
            if (campRowCount != null) campRowCount.text = $"{camp.MemberCount} / {CampView.SeatCount}";
        }

        private void ClearNavSelection()
        {
            CloseSkillEquipmentPicker();
            if (selected != null && rows.TryGetValue(selected.Id, out var old))
                old.Root.RemoveFromClassList("skill-row--selected");
            selected = null;
            bankRow?.RemoveFromClassList("skill-row--selected");
            campRow?.RemoveFromClassList("skill-row--selected");
            townRow?.RemoveFromClassList("skill-row--selected");
            questRow?.RemoveFromClassList("skill-row--selected");
            shopRow?.RemoveFromClassList("skill-row--selected");
            skillDetailHost.style.display = DisplayStyle.None;
            skillForecast.style.display = DisplayStyle.None;
            // Reset the complete ambient layer during navigation. Leaving only the id null made
            // the next inactive skill look like it was still using the previous skill's worker.
            ambientShownFor = null;
            if (actionActorImage != null)
            {
                actionActorImage.image = null;
                actionActorImage.tintColor = Color.white;
            }
            SetDisplay(actionActorStage, false);
            skillDetail?.EnableInClassList("detail--activity-running", false);
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            bank.Visible = false;
            if (camp != null) camp.Visible = false;
            if (town != null) town.Visible = false;
            itemToastStack?.RemoveFromClassList("item-toast-stack--top");
            itemToastStack?.RemoveFromClassList("item-toast-stack--combat");
            PositionItemToasts();
            SetDisplay(questView, false);
            SetDisplay(shopView, false);
            if (catalog != null) catalog.Visible = false;
            debugButton?.RemoveFromClassList("header__debug--open");
            MusicPlayer.AtCamp = false;
            combatPanel?.Hide();
            RefreshDebugTools();    // the town's debug buttons go when the town does
        }

        private void ShowCamp()
        {
            ClearNavSelection();
            campRow.AddToClassList("skill-row--selected");
            camp.Visible = true;
            MusicPlayer.AtCamp = true;      // the cave theme plays only by the fire
        }

        private void ShowTown()
        {
            ClearNavSelection();
            townRow.AddToClassList("skill-row--selected");
            town.Visible = true;
            // The town's buildings run along the bottom; item pop-ups go to the forest at the top instead.
            itemToastStack?.AddToClassList("item-toast-stack--top");
            RefreshDebugTools();
        }

        private void ShowBank()
        {
            ClearNavSelection();
            bankRow.AddToClassList("skill-row--selected");
            bank.Visible = true;
        }

        private void ShowCatalog()
        {
            ClearNavSelection();
            debugButton?.AddToClassList("header__debug--open");
            catalog.Visible = true;
        }

        private void ShowQuests()
        {
            ClearNavSelection();
            questRow.AddToClassList("skill-row--selected");
            SetDisplay(questView, true);
            RefreshQuestView();
        }

        private void SetQuestView(QuestJournalView view)
        {
            questViewMode = view;
            RefreshQuestView();
        }

        private void ShowShop()
        {
            shopPreferredCategory = selected != null && selected.Group != SkillGroup.Combat ? selected.DisplayName : null;
            shopSelectedCategory = shopPreferredCategory;
            ClearNavSelection();
            shopRow.AddToClassList("skill-row--selected");
            SetDisplay(shopView, true);
            RefreshShopView();
            RefreshMerchantView();
        }

        private void ShowMerchant()
        {
            if (currentSession?.Merchant.IsPresent != true) return;
            SetDisplay(merchantToast, false);
            SetDisplay(merchantModal, true);
            RefreshMerchantView();
        }

        private void CloseMerchant() => SetDisplay(merchantModal, false);

        private void Select(SkillDefinition skill)
        {
            CloseSkillMastery();
            ClearNavSelection();
            skillDetailHost.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.Flex;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            selected = skill;
            SetDisplay(skillMasteryButton, skill.Group != SkillGroup.Combat);
            RefreshSkillSurgePopup();
            debugSkill = skill;
            RefreshDebugTools();
            if (rows.TryGetValue(skill.Id, out var row))
                row.Root.AddToClassList("skill-row--selected");

            foreach (SkillGroup g in System.Enum.GetValues(typeof(SkillGroup)))
                detailBadge.RemoveFromClassList(GroupClass(g));
            detailBadge.AddToClassList(GroupClass(skill.Group));
            detailBadgeLetter.text = Initial(skill);
            bool hasIcon = skill.Icon != null;
            detailBadge.EnableInClassList("badge--icon", hasIcon);
            detailBadgeIcon.image = skill.Icon;
            detailBadgeIcon.style.display = hasIcon ? DisplayStyle.Flex : DisplayStyle.None;
            detailBadgeLetter.style.display = hasIcon ? DisplayStyle.None : DisplayStyle.Flex;
            // Keep the painted scene behind both the worker and the transparent skill controls.
            skillBackdrop.style.backgroundImage = skill.Backdrop != null
                ? new StyleBackground(skill.Backdrop)
                : new StyleBackground(StyleKeyword.None);
            detailName.text = skill.DisplayName;
            detailGroup.text = skill.Group.ToString();
            detailDescription.text = skill.Description;
            StyleSkillScene(skill);
            BuildActionCards();
            bool isFarming = skill.Id == "farming";
            bool isCombatSkill = IsCombatSkill(skill.Id);
            if (isCombatSkill)
            {
                itemToastStack?.AddToClassList("item-toast-stack--combat");
                combatPanel?.ShowForSkill(skill.Id);
                if (equipmentDrawer != null) equipmentDrawer.style.display = DisplayStyle.None;
                if (equipmentToggle != null) equipmentToggle.text = "Equipment";
            }
            else combatPanel?.Hide();
            UpdateAmbientActivity();
            actionsSection.style.display = isFarming || isCombatSkill ? DisplayStyle.None : DisplayStyle.Flex;
            farmingPanel.style.display = isFarming ? DisplayStyle.Flex : DisplayStyle.None;
            if (isFarming) BuildFarmingPlots();
            BuildSkillForecast();
            BuildEquipment();
            RefreshEquipment();
        }

        // Action cards ------------------------------------------------------------------------

        private void BuildActionCards()
        {
            actionList.Clear();
            stationTabs.Clear();
            craftingSidebar.Clear();
            SetDisplay(craftingSidebar, false);
            actionList.RemoveFromClassList("armor-recipes");
            SetDisplay(stationTabs, false);
            cards.Clear();
            shownProgress = -1f; // the new cards' bars are drawn on the next frame
            bool craftingSkill = IsCraftingSkill(selected);
            actionsBrowser?.EnableInClassList("actions-browser--crafting", craftingSkill);
            if (craftingSkill)
            {
                BuildCraftingRecipeList();
                return;
            }
            selectedCraftingRecipe = null;
            SetDisplay(craftingPanels, false);
            if (selected.Id == "hunting")
            {
                BuildTrails();
                return;
            }
            bool hasActions = false;
            // The next gathering milestones keep their names hidden until unlocked.
            int level = playerSkills.GetLevel(selected.Id);
            var reached = selected.Actions.Where(a => a != null && a.RequiredLevel <= level).ToList();
            var ahead = selected.Actions.Where(a => a != null && a.RequiredLevel > level).ToList();
            // A skill whose actions name more than one category (Alchemy: Potions, Health Potions)
            // shows a tab per category it has reached and only the picked tab's cards. Categories not
            // reached yet share one "???" tab with the next of them.
            var categories = new List<string>();
            foreach (var action in reached)
                if (!categories.Contains(action.Category)) categories.Add(action.Category);
            var hiddenCategories = ahead.Where(a => !categories.Contains(a.Category)).ToList();
            bool hasHiddenTab = hiddenCategories.Count > 0 && categories.Count > 0;
            bool tabbed = (categories.Count > 1 || hasHiddenTab) && actionTabs != null;
            string shownCategory = null;
            if (tabbed)
            {
                var tabNames = new List<string>(categories);
                if (hasHiddenTab) tabNames.Add(HiddenCategoryTab);
                if (!actionCategoryBySkill.TryGetValue(selected.Id, out shownCategory) || !tabNames.Contains(shownCategory))
                    shownCategory = runner?.Current != null && runner.Current.Skill == selected ? runner.Current.Category : tabNames[0];
                actionTabs.Clear();
                foreach (var category in tabNames)
                {
                    string name = category;
                    var tab = new Button(() => { actionCategoryBySkill[selected.Id] = name; BuildActionCards(); })
                    { text = string.IsNullOrEmpty(name) ? "Other" : name };
                    tab.AddToClassList("shop-category");
                    if (name == shownCategory) tab.AddToClassList("shop-category--selected");
                    actionTabs.Add(tab);
                }
            }
            if (actionTabs != null) actionTabs.style.display = tabbed ? DisplayStyle.Flex : DisplayStyle.None;
            if (tabbed && shownCategory == HiddenCategoryTab)
            {
                AddNextUnlockCard(hiddenCategories);
                hasActions = true;
            }
            else
            {
                foreach (var action in reached)
                {
                    if (tabbed && action.Category != shownCategory) continue;
                    actionList.Add(CreateCard(action));
                    hasActions = true;
                }
                hasActions |= AddNextUnlockCard(ahead.Where(a => !tabbed || a.Category == shownCategory));
            }
            if (!hasActions && (selected.Id == "melee" || selected.Id == "ranged" || selected.Id == "magic" || selected.Id == "defence"))
                actionsEmpty.text = "Combat XP is earned by fighting enemies in the Combat and Dungeons tabs.";
            else actionsEmpty.text = "Coming soon.";
            actionsEmpty.style.display = hasActions ? DisplayStyle.None : DisplayStyle.Flex;
            if (actionsHint != null)
            {
                actionsHint.text = "";
                actionsHint.style.display = DisplayStyle.None;
            }
            RefreshCards();
        }

        private const string HiddenCategoryTab = "???";

        // Cards are at least this wide; on PC each row stretches its cards to fill the space, so
        // there is no empty strip at the right of the grid. Each card also has a 6px right margin.
        private const float CardMinWidth = 240f;
        private const float CardGap = 6f;

        /// <summary>Sizes the action cards directly inside <paramref name="container"/> so a whole number of
        /// them fills its width. The phone keeps its fixed card width.</summary>
        private void FitCardsToWidth(VisualElement container)
        {
            container.EnableInClassList("actions--wide", !phoneLayout);
            float width = container.contentRect.width;
            if (float.IsNaN(width) || width <= 0f) return;
            float minWidth = selected?.Id switch
            {
                "hunting" => 290, "fishing" => 335, "mining" => 315, "cooking" => 276,
                "leatherworking" => 286, "woodworking" => 300, _ => CardMinWidth
            };
            int columns = Mathf.Max(1, Mathf.FloorToInt(width / (minWidth + CardGap)));
            if (container.ClassListContains("armor-recipes")) columns = Mathf.Clamp(columns, 1, 2);
            // Widths are pixel-rounded by UI Toolkit on scaled panels. Keep a small
            // allowance so the last card cannot wrap onto its own row.
            float cardWidth = Mathf.Floor(width / columns - CardGap - 2f);
            foreach (var child in container.Children())
            {
                if (!child.ClassListContains("action-card")) continue;
                var wanted = phoneLayout ? new StyleLength(StyleKeyword.Null) : new StyleLength(cardWidth);
                if (child.style.width != wanted) child.style.width = wanted;
            }
        }

        /// <summary>A hidden card for the lowest-level action not reached yet: its level, never what it is.</summary>
        private bool AddNextUnlockCard(IEnumerable<SkillAction> ahead)
        {
            var upcoming = ahead.Where(a => a != null).ToList();
            if (upcoming.Count == 0) return false;
            if (selected.Id is "woodcutting" or "mining" or "herbalism" or "fishing")
            {
                foreach (var milestone in upcoming.OrderBy(a => a.RequiredLevel).GroupBy(a => a.RequiredLevel).Take(3))
                {
                    var preview = new VisualElement { pickingMode = PickingMode.Ignore };
                    preview.AddToClassList("action-card");
                    preview.AddToClassList("action-card--mystery");
                    GatherLandscape(preview, milestone.First(), true);
                    var caption = new Label($"Undiscovered  ·  Lv {milestone.Key}");
                    caption.AddToClassList("action-card__name");
                    preview.Add(caption);
                    actionList.Add(preview);
                }
                return true;
            }
            int next = upcoming.Min(a => a.RequiredLevel);
            int count = upcoming.Count(a => a.RequiredLevel == next);
            var card = new VisualElement { tooltip = "Reach this level to find out what it is." };
            card.AddToClassList("action-card");
            card.AddToClassList("action-card--mystery");
            var mark = new Label("?");
            mark.AddToClassList("action-card__mystery-mark");
            var text = new VisualElement();
            text.AddToClassList("action-card__labels");
            var name = new Label(count > 1 ? $"{count} new unlocks" : "Next unlock");
            name.AddToClassList("action-card__name");
            var level = new Label($"Unlocks at level {next}");
            level.AddToClassList("action-card__mystery-level");
            text.Add(name);
            text.Add(level);
            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            heading.Add(mark);
            heading.Add(text);
            card.Add(heading);
            actionList.Add(card);
            return true;
        }

        // What the hint under the action cards calls working at a gathering or crafting skill.
        private static string ActionVerb(string skillId) => skillId switch
        {
            "woodcutting" => "chopping", "mining" => "mining", "fishing" => "fishing", "herbalism" => "picking",
            "farming" => "farming", "smithing" => "smithing", "woodworking" => "carving", "cooking" => "cooking",
            "alchemy" => "brewing", "hunting" => "hunting", "leatherworking" => "stitching", _ => "working",
        };

        private VisualElement CreateCard(SkillAction action)
        {
            var card = new VisualElement { pickingMode = PickingMode.Position };
            card.AddToClassList("action-card");
            RegisterItemTooltip(card, action.Item);

            var top = new VisualElement();
            top.AddToClassList("action-card__top");
            // The name gets the whole row ("Mine Aetherite Ore" collided with a level tag beside it);
            // the level leads the details line, and the output line below names the item.
            // Gathering and crafting cards are named after what they make ("Pine Logs", not "Chop Pine"),
            // the action's own name is the tooltip.
            // An action with several drops (a hunt) is named after itself: "Hunt Chicken", not its leather.
            string cardName = action.Item != null && action.Skill != null && action.Skill.Group != SkillGroup.Combat
                && action.Byproducts.Count == 0 ? action.Item.DisplayName : action.DisplayName;
            var name = new Label(cardName) { tooltip = action.DisplayName };
            name.AddToClassList("action-card__name");
            top.Add(name);

            var info = new Label($"Lv {action.RequiredLevel}  ·  {action.Duration:0.#}s  ·  {action.Xp:N0} XP");
            info.AddToClassList("action-card__info");

            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("action-card__icon-frame");
            var icon = new Image { image = action.Item != null ? action.Item.Icon : null, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("action-card__icon");
            icon.style.display = action.Item != null && action.Item.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            var stamp = new Image { image = GetActionStamp(action), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            stamp.AddToClassList("action-card__icon-stamp");
            iconFrame.Add(icon);
            iconFrame.Add(stamp);
            var labels = new VisualElement();
            labels.AddToClassList("action-card__labels");
            labels.Add(top);
            // The level line, with the banked count (added below) at its right.
            var infoRow = new VisualElement();
            infoRow.AddToClassList("action-card__info-row");
            infoRow.Add(info);
            labels.Add(infoRow);
            if (action.Category == "Armor" && action.Item != null)
            {
                var guard = new Label($"+{action.Item.CombatGuard} guard  ·  Defence {action.Item.RequiredSkillLevel}");
                guard.AddToClassList("armor-guard");
                labels.Add(guard);
            }
            heading.Add(iconFrame);
            heading.Add(labels);

            // What one action uses: a slim row per ingredient, "[icon] 1 × Mint" on the left and how
            // many are in the bank on the right (red when there aren't enough). No caption: the rows
            // read as costs on their own, which keeps crafting cards compact.
            var materials = new VisualElement();
            materials.AddToClassList("action-card__needs");
            var needs = new List<NeedRow>();
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = ingredient.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                var amount = new Label($"{ingredient.quantity} × {ingredient.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankSymbol());
                row.Add(have);
                RegisterItemTooltip(row, ingredient.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = ingredient.item.Id, Quantity = ingredient.quantity,
                    Tooltip = $"Each one uses {ingredient.quantity} {ingredient.item.DisplayName}" });
            }

            // What one action gives besides its item, such as a hunt's meat and feathers, in the same
            // row style: "[icon] 1 × Raw Chicken" and how many are in the bank.
            if (action.Byproducts.Count > 0)
            {
                var caption = new Label("ALSO GIVES");
                caption.AddToClassList("action-card__needs-caption");
                materials.Add(caption);
            }
            foreach (var drop in action.Byproducts)
            {
                if (drop.item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = drop.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                int each = Math.Max(1, drop.quantity);
                var amount = new Label($"{each} × {drop.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankSymbol());
                row.Add(have);
                RegisterItemTooltip(row, drop.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = drop.item.Id, Quantity = each, IsDrop = true,
                    Tooltip = $"Each one also gives {each} {drop.item.DisplayName}" });
            }

            // How many of the item are already in the bank, after the bank symbol.
            var ownedRow = new VisualElement();
            ownedRow.AddToClassList("action-card__owned");
            ownedRow.Add(BankSymbol());
            var owned = new Label();
            owned.AddToClassList("action-card__owned-count");
            ownedRow.Add(owned);
            var lockLabel = new Label($"Requires level {action.RequiredLevel}");
            lockLabel.AddToClassList("action-card__lock");

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);

            AddScenery(card, action, icon);
            card.Add(heading);
            card.Add(materials);
            if (action.Item != null && action.Item.HasSkillBuff)
            {
                string skillName = database?.Get(action.Item.SkillBuffSkillId)?.DisplayName ?? action.Item.SkillBuffSkillId;
                var buff = new Label($"Meal buff: +{action.Item.SkillBuffXpPercent}% {skillName} XP · {action.Item.SkillBuffActionSpeedPercent}% faster · {TimeSpan.FromSeconds(action.Item.SkillBuffDurationSeconds).TotalMinutes:0} min");
                buff.AddToClassList("action-card__buff");
                card.Add(buff);
            }
            infoRow.Add(ownedRow);
            card.Add(lockLabel);
            card.Add(bar);

            card.RegisterCallback<ClickEvent>(_ => OnCardClicked(action));

            cards[action] = new ActionCard { Root = card, Icon = icon, Owned = owned, OwnedRow = ownedRow, Materials = materials,
                Needs = needs, Lock = lockLabel, BarFill = fill };
            return card;
        }

        /// <summary>The Bank button's chest icon, small, standing for "in your bank".</summary>
        private VisualElement BankSymbol()
        {
            var symbol = new Image { image = bankIcon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, tooltip = "In your bank" };
            symbol.AddToClassList("action-card__bank-symbol");
            return symbol;
        }

        private Texture2D GetActionStamp(SkillAction action)
        {
            if (action == null) return null;
            if (actionStampCache.TryGetValue(action.Id, out var cached)) return cached;

            // A tiny point-filtered pixel seal gives repeated outputs (such as the same combat drop
            // from different styles) a distinct, stable action mark without obscuring the item art.
            int ordinal = 1;
            bool found = false;
            if (database != null)
            {
                foreach (var skill in database.Skills)
                {
                    if (skill == null) continue;
                    foreach (var candidate in skill.Actions)
                    {
                        if (candidate == action) { found = true; break; }
                        ordinal++;
                    }
                    if (found) break;
                }
            }
            if (!found) ordinal = Mathf.Abs(action.Id != null ? action.Id.GetHashCode() : ordinal) % 65534 + 1;

            const int size = 4;
            var pixels = new Color[size * size];
            Color accent = Color.HSVToRGB((ordinal * 0.6180339f) % 1f, 0.62f, 0.82f);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (ordinal & (1 << i)) != 0 ? accent : new Color(0, 0, 0, 0);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"ActionStamp_{action.Id}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            actionStampCache[action.Id] = texture;
            return texture;
        }

        private void OnCardClicked(SkillAction action)
        {
            if (IsCraftingSkill(selected))
            {
                SelectCraftingRecipe(action);
                return;
            }
            if (!action.IsUnlocked(playerSkills)) return;
            SetForecastAction(action);
            if (runner.Current == action) { runner.Stop(); return; }
            if (!runner.HasTool(action)) { OnToolMissing(action); return; }
            if (!runner.HasRoomFor(action)) { OnBankFull(action); return; }
            if (!runner.HasMaterials(action))
            {
                statusText.text = $"Need {FormatIngredients(action, false)}";
                return;
            }
            runner.TryStart(action);
        }

        private void OnBankFull(SkillAction action)
        {
            string item = action.Item != null ? action.Item.DisplayName : action.DisplayName;
            statusText.text = $"Bank full: no free slot for {item}";
        }
        private void OnMaterialsMissing(SkillAction action) => statusText.text = $"Out of materials for {action.DisplayName}";
        private void OnToolMissing(SkillAction action) => statusText.text = $"{action.DisplayName} needs {ToolNeeded(action)} in the Tool slot";

        /// <summary>"a Willow Rod or better" for an action that needs a tool tier.</summary>
        private string ToolNeeded(SkillAction action)
        {
            var tool = database?.ToolForTier(action.Skill?.Id, action.RequiredToolTier);
            return tool != null ? $"a {tool.DisplayName} or better" : $"a tier {action.RequiredToolTier} tool";
        }

        private string FormatIngredients(SkillAction action, bool includeCounts)
        {
            var parts = new List<string>();
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                string amount = includeCounts ? $"{inventory.Count(ingredient.item.Id)}/{ingredient.quantity}" : $"{ingredient.quantity}";
                parts.Add($"{amount} {ingredient.item.DisplayName}");
            }
            return parts.Count == 0 ? "no materials" : string.Join(" + ", parts);
        }

        private void RefreshCards()
        {
            foreach (var (action, card) in cards)
            {
                bool unlocked = action.IsUnlocked(playerSkills);
                bool active = runner.Current == action;
                card.Root.EnableInClassList("action-card--locked", !unlocked);
                card.Root.EnableInClassList("action-card--active", active);
                card.Root.EnableInClassList("action-card--selected", IsCraftingSkill(action.Skill) && action == selectedCraftingRecipe);
                // Unlocked by level but missing the tool (a fishing rod): the lock line names the tool.
                bool hasTool = runner.HasTool(action);
                card.Lock.text = unlocked ? $"Needs {ToolNeeded(action)}" : $"Requires level {action.RequiredLevel}";
                card.Lock.style.display = unlocked && hasTool ? DisplayStyle.None : DisplayStyle.Flex;
                bool showOwned = action.Item != null && (unlocked || IsCraftingSkill(action.Skill));
                card.OwnedRow.style.display = showOwned ? DisplayStyle.Flex : DisplayStyle.None;
                if (showOwned)
                {
                    long banked = inventory.Count(action.Item.Id);
                    // Most actions make one; only say how many when it's more.
                    card.Owned.text = action.Quantity > 1 ? $"{banked:N0}  ·  makes {action.Quantity}" : $"{banked:N0}";
                    card.OwnedRow.tooltip = $"{banked:N0} {action.Item.DisplayName} in your bank";
                }
                card.Materials.style.display = card.Needs.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                foreach (var need in card.Needs)
                {
                    long have = inventory.Count(need.ItemId);
                    need.Have.text = $"{have:N0}";
                    need.Root.EnableInClassList("action-card__need--missing", !need.IsDrop && have < need.Quantity);
                    need.Root.tooltip = $"{need.Tooltip}. You have {have:N0} in your bank.";
                }
                if (!active) SetMovingFill(card.BarFill, 0f);
            }
        }

        /// <summary>
        /// Fills a bar that moves every frame (the action progress bars). The fill keeps its full
        /// width and is scaled from its left edge instead, so each frame only repaints it: a width
        /// change would re-lay out the whole panel 60 times a second. The bar clips the fill.
        /// </summary>
        private static void SetMovingFill(VisualElement fill, float fraction)
        {
            fill.pickingMode = PickingMode.Ignore;
            fill.style.width = Length.Percent(100);
            fill.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50));
            // Never exactly 0: a zero scale can't be inverted for picking. 0.0001 is invisible.
            fill.style.scale = new Scale(new Vector3(Mathf.Clamp(fraction, 0.0001f, 1f), 1f, 1f));
        }

        private void OnCurrentActionChanged(SkillAction action)
        {
            statusText.text = action == null ? "Idle" : $"{action.Skill.DisplayName}: {action.DisplayName}";
            shownProgress = -1f;
            foreach (var (id, row) in rows)
                row.Root.EnableInClassList("skill-row--active", action != null && action.Skill.Id == id);
            RefreshCards();
            RefreshCraftingPanels();
            UpdateAmbientActivity();
            if (action != null && selected != null && action.Skill.Id == selected.Id)
                SetForecastAction(action);
            else
                QueueForecastRefresh();
            if (IsForecastShown) RefreshSkillForecast();
        }

        /// <summary>
        /// Runs every frame. The worker and the forecast strip are only shown, hidden and laid out
        /// when the running skill changes; on other frames only the worker's pulse is updated
        /// (a scale change repaints, a display or size change re-lays out the panel).
        /// </summary>
        private void UpdateAmbientActivity()
        {
            bool combatScreen = selected != null && IsCombatSkill(selected.Id);
            string shownFor = !combatScreen && IsAmbientActivityActive() ? selected.Id : null;
            bool active = shownFor != null;
            if (skillForecast != null) SetDisplay(skillForecast, active);
            RefreshBottomBarVisibility();
            if (actionActorStage == null) return;
            if (shownFor != ambientShownFor)
            {
                ambientShownFor = shownFor;
                skillDetail?.EnableInClassList("detail--activity-running", active);
                if (active) QueueForecastRefresh();

                SetDisplay(actionActorStage, active);
                PositionItemToasts();
                if (active)
                {
                    actionActorImage.tintColor = shownFor switch
                    {
                        "fishing" or "hunting" => new Color(.83f, .88f, .98f),
                        "mining" => new Color(.93f, .88f, .94f),
                        "woodcutting" or "herbalism" => new Color(.91f, .92f, .81f),
                        _ => new Color(.97f, .88f, .78f)
                    };
                }
                else actionActorImage.image = null;
            }
            DrawWorker(shownFor);
        }

        private bool IsAmbientActivityActive()
        {
            if (selected == null) return false;
            if (selected.Id == "farming")
            {
                // A plain loop: this runs every frame, and LINQ over the plots allocates each time.
                for (int i = 0; farming != null && i < farming.PlotCount; i++)
                    if (!string.IsNullOrEmpty(farming.GetPlot(i).cropId)) return true;
                return false;
            }
            if (IsCombatSkill(selected.Id))
                return combat != null && combat.IsActive && (combat.ActiveSkillId == selected.Id || selected.Id == "defence");
            return runner?.Current?.Skill?.Id == selected.Id;
        }

        private void OnGoldChanged(long amount)
        {
            RefreshGold();
            if (shopGold != null) shopGold.text = amount.ToString("N0");
            if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
        }

        private void OnFoodBuffChanged()
        {
            bank?.RefreshFoodBuffStatus();
            RefreshCraftingPanels();
        }

        private void RefreshGold()
        {
            if (goldBalance != null && currentSession != null) goldBalance.text = currentSession.Gold.ToString("N0");
        }

        private void OnInventoryChanged(string itemId, long count)
        {
            // One action can change several items at once: everything is redrawn once, next frame.
            bankDirty = true;
            if (skillEquipmentModal?.style.display == DisplayStyle.Flex) skillEquipmentPickerDirty = true;
        }

        // Refresh -----------------------------------------------------------------------------

        private void OnXpChanged(string skillId, int oldLevel, int newLevel)
        {
            RefreshSkillMasteryIfOpen();
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (newLevel > oldLevel) SoundEffects.PlayAction("levelup");
            if (selected != null && selected.Id == skillId)
            {
                RefreshCraftingPanels();
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) skillEquipmentPickerDirty = true;
                if (oldLevel != newLevel)
                {
                    // A level that reaches a hidden unlock reveals it: rebuild the cards.
                    if (skill != null && skill.Actions.Any(a => a != null && a.RequiredLevel > oldLevel && a.RequiredLevel <= newLevel))
                        BuildActionCards();
                    else RefreshCards();
                    BuildSkillForecast();
                }
                else QueueForecastRefresh(); // XP lands on every blow and action: redraw once, later
                if (skillId == "farming" && oldLevel != newLevel) BuildFarmingPlots();
            }
            if (oldLevel != newLevel) RefreshTotal();
            if (oldLevel != newLevel && (skillId == "melee" || skillId == "ranged" || skillId == "magic" || skillId == "defence"))
                combatPanel?.Refresh();
        }

        private void RefreshRow(SkillDefinition skill)
        {
            if (skill == null || playerSkills == null || !rows.TryGetValue(skill.Id, out var row) || row == null ||
                row.Level == null || row.BarFill == null || row.Percent == null) return;
            long xp = playerSkills.GetXp(skill.Id);
            int level = XpTable.LevelForXp(xp);
            bool maxed = level >= XpTable.MaxLevel;
            float progress = XpTable.ProgressInLevel(xp);
            row.Level.text = level.ToString();
            row.Level.tooltip = $"Level {level} of {XpTable.MaxLevel}";
            row.Level.EnableInClassList("skill-row__level--max", maxed);
            row.BarFill.style.width = Length.Percent(progress * 100f);
            // Rounded down, so it never reads 100% before the level is reached.
            row.Percent.text = maxed ? "MAX" : $"{Mathf.Min(99, Mathf.FloorToInt(progress * 100f))}%";
            row.Percent.tooltip = maxed ? "Max level" : $"{XpTable.XpToNextLevel(xp):N0} XP to level {level + 1}";
            row.Percent.EnableInClassList("skill-row__percent--max", maxed);
            if (hoveredSkill != null && hoveredSkill.Id == skill.Id)
                UpdateSkillHoverTooltip(skill, row.Root);
        }

        private void ShowSkillHoverTooltip(SkillDefinition skill, VisualElement rowRoot)
        {
            if (skill == null || rowRoot == null || skillHoverTooltip == null || playerSkills == null) return;
            hoveredSkill = skill;
            UpdateSkillHoverTooltip(skill, rowRoot);
            SetDisplay(skillHoverTooltip, true);
            skillHoverTooltip.BringToFront();
        }

        private void HideSkillHoverTooltip(SkillDefinition skill)
        {
            if (skill == null || hoveredSkill == null || hoveredSkill.Id != skill.Id) return;
            hoveredSkill = null;
            SetDisplay(skillHoverTooltip, false);
        }

        private void UpdateSkillHoverTooltip(SkillDefinition skill, VisualElement rowRoot)
        {
            if (skill == null || rowRoot == null || uiRoot == null || skillHoverTooltip == null || playerSkills == null) return;

            long xp = playerSkills.GetXp(skill.Id);
            int level = XpTable.LevelForXp(xp);
            bool maxed = level >= XpTable.MaxLevel;

            if (skillHoverIcon != null) skillHoverIcon.image = skill.Icon;
            if (skillHoverName != null) skillHoverName.text = skill.DisplayName;
            if (skillHoverLevel != null) skillHoverLevel.text = maxed ? "MAX LEVEL" : $"LEVEL {level} / {XpTable.MaxLevel}";
            if (skillHoverRemaining != null)
                skillHoverRemaining.text = maxed ? "All skill levels mastered" : $"{XpTable.XpToNextLevel(xp):N0} XP left to level {level + 1}";
            if (skillHoverProgressFill != null)
                skillHoverProgressFill.style.width = Length.Percent(maxed ? 100f : XpTable.ProgressInLevel(xp) * 100f);

            Rect rootBounds = uiRoot.worldBound;
            Rect rowBounds = rowRoot.worldBound;
            const float tooltipWidth = 264f;
            const float tooltipHeight = 96f;
            float left = rowBounds.xMax - rootBounds.xMin + 10f;
            if (left + tooltipWidth > rootBounds.width - 8f)
                left = rowBounds.xMin - rootBounds.xMin - tooltipWidth - 10f;
            float top = rowBounds.yMin - rootBounds.yMin;
            skillHoverTooltip.style.left = Mathf.Clamp(left, 8f, Mathf.Max(8f, rootBounds.width - tooltipWidth - 8f));
            skillHoverTooltip.style.top = Mathf.Clamp(top, 8f, Mathf.Max(8f, rootBounds.height - tooltipHeight - 8f));
        }

        private void RefreshTotal()
        {
<<<<<<< Updated upstream
            // The language can finish loading before a profile is open: nothing to total yet.
=======
>>>>>>> Stashed changes
            if (database == null || playerSkills == null || totalLevel == null) return;
            int max = database.Skills.Count * XpTable.MaxLevel;
            totalLevel.text = $"Total level {playerSkills.TotalLevel(database.Skills)} / {max}";
        }

        // Helpers -----------------------------------------------------------------------------

        private static void SetDisplay(VisualElement element, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display) element.style.display = display;
        }

        private static bool IsCombatSkill(string skillId) => CombatSkills.Contains(skillId);

        private static string GroupClass(SkillGroup group) => $"group--{group.ToString().ToLowerInvariant()}";

        private static string Initial(SkillDefinition skill) =>
            string.IsNullOrEmpty(skill.DisplayName) ? "?" : skill.DisplayName.Substring(0, 1);
    }
}
