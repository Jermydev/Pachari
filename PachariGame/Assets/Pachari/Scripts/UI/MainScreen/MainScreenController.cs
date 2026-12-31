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
        private Label skillHoverName, skillHoverXp, skillHoverLevel, skillHoverRemaining, skillHoverCamp, skillHoverReady;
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
        private sealed class EquipmentCard
        {
            public Button Button;
            public Image Icon;
            public GearSlot Look;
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
            public VisualElement ArtPanel, Row; // on a computer the bed with all that grows in it, one picture
            public string CropId, BedShown;
            public VisualElement Soil;
            public VisualElement ProgressTrack;
            public VisualElement ProgressFill;
            public Image ArtImage;
            public Label State;
            public Label ArtName;
            public float ClearAskedUntil, HarvestedAt = -1f;
            public Label GrowthCaption;
            public Label GrowthTime;
            public Label Heading;
            public Label Status;
            public Label Supplies;
            public DropdownField Crop;
            public Image CropPicture;
            public ItemDefinition Picked => Crop.index >= 0 && Crop.index < Crops.Count ? Crops[Crop.index].ProduceItem : null;
            public Button Plant;
            public bool Chosen; // the player picked the crop of this empty plot by hand
            public List<FarmingCropDefinition> Crops = new();
            public float BaseScale = 1f; // the look of the growing crop (Farming.cs)
            public bool Ripe, Animating;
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
            skillHoverReady = root.Q<Label>("skill-hover-ready");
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
            equipmentDrawer?.RegisterCallback<GeometryChangedEvent>(_ => FitWorkGear());
            equipmentDrawer?.parent?.RegisterCallback<GeometryChangedEvent>(_ => FitWorkGear());
            equipmentToggle?.parent.RegisterCallback<GeometryChangedEvent>(_ => FitWorkGear());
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
            questList?.RegisterCallback<GeometryChangedEvent>(e => questList.EnableInClassList("quest-board-list--wide", e.newRect.width >= (phoneLayout ? 900 : 1080))); // the text of the quest beside its work, or above it
            questActBanner = root.Q<Label>("quest-act-banner");
            questBoardStatus = root.Q<Label>("quest-board-status");
            questCountLabel = root.Q<Label>("quest-count");
            questActiveButton = root.Q<Button>("quest-tab-active");
            questAllButton = root.Q<Button>("quest-tab-all");
            questCompletedButton = root.Q<Button>("quest-tab-completed");
            shopView = root.Q("shop-view");
            if (shopView != null) SoftShade.Behind(shopView);
            shopList = root.Q("shop-list");
            shopCategories = root.Q("shop-categories");
            shopStatus = root.Q<Label>("shop-status");
            SetUpShopHead(root);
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
            SetupSidePanels();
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
            bank = new BankView(root.Q("bank-view")) { Visible = false, OpenChest = OpenFromBank, RaidsOf = () => currentSession?.Raids, ImageFor = ItemImage, SellValue = (quantity, item) => currentSession != null ? currentSession.SellPrice(quantity, item) : item.ValueOf(quantity) };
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
            if (debugButton != null) SetDisplay(debugButton, TestTools.On);
            camp?.Dispose();
            camp = new CampView(root.Q("camp-view"), campArt)
                { Database = database, Visible = false };
            camp.MemberClicked = ShowFriend;
            (camp.Props.TrophyClicked, camp.Props.PetClicked) = (ShowTrophies, id => { if (id == 0) OpenBoardTab(BoardTab.Companions); else ShowFriend(id); }); // a friend's stands on the page of that friend
            ArrangeForPhone();
            town?.Dispose();
            town = new TownView(root.Q("town-view"), townArt) { Visible = false };
            town.SelectionChanged += RefreshDebugTools;
            town.BoardOpened += ShowContracts;
            AddLibrary(root.Q("town-view"));
            SetupTownRebuild(root.Q("town-view"));
            SetupHostTown(root.Q("town-view"));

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
            game.CountingStarted += CloseSession;

            if (game.Current != null) Bind(game.Current);
            else mainScreen.style.display = DisplayStyle.None;
        }

        private void OnDisable()
        {
            camp?.Dispose();
            camp = null;
            ListenToHostTown(null);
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
            game.CountingStarted -= CloseSession;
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
            pictureMemory.Tick(Time.unscaledTime);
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
                    MoveGatherBar(progress / 100f);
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
            CloseSession();
        }

        // Also when the time asleep is counted for a while: the camp stays, and the profile comes back.
        private void CloseSession()
        {
            Unbind();
            MusicPlayer.AtCamp = false;
            SetSoundPanelOpen(false);
            SetPhoneMenuOpen(false);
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
            lastClass = null;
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
            CloseSoldLately();
            CloseBankTabWindow();
            recentGains.Clear(); // the next profile did not find them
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

        private void Select(SkillDefinition skill)
        {
            if (skill.Id == "defence" && ShowDefence()) return;
            hoverBox?.Hide();
            CloseSkillMastery();
            ClearNavSelection();
            lastClass = RaidFighter.Styles.Contains(skill.Id) ? skill.Id : lastClass;
            ShowClassPage(false);
            skillDetailHost.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.Flex;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            selected = skill;
            lowCardsLine?.RemoveFromHierarchy(); // it stands in the head of the page, which all skills share
            if (openedCard?.Skill != skill) openedCard = null;
            areaShown = null; // the page chooses its area anew
            selectedCraftingRecipe = null; // a page that is opened begins with the running recipe again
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
            ShowBackdrop();
            LoadPagesAhead();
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

                combatRow?.AddToClassList("skill-row--selected");
                itemToastStack?.AddToClassList(phoneLayout ? "item-toast-stack--combat" : "item-toast-stack--bar");
                combatPanel?.ShowForSkill(skill.Id);
                if (equipmentDrawer != null) equipmentDrawer.style.display = DisplayStyle.None;
                if (equipmentToggle != null) equipmentToggle.text = "Equipment";
            }
            else combatPanel?.Hide();
            // Crafting pop-ups would cover the recipe panels on the right, so they sit in the header like in the shop.
            if (IsCraftingSkill(skill) || HasGatherCard) itemToastStack?.AddToClassList("item-toast-stack--header");
            PlaceContentToasts();
            UpdateForecastVisibility();
            actionsSection.style.display = isFarming || isCombatSkill ? DisplayStyle.None : DisplayStyle.Flex;
            farmingPanel.style.display = isFarming ? DisplayStyle.Flex : DisplayStyle.None;
            if (isFarming) BuildFarmingPlots();
            BuildSkillForecast();
            BuildEquipment();
            RefreshEquipment();
        }

        private void OnCurrentActionChanged(SkillAction action)
        {
            RefreshBackToRecipe();
            LoadPagesAhead();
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
                MarkNewAreas(skill, oldLevel, newLevel);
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
