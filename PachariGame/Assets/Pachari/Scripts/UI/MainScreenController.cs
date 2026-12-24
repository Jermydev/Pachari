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

        [Header("Town art (Pachari/Take Town Pictures)")]
        [SerializeField] private TownArt townArt = new();

        [Header("Button icons (Art/Icons/nav_*.png)")]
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
        private TownView town;
        private VisualElement townRow;
        private Label townRowCount;
        private string localName = "";
        private VisualElement bankRow;
        private Label bankRowCount;
        private VisualElement questRow, shopRow, questView, shopView, questList, shopList, shopCategories;
        private Label questRowCount, shopStatus, questActBanner, questBoardStatus, questCountLabel;
        private Button questActiveButton, questAllButton, questCompletedButton;
        private QuestJournalView questViewMode = QuestJournalView.Active;
        private Button shopMerchantButton, merchantToastOpen, merchantToastClose, merchantClose, debugSpawnMerchantButton, debugAddGoldButton;
        private VisualElement merchantToast, merchantModal, merchantGoods;
        private VisualElement itemToastStack;
        private readonly Dictionary<string, ItemToastState> itemToasts = new(StringComparer.Ordinal);
        private readonly List<ItemToastState> itemToastOrder = new();
        private Image merchantPortrait;
        private Label merchantGold, merchantStatus, merchantCountdown;
        private Texture2D merchantPortraitTexture;
        private string shopSelectedCategory;
        private Label profileName, welcomeTitle, welcomeBody, goldBalance;
        private Label statusText;
        private VisualElement totalLevelBadge;
        private Label totalLevelPercent;
        private IVisualElementScheduledItem noticeHide;
        private VisualElement uiRoot, skillHoverTooltip, skillHoverProgressFill;
        private Image skillHoverIcon;
        private Label skillHoverName, skillHoverXp, skillHoverLevel, skillHoverRemaining, skillHoverCamp;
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
        private Label actionsEmpty;
        private Label actionsHint;
        private DropdownField forecastActionPicker, forecastTargetPicker;
        private Label forecastCurrentAction, forecastXpRate, forecastEta, forecastMethod;
        private readonly List<SkillAction> forecastActions = new();
        private readonly List<int> forecastGoalLevels = new();
        private readonly Dictionary<string, string> forecastActionBySkill = new();
        private readonly Dictionary<string, int> forecastGoalBySkill = new();
        private GameSession currentSession;
        private float farmingRefreshTimer;
        private float forecastRefreshTimer;
        private float foodBuffUiTimer;
        private bool wasMerchantPresent;
        private bool forecastDirty;
        private string forecastSkillId;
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
        private bool bankDirty, craftingDirty;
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
            public VisualElement CampTags;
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
        // Fishing also has a Bait slot, under its Accessory, and a Tackle slot for floats and lures.
        private static readonly EquipmentSlot?[][] FishingEquipmentLayout =
        {
            new EquipmentSlot?[] { null, EquipmentSlot.Helmet, null },
            new EquipmentSlot?[] { EquipmentSlot.Tool, EquipmentSlot.Chest, EquipmentSlot.Ring1 },
            new EquipmentSlot?[] { EquipmentSlot.Accessory, EquipmentSlot.Legs, EquipmentSlot.Ring2 },
            new EquipmentSlot?[] { EquipmentSlot.Bait, EquipmentSlot.Boots, EquipmentSlot.Tackle },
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
            public Toggle Replant;
            public bool NeedsSeeds;
            public float ClearAskedUntil;
            public Label GrowthCaption;
            public Label GrowthTime;
            public Label Heading;
            public Label Status;
            public Label Supplies;
            public DropdownField Crop;
            public Button Plant, Next;
            public bool Chosen; // the player picked the crop of this empty plot by hand
            public List<FarmingCropDefinition> Crops = new();
            public float LastProgress, BaseScale = 1f, BounceUntil; // the look of the growing crop (Farming.cs)
            public bool Ripe, Animating;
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
            public Label Time;
            public (int tenths, float seconds) ShownTime;   // what Time says now, so it is only written again when that changes
            public Label Info;
            public SkillAction Action;
        }

        private sealed class NeedRow
        {
            public VisualElement Root;
            public Label Have;
            public string ItemId;
            public int FishTier;    // above 0: any raw fish of this tier counts (ItemId is only the one drawn)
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
            statusText = root.Q<Label>("status-text");
            totalLevelBadge = root.Q("total-level-badge");
            totalLevelPercent = root.Q<Label>("total-level-percent");
            statusText?.BringToFront();
            statusText?.RegisterCallback<GeometryChangedEvent>(_ => PlaceNotice());
            skillList = root.Q<ScrollView>("skill-list");
            skillHoverTooltip = root.Q("skill-hover-tooltip");
            skillHoverIcon = root.Q<Image>("skill-hover-icon");
            skillHoverName = root.Q<Label>("skill-hover-name");
            skillHoverLevel = root.Q<Label>("skill-hover-level");
            skillHoverXp = root.Q<Label>("skill-hover-xp");
            skillHoverTooltip?.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.size != evt.oldRect.size && hoveredSkill != null && rows.TryGetValue(hoveredSkill.Id, out var row))
                    UpdateSkillHoverTooltip(hoveredSkill, row.Root);
            });
            skillHoverRemaining = root.Q<Label>("skill-hover-remaining");
            skillHoverCamp = root.Q<Label>("skill-hover-camp");
            if (skillHoverCamp != null) skillHoverCamp.enableRichText = false; // names come from other players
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
            forecastMore = null;
            forecastSkillId = null;
            detailName = root.Q<Label>("detail-name");
            detailGroup = root.Q<Label>("detail-group");
            detailDescription = root.Q<Label>("detail-description");
            actionList = root.Q("action-list");
            actionList.RegisterCallback<GeometryChangedEvent>(_ => FitCardsToWidth(actionList));
            actionsBrowser = root.Q("actions-browser");
            actionTabs = root.Q("action-tabs");
            questView = root.Q("quest-view");
            questList = root.Q("quest-list");
            questList?.RegisterCallback<GeometryChangedEvent>(e => questList.EnableInClassList("quest-board-list--wide", e.newRect.width >= 1080)); // the text of the quest beside its work, or above it
            questActBanner = root.Q<Label>("quest-act-banner");
            questBoardStatus = root.Q<Label>("quest-board-status");
            questCountLabel = root.Q<Label>("quest-count");
            questActiveButton = root.Q<Button>("quest-tab-active");
            questAllButton = root.Q<Button>("quest-tab-all");
            questCompletedButton = root.Q<Button>("quest-tab-completed");
            shopView = root.Q("shop-view");
            shopList = root.Q("shop-list");
            shopCategories = root.Q("shop-categories");
            shopStatus = root.Q<Label>("shop-status");
            shopMerchantButton = root.Q<Button>("shop-merchant-button");
            merchantToast = root.Q("merchant-toast");
            itemToastStack = root.Q("item-toast-stack");
            merchantToastOpen = root.Q<Button>("merchant-toast-open");
            merchantToastClose = root.Q<Button>("merchant-toast-close");
            merchantModal = root.Q("merchant-modal");
            merchantPortrait = root.Q<Image>("merchant-portrait");
            merchantGold = root.Q<Label>("merchant-gold");
            merchantStatus = root.Q<Label>("merchant-status");
            merchantCountdown = root.Q<Label>("merchant-countdown");
            merchantGoods = root.Q("merchant-goods");
            merchantClose = root.Q<Button>("merchant-close");
            merchantPortraitTexture = Resources.Load<Texture2D>("Pachari/TravelingMerchant");
            if (merchantPortrait != null) merchantPortrait.image = merchantPortraitTexture;
            SetupPeddler(root);
            SetupRareMoments();
            actionsEmpty = root.Q<Label>("actions-empty");
            actionsHint = root.Q<Label>("actions-hint");
            InitializeCraftingUi(root);
            SetupNowBar();
            SetupStopAfter();
            BuildEquipmentTooltip(root);
            SetupFeel(root);
            skillDetail = root.Q("skill-detail");
            soundButton = root.Q<Button>("sound-button");
            soundPanel = root.Q("sound-panel");
            SetupDesk();
            musicButton = root.Q<Button>("music-button");
            musicVolume = root.Q<Slider>("music-volume");
            sfxButton = root.Q<Button>("sfx-button");
            sfxVolume = root.Q<Slider>("sfx-volume");
            SetupGameSettingsUi(root);
            SetUpBoardTabs(root);
            SetupSkillExpansionUi(root);
            SetupOnlineUi(root);
            SetupComfort(root);
            SetupRandomEvents(root);
            SetupLively();
            SetupSteam(root);
            SetupPad(root);
            SetUpNotifications(root);
            SetUpBankSpace(root);
            bank = new BankView(root.Q("bank-view")) { Visible = false, OpenChest = OpenFromBank, RaidsOf = () => currentSession?.Raids, ImageFor = ItemImage, SellValue = (quantity, unit) => currentSession != null ? currentSession.SellPrice(quantity, unit) : quantity * unit };
            SetupBankTabs();
            SetupSoldLately(root);
            SetupSpareGear(root);
            bank.ShowInfo = id => ShowItemInfo(database.FindItem(id));
            bank.TogglePin = (id, have) => TogglePin(GoalKind.Item, id, GoalTracker.NextAmount(have));
            bank.IsPinned = id => currentSession != null && currentSession.Pins.IsPinned(GoalKind.Item, id);
            catalog = new ItemCatalogView(root.Q("catalog-view")) { Visible = false };
            catalog.ItemHoverEnded += HideEquipmentTooltip;
            debugButton = root.Q<Button>("debug-button");
            // A developer tool: shown in the editor and development builds only.
            if (debugButton != null) SetDisplay(debugButton, Debug.isDebugBuild);
            camp?.Dispose();
            camp = new CampView(root.Q("camp-view"), campArt)
                { Database = database, Visible = false };
            camp.MemberClicked = ShowFriend;
            town?.Dispose();
            town = new TownView(root.Q("town-view"), townArt) { Visible = false };
            town.SelectionChanged += RefreshDebugTools;
            town.BoardOpened += ShowContracts;
            AddLibrary(root.Q("town-view"));
            SetupTownRebuild(root.Q("town-view"));

            if (wiredRoot != root)
            {
                wiredRoot = root;
                combatPanel = new CombatPanel(root);
                combatPanel.ItemClicked += item => ShowItemInfo(item);
                combatPanel.ItemHoverEnded += HideEquipmentTooltip;
                root.Q<Button>("profiles-button").clicked += LeaveProfile;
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
                root.Q<Button>("welcome-close").clicked += CloseWelcome;
            // A click anywhere on the welcome-back screen (box or backdrop) closes it.
            welcomeModal.RegisterCallback<ClickEvent>(_ => CloseWelcome());
                if (questActiveButton != null) questActiveButton.clicked += () => SetQuestView(QuestJournalView.Active);
                if (questAllButton != null) questAllButton.clicked += () => SetQuestView(QuestJournalView.All);
                if (questCompletedButton != null) questCompletedButton.clicked += () => SetQuestView(QuestJournalView.Completed);
                if (shopMerchantButton != null) shopMerchantButton.clicked += ShowMerchant;
                if (merchantToastOpen != null) merchantToastOpen.clicked += ShowMerchant;
                if (merchantToastClose != null) merchantToastClose.clicked += ForgetPeddlerCall;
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
                SetUpCompletionPanel(root);
                SetUpGoalBox(root);
                SetUpNextSteps(root);
                SetupMusic(root);
                SetupHeader(root);
                SetupPages(root);
                SetupItemInfo(root);
                SetupHelp(root);
                SetupSceneLife();
                SetupEye(root);
                SetupSaveProblem(root);
                SetUpPhoneLayout(root);
            }

            welcomeModal.style.display = DisplayStyle.None;
            SetSoundPanelOpen(false);
            MusicPlayer.MutedChanged += OnMusicMutedChanged;
            MusicPlayer.SongChanged += OnSongChanged;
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
            UnbindSteam();
            UnbindPad();
            StopShortcuts();
            StopMusicWindow();
            CloseHelp();
            CloseItemInfo();
            MusicPlayer.MutedChanged -= OnMusicMutedChanged;
            SoundEffects.MutedChanged -= OnSfxMutedChanged;
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= OnSessionEnded;
        }

        private void OnDestroy()
        {
            ClearSettingsHooks();
            ClearFeelHooks();
            PachariLocalization.ClearLabels();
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
            TickGuide();
            TickMusic();
            TickHelp();
            TickSmallWindow();
            TickNowBar();
            TickPad(Time.unscaledDeltaTime);
            if (camp != null && camp.Visible && (LocalCampStyle != lastCampStyle || lastCampLevel != LocalCampLevel(LocalCampStyle) || IsLookNew() || IsWorkNew())) RefreshCamp();
            TickSkillExpansionUi(Time.unscaledDeltaTime);
            RefreshClock();
            UpdateItemToasts();
            UpdateNotifications();
            TickHeldNews();
            UpdateActionTimes();
            TickResourceChangeTracker(Time.unscaledDeltaTime);
            TickCauldronPage(Time.unscaledDeltaTime);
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
                if (shopView != null && shopView.style.display == DisplayStyle.Flex && !GoldShopUnchanged()) RefreshShopView();
                if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
                combatPanel?.Refresh();
                PopBankArrivals();
            }
            else if (craftingDirty && runner != null) RefreshCraftingPanels();
            craftingDirty = false;
            if (skillEquipmentPickerDirty)
            {
                skillEquipmentPickerDirty = false;
                RefreshSkillEquipmentPicker();
            }
            TickJudging();
            if (questsDirty && currentSession != null && !IsBoardPressed)
            {
                questsDirty = false;
                RefreshQuestNavigation();
                string boardState = $"{currentSession.Quests.ActiveCount} {currentSession.Quests.GetReadyToClaim().Count()} {currentSession.Bounties.ReadyCount}";
                if (boardState != whatNextBoard) QueueWhatNext();
                whatNextBoard = boardState;
                if (questView != null && questView.style.display == DisplayStyle.Flex) RefreshQuestView();
                RefreshTownMarks();
                if (town?.SelectedId != null && town.Visible) RefreshTownRebuild();
            }
            if (runner != null)
            {
                UpdateCraftingProgress();
                // Styles are only touched when the bar moves (each change re-lays out the panel).
                float progress = runner.Progress * 100f;
                if (!Mathf.Approximately(progress, shownProgress))
                {
                    shownProgress = progress;
                    if (runner.Current != null && cards.TryGetValue(runner.Current, out var card))
                    {
                        SetMovingFill(card.BarFill, progress / 100f);
                        RefreshCardTime(runner.Current, card);
                    }
                }
            }
            UpdateForecastVisibility();
            combatPanel?.UpdateAnimation(Time.unscaledTime, Time.unscaledDeltaTime, GameSettings.ActionAnimations);
            TickPeddler(Time.unscaledDeltaTime);
            TickRareMoments();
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

        private void CloseWelcome()
        {
            if (welcomeModal == null || welcomeModal.style.display == DisplayStyle.None) return;
            welcomeModal.style.display = DisplayStyle.None;
            HideEquipmentTooltip();
        }
        private bool IsForecastShown => skillForecast != null && skillForecast.style.display == DisplayStyle.Flex;

        /// <summary>Asks for a forecast redraw on a coming frame instead of straight away.</summary>
        private void QueueForecastRefresh() => forecastDirty = true;

        // Sound ------------------------------------------------------------------------------

        /// <summary>Skill whose sound plays as a sample when the effects slider is let go.</summary>
        private string SampleSkillId => runner?.Current?.Skill != null ? runner.Current.Skill.Id
            : selected != null ? selected.Id : "mining";

        private bool IsSoundPanelOpen => soundPanel != null && soundPanel.ClassListContains("sound-panel--open") && !IsFadingOut(soundPanel);

        /// <summary>
        /// Hangs a drop-down just below the header control that opens it, right edges lined up, so
        /// it never covers its own button (or its neighbours) at any screen size or UI scale.
        /// </summary>
        private void PlaceUnder(VisualElement menu, VisualElement anchor)
        {
            if (headerMoreMenu != null && anchor?.parent == headerMoreMenu) anchor = headerMoreButton;
            if (menu?.parent == null || anchor == null || anchor.panel == null) return;
            var bounds = anchor.worldBound;
            var corner = menu.parent.WorldToLocal(new Vector2(bounds.xMax, bounds.yMax));
            menu.style.right = Mathf.Max(0f, menu.parent.layout.width - corner.x);
            menu.style.top = corner.y + 6f;
        }

        private void SetSoundPanelOpen(bool open)
        {
            if (open) PlaceUnder(soundPanel, soundButton);
            FadeMenu(soundPanel, open, on => soundPanel?.EnableInClassList("sound-panel--open", on));
            if (itemToastStack != null) itemToastStack.style.visibility = open ? Visibility.Hidden : StyleKeyword.Null; // not over the settings
            soundButton?.EnableInClassList("header__sound--open", open);
        }

        private void OnRootPointerDown(PointerDownEvent e)
        {
            if (e.target is not VisualElement target) return;
            // A click anywhere else closes the Settings, Debug Skills and skill completion drop-downs.
            // A press on the button that opened one is left alone: the button toggles it itself.
            if (IsSoundPanelOpen && !IsPressOn(soundPanel, target, e) && !IsPressOn(soundButton, target, e))
                SetSoundPanelOpen(false);
            if (IsDebugSkillsOpen && !IsPressOn(debugSkillsPanel, target, e) && !IsPressOn(debugSkillsButton, target, e))
                SetDebugSkillsOpen(false);
            if (IsCompletionOpen && !IsPressOn(completionPanel, target, e) && !IsPressOn(totalLevelBadge, target, e))
                SetCompletionOpen(false);
            if (IsGoalsOpen && !IsPressOn(goalPanel, target, e) && !IsPressOn(goalFold, target, e)) SetGoalsOpen(false);
            if (IsNotificationsOpen && !IsPressOn(notificationsPanel, target, e) && !IsPressOn(notificationsButton, target, e))
                SetNotificationsOpen(false);
        }

        /// <summary>
        /// Whether a press landed on an element. VisualElement.Contains only counts what is inside the
        /// element, not the element itself, and a press can arrive aimed elsewhere, so the area is
        /// checked too; otherwise a toggle button would close its menu on the press and open it
        /// again on the click.
        /// </summary>
        private static bool IsPressOn(VisualElement element, VisualElement target, PointerDownEvent e) =>
            element != null && (target == element || element.Contains(target) || element.worldBound.Contains(e.position));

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
            GlowActionBar(action);
        }

        // Session -----------------------------------------------------------------------------

        private void OnSessionStarted(GameSession session, OfflineReport report)
        {
            Bind(session);
            if (report != null && (IsWorthTelling(report) || session.LoadNotes.Count > 0))
                ShowWelcome(session, report);
        }

        private void OnSessionEnded()
        {
            OnOnlineSessionEnded();
            Unbind();
            MusicPlayer.AtCamp = false;
            SetSoundPanelOpen(false);
            welcomeModal.style.display = DisplayStyle.None;
            mainScreen.style.display = DisplayStyle.None;
        }

        private void Bind(GameSession session)
        {
            Unbind();
            currentSession = session;
            forecastGoalBySkill.Clear(); // goals belong to the profile, not the screen
            MusicPlayer.InSession = true;
            BindSkillExpansionSession(session);
            playerSkills = session.Skills;
            inventory = session.Inventory;
            equipment = session.Equipment;
            farming = session.Farming;
            runner = session.Runner;
            combat = session.Combat;
            playerSkills.XpChanged += OnXpChanged;
            session.GoldChanged += OnGoldChanged;
            session.Camp.Changed += OnCampBonusesChanged;
            session.FoodBuffChanged += OnFoodBuffChanged;
            BindCauldrons(session);
            session.Quests.Changed += OnQuestJournalChanged;
            inventory.Changed += OnInventoryChanged;
            inventory.ItemAdded += OnItemAdded;
            equipment.Changed += OnEquipmentChanged;
            farming.Changed += OnFarmingChanged;
            BindCues(session);
            BindStopAfter(session);
            BindDesk(session);
            runner.CurrentChanged += OnCurrentActionChanged;
            runner.Completed += OnActionCompleted;
            runner.ResourcesChanged += OnActionResourcesChanged;
            runner.BankFull += OnBankFull;
            runner.MaterialsMissing += OnMaterialsMissing;
            runner.ToolMissing += OnToolMissing;
            runner.ToolSwapped += OnToolSwapped;
            session.Merchant.Changed += OnMerchantChanged;
            session.Town.LevelChanged += OnTownLevelChanged;
            town?.Bind(session.Town);
            BindTownRebuild(session);
            CloseSkillEquipmentPicker();
            combatPanel?.Bind(session.Combat, database);

            profileName.text = session.ProfileName;
            localName = session.ProfileName;
            OnOnlineSessionStarted();
            RefreshCamp();
            selected = null;
            RefreshHeader();
            debugSkill = null;
            RefreshDebugTools();
            bank.Bind(inventory, database, (itemId, quantity) => session.SellItem(itemId, quantity, database),
                itemId => BrewCatalog.Of(itemId) is { } brew ? Drink(session, brew) : session.ConsumeFood(itemId, database), () => BuffSummary(session),
                HideEquipmentTooltip);
            catalog.Bind(database, shopIcon, inventory);
            goldCounter?.Reset();
            RefreshGold();
            ForgetLastProfile();
            BuildSkillList();
            MeetPeddler();
            RefreshMerchantView();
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
            CloseRecords();
            CloseRequests();
            CloseFriend();
            ClosePachari();
            SetMoreMenuOpen(false);
            shownRelicLevel = 0;
            MusicPlayer.InSession = false;
            UnbindSkillExpansionSession();
            if (playerSkills != null) playerSkills.XpChanged -= OnXpChanged;
            if (currentSession != null) currentSession.GoldChanged -= OnGoldChanged;
            if (currentSession != null) currentSession.Camp.Changed -= OnCampBonusesChanged;
            if (currentSession != null) currentSession.FoodBuffChanged -= OnFoodBuffChanged;
            UnbindCauldrons();
            if (currentSession != null) currentSession.Quests.Changed -= OnQuestJournalChanged;
            if (currentSession != null) currentSession.Merchant.Changed -= OnMerchantChanged;
            if (currentSession != null) currentSession.Town.LevelChanged -= OnTownLevelChanged;
            UnbindTownRebuild();
            town?.Unbind();
            if (inventory != null) inventory.Changed -= OnInventoryChanged;
            if (inventory != null) inventory.ItemAdded -= OnItemAdded;
            UnbindCues();
            UnbindStopAfter();
            UnbindDesk();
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
            runner.ToolSwapped -= OnToolSwapped;
            }
            combatPanel?.Unbind();
            CloseSkillEquipmentPicker();
            ForgetRareMoments();
            ForgetPeddlerCall();
            SetDisplay(merchantModal, false);
            ClearItemToasts();
            SetNotificationsOpen(false);
            notifications.Clear();
            ResetCraftingUi();
            HideEquipmentTooltip();
            wasMerchantPresent = false;
            bank?.Unbind();
            bankDirty = craftingDirty = false;
            skillEquipmentPickerDirty = false;
            questsDirty = false;
            judging.Clear();
            questList?.Clear(); // its cards belong to this profile
            playerSkills = null;
            nowWhy = nowWork = ""; // and the bar does not tell what the last one did
            skillScrolls.Clear(); // another profile starts with pages of its own
            scrolledSkillId = null;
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

            // Camp, Town, Bank, Quests, Journal, Shop, Party and the peddler sit in the header beside the title, leaving the left
            // bar to the skills. (Without the header slot they go back to the top of the list.)
            if (headerNav != null)
            {
                headerNav.Clear();
                headerNav.Add(CreateCampRow());
                headerNav.Add(CreateTownRow());
                headerNav.Add(CreateBankRow());
                headerNav.Add(CreateQuestRow());
                headerNav.Add(CreateJournalRow());
                headerNav.Add(CreateShopRow());
                headerNav.Add(CreatePartyRow());
                headerNav.Add(CreatePeddlerRow());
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
                services.Add(CreateJournalRow());
                services.Add(CreateShopRow());
                services.Add(CreatePartyRow());
                services.Add(CreatePeddlerRow());
                skillList.Add(services);
            }

            skillList.Add(CreateSkillListHead());
            foreach (SkillGroup group in System.Enum.GetValues(typeof(SkillGroup)))
            {
                bool any = false;
                foreach (var skill in database.Skills)
                {
                    if (skill == null || skill.Group != group) continue;
                    if (!any)
                    {
                        // The arrow button lies on the line of the first title, so a title must let the pointer through.
                        var title = new Label(group.ToString().ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
                        title.AddToClassList("group-title");
                        skillList.Add(title);
                        any = true;
                    }
                    skillList.Add(CreateRow(skill));
                }
            }
            if (whatNextBox != null) skillList.Add(whatNextBox);
            ApplySkillListCollapsed();
        }

        // Desktop: the arrow at the top of the skill list folds it down to each skill's icon, level
        // and percent to the next level, giving the skill screen more room. Remembered between runs.
        private Button skillListToggle;

        private VisualElement CreateSkillListHead()
        {
            var head = new VisualElement();
            head.AddToClassList("skill-list__head");
            var title = new Label("SKILLS") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("skill-list__title");
            head.Add(title);
            skillListToggle = new Button(() =>
            {
                GameSettings.SkillListCollapsed = !GameSettings.SkillListCollapsed;
                ApplySkillListCollapsed();
            });
            skillListToggle.AddToClassList("button");
            skillListToggle.AddToClassList("skill-list__toggle");
            // A chevron drawn from two borders of a turned square, so it needs no font glyph.
            var chevron = new VisualElement { pickingMode = PickingMode.Ignore };
            chevron.AddToClassList("skill-list__chevron");
            skillListToggle.Add(chevron);
            head.Add(skillListToggle);
            return head;
        }

        private void ApplySkillListCollapsed()
        {
            if (skillList == null) return;
            bool collapsed = GameSettings.SkillListCollapsed && !phoneLayout;
            skillList.EnableInClassList("skill-list--collapsed", collapsed);
            RefreshWhatNext();
            if (skillListToggle != null)
                skillListToggle.tooltip = collapsed ? "Show skill names" : "Collapse to icons and levels";
        }

        private VisualElement CreateRow(SkillDefinition skill)
        {
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.RegisterCallback<PointerEnterEvent>(_ => ShowSkillHoverTooltip(skill, row));
            row.RegisterCallback<PointerLeaveEvent>(_ => LeaveSkillRow(skill));

            row.AddToClassList("skill-row--" + skill.Group.ToString().ToLowerInvariant());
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
            var campTags = new VisualElement { pickingMode = PickingMode.Ignore };
            campTags.AddToClassList("skill-row__camp");
            campTags.style.display = DisplayStyle.None;
            text.Add(campTags);
            row.Add(text);

            row.RegisterCallback<ClickEvent>(_ => { Select(skill); HideSkillHoverTooltip(skill); }); // the box would lie over the first card

            rows[skill.Id] = new SkillRow { Skill = skill, Root = row, Name = name, Level = level, BarFill = fill, Percent = percent, CampTags = campTags };
            RefreshRow(skill);
            RefreshCampTags(rows[skill.Id]);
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
            shopRow = CreateNavRow("S", "badge--shop", "Shop", shopIcon, out shopRowCount);
            shopRow.AddToClassList("nav-half");
            shopRow.RegisterCallback<ClickEvent>(_ => ShowShop());
            return shopRow;
        }

        private void RefreshQuestNavigation()
        {
            if (questRowCount == null || currentSession == null) return;
            var journal = currentSession.Quests;
            int ready = journal.GetReadyToClaim().Count() + journal.GetActiveOrAvailable().Count(journal.HasGoodsFor) + currentSession.Bounties.ReadyCount;
            // Only what can be turned in is worth a number, in gold.
            var waiting = currentSession.Fire.Waiting;
            bool night = waiting != null;
            SetNavCount(questRowCount, ready > 0 ? $"{ready}" : "", "Quests" + (ready > 0 ? $"\n{ready} ready to turn in" : "") + (night ? $"\n{waiting.Kind} waits for you" : journal.LastActWaits ? "\nThe last act waits for you" : ""), true);
            ShowNavDot(questRowCount, (night || journal.LastActWaits) && ready == 0);
            RefreshJournalButton(); // a finished set is claimed there
        }

        private void RefreshBankRow()
        {
            if (bankRowCount == null || inventory == null) return;
            // Only worth a number once it gets full.
            bool nearlyFull = inventory.UsedSlots * 10 >= inventory.Capacity * 8;
            SetNavCount(bankRowCount, nearlyFull ? $"{inventory.UsedSlots}/{inventory.Capacity}" : "", $"Bank\n{inventory.UsedSlots} of {inventory.Capacity} slots used");
            RefreshBankMoreButton();
            bankRowCount.EnableInClassList("nav-tile__count--full", inventory.IsFull);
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

        /// <summary>The Town tile's hover text: every building's level added up, out of the most there can be.</summary>
        private void RefreshTownCount()
        {
            var state = currentSession?.Town;
            if (townRowCount == null || state == null) return;
            string ready = payable.Count == 0 ? "" : $"\nYou can pay for {(payable.Count == 1 ? TownCatalog.Find(payable[0]).Name : $"{payable.Count} buildings")} now";
            SetNavCount(townRowCount, "", $"Town\nTown level {state.TotalLevels} of {state.MaxTotalLevels}{ready}");
        }

        // The buildings whose next level can be paid for now, looked up now and then: gold and goods change with every action.
        private readonly List<string> payable = new();
        private VisualElement townDot;
        private float payableClock;

        private void TickPayableBuildings(float deltaSeconds)
        {
            payableClock -= deltaSeconds;
            if (payableClock > 0 || currentSession == null || townRow == null) return;
            payableClock = 1f;
            RefreshNoticeBoard(); // a new fighting level may open it
            RefreshTownConditions(true);
            var now = TownCatalog.Buildings.Where(b => currentSession.CanPayBuilding(b.Id)).Select(b => b.Id).ToList();
            town?.MarkPayable(now);
            if (townDot?.panel != null && now.SequenceEqual(payable)) return;
            payable.Clear();
            payable.AddRange(now);
            if (townDot?.panel == null)
            {
                townDot = new VisualElement { name = "town-dot", pickingMode = PickingMode.Ignore };
                townDot.AddToClassList("better-mark");
                townRow.Q(className: "nav-tile__badge").Add(townDot);
            }
            SetDisplay(townDot, payable.Count > 0);
            RefreshTownCount();
        }

        private void OnTownLevelChanged(string buildingId, int level)
        {
            RefreshTownCount();
            RefreshTownConditions(false);
            RefreshDebugTools();
        }

        /// <summary>A Camp / Bank button: its icon (or a letter if there is none), title and a count.</summary>
        private static VisualElement CreateNavRow(string letterText, string badgeClass, string title, Texture2D icon,
            out Label right)
        {
            // A tile in the top bar: a big icon, the name under it, and a small number in the corner when there is one to tell.
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            row.AddToClassList("nav-tile");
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
                AddNavMotion(row, image);
                badge.Add(image);
            }
            else
            {
                var letter = new Label(letterText);
                letter.AddToClassList("badge__letter");
                badge.Add(letter);
            }
            row.Add(badge);
            var name = new Label(title);
            name.AddToClassList("skill-row__name");
            name.AddToClassList("nav-tile__name");
            row.Add(name);
            right = new Label();
            right.AddToClassList("skill-row__level");
            right.AddToClassList("nav-tile__count");
            row.Add(right);
            name.pickingMode = PickingMode.Ignore;
            right.pickingMode = PickingMode.Ignore;
            right.style.display = DisplayStyle.None;
            row.tooltip = title;
            return row;
        }

        /// <summary>The small number in the corner of a top bar tile (none hides it); its hover text says what it counts.</summary>
        private static void SetNavCount(Label count, string number, string hover, bool ready = false)
        {
            if (count == null) return;
            count.text = number;
            count.style.display = number.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            count.EnableInClassList("nav-tile__count--ready", ready);
            if (count.parent != null) count.parent.tooltip = hover;
        }

        /// <summary>Who is at the fire: the lobby's members while in one, otherwise just you.</summary>
        private string lastCampStyle;
        private (string outfit, string dye, string title) lastCampLook;
        /// <summary>Alone there is no lobby to say that the outfit or title changed, so the camp looks itself.</summary>
        private bool IsLookNew() => currentSession != null &&
            lastCampLook != (currentSession.Wardrobe.OutfitId, currentSession.Wardrobe.DyeId, currentSession.Titles.Shown);
        private int lastCampLevel;
        private (string skill, int level) lastCampWork;
        private (string, int) CampWork => currentSession?.ActiveSkillId is { Length: > 0 } id ? (id, currentSession.Skills.GetLevel(id)) : ("", 0);
        private bool IsWorkNew() => lastCampWork != CampWork;
        private void RefreshCamp()
        {
            if (camp == null) return;
            lastCampStyle = LocalCampStyle;
            lastCampWork = CampWork;
            lastCampLevel = LocalCampLevel(lastCampStyle);
            lastCampLook = (currentSession?.Wardrobe.OutfitId, currentSession?.Wardrobe.DyeId, currentSession?.Titles.Shown);
            var members = LobbyCampMembers() ?? new List<CampMember> { LocalCampMember(localName, 0) };
            camp.SetMembers(members);
            camp.Props.SetTrophies(TrophiesAtTheFire, database);
            camp.Props.SetPets(currentSession?.Companions, camp.IsTaken);
            SetNavCount(campRowCount, camp.MemberCount > 1 ? $"{camp.MemberCount}/{CampView.SeatCount}" : "", $"Camp\n{camp.MemberCount} of {CampView.SeatCount} at the fire");
        }

        private void ClearNavSelection()
        {
            hoverBox?.Hide(); // it explained something on the page that closes now
            SetSceneBare(false);
            var archive = skillDetailHost.panel?.visualTree.Q("library-panel");
            if (archive != null) archive.style.display = DisplayStyle.None;
            CloseSkillEquipmentPicker();
            if (selected != null && rows.TryGetValue(selected.Id, out var old))
                old.Root.RemoveFromClassList("skill-row--selected");
            selected = null;
            RefreshHeader();
            bankRow?.RemoveFromClassList("skill-row--selected");
            campRow?.RemoveFromClassList("skill-row--selected");
            townRow?.RemoveFromClassList("skill-row--selected");
            questRow?.RemoveFromClassList("skill-row--selected");
            shopRow?.RemoveFromClassList("skill-row--selected");
            partyRow?.RemoveFromClassList("skill-row--selected");
            skillDetailHost.style.display = DisplayStyle.None;
            skillForecast.style.display = DisplayStyle.None;
            forecastSkillId = null;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            bank.Visible = false;
            if (camp != null) camp.Visible = false;
            if (raidView != null) raidView.Visible = false;
            if (towerView != null) towerView.Visible = false;
            if (town != null) town.Visible = false;
            itemToastStack?.RemoveFromClassList("item-toast-stack--top");
            itemToastStack?.RemoveFromClassList("item-toast-stack--header");
            itemToastStack?.RemoveFromClassList("item-toast-stack--party");
            itemToastStack?.RemoveFromClassList("item-toast-stack--combat");
            itemToastStack?.RemoveFromClassList("item-toast-stack--bar");
            PlaceContentToasts();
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
            RefreshCamp();
            camp.Visible = true;
            MusicPlayer.AtCamp = true;      // the cave theme plays only by the fire
        }

        private void ShowTown()
        {
            ClearNavSelection();
            townRow.AddToClassList("skill-row--selected");
            town.Visible = true;
            RefreshTownConditions(true);
            TownNewsIsOld(); // the window of a building may still be open from the last visit
            RefreshTownMarks();
            RefreshNoticeBoard();
            MessagesOffThePage(); // the town's buildings fill the map, and the quests of whoever lives there have their buttons at the right
            RefreshDebugTools();
        }

        private void ShowBank()
        {
            ClearNavSelection();
            bankRow.AddToClassList("skill-row--selected");
            bank.Visible = true;
            MessagesOffThePage(); // not over the sell buttons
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
            MessagesOffThePage(); // a reward brings news, and the next Claim reward lies where the news would be
            RefreshQuestView();
        }

        private void SetQuestView(QuestJournalView view)
        {
            boardTab = BoardTab.Story;
            questViewMode = view;
            RefreshQuestView();
        }

        private void ShowShop()
        {
            shopSelectedCategory = ShopOrder.FirstTab(currentSession, database, selected?.Id);
            shopShelf.Clear();
            shopStatus.text = ""; // what was bought on the last visit is no news
            currentSession.LookAtShop();
            RefreshNextStepNotes();
            ClearNavSelection();
            shopRow.AddToClassList("skill-row--selected");
            SetDisplay(shopView, true);
            MessagesOffThePage();
            RefreshShopView();
            RefreshMerchantView();
        }

        private void Select(SkillDefinition skill)
        {
            hoverBox?.Hide();
            CloseSkillMastery();
            ClearNavSelection();
            skillDetailHost.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.Flex;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            selected = skill;
            if (openedCard?.Skill != skill) openedCard = null;
            RefreshHeader();
            SetDisplay(skillMasteryButton, skill.Group != SkillGroup.Combat);
            RefreshSkillSurge();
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
            skillBackdrop.style.backgroundImage = SkillPicture(skill);
            detailName.text = skill.DisplayName;
            detailGroup.text = skill.Group.ToString();
            detailDescription.text = skill.Description;
            StyleSkillScene(skill);
            BuildActionCards();
            PlaceBestXp();
            RefreshBackToRecipe();
            RefreshNextGoal(); // at once, not with its next look a second later
            bool isFarming = skill.Id == "farming";
            bool isCombatSkill = IsCombatSkill(skill.Id);
            if (isCombatSkill)
            {
                itemToastStack?.AddToClassList(phoneLayout ? "item-toast-stack--combat" : "item-toast-stack--bar");
                combatPanel?.ShowForSkill(skill.Id);
                if (equipmentDrawer != null) equipmentDrawer.style.display = DisplayStyle.None;
                if (equipmentToggle != null) equipmentToggle.text = "Equipment";
            }
            else combatPanel?.Hide();
            // Crafting pop-ups would cover the recipe panels on the right, so they sit in the header like in the shop.
            if (IsCraftingSkill(skill)) itemToastStack?.AddToClassList("item-toast-stack--header");
            PlaceContentToasts();
            UpdateForecastVisibility();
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
            BuildCauldrons();
            actionList.Clear();
            fishingPanel = null;
            RemoveFishingHeaderWaters();
            stationTabs.Clear();
            armorSetTabs.Clear();
            SetDisplay(armorSetTabs, false);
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
            if (selected.Actions.Any(a => a != null && a.CatchesFromTool))
            {
                BuildFishingWaters();
                RefreshCards();
                return;
            }
            bool hasActions = false;
            // The next gathering milestones keep their names hidden until unlocked.
            int level = playerSkills.GetLevel(selected.Id);
            var reached = selected.Actions.Where(a => a != null && a.RequiredLevel <= level).ToList();
            var ahead = selected.Actions.Where(a => a != null && a.RequiredLevel > level).ToList();
            var tabNames = selected.Actions.Where(a => a != null).Select(a => a.Category).Distinct().ToList();
            bool tabbed = tabNames.Count > 1 && actionTabs != null;
            string shownCategory = null;
            if (tabbed)
            {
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
            int low = FoldLowCards(reached.Where(a => !tabbed || a.Category == shownCategory));
            foreach (var action in reached)
            {
                if (tabbed && action.Category != shownCategory || foldedCards.Contains(action)) continue;
                actionList.Add(CreateCard(action));
                hasActions = true;
            }
            hasActions |= AddNextUnlockCard(ahead.Where(a => !tabbed || a.Category == shownCategory));
            AddLowCardsLine(low);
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
            // Size the new cards now and once laid out: switching skills keeps the list's width, so no
            // geometry change would re-fit them.
            FitCardsToWidth(actionList);
            actionList.schedule.Execute(() => FitCardsToWidth(actionList));
        }



        // Cards are at least this wide; on PC each row stretches its cards to fill the space, so
        // there is no empty strip at the right of the grid. Each card also has a 6px right margin.
        private const float CardMinWidth = 285f;
        // A short row (fewer cards than fit) spreads its cards out, up to this width each.
        private const float CardMaxWidth = 420f;
        private const float CardGap = 10f;

        /// <summary>Sizes the action cards directly inside <paramref name="container"/> so a whole number of
        /// them fills its width. The phone keeps its fixed card width.</summary>
        private void FitCardsToWidth(VisualElement container)
        {
            container.EnableInClassList("actions--wide", !phoneLayout);
            float width = container.contentRect.width;
            if (float.IsNaN(width) || width <= 0f) return;
            float minWidth = selected?.Id switch
            {
                "hunting" => 290, "fishing" => 335, "cooking" => 276,
                "leatherworking" => 286, "woodworking" => 300, _ => CardMinWidth
            };
            int columns = Mathf.Max(1, Mathf.FloorToInt(width / (minWidth + CardGap)));
            if (container.ClassListContains("armor-recipes")) columns = Mathf.Clamp(columns, 1, 2);
            // Fewer cards than columns: use fewer, wider columns so the row reaches the right side.
            int cardCount = container.Children().Count(child => child.ClassListContains("action-card"));
            if (cardCount > 0 && cardCount < columns)
                columns = Mathf.Max(cardCount, Mathf.CeilToInt(width / (CardMaxWidth + CardGap)));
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
                    var caption = new Label("Undiscovered");
                    caption.AddToClassList("action-card__name");
                    preview.Add(caption);
                    preview.Add(Words($"Unlocks at {selected.DisplayName} level {milestone.Key}", "action-card__mystery-level"));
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

            // A cast's XP and catch come from the rod, so its card names the time per cast only.
            var info = new Label(action.CatchesFromTool
                ? "Catch and XP from your rod"
                : CardInfoText(action));
            info.AddToClassList("action-card__info");

            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("action-card__icon-frame");
            var icon = new Image { image = action.Item != null ? action.Item.Icon : null, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("action-card__icon");
            icon.style.display = action.Item != null && action.Item.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            iconFrame.Add(icon);
            var labels = new VisualElement();
            labels.AddToClassList("action-card__labels");
            labels.Add(top);
            // The level line, with the banked count (added below) at its right.
            var infoRow = new VisualElement();
            infoRow.AddToClassList("action-card__info-row");
            infoRow.Add(info);
            labels.Add(infoRow);
            // How long one takes for this player, and while it runs, how long is left.
            var time = new Label();
            time.AddToClassList("action-card__time");
            labels.Add(time);
            if (action.Category == "Armor" && action.Item != null)
            {
                var guard = new Label($"{ClassDefence.ArmourText(action.Item, "  ·  ")}  ·  {action.Item.WearStyleName} {action.Item.RequiredSkillLevel}");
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
                var itemIcon = new Image { image = ItemImage(ingredient.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                var amount = new Label($"{ingredient.quantity} × {ingredient.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankPill(have));
                RegisterItemTooltip(row, ingredient.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = ingredient.item.Id, FishTier = ingredient.fishTier, Quantity = ingredient.quantity,
                    Tooltip = $"Each one uses {ingredient.quantity} {ingredient.DisplayName}" });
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
                var itemIcon = new Image { image = ItemImage(drop.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                int each = Math.Max(1, drop.quantity);
                var amount = new Label($"{each} × {drop.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankPill(have));
                RegisterItemTooltip(row, drop.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = drop.item.Id, Quantity = each, IsDrop = true,
                    Tooltip = $"Each one also gives {each} {drop.item.DisplayName}" });
            }

            // Lucky finds, such as worms while picking herbs: "[icon] 4% Earthworm" and the bank count.
            if (action.ChanceDrops.Count > 0)
            {
                var caption = new Label("SOMETIMES FINDS");
                caption.AddToClassList("action-card__needs-caption");
                materials.Add(caption);
            }
            foreach (var drop in action.ChanceDrops)
            {
                if (drop.item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("action-card__need");
                var itemIcon = new Image { image = ItemImage(drop.item), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                itemIcon.AddToClassList("action-card__need-icon");
                string quantity = drop.Minimum == drop.Maximum
                    ? (drop.Minimum == 1 ? "" : $"{drop.Minimum} ")
                    : $"{drop.Minimum}–{drop.Maximum} ";
                var amount = new Label($"{drop.chancePercent:0.#}% {quantity}{drop.item.DisplayName}");
                amount.AddToClassList("action-card__need-name");
                var have = new Label();
                have.AddToClassList("action-card__need-have");
                row.Add(itemIcon);
                row.Add(amount);
                row.Add(BankPill(have));
                RegisterItemTooltip(row, drop.item);
                materials.Add(row);
                needs.Add(new NeedRow { Root = row, Have = have, ItemId = drop.item.Id, Quantity = 1, IsDrop = true,
                    Tooltip = $"Each completion has a {drop.chancePercent:0.#}% chance to find {quantity}{drop.item.DisplayName}" });
            }

            // How many of the item are already in the bank, after the bank symbol.
            var ownedRow = new VisualElement();
            ownedRow.AddToClassList("action-card__owned");
            ownedRow.AddToClassList("action-card__bank-pill");
            ownedRow.Add(BankSymbol());
            var owned = new Label();
            owned.AddToClassList("action-card__owned-count");
            ownedRow.Add(owned);
            var lockLabel = new Label($"Needs level {action.RequiredLevel}");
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
                Needs = needs, Lock = lockLabel, BarFill = fill, Time = time, Info = info, Action = action };
            RefreshCardXp(cards[action]);
            RefreshCardTime(action, cards[action]);
            return card;
        }

        /// <summary>The Bank button's chest icon, small, standing for "in your bank".</summary>
        private VisualElement BankSymbol()
        {
            var symbol = new Image { image = SmallPicture.Of(bankIcon), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, tooltip = "In your bank" };
            symbol.AddToClassList("action-card__bank-symbol");
            return symbol;
        }

        /// <summary>"[chest] 20 in bank": a small framed tag so a bank count reads as one, not as a cost.</summary>
        private VisualElement BankPill(Label count)
        {
            var pill = new VisualElement { pickingMode = PickingMode.Ignore };
            pill.AddToClassList("action-card__bank-pill");
            pill.Add(BankSymbol());
            pill.Add(count);
            return pill;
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
                string locked = runner.LockedMaterial(action);
                ShowNotice(locked != null ? TradeRules.LockedMessage(locked) : $"Need {FormatIngredients(action, false)}");
                return;
            }
            runner.TryStart(action);
        }

        private void OnBankFull(SkillAction action)
        {
            string item = action.Item != null ? action.Item.DisplayName : action.DisplayName;
            StoppedBecause($"Bank full: no free slot for {item}");
        }
        private void OnMaterialsMissing(SkillAction action)
        {
            string locked = runner.LockedMaterial(action);
            StoppedBecause(locked != null ? TradeRules.LockedMessage(locked) : $"Out of materials for {action.DisplayName}");
        }
        private void OnToolMissing(SkillAction action) => ShowNotice($"{action.DisplayName} needs {ToolNeeded(action)} in the Tool slot");
        private void OnToolSwapped(SkillAction action) => ShowNotice($"Rod swapped: stopped fishing at {action.DisplayName}. Start again to fish with the new rod.");

        /// <summary>"a Willow Rod or better" for an action that needs a tool tier.</summary>
        private string ToolNeeded(SkillAction action)
        {
            var tool = database?.ToolForTier(action.Skill?.Id, action.RequiredToolTier);
            return tool != null ? $"{WithArticle(tool.DisplayName)} or better" : $"a tier {action.RequiredToolTier} tool";
        }

        private static string WithArticle(string name) => ItemCatalog.WithArticle(name);

        private string FormatIngredients(SkillAction action, bool includeCounts)
        {
            var parts = new List<string>();
            foreach (var ingredient in action.Ingredients)
            {
                if (ingredient.item == null) continue;
                string amount = includeCounts ? $"{(database != null ? database.Count(inventory, ingredient) : inventory.Count(ingredient.item.Id))}/{ingredient.quantity}" : $"{ingredient.quantity}";
                parts.Add($"{amount} {ingredient.DisplayName}");
            }
            return parts.Count == 0 ? "no materials" : string.Join(" + ", parts);
        }

        /// <summary>"Takes 2.85s  (5% faster)"; "1.2s left of 2.85s" while it runs. The hover box names what makes it faster.</summary>
        /// <summary>"Lv 10  ·  5 XP": the XP is what this player gets, boosts included, as in the crafting side panel.</summary>
        private string CardInfoText(SkillAction action) =>
            $"Lv {action.RequiredLevel}  ·  {(runner != null ? runner.ExperienceFor(action) : action.Xp):N0} XP";

        /// <param name="sources">Where the skill's XP boost comes from. The same for all its cards, so a refresh of many asks only once.</param>
        /// <param name="parts">The words for them, for the same reason.</param>
        private void RefreshCardXp(ActionCard card, List<(string source, int percent)> sources = null, string parts = null)
        {
            if (card?.Info == null || card.Action == null || card.Action.CatchesFromTool || runner == null || currentSession == null) return;
            long boosted = runner.ExperienceFor(card.Action);
            string text = CardInfoText(card.Action);
            if (card.Info.text != text) card.Info.text = text;
            sources ??= currentSession.XpBonusSources(card.Action.Skill.Id);
            parts ??= XpBonusText.Parts(sources);
            card.Info.tooltip = XpBonusText.TooltipWith(card.Action.Xp, boosted, parts);
            SetTooltipNote(card.Root, boosted != card.Action.Xp ? parts : "");
        }

        private void RefreshCardTime(SkillAction action, ActionCard card)
        {
            if (card?.Time == null || runner == null || currentSession == null) return;
            float seconds = runner.DurationFor(action);
            bool running = runner.Current == action;
            float left = running ? Mathf.Max(0f, seconds - (float)runner.Elapsed) : 0f;
            var shown = (running ? Mathf.RoundToInt(left * 10f) : -1, seconds);
            if (card.ShownTime == shown) return;
            card.ShownTime = shown;
            string text;
            if (running)
                text = $"{left:0.0}s left of {ActionTime(seconds)}";
            else
                text = !action.CatchesFromTool && seconds < action.Duration - 0.004f
                    ? $"Takes {ActionTime(seconds)}  ({(1f - seconds / action.Duration) * 100f:0}% faster)" : $"Takes {ActionTime(seconds)}";
            if (card.Time.text != text) card.Time.text = text;
        }

        private static string ActionTime(float seconds) =>
            seconds >= 60f ? $"{(int)(seconds / 60f)}m {seconds % 60f:0.#}s" : $"{seconds:0.##}s";

        private void RefreshCards()
        {
            if (selected == null) return; // another page is open: choosing a skill builds its cards anew
            RefreshFishingPanel();
            var sources = currentSession?.XpBonusSources(selected.Id);
            string parts = XpBonusText.Parts(sources);
            foreach (var (action, card) in cards)
            {
                bool unlocked = action.IsUnlocked(playerSkills);
                bool active = runner.Current == action;
                card.Root.EnableInClassList("action-card--locked", !unlocked);
                card.Root.EnableInClassList("action-card--active", active);
                card.Root.EnableInClassList("action-card--selected", IsCraftingSkill(action.Skill) && action == selectedCraftingRecipe);
                // Unlocked by level but missing the tool (a fishing rod): the lock line names the tool.
                bool hasTool = runner.HasTool(action);
                card.Lock.text = unlocked ? $"Needs {ToolNeeded(action)}" : $"Needs level {action.RequiredLevel}";
                card.Lock.style.display = unlocked && hasTool ? DisplayStyle.None : DisplayStyle.Flex;
                bool showOwned = action.Item != null && (unlocked || IsCraftingSkill(action.Skill));
                card.OwnedRow.style.display = showOwned ? DisplayStyle.Flex : DisplayStyle.None;
                if (showOwned)
                {
                    long banked = inventory.Count(action.Item.Id);
                    // Most actions make one; only say how many when it's more.
                    card.Owned.text = action.Quantity > 1 ? $"{banked:N0} in bank  ·  makes {action.Quantity}" : $"{banked:N0} in bank";
                    card.OwnedRow.tooltip = $"{banked:N0} {action.Item.DisplayName} in your bank";
                }
                card.Materials.style.display = card.Needs.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                foreach (var need in card.Needs)
                {
                    long have = need.FishTier > 0 ? database.Count(inventory, new RecipeIngredient(database.FindItem(need.ItemId), need.Quantity, need.FishTier)) : inventory.Count(need.ItemId);
                    need.Have.text = $"{have:N0} in bank";
                    need.Root.EnableInClassList("action-card__need--missing", !need.IsDrop && have < need.Quantity);
                    need.Root.tooltip = $"{need.Tooltip}. You have {have:N0} in your bank.";
                }
                RefreshCardTime(action, card);
                if (action.Skill.Id == selected.Id) RefreshCardXp(card, sources, parts); else RefreshCardXp(card);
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
            RefreshBackToRecipe();
            shownProgress = -1f;
            if (action != null) CloseGoalDone();
            foreach (var (id, row) in rows)
                row.Root.EnableInClassList("skill-row--active", action != null && action.Skill.Id == id);
            RefreshCards();
            RefreshCraftingPanels();
            UpdateForecastVisibility();
            if (action != null && selected != null && action.Skill.Id == selected.Id)
                SetForecastAction(action);
            else
                QueueForecastRefresh();
            if (IsForecastShown) RefreshSkillForecast();
        }

        private void UpdateForecastVisibility()
        {
            string shownFor = selected != null && !IsCombatSkill(selected.Id) && IsAmbientActivityActive() ? selected.Id : null;
            if (skillForecast != null) SetDisplay(skillForecast, shownFor != null);
            RefreshBottomBarVisibility();
            if (forecastSkillId == shownFor) return;
            forecastSkillId = shownFor;
            if (shownFor != null) QueueForecastRefresh();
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
            RefreshGoldShopIfNeeded();
            if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
        }

        // One brew works at a time: another one takes its place, so the player is asked first.
        private bool Drink(GameSession session, Brew brew)
        {
            if (session.BrewLostBy(brew) is not { } lost) return DrinkNow(session, brew);
            string name = database.FindItem(brew.ItemId).DisplayName, old = database.FindItem(lost.brew.ItemId).DisplayName;
            AskFirst($"Drink {name} instead of {old}?", $"Only one brew for {(brew.IsForFights ? "fights" : "work")} works at a time. Your {old} still has {WillLast.Format(TimeSpan.FromSeconds(lost.seconds))}. That time would be lost.",
                "Keep it", $"Drink {name}", () => DrinkNow(session, brew));
            return false;
        }

        private bool DrinkNow(GameSession session, Brew brew)
        {
            if (session.DrinkBrew(brew.ItemId)) return true;
            ShowNotice($"You drank {ActiveBrews.MostBottles} bottles of it already. Drink more when one of them has worn off.", false);
            return false;
        }

        // The meal and the brews that work, one line each.
        private string BuffSummary(GameSession session)
        {
            var lines = new[] { session.FoodBuffRemainingSeconds > 0 ? session.FoodBuffSummary(database) : "", session.BrewSummary(true), session.BrewSummary(false) }.Where(l => l.Length > 0).ToList();
            return lines.Count > 0 ? string.Join("\n", lines) : session.FoodBuffSummary(database);
        }

        private void OnFoodBuffChanged()
        {
            bank?.RefreshFoodBuffStatus();
            RefreshCraftingPanels();
        }

        private void RefreshGold()
        {
            if (goldBalance == null || currentSession == null) return;
            long gold = currentSession.Gold;
            if (goldCounter != null) goldCounter.Set(gold, GameSettings.ScreenEffects);
            else goldBalance.text = WalletAmount(gold);
            // The exact amount on hover once the wallet shortens it.
            goldBalance.parent.parent.tooltip = gold >= WalletShortFrom ? $"{gold:N0} gold" : "";
        }

        // The wallet shows the full amount up to 99,999,999; past that it shortens (123.4M, 4.56B) so
        // the header never runs out of room.
        private const long WalletShortFrom = 100_000_000;

        private static string WalletAmount(long gold)
        {
            if (gold < WalletShortFrom) return gold.ToString("N0");
            if (gold < 1_000_000_000L) return (gold / 1e6).ToString("0.#") + "M";
            if (gold < 1_000_000_000_000L) return (gold / 1e9).ToString(gold < 10_000_000_000L ? "0.##" : "0.#") + "B";
            if (gold < 1_000_000_000_000_000L) return (gold / 1e12).ToString("0.##") + "T";
            return (gold / 1e15).ToString("0.#") + "Q";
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
            if (oldLevel != newLevel) RefreshSkillMasteryIfOpen(); // not on every bit of XP: a click on a choice would get lost
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (newLevel > oldLevel)
            {
                SoundEffects.PlayAction("levelup");
                ShowLevelUp(skillId, newLevel);
                TellNewThings(skill, oldLevel, newLevel);
            }
            if (selected != null && selected.Id == skillId)
            {
                craftingDirty = true; // what was made changes the bank as well: the recipe is drawn once for both, next frame
                if (skillEquipmentModal?.style.display == DisplayStyle.Flex) skillEquipmentPickerDirty = true;
                if (oldLevel != newLevel)
                {
                    // A level that reaches a hidden unlock reveals it: rebuild the cards.
                    if (skill != null && skill.Actions.Any(a => a != null && a.RequiredLevel > oldLevel && a.RequiredLevel <= newLevel))
                        BuildActionCards();
                    else RefreshCards();
                    PlaceBestXp();
                    BuildSkillForecast();
                }
                else QueueForecastRefresh(); // XP lands on every blow and action: redraw once, later
                if (skillId == "farming" && oldLevel != newLevel) BuildFarmingPlots();
            }
            if (oldLevel != newLevel) RefreshTotal();
            RefreshCompletionPanel();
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
            if (skill.Id == Cauldrons.SkillId) RefreshCauldronMark();
            if (hoveredSkill != null && hoveredSkill.Id == skill.Id)
                UpdateSkillHoverTooltip(skill, row.Root);
        }

        private void ShowSkillHoverTooltip(SkillDefinition skill, VisualElement rowRoot)
        {
            if (skill == null || rowRoot == null || skillHoverTooltip == null || playerSkills == null) return;
            skillLeaveTimer?.Pause();
            hoveredSkill = skill;
            UpdateSkillHoverTooltip(skill, rowRoot);
            SetDisplay(skillHoverTooltip, true);
            skillHoverTooltip.BringToFront();
        }

        // The small gap to the next row does not close the box: it would blink on the way down the list.
        private IVisualElementScheduledItem skillLeaveTimer;
        private void LeaveSkillRow(SkillDefinition skill)
        {
            skillLeaveTimer?.Pause();
            skillLeaveTimer = skillHoverTooltip?.schedule.Execute(() => HideSkillHoverTooltip(skill));
            skillLeaveTimer?.ExecuteLater(ItemHover.GraceMs);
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
            if (skillHoverLevel != null) skillHoverLevel.text = maxed ? $"LEVEL {level}   ·   MAX" : $"LEVEL {level} / {XpTable.MaxLevel}    ·    {Mathf.FloorToInt(XpTable.ProgressInLevel(xp) * 100f)}% TO NEXT";
            if (skillHoverXp != null)
                skillHoverXp.text = maxed ? $"{xp:N0} total XP" : $"{xp:N0} / {XpTable.XpForLevel(level + 1):N0} XP";
            if (skillHoverRemaining != null)
                skillHoverRemaining.text = maxed ? "All skill levels mastered" : $"{XpTable.XpToNextLevel(xp):N0} XP left to level {level + 1}";
            string campLine = CampLineFor(skill);
            if (skillHoverCamp != null) skillHoverCamp.text = campLine;
            SetDisplay(skillHoverCamp, campLine.Length > 0);
            if (skillHoverProgressFill != null)
                skillHoverProgressFill.style.width = Length.Percent(maxed ? 100f : XpTable.ProgressInLevel(xp) * 100f);

            Rect rootBounds = uiRoot.worldBound;
            Rect rowBounds = rowRoot.worldBound;
            float tooltipWidth = Mathf.Clamp(rootBounds.width - 16f, 1f, 352f);
            skillHoverTooltip.style.width = tooltipWidth;
            float tooltipHeight = float.IsNaN(skillHoverTooltip.resolvedStyle.height) ? 170f : Mathf.Max(154f, skillHoverTooltip.resolvedStyle.height);
            float left = rowBounds.xMax - rootBounds.xMin + 10f;
            if (left + tooltipWidth > rootBounds.width - 8f)
                left = rowBounds.xMin - rootBounds.xMin - tooltipWidth - 10f;
            float top = rowBounds.yMin - rootBounds.yMin;
            skillHoverTooltip.style.left = Mathf.Clamp(left, 8f, Mathf.Max(8f, rootBounds.width - tooltipWidth - 8f));
            skillHoverTooltip.style.top = Mathf.Clamp(top, 8f, Mathf.Max(8f, rootBounds.height - tooltipHeight - 8f));
        }

        // Rank titles by game completion: 0% is a new profile (every skill at 1), 100% is every
        // skill at 99. Each rank runs from its own percent up to just before the next one's.
        private static readonly (float from, string id, string name)[] TotalLevelRanks =
        {
            (0f, "novice", "Novice"), (5f, "apprentice", "Apprentice"), (15f, "journeyman", "Journeyman"),
            (25f, "adept", "Adept"), (40f, "expert", "Expert"), (55f, "veteran", "Veteran"),
            (70f, "master", "Master"), (85f, "grandmaster", "Grandmaster"), (100f, "legend", "Legend"),
        };

        /// <summary>Completion to one decimal, rounded down so 99.96% never shows as 100.0%.</summary>
        internal static float CompletionPercent(int total, int skills, int max)
        {
            if (max <= skills) return 100f;
            float exact = Mathf.Clamp01((total - skills) / (float)(max - skills)) * 100f;
            return total >= max ? 100f : Mathf.Floor(exact * 10f + 0.0001f) / 10f;
        }

        private void RefreshTotal()
        {
            // The language can finish loading before a profile is open: nothing to total yet.
            if (database == null || playerSkills == null || totalLevelPercent == null) return;
            UpdateRelic();
            RefreshHeader();
            int skills = database.Skills.Count;
            int max = skills * XpTable.MaxLevel;
            int total = playerSkills.TotalLevel(database.Skills);

            float percent = CompletionPercent(total, skills, max);
            int tier = RankTier(percent);
            var rank = TotalLevelRanks[tier];

            // The badge shows the journal and the percent; the rank and total level are on hover.
            totalLevelPercent.text = $"{percent:0.0}%";
            if (totalLevelBadge != null)
            {
                string range = tier < TotalLevelRanks.Length - 1
                    ? $"{rank.name}: {rank.from:0.0}% to {TotalLevelRanks[tier + 1].from - 0.1f:0.0}%. Next: {TotalLevelRanks[tier + 1].name} at {TotalLevelRanks[tier + 1].from:0.0}%."
                    : "Legend: every skill is at 99.";
                totalLevelBadge.tooltip = $"Skills {percent:0.0}% complete (total level {total:N0} of {max:N0}).\n{range}";
            }
        }

        /// <summary>Which rank (Novice ... Legend) a completion percent has earned.</summary>
        private static int RankTier(float percent)
        {
            int tier = 0;
            while (tier < TotalLevelRanks.Length - 1 && percent >= TotalLevelRanks[tier + 1].from) tier++;
            return tier;
        }
        /// <summary>A short message under the header ("Bank full", "Out of materials") that fades after a few seconds.</summary>
        private void ShowNotice(string message, bool listed = true)
        {
            if (statusText == null || string.IsNullOrEmpty(message)) return;
            if (listed) notifications.AddMessage(message, DateTime.Now);
            if (HoldNotice(message)) return;
            statusText.text = message;
            statusText.AddToClassList(NoticeShown);
            noticeNow = message;
            PlaceNotice();
            noticeHide?.Pause();
            noticeHide = statusText.schedule.Execute(() => { statusText.RemoveFromClassList(NoticeShown); noticeNow = null; }).StartingIn(3500);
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
