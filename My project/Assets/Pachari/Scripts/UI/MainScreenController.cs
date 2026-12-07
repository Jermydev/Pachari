using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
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
    public class MainScreenController : MonoBehaviour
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
        private VisualElement equipmentDrawer, farmingPanel, farmingPlotList, actionsSection, skillForecast, forecastOutputList;
        private Button equipmentToggle;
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
        private ScrollView skillList;
        private VisualElement headerNav;   // Camp, Town, Bank, Quests and Shop, beside the title
        private VisualElement detailBadge;
        private Image detailBadgeIcon;
        private Label detailBadgeLetter, detailName, detailGroup, detailDescription, detailLevel, detailXp, detailNext;
        private Label equipmentBonuses;
        private VisualElement equipmentList;
        private readonly Dictionary<EquipmentSlot, EquipmentCard> equipmentCards = new();
        private VisualElement detailBarFill;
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
        private readonly Dictionary<string, Texture2D> ambientActorTextures = new();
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
        }
        private bool updatingForecastPickers;
        // One action completion changes the bank several times (ingredients out, output in);
        // the panels that depend on it are refreshed once, on the next frame.
        private bool bankDirty;
        private bool questsDirty;
        private float shownProgress = -1f;

        private sealed class SkillRow
        {
            public VisualElement Root;
            public Label Level;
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
        }

        private void OnEnable()
        {
            if (game == null) game = GetComponent<GameManager>();

            var root = GetComponent<UIDocument>().rootVisualElement;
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
            headerNav = root.Q("header-nav");
            detailBadge = root.Q("detail-badge");
            detailBadgeLetter = root.Q<Label>("detail-badge-letter");
            detailBadgeIcon = root.Q<Image>("detail-badge-icon");
            equipmentBonuses = root.Q<Label>("equipment-bonuses");
            equipmentList = root.Q("equipment-list");
            equipmentDrawer = root.Q("equipment-drawer");
            equipmentToggle = root.Q<Button>("equipment-toggle");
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
            detailLevel = root.Q<Label>("detail-level");
            detailXp = root.Q<Label>("detail-xp");
            detailNext = root.Q<Label>("detail-next");
            detailBarFill = root.Q("detail-bar-fill");
            actionList = root.Q("action-list");
            actionsBrowser = root.Q("actions-browser");
            actionTabs = root.Q("action-tabs");
            actionActorStage = root.Q("action-actor-stage");
            actionActorImage = root.Q<Image>("action-actor-image");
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
            skillDetail = root.Q("skill-detail");
            soundButton = root.Q<Button>("sound-button");
            soundPanel = root.Q("sound-panel");
            musicButton = root.Q<Button>("music-button");
            musicVolume = root.Q<Slider>("music-volume");
            sfxButton = root.Q<Button>("sfx-button");
            sfxVolume = root.Q<Slider>("sfx-volume");
            bank = new BankView(root.Q("bank-view")) { Visible = false };
            catalog = new ItemCatalogView(root.Q("catalog-view")) { Visible = false };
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
                root.Q<Button>("profiles-button").clicked += () => game.ExitToProfiles();
                if (soundButton != null) soundButton.clicked += () => SetSoundPanelOpen(!IsSoundPanelOpen);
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
                forecastActionPicker.RegisterValueChangedCallback(_ => OnForecastActionChanged());
                forecastTargetPicker.RegisterValueChangedCallback(_ => OnForecastTargetChanged());
                SetUpDebugTools(root);
                // A soft click for anything clickable: buttons, skill rows, action cards and item tiles.
                root.RegisterCallback<ClickEvent>(e =>
                {
                    for (var ve = e.target as VisualElement; ve != null; ve = ve.parent)
                        if (ve is Button || ve.ClassListContains("skill-row") || ve.ClassListContains("action-card")
                            || ve.ClassListContains("bank-slot") || ve.ClassListContains("badge")
                            || ve.ClassListContains("town-building"))
                        {
                            SoundEffects.PlayAction("ui");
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
            MusicPlayer.MutedChanged -= OnMusicMutedChanged;
            SoundEffects.MutedChanged -= OnSfxMutedChanged;
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= OnSessionEnded;
        }

        private void OnDestroy()
        {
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
            RefreshClock();
            UpdateItemToasts();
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
                if (shopView != null && shopView.style.display == DisplayStyle.Flex) RefreshShopView();
                if (merchantModal?.style.display == DisplayStyle.Flex) RefreshMerchantView();
                combatPanel?.Refresh();
            }
            if (questsDirty && currentSession != null)
            {
                questsDirty = false;
                RefreshQuestNavigation();
                if (questView != null && questView.style.display == DisplayStyle.Flex) RefreshQuestView();
            }
            if (runner != null)
            {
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
            combatPanel?.UpdateAnimation(Time.unscaledTime, Time.unscaledDeltaTime);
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
                toggle.text = muted ? "Off" : "On";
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
            combatPanel?.Bind(session.Combat, database);

            profileName.text = session.ProfileName;
            localName = session.ProfileName;
            campPreviewFull = false;
            RefreshCamp();
            selected = null;
            debugSkill = null;
            RefreshDebugTools();
            bank.Bind(inventory, database, (itemId, quantity) => session.SellItem(itemId, quantity, database),
                itemId => session.ConsumeFood(itemId, database), () => session.FoodBuffSummary(database));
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
                runner.BankFull -= OnBankFull;
                runner.MaterialsMissing -= OnMaterialsMissing;
                runner.ToolMissing -= OnToolMissing;
            }
            combatPanel?.Unbind();
            SetDisplay(merchantToast, false);
            SetDisplay(merchantModal, false);
            ClearItemToasts();
            wasMerchantPresent = false;
            merchantToastTimer = 0;
            bank?.Unbind();
            bankDirty = false;
            questsDirty = false;
            playerSkills = null;
            currentSession = null;
            inventory = null;
            equipment = null;
            farming = null;
            runner = null;
            combat = null;
        }

        private void ShowWelcome(GameSession session, OfflineReport report)
        {
            welcomeTitle.text = $"Welcome back, {session.ProfileName}";
            welcomeBody.text = StopSummary(report);
            welcomeBody.EnableInClassList("welcome__stop--warn",
                report.StopReason != OfflineStopReason.StillRunning && report.StopReason != OfflineStopReason.NothingRunning);

            // The summary lives in a box under the stop line, rebuilt each time.
            var details = welcomeBody.parent.Q("welcome-details");
            if (details == null)
            {
                details = new VisualElement { name = "welcome-details" };
                details.AddToClassList("welcome__details");
                welcomeBody.parent.Insert(welcomeBody.parent.IndexOf(welcomeBody) + 1, details);
                // Away / active sit above the stop line.
                var times = new VisualElement { name = "welcome-times" };
                times.AddToClassList("welcome__times");
                welcomeBody.parent.Insert(welcomeBody.parent.IndexOf(welcomeBody), times);
            }
            details.Clear();
            var timesRow = welcomeBody.parent.Q("welcome-times");
            timesRow.Clear();
            timesRow.Add(WelcomeStat("AWAY", FormatDuration(report.TimeAway)));
            timesRow.Add(WelcomeStat(report.Action != null ? report.Action.Skill.DisplayName.ToUpperInvariant() : "ACTIVE",
                report.Action != null ? FormatDuration(report.TimeActive) : "—"));

            if (report.Action != null)
            {
                var action = WelcomeLine($"{report.Action.DisplayName}  ·  {report.Completions:N0} done", "welcome__action");
                details.Add(action);
                if (report.Produced.Count > 0)
                {
                    details.Add(WelcomeLine("MADE", "welcome__heading"));
                    foreach (var (item, quantity) in report.Produced) details.Add(WelcomeItem(item, $"+{quantity:N0}", false));
                }
                if (report.Used.Count > 0)
                {
                    details.Add(WelcomeLine("USED", "welcome__heading"));
                    foreach (var (item, quantity) in report.Used) details.Add(WelcomeItem(item, $"−{quantity:N0}", true));
                }
                if (report.XpGained > 0 || report.SecondaryXpGained > 0)
                {
                    details.Add(WelcomeLine("XP", "welcome__heading"));
                    string skill = report.Action.Skill.DisplayName;
                    string xp = $"+{report.XpGained:N0} {skill} XP";
                    if (report.LevelAfter > report.LevelBefore) xp += $"   ·   level {report.LevelBefore} → {report.LevelAfter}!";
                    details.Add(WelcomeLine(xp, "welcome__xp"));
                    if (report.SecondaryXpGained > 0 && report.Action.SecondaryXpSkill != null)
                        details.Add(WelcomeLine($"+{report.SecondaryXpGained:N0} {report.Action.SecondaryXpSkill.DisplayName} XP", "welcome__xp"));
                }
            }
            if (report.Harvests.Count > 0)
            {
                details.Add(WelcomeLine("FARM HARVESTS", "welcome__heading"));
                foreach (var (itemId, quantity) in report.Harvests)
                {
                    var item = database?.FindItem(itemId);
                    details.Add(item != null ? WelcomeItem(item, $"+{quantity:N0}", false)
                        : WelcomeLine($"+{quantity:N0} {itemId}", "welcome__xp"));
                }
            }
            if (report.WasCapped)
                details.Add(WelcomeLine($"Only the first {OfflineProgress.MaxOfflineHours:0} hours away count.", "welcome__note"));
            welcomeModal.style.display = DisplayStyle.Flex;
        }

        /// <summary>One sentence on how long the action ran and why it stopped.</summary>
        private string StopSummary(OfflineReport report)
        {
            if (report.Action == null)
                return report.Harvests.Count > 0
                    ? "No action was running, but your crops kept growing."
                    : "No action was running, so nothing was gathered.";
            string verb = report.Action.DisplayName;
            string ran = FormatDuration(report.TimeActive);
            switch (report.StopReason)
            {
                case OfflineStopReason.OutOfMaterials:
                    string missing = report.MissingItem != null ? report.MissingItem.DisplayName : "materials";
                    return report.Completions == 0
                        ? $"{verb} didn't start: you're out of {missing}."
                        : $"{verb} ran for {ran} before running out of {missing}.";
                case OfflineStopReason.BankFull:
                    return report.Completions == 0
                        ? $"{verb} didn't start: your bank was full."
                        : $"{verb} ran for {ran} before your bank filled up.";
                case OfflineStopReason.ToolMissing:
                    return $"{verb} didn't start: it needs {ToolNeeded(report.Action)}.";
                default:
                    return report.WasCapped
                        ? $"{verb} ran for the full {OfflineProgress.MaxOfflineHours:0} hours and is still going."
                        : $"{verb} ran the whole time and is still going.";
            }
        }

        private static VisualElement WelcomeStat(string label, string value)
        {
            var stat = new VisualElement();
            stat.AddToClassList("welcome__stat");
            var top = new Label(label);
            top.AddToClassList("welcome__stat-label");
            var bottom = new Label(value);
            bottom.AddToClassList("welcome__stat-value");
            stat.Add(top);
            stat.Add(bottom);
            return stat;
        }

        private static Label WelcomeLine(string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList(className);
            return label;
        }

        private static VisualElement WelcomeItem(ItemDefinition item, string amount, bool used)
        {
            var row = new VisualElement();
            row.AddToClassList("welcome__item");
            var icon = new VisualElement();
            icon.AddToClassList("welcome__item-icon");
            if (item.Icon != null) icon.style.backgroundImage = new StyleBackground(item.Icon);
            var name = new Label(item.DisplayName);
            name.AddToClassList("welcome__item-name");
            var count = new Label(amount);
            count.AddToClassList(used ? "welcome__item-count--used" : "welcome__item-count");
            row.Add(icon);
            row.Add(name);
            row.Add(count);
            return row;
        }

        private static string FormatDuration(TimeSpan t)
        {
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes}m";
            if (t.TotalMinutes >= 1) return $"{(int)t.TotalMinutes}m";
            return t.TotalSeconds >= 1 ? $"{(int)t.TotalSeconds}s" : "0m";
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

            rows[skill.Id] = new SkillRow { Root = row, Level = level, BarFill = fill, Percent = percent };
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

        /// <summary>Who is at the fire. Only the local player until lobbies exist.</summary>
        private void RefreshCamp()
        {
            if (camp == null) return;
            var members = new List<CampMember> { new(localName, true) };
            if (campPreviewFull)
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

        private void SummonMerchant()
        {
            if (currentSession?.Merchant == null) return;
            currentSession.Merchant.ForceAppear();
            // ForceAppear can happen while the merchant is already in town. In that case the
            // presence transition won't fire again, so explicitly refresh the test notification.
            ShowMerchantToast();
            RefreshMerchantView();
        }

        private void ShowMerchantToast()
        {
            if (merchantToast == null) return;
            merchantToastTimer = 12f;
            SetDisplay(merchantToast, true);
        }

        private void OnMerchantChanged()
        {
            bool present = currentSession?.Merchant.IsPresent == true;
            if (present && !wasMerchantPresent)
                ShowMerchantToast();
            wasMerchantPresent = present;
            RefreshMerchantView();
        }

        private void RefreshMerchantView()
        {
            var merchant = currentSession?.Merchant;
            bool present = merchant?.IsPresent == true;
            bool shopOpen = shopView != null && shopView.style.display == DisplayStyle.Flex;
            if (shopMerchantButton != null) SetDisplay(shopMerchantButton, present && shopOpen);
            if (!present)
            {
                SetDisplay(merchantModal, false);
                merchantGoods?.Clear();
                if (merchantStatus != null) merchantStatus.text = "The peddler has moved on. Keep an ear out for the next visit.";
                return;
            }

            if (merchantGold != null) merchantGold.text = currentSession.Gold.ToString("N0");
            RefreshMerchantCountdown();
            if (merchantStatus != null) merchantStatus.text = "The peddler's rare stock is limited. Purchases are delivered straight to your bank.";
            if (merchantGoods == null) return;
            merchantGoods.Clear();
            foreach (var offer in merchant.Offers)
            {
                if (offer?.Item == null) continue;
                var row = new VisualElement();
                row.AddToClassList("merchant-offer");
                var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("merchant-offer__icon");
                var body = new VisualElement();
                body.AddToClassList("merchant-offer__body");
                var name = new Label(offer.Item.DisplayName);
                name.AddToClassList("merchant-offer__name");
                var rarity = new Label(offer.Rarity);
                rarity.AddToClassList("merchant-offer__rarity");
                var detail = new Label(offer.Detail);
                detail.AddToClassList("merchant-offer__detail");
                var stock = new Label(offer.StockRemaining > 0 ? $"IN STOCK · {offer.StockRemaining} REMAINING" : "SOLD OUT");
                stock.AddToClassList("merchant-offer__stock");
                body.Add(name);
                body.Add(rarity);
                body.Add(detail);
                body.Add(stock);
                bool owned = offer.Item.IsEquipment && (inventory.Count(offer.Item.Id) > 0 || equipment.All.Any(entry => entry.itemId == offer.Item.Id));
                bool bankCanAdd = inventory.CanAdd(offer.Item.Id);
                bool canBuy = offer.StockRemaining > 0 && !owned && currentSession.Gold >= offer.GoldCost && bankCanAdd;
                var buy = new Button(() => BuyMerchantOffer(offer.Item.Id))
                {
                    text = offer.StockRemaining <= 0 ? "Sold out" : owned ? "Owned" : !bankCanAdd ? "Bank full" : $"Buy · {offer.GoldCost:N0} gold"
                };
                buy.AddToClassList("button");
                buy.AddToClassList("button--primary");
                buy.AddToClassList("merchant-offer__buy");
                buy.SetEnabled(canBuy);
                row.Add(icon);
                row.Add(body);
                row.Add(buy);
                merchantGoods.Add(row);
            }
        }

        private void RefreshMerchantCountdown()
        {
            if (merchantCountdown == null || currentSession?.Merchant == null) return;
            int seconds = Mathf.CeilToInt(currentSession.Merchant.SecondsRemaining);
            merchantCountdown.text = $"DEPARTS IN {seconds / 60:00}:{seconds % 60:00}";
        }

        private void BuyMerchantOffer(string itemId)
        {
            if (currentSession == null) return;
            bool bought = currentSession.Merchant.TryPurchase(itemId, currentSession);
            if (!bought && merchantStatus != null) merchantStatus.text = "Purchase failed · check your gold, bank space and remaining stock.";
            else if (bought && merchantStatus != null) merchantStatus.text = "A fine choice. Your goods have been sent to the bank.";
        }

        private void RefreshQuestView()
        {
            if (questList == null || currentSession == null) return;
            questList.Clear();
            var journal = currentSession.Quests;
            var actDefinition = journal.Definitions.FirstOrDefault(q => q.ActNumber == journal.CurrentActNumber);
            if (questActBanner != null)
            {
                string actTitle = actDefinition?.ActTitle ?? "The Greenwood Promise";
                questActBanner.text = journal.CurrentActComplete
                    ? $"ACT {journal.CurrentActNumber} CLEARED  /  {actTitle.ToUpperInvariant()}"
                    : $"ACT {journal.CurrentActNumber}  /  {actTitle.ToUpperInvariant()}";
            }

            questActiveButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.Active);
            questAllButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.All);
            questCompletedButton?.EnableInClassList("quest-tab--selected", questViewMode == QuestJournalView.Completed);

            IEnumerable<QuestDefinition> visible = questViewMode switch
            {
                QuestJournalView.All => journal.Definitions,
                QuestJournalView.Completed => journal.GetCompleted(),
                _ => journal.GetActiveOrAvailable()
            };
            var quests = visible.ToList();
            if (questBoardStatus != null)
            {
                string prefix = questViewMode == QuestJournalView.All ? "Every contract is recorded here, including sealed act chapters. "
                    : questViewMode == QuestJournalView.Completed ? "Claimed contracts are filed here as your completed story record. "
                    : "Your current trail is shown here. Claim rewards here to move finished contracts into Completed. ";
                questBoardStatus.text = prefix + journal.LastMessage;
            }
            if (quests.Count == 0)
            {
                string emptyText = questViewMode == QuestJournalView.Active
                    ? "No contracts are ready. Complete the previous chapter or meet its skill requirement."
                    : questViewMode == QuestJournalView.Completed
                        ? "No claimed contracts yet. Quest history appears here after you claim its rewards."
                        : "The quest archive is empty.";
                var empty = new Label(emptyText);
                empty.AddToClassList("quest-empty");
                questList.Add(empty);
            }

            foreach (var definition in quests)
            {
                var state = journal.GetProgress(definition.Id);
                bool objectiveComplete = state?.accepted == true && state.progress >= definition.Goal;
                bool questComplete = objectiveComplete || state?.claimed == true;
                bool unlocked = journal.IsUnlocked(definition);
                var card = new VisualElement();
                card.AddToClassList("quest-card");
                if (definition.IsActFinal) card.AddToClassList("quest-card--finale");
                if (!unlocked && !questComplete && state?.accepted != true) card.AddToClassList("quest-card--locked");
                if (questComplete) card.AddToClassList("quest-card--complete");
                var body = new VisualElement();
                body.AddToClassList("quest-card__body");
                var eyebrow = new Label($"ACT {definition.ActNumber}  /  STEP {definition.Step:00}  /  {definition.Questline.ToUpperInvariant()}");
                eyebrow.AddToClassList("quest-card__eyebrow");
                var title = new Label(definition.Title);
                title.AddToClassList("quest-card__title");
                var description = new Label(definition.Description);
                description.AddToClassList("quest-card__description");
                string progressText = state?.claimed == true ? "QUEST COMPLETE  ·  REWARD CLAIMED"
                    : objectiveComplete ? "OBJECTIVE COMPLETE  ·  REWARD READY TO CLAIM"
                    : state?.accepted == true ? $"IN PROGRESS  ·  {state.progress:N0} / {definition.Goal:N0}"
                    : unlocked ? "NEW CONTRACT  ·  READY TO ACCEPT" : $"SEALED  ·  {journal.UnlockReason(definition)}";
                var progressLabel = new Label(progressText);
                progressLabel.AddToClassList("quest-card__progress");
                if (questComplete) progressLabel.AddToClassList("quest-card__progress--complete");
                body.Add(title);
                body.Insert(0, eyebrow);
                body.Add(description);
                body.Add(progressLabel);
                if (state?.accepted == true)
                {
                    var bar = new VisualElement();
                    bar.AddToClassList("quest-card__bar");
                    var fill = new VisualElement();
                    fill.AddToClassList("quest-card__bar-fill");
                    float progressPercent = questComplete ? 100f : Mathf.Clamp(100f * state.progress / definition.Goal, 0f, 100f);
                    fill.style.width = Length.Percent(progressPercent);
                    bar.Add(fill);
                    body.Add(bar);
                }

                var rewardSummary = new Label(RewardSummary(journal, definition));
                rewardSummary.AddToClassList("quest-card__rewards");
                body.Add(rewardSummary);
                var rewardItems = journal.GetResolvedRewards(definition);
                if (rewardItems.Count > 0)
                {
                    var rewardStrip = new VisualElement();
                    rewardStrip.AddToClassList("quest-reward-strip");
                    foreach (var reward in rewardItems)
                    {
                        var rewardChip = new VisualElement();
                        rewardChip.AddToClassList("quest-reward-chip");
                        if (reward.item.Icon != null)
                        {
                            var icon = new Image { image = reward.item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                            icon.AddToClassList("quest-reward-chip__icon");
                            rewardChip.Add(icon);
                        }
                        var itemName = new Label($"{reward.quantity:N0} × {reward.item.DisplayName}");
                        itemName.AddToClassList("quest-reward-chip__name");
                        rewardChip.Add(itemName);
                        rewardStrip.Add(rewardChip);
                    }
                    body.Add(rewardStrip);
                }
                var action = new Button();
                action.AddToClassList("button");
                action.AddToClassList("quest-card__action");
                if (state?.claimed == true)
                {
                    action.text = "Filed";
                    action.SetEnabled(false);
                }
                else if (objectiveComplete)
                {
                    action.text = "Claim rewards";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryClaim(definition.Id);
                }
                else if (state?.accepted != true && unlocked)
                {
                    action.text = "Accept contract";
                    action.AddToClassList("button--primary");
                    action.clicked += () => journal.TryAccept(definition.Id);
                }
                else if (state?.accepted == true)
                {
                    action.text = "In progress";
                    action.SetEnabled(false);
                }
                else if (!unlocked)
                {
                    action.text = "Sealed";
                    action.SetEnabled(false);
                }
                else
                {
                    action.text = "In progress";
                    action.SetEnabled(false);
                }
                card.Add(body);
                card.Add(action);
                questList.Add(card);
            }
            RefreshQuestNavigation();
        }

        private static string RewardSummary(QuestJournal journal, QuestDefinition definition)
        {
            long gold = (long)definition.GoldReward + (definition.IsActFinal ? definition.ActGoldReward : 0);
            long xp = (long)definition.XpReward + (definition.IsActFinal ? definition.ActXpReward : 0);
            string xpSkill = definition.IsActFinal && definition.ActXpSkillId != definition.XpSkillId
                ? $"{definition.XpSkillId} + {definition.ActXpSkillId}" : definition.XpSkillId;
            string summary = $"REWARDS   {gold:N0} gold  ·  {xp:N0} {xpSkill} XP";
            if (definition.IsActFinal) summary += $"  ·  ACT {definition.ActNumber} CHAPTER BONUS";
            return summary;
        }

        private void RefreshShopView()
        {
            if (shopList == null || shopCategories == null || database == null || currentSession == null) return;
            shopGold.text = currentSession.Gold.ToString("N0");
            var offers = ShopCatalog.GetOffers(database).Where(offer => offer?.Item != null).ToList();
            var categories = offers.Select(offer => offer.Category)
                .Where(category => !string.IsNullOrWhiteSpace(category))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (!categories.Contains(shopSelectedCategory, StringComparer.Ordinal))
            {
                shopSelectedCategory = categories.Contains(shopPreferredCategory, StringComparer.Ordinal)
                    ? shopPreferredCategory
                    : categories.FirstOrDefault();
            }

            shopCategories.Clear();
            foreach (var categoryName in categories)
            {
                var categoryButton = new Button(() =>
                {
                    shopSelectedCategory = categoryName;
                    shopPreferredCategory = null;
                    RefreshShopView();
                }) { text = categoryName };
                categoryButton.AddToClassList("shop-category");
                if (string.Equals(categoryName, shopSelectedCategory, StringComparison.Ordinal))
                    categoryButton.AddToClassList("shop-category--selected");
                shopCategories.Add(categoryButton);
            }

            shopList.Clear();
            foreach (var offer in offers.Where(offer => string.Equals(offer.Category, shopSelectedCategory, StringComparison.Ordinal)))
            {
                var row = new VisualElement();
                row.AddToClassList("shop-offer");
                if (offer.Item.Icon != null)
                {
                    var icon = new Image { image = offer.Item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("shop-offer__icon");
                    row.Add(icon);
                }
                else
                {
                    var icon = new Label(offer.Item.IsEquipment ? "✦" : "•");
                    icon.AddToClassList("shop-offer__placeholder");
                    row.Add(icon);
                }
                var body = new VisualElement();
                body.AddToClassList("shop-offer__body");
                var name = new Label(offer.Item.DisplayName);
                name.AddToClassList("shop-offer__name");
                var category = new Label(offer.Category);
                category.AddToClassList("shop-offer__category");
                var detail = new Label(offer.Detail);
                detail.AddToClassList("shop-offer__detail");
                body.Add(name);
                body.Add(category);
                body.Add(detail);
                row.Add(body);

                bool alreadyOwned = offer.Item.IsEquipment && (inventory.Count(offer.Item.Id) > 0 || equipment.All.Any(e => e.itemId == offer.Item.Id));
                bool canBuy = !alreadyOwned && currentSession.Gold >= offer.GoldCost && inventory.CanAdd(offer.Item.Id);
                var button = new Button(() => BuyShopOffer(offer));
                button.AddToClassList("button");
                button.AddToClassList("button--primary");
                button.AddToClassList("shop-offer__button");
                button.text = alreadyOwned ? "Owned" : inventory.CanAdd(offer.Item.Id) ? $"Buy · {offer.GoldCost} gold" : "Bank full";
                button.SetEnabled(canBuy);
                row.Add(button);
                shopList.Add(row);
            }
        }

        private void BuyShopOffer(ShopOffer offer)
        {
            if (offer == null || currentSession == null) return;
            bool bought = currentSession.BuyShopOffer(offer.Item.Id, 1, database);
            shopStatus.text = bought ? $"Bought {offer.UnitsPerPurchase} × {offer.Item.DisplayName}." : "Cannot buy that offer: check your gold and bank space.";
            RefreshShopView();
        }

        // Quest progress moves on every action and kill: the board is redrawn once, next frame.
        private void OnQuestJournalChanged() => questsDirty = true;

        private void Select(SkillDefinition skill)
        {
            ClearNavSelection();
            skillDetailHost.style.display = DisplayStyle.Flex;
            skillDetail.style.display = DisplayStyle.Flex;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            selected = skill;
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
            RefreshDetail();
            BuildActionCards();
            bool isFarming = skill.Id == "farming";
            bool isCombatSkill = IsCombatSkill(skill.Id);
            if (isCombatSkill)
            {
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

        private void ToggleEquipmentDrawer()
        {
            if (selected == null || equipmentDrawer == null) return;
            bool open = equipmentDrawer.style.display != DisplayStyle.Flex;
            equipmentDrawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) equipmentDrawer.BringToFront();   // draw over the skill header and action cards
            equipmentToggle.text = open ? "Hide Equipment" : "Equipment";
        }

        private void BuildEquipment()
        {
            equipmentList.Clear();
            equipmentCards.Clear();
            hoveredSlot = null;
            var doll = new VisualElement();
            doll.AddToClassList("equipment-doll");
            foreach (var row in EquipmentLayout)
            {
                var line = new VisualElement();
                line.AddToClassList("equipment-doll__row");
                foreach (var cell in row)
                {
                    if (cell is not EquipmentSlot slot)
                    {
                        var gap = new VisualElement();
                        gap.AddToClassList("equipment-doll__gap");
                        line.Add(gap);
                        continue;
                    }
                    var button = new Button(() => CycleEquipment(slot));
                    button.AddToClassList("equipment-doll__slot");
                    var icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    icon.AddToClassList("equipment-doll__icon");
                    button.Add(icon);
                    var card = new EquipmentCard { Button = button, Icon = icon };
                    button.RegisterCallback<PointerEnterEvent>(_ => { hoveredSlot = slot; equipmentInfo.text = card.Info; });
                    button.RegisterCallback<PointerLeaveEvent>(_ => { hoveredSlot = null; equipmentInfo.text = EquipmentHint; });
                    line.Add(button);
                    equipmentCards[slot] = card;
                }
                doll.Add(line);
            }
            equipmentList.Add(doll);
            equipmentInfo = new Label(EquipmentHint);
            equipmentInfo.AddToClassList("equipment-doll__info");
            equipmentList.Add(equipmentInfo);
        }

        private const string EquipmentHint = "Hover a slot for details · click to cycle the gear you own";

        private void CycleEquipment(EquipmentSlot slot)
        {
            if (selected == null || database == null) return;
            string currentId = equipment.GetItemId(selected.Id, slot);
            var owned = new List<ItemDefinition>();
            foreach (var item in database.WearableBy(selected.Id))
            {
                if (item == null || !item.Fits(selected.Id, slot)) continue;
                if (inventory.Count(item.Id) > 0 || item.Id == currentId) owned.Add(item);
            }
            int index = owned.FindIndex(item => item.Id == currentId);
            bool changed;
            if (owned.Count == 0)
            {
                statusText.text = $"No {SlotName(slot).ToLowerInvariant()} in your bank yet";
                return;
            }
            int level = playerSkills.GetLevel(selected.Id);
            var eligible = owned.Where(item => item.RequiredSkillLevel <= level).ToList();
            if (eligible.Count == 0)
            {
                int required = owned.Min(item => item.RequiredSkillLevel);
                statusText.text = $"Requires {selected.DisplayName} level {required} to equip this gear";
                return;
            }
            index = eligible.FindIndex(item => item.Id == currentId);
            if (index < 0) changed = equipment.TryEquip(selected.Id, slot, eligible[0], inventory, level);
            else if (index + 1 < eligible.Count) changed = equipment.TryEquip(selected.Id, slot, eligible[index + 1], inventory, level);
            else changed = equipment.Unequip(selected.Id, slot, inventory);
            if (!changed) statusText.text = "Bank is full; make room before changing gear";
            else statusText.text = $"{selected.DisplayName} {SlotName(slot)} updated";
            RefreshEquipment();
            RefreshCards();
        }

        private void RefreshEquipment()
        {
            if (selected == null || equipment == null || database == null || equipmentCards.Count == 0) return;
            foreach (var (slot, card) in equipmentCards)
            {
                string currentId = equipment.GetItemId(selected.Id, slot);
                var current = database.FindItem(currentId);
                ItemDefinition preview = null;
                foreach (var item in selected.EquipmentItems)
                    if (item != null && item.EquipmentSlot == slot) { preview = item; break; }
                card.Icon.image = current != null ? current.Icon : EquipmentSlotIcons.For(slot);
                card.Button.EnableInClassList("equipment-doll__slot--filled", current != null);
                card.Info = current != null
                    ? $"{SlotName(slot)}: {current.DisplayName}\n{BonusText(current)}"
                    : preview != null
                        ? $"{SlotName(slot)}: empty\nSet piece: {preview.DisplayName} · requires level {preview.RequiredSkillLevel}"
                        : $"{SlotName(slot)}: empty\nFind or craft gear for this slot";
                card.Button.tooltip = current != null ? $"{current.DisplayName} · click to cycle or unequip" : $"{SlotName(slot)} · empty";
            }
            if (equipmentInfo != null)
                equipmentInfo.text = hoveredSlot is { } shown && equipmentCards.TryGetValue(shown, out var hovered) ? hovered.Info : EquipmentHint;
            int xp = equipment.SkillXpBonusPercent(selected.Id, database);
            int speed = equipment.ActionSpeedBonusPercent(selected.Id, database);
            int yield = equipment.YieldBonusPercent(selected.Id, database);
            equipmentBonuses.text = xp + speed + yield == 0 ? "No bonuses yet · gear is unique to each skill, rings fit any" : $"Equipped bonuses  ·  +{xp}% XP  ·  −{speed}% action time  ·  +{yield}% yield";
        }

        private void BuildFarmingPlots()
        {
            farmingPlotList.Clear();
            farmPlotCards.Clear();
            if (farming == null || inventory == null) return;
            for (int i = 0; i < farming.PlotCount; i++)
            {
                int plotIndex = i;
                var card = new FarmingPlotCard { Root = new VisualElement() };
                card.Root.AddToClassList("farm-plot");
                card.Heading = new Label();
                card.Heading.AddToClassList("farm-plot__heading");
                card.Status = new Label();
                card.Status.AddToClassList("farm-plot__status");
                card.Supplies = new Label();
                card.Supplies.AddToClassList("farm-plot__supplies");
                card.Crop = new DropdownField();
                card.Crop.AddToClassList("farm-plot__crop");
                card.Plant = new Button(() => OnFarmPlotButton(plotIndex, card));
                card.Plant.AddToClassList("button");
                card.Plant.AddToClassList("button--primary");
                card.Plant.AddToClassList("farm-plot__button");
                card.Root.Add(card.Heading);
                card.Root.Add(card.Status);
                card.Root.Add(card.Supplies);
                card.Root.Add(card.Crop);
                card.Root.Add(card.Plant);
                farmingPlotList.Add(card.Root);
                farmPlotCards[i] = card;
            }
            RefreshFarmingPlots();
        }

        private readonly Dictionary<int, FarmingPlotCard> farmPlotCards = new();

        private void OnFarmPlotButton(int index, FarmingPlotCard card)
        {
            var plot = farming.GetPlot(index);
            if (!string.IsNullOrEmpty(plot.cropId))
            {
                farming.ClearPlot(index);
                return;
            }
            if (card.Crops.Count == 0 || card.Crop.index < 0 || card.Crop.index >= card.Crops.Count) return;
            if (!farming.TryPlant(index, card.Crops[card.Crop.index].Id, DateTime.UtcNow))
                statusText.text = "You need the selected seeds in your bank to plant this plot";
            RefreshFarmingPlots();
        }

        private void RefreshFarmingPlots()
        {
            if (farming == null || inventory == null || farmPlotCards.Count == 0) return;
            int level = playerSkills.GetLevel("farming");
            int unlockedPlots = farming.UnlockedPlotCount;
            // The crops on offer are the same for every plot: worked out once per refresh (this
            // runs every second while the farming page is open), not once per plot.
            var crops = farming.Crops.Where(c => c != null && c.RequiredLevel <= level && c.SeedItem != null && c.ProduceItem != null).ToList();
            var cropOptions = crops.Select(c => $"{c.DisplayName} · {c.GrowthHours:0.#}h").ToList();
            if (cropOptions.Count == 0) cropOptions.Add("No crops unlocked");
            foreach (var (index, card) in farmPlotCards)
            {
                bool unlocked = index < unlockedPlots;
                var plot = farming.GetPlot(index);
                card.Root.EnableInClassList("farm-plot--locked", !unlocked);
                card.Heading.text = unlocked ? $"Plot {index + 1}" : $"Plot {index + 1} · unlocks at level {farming.UnlockLevelFor(index)}";
                card.Crops = crops;
                if (!cropOptions.SequenceEqual(card.Crop.choices))
                {
                    card.Crop.choices = new List<string>(cropOptions);
                    card.Crop.index = 0;
                }

                bool planted = !string.IsNullOrEmpty(plot.cropId);
                var crop = planted ? farming.GetCrop(plot.cropId) : card.Crops.Count > 0 ? card.Crops[Mathf.Clamp(card.Crop.index, 0, card.Crops.Count - 1)] : null;
                card.Crop.style.display = unlocked && !planted ? DisplayStyle.Flex : DisplayStyle.None;
                card.Plant.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                if (!unlocked)
                {
                    card.Status.text = "Reach the farming level shown above to unlock this plot.";
                    card.Supplies.text = "";
                    card.Plant.text = "Locked";
                    card.Plant.SetEnabled(false);
                }
                else if (planted && crop != null)
                {
                    long remainingTicks = plot.nextHarvestUtcTicks - DateTime.UtcNow.Ticks;
                    if (remainingTicks > 0)
                    {
                        card.Status.text = $"Growing · ready in {FormatDuration(TimeSpan.FromTicks(remainingTicks))}";
                        card.Supplies.text = $"Harvest: {crop.HarvestQuantity} {crop.ProduceItem.DisplayName} · +{crop.Xp} Farming XP";
                    }
                    else
                    {
                        bool canCollect = inventory.CanAdd(crop.ProduceItem.Id) && (crop.SeedReturn <= 0 || inventory.CanAdd(crop.SeedItem.Id));
                        card.Status.text = canCollect ? "Ready · collecting automatically" : "Ready · make room in your bank to collect";
                        card.Supplies.text = $"Returns {crop.SeedReturn} seed per harvest so this plot keeps growing.";
                    }
                    card.Plant.text = "Clear plot";
                    card.Plant.SetEnabled(true);
                }
                else
                {
                    long seedCount = crop?.SeedItem != null ? inventory.Count(crop.SeedItem.Id) : 0;
                    card.Status.text = crop == null ? "No crops unlocked yet." : $"Empty · {crop.GrowthHours:0.#} hour{(crop.GrowthHours == 1 ? "" : "s")} per harvest";
                    card.Supplies.text = crop == null ? "" : $"{crop.SeedItem.DisplayName}: {seedCount:N0} · a seed is returned on each harvest";
                    card.Plant.text = seedCount > 0 ? "Plant" : "Need seeds";
                    card.Plant.SetEnabled(crop != null && seedCount > 0);
                }
            }
        }

        private bool IsFarmingShown => selected != null && selected.Id == "farming";

        private void OnFarmingChanged()
        {
            if (!IsFarmingShown) return;
            RefreshFarmingPlots();
            QueueForecastRefresh();
        }

        private void OnEquipmentChanged(string skillId)
        {
            if (selected != null && selected.Id == skillId)
            {
                RefreshEquipment();
                QueueForecastRefresh();
            }
            combatPanel?.Refresh();
            RefreshCards();
        }

        private static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Tool => "Weapon / Tool", EquipmentSlot.Ring1 => "Ring 1", EquipmentSlot.Ring2 => "Ring 2",
            _ => slot.ToString(),
        };
        private static string BonusText(ItemDefinition item)
        {
            string bonuses = $"+{item.SkillXpBonusPercent}% XP · −{item.ActionSpeedBonusPercent}% time · +{item.YieldBonusPercent}% yield";
            if (item.CombatPower > 0) bonuses += $" · +{item.CombatPower} combat power";
            if (item.CombatGuard > 0) bonuses += $" · +{item.CombatGuard} guard";
            return bonuses;
        }
        // Action cards ------------------------------------------------------------------------

        private void BuildActionCards()
        {
            actionList.Clear();
            cards.Clear();
            shownProgress = -1f; // the new cards' bars are drawn on the next frame
            bool craftingSkill = selected != null && (selected.Id == "smithing" || selected.Id == "woodworking" || selected.Id == "cooking" || selected.Id == "leatherworking");
            actionsBrowser?.EnableInClassList("actions-browser--crafting", craftingSkill);
            bool hasActions = false;
            // Only what the player has reached is shown; the next unlock is a hidden card that gives
            // its level and nothing else, and anything after it isn't shown at all.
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
                bool showHint = hasActions && selected.Group != SkillGroup.Combat;
                actionsHint.text = showHint ? $"Click an item to start {ActionVerb(selected.Id)}, and click it again to stop." : "";
                actionsHint.style.display = showHint ? DisplayStyle.Flex : DisplayStyle.None;
            }
            RefreshCards();
        }

        private const string HiddenCategoryTab = "???";

        /// <summary>A hidden card for the lowest-level action not reached yet: its level, never what it is.</summary>
        private bool AddNextUnlockCard(IEnumerable<SkillAction> ahead)
        {
            var upcoming = ahead.Where(a => a != null).ToList();
            if (upcoming.Count == 0) return false;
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
            var card = new VisualElement();
            card.AddToClassList("action-card");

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
            heading.Add(iconFrame);
            heading.Add(labels);

            // What one action uses: a row per ingredient, "[icon] 1 × Mint" on the left and how
            // many are in the bank on the right (red when there aren't enough).
            var materials = new VisualElement();
            materials.AddToClassList("action-card__needs");
            var needs = new List<NeedRow>();
            if (action.Ingredients.Count > 0)
            {
                var caption = new Label("NEEDS");
                caption.AddToClassList("action-card__needs-caption");
                materials.Add(caption);
            }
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

        private void BuildSkillForecast()
        {
            if (selected == null || forecastActionPicker == null || forecastTargetPicker == null) return;
            updatingForecastPickers = true;
            forecastActions.Clear();
            bool farmingSkill = selected.Id == "farming";
            bool combatSkill = IsCombatSkill(selected.Id);
            forecastActionPicker.style.display = DisplayStyle.None;

            if (!farmingSkill && !combatSkill)
            {
                foreach (var action in selected.Actions)
                    if (action != null && action.IsUnlocked(playerSkills)) forecastActions.Add(action);

                forecastActionPicker.choices = forecastActions.Count > 0
                    ? forecastActions.Select(a => $"{a.DisplayName} · {a.Duration:0.#}s").ToList()
                    : new List<string> { "No unlocked actions" };
                forecastActionPicker.SetEnabled(forecastActions.Count > 0);
                if (forecastActions.Count > 0)
                {
                    SkillAction preferred = runner?.Current != null && runner.Current.Skill.Id == selected.Id
                        ? runner.Current
                        : null;
                    if (preferred == null && forecastActionBySkill.TryGetValue(selected.Id, out string savedActionId))
                        preferred = forecastActions.FirstOrDefault(a => a.Id == savedActionId);
                    if (preferred == null) preferred = forecastActions[0];
                    forecastActionBySkill[selected.Id] = preferred.Id;
                    forecastActionPicker.index = forecastActions.IndexOf(preferred);
                }
                else forecastActionPicker.index = 0;
            }
            else
            {
                forecastActionPicker.choices = new List<string>();
                forecastActionPicker.SetEnabled(false);
            }

            // The level list never changes: it is built once and shared, not rebuilt per skill.
            if (forecastGoalLevels.Count == 0)
                for (int level = 2; level <= XpTable.MaxLevel; level++) forecastGoalLevels.Add(level);
            if (forecastTargetPicker.choices != GoalLevelChoices) forecastTargetPicker.choices = GoalLevelChoices;
            int currentLevel = playerSkills.GetLevel(selected.Id);
            // A goal that has been reached moves on to the next ten levels.
            if (!forecastGoalBySkill.TryGetValue(selected.Id, out int goalLevel)
                || goalLevel <= currentLevel && currentLevel < XpTable.MaxLevel)
                goalLevel = Mathf.Min(XpTable.MaxLevel, currentLevel + 10);
            goalLevel = Mathf.Clamp(goalLevel, 2, XpTable.MaxLevel);
            forecastGoalBySkill[selected.Id] = goalLevel;
            forecastTargetPicker.index = forecastGoalLevels.IndexOf(goalLevel);
            forecastTargetPicker.SetEnabled(currentLevel < XpTable.MaxLevel);
            updatingForecastPickers = false;
            RefreshSkillForecast();
        }

        private void OnForecastActionChanged()
        {
            if (updatingForecastPickers || selected == null) return;
            int index = forecastActionPicker.index;
            if (index < 0 || index >= forecastActions.Count) return;
            forecastActionBySkill[selected.Id] = forecastActions[index].Id;
            RefreshSkillForecast();
        }

        private void OnForecastTargetChanged()
        {
            if (updatingForecastPickers || selected == null) return;
            int index = forecastTargetPicker.index;
            if (index < 0 || index >= forecastGoalLevels.Count) return;
            forecastGoalBySkill[selected.Id] = forecastGoalLevels[index];
            RefreshSkillForecast();
        }

        private void SetForecastAction(SkillAction action)
        {
            if (action == null || selected == null || action.Skill == null || action.Skill.Id != selected.Id) return;
            int index = forecastActions.IndexOf(action);
            if (index < 0) return;
            forecastActionBySkill[selected.Id] = action.Id;
            if (forecastActionPicker.index != index) forecastActionPicker.index = index;
            QueueForecastRefresh();
        }

        private readonly Dictionary<string, (ItemDefinition item, double rate)> forecastOutputs = new();
        private readonly List<(ItemDefinition item, double rate)> sortedForecastOutputs = new();

        private void RefreshSkillForecast()
        {
            forecastDirty = false;
            // Hidden while the skill is idle: it is redrawn when it next appears.
            if (selected == null || playerSkills == null || forecastOutputList == null || !IsForecastShown) return;
            var outputs = forecastOutputs;
            outputs.Clear();
            double xpPerHour = 0;
            string method = "";

            if (selected.Id == "farming")
            {
                int speedBonus = Mathf.Clamp(equipment?.ActionSpeedBonusPercent("farming", database) ?? 0, 0, 80);
                int xpBonus = Mathf.Clamp(equipment?.SkillXpBonusPercent("farming", database) ?? 0, 0, 100);
                int yieldBonus = Mathf.Clamp(equipment?.YieldBonusPercent("farming", database) ?? 0, 0, 100);
                int plantedPlots = 0;
                for (int i = 0; farming != null && i < farming.PlotCount; i++)
                {
                    var plot = farming.GetPlot(i);
                    if (string.IsNullOrEmpty(plot.cropId)) continue;
                    var crop = farming.GetCrop(plot.cropId);
                    if (crop?.ProduceItem == null) continue;
                    plantedPlots++;
                    double hours = plot.growthDurationTicks > 0
                        ? TimeSpan.FromTicks(plot.growthDurationTicks).TotalHours
                        : Math.Max(0.1, crop.GrowthHours * (1.0 - speedBonus / 100.0));
                    if (hours <= 0) continue;
                    xpPerHour += crop.Xp * (100.0 + xpBonus) / 100.0 / hours;
                    double producePerHarvest = crop.HarvestQuantity * (100.0 + yieldBonus) / 100.0;
                    AddForecastOutput(outputs, crop.ProduceItem, producePerHarvest / hours);
                    if (crop.SeedItem != null && crop.SeedReturn > 0)
                        AddForecastOutput(outputs, crop.SeedItem, crop.SeedReturn / hours);
                }
                method = plantedPlots > 0
                    ? $"Passive rate across {plantedPlots} planted plot{(plantedPlots == 1 ? "" : "s")}; assumes harvests can be collected."
                    : "Plant a crop to estimate passive farming XP and harvests per hour.";
            }
            else if (IsCombatSkill(selected.Id))
            {
                if (combat?.IsActive == true && combat.CurrentEnemy != null)
                {
                    xpPerHour = combat.EstimatedXpPerHour(selected.Id);
                    bool dungeon = combat.DungeonWaveCount > 0;
                    method = dungeon
                        ? $"Approximate pace against {combat.CurrentEnemy.DisplayName}; dungeon items come from its reward chest."
                        : $"Approximate pace against {combat.CurrentEnemy.DisplayName}, including equipped combat bonuses.";
                    if (!dungeon && combat.EstimatedKillsPerHour > 0)
                        foreach (var drop in combat.CurrentEnemy.Drops)
                            if (drop?.Item != null)
                                AddForecastOutput(outputs, drop.Item, combat.EstimatedKillsPerHour * drop.ChancePercent / 100.0
                                    * (drop.MinimumQuantity + drop.MaximumQuantity) / 2.0);
                    if (xpPerHour <= 0)
                        method = $"Switch to {selected.DisplayName} in the fighting style picker to estimate this skill's XP.";
                }
                else method = "Start a combat encounter to estimate XP and expected drops per hour.";
            }
            else
            {
                SkillAction action = null;
                if (forecastActionBySkill.TryGetValue(selected.Id, out string actionId))
                    action = forecastActions.FirstOrDefault(a => a.Id == actionId);
                if (action == null && forecastActionPicker.index >= 0 && forecastActionPicker.index < forecastActions.Count)
                    action = forecastActions[forecastActionPicker.index];

                if (action != null)
                {
                    int speedBonus = Mathf.Clamp(equipment?.ActionSpeedBonusPercent(selected.Id, database) ?? 0, 0, 80);
                    int xpBonus = equipment?.SkillXpBonusPercent(selected.Id, database) ?? 0;
                    int yieldBonus = equipment?.YieldBonusPercent(selected.Id, database) ?? 0;
                    double seconds = Math.Max(0.1, action.Duration * (1.0 - speedBonus / 100.0));
                    double xpPerCompletion = Math.Round(action.Xp * (100.0 + xpBonus) / 100.0, MidpointRounding.AwayFromZero);
                    xpPerHour = xpPerCompletion * 3600.0 / seconds;
                    if (action.Item != null)
                        AddForecastOutput(outputs, action.Item, action.Quantity * (100.0 + yieldBonus) / 100.0 * 3600.0 / seconds);
                    foreach (var drop in action.Byproducts)
                        if (drop.item != null)
                            AddForecastOutput(outputs, drop.item, Math.Max(1, drop.quantity) * (100.0 + yieldBonus) / 100.0 * 3600.0 / seconds);
                    method = $"{action.DisplayName} · {seconds:0.#} sec per action, with equipped bonuses.";
                }
                else method = "No unlocked action is available for this skill yet.";
            }

            if (selected.Id == "farming")
                forecastCurrentAction.text = "Passive farming · plots growing";
            else if (IsCombatSkill(selected.Id))
                forecastCurrentAction.text = combat?.CurrentEnemy != null
                    ? $"Fighting {combat.CurrentEnemy.DisplayName}"
                    : $"Combat · {selected.DisplayName}";
            else
            {
                SkillAction running = runner?.Current;
                forecastCurrentAction.text = running?.Skill?.Id == selected.Id ? running.DisplayName : "Skill activity";
            }
            forecastXpRate.text = xpPerHour > 0 ? $"{FormatForecastRate(xpPerHour)} XP / hr" : "— XP / hr";
            int goalLevel = forecastTargetPicker.index >= 0 && forecastTargetPicker.index < forecastGoalLevels.Count
                ? forecastGoalLevels[forecastTargetPicker.index]
                : XpTable.MaxLevel;
            long currentXp = playerSkills.GetXp(selected.Id);
            long targetXp = XpTable.XpForLevel(goalLevel);
            long xpRemaining = Math.Max(0, targetXp - currentXp);
            if (xpRemaining <= 0)
                forecastEta.text = $"Level {goalLevel} reached";
            else if (xpPerHour <= 0)
                forecastEta.text = "Start an activity to estimate";
            else
                forecastEta.text = $"~{FormatForecastDuration(xpRemaining * 3600.0 / xpPerHour)} to level {goalLevel}";
            forecastMethod.text = method;

            // Rows are kept and refilled, not rebuilt: this runs every second while a skill works.
            sortedForecastOutputs.Clear();
            sortedForecastOutputs.AddRange(outputs.Values);
            sortedForecastOutputs.Sort((a, b) => string.CompareOrdinal(a.item.DisplayName, b.item.DisplayName));
            for (int i = 0; i < sortedForecastOutputs.Count; i++)
            {
                if (i == forecastRows.Count) forecastRows.Add(CreateForecastRow());
                FillForecastRow(forecastRows[i], sortedForecastOutputs[i].item, sortedForecastOutputs[i].rate);
            }
            for (int i = sortedForecastOutputs.Count; i < forecastRows.Count; i++)
                SetDisplay(forecastRows[i].Root, false);
            if (forecastEmpty == null)
            {
                forecastEmpty = new Label("No item output expected at this rate.");
                forecastEmpty.AddToClassList("skill-forecast__empty");
                forecastOutputList.Add(forecastEmpty);
            }
            SetDisplay(forecastEmpty, sortedForecastOutputs.Count == 0);
        }

        private static void SetDisplay(VisualElement element, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display) element.style.display = display;
        }

        private static List<string> BuildGoalLevelChoices()
        {
            var choices = new List<string>();
            for (int level = 2; level <= XpTable.MaxLevel; level++) choices.Add($"Level {level}");
            return choices;
        }

        private static bool IsCombatSkill(string skillId) =>
            skillId == "melee" || skillId == "ranged" || skillId == "magic" || skillId == "defence";

        private static void AddForecastOutput(Dictionary<string, (ItemDefinition item, double rate)> outputs,
            ItemDefinition item, double rate)
        {
            if (item == null || rate <= 0) return;
            if (outputs.TryGetValue(item.Id, out var existing))
                outputs[item.Id] = (item, existing.rate + rate);
            else outputs[item.Id] = (item, rate);
        }

        private ForecastRow CreateForecastRow()
        {
            var row = new ForecastRow
            {
                Root = new VisualElement(),
                Icon = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore },
                Fallback = new Label(),
                Name = new Label(),
                Rate = new Label(),
            };
            row.Root.AddToClassList("skill-forecast__item");
            row.Icon.AddToClassList("skill-forecast__item-icon");
            row.Fallback.AddToClassList("skill-forecast__item-fallback");
            var text = new VisualElement();
            text.AddToClassList("skill-forecast__item-details");
            row.Name.AddToClassList("skill-forecast__item-name");
            row.Rate.AddToClassList("skill-forecast__item-rate");
            text.Add(row.Name);
            text.Add(row.Rate);
            row.Root.Add(row.Icon);
            row.Root.Add(row.Fallback);
            row.Root.Add(text);
            // Before the "no output" label, so that label stays last.
            if (forecastEmpty != null) forecastOutputList.Insert(forecastOutputList.IndexOf(forecastEmpty), row.Root);
            else forecastOutputList.Add(row.Root);
            return row;
        }

        private static void FillForecastRow(ForecastRow row, ItemDefinition item, double rate)
        {
            SetDisplay(row.Root, true);
            bool hasIcon = item.Icon != null;
            if (row.Icon.image != item.Icon) row.Icon.image = item.Icon;
            SetDisplay(row.Icon, hasIcon);
            SetDisplay(row.Fallback, !hasIcon);
            if (!hasIcon) row.Fallback.text = string.IsNullOrEmpty(item.DisplayName) ? "?" : item.DisplayName.Substring(0, 1);
            row.Name.text = item.DisplayName;
            row.Rate.text = $"{FormatForecastRate(rate)} / hr";
        }

        private static string FormatForecastRate(double rate)
        {
            if (rate < 0.1) return "<0.1";
            return rate < 10 ? rate.ToString("0.0") : rate.ToString("N0");
        }

        private static string FormatForecastDuration(double seconds)
        {
            if (seconds >= 60.0 * 60 * 24 * 365 * 100) return "over 100 years";
            long wholeSeconds = Math.Max(0, (long)Math.Ceiling(seconds));
            var time = TimeSpan.FromSeconds(wholeSeconds);
            if (time.TotalDays >= 1) return $"{(int)time.TotalDays}d {time.Hours}h";
            if (time.TotalHours >= 1) return $"{(int)time.TotalHours}h {time.Minutes}m";
            if (time.TotalMinutes >= 1) return $"{time.Minutes}m {time.Seconds}s";
            return $"{time.Seconds}s";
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
                // Unlocked by level but missing the tool (a fishing rod): the lock line names the tool.
                bool hasTool = runner.HasTool(action);
                card.Lock.text = unlocked ? $"Needs {ToolNeeded(action)}" : $"Requires level {action.RequiredLevel}";
                card.Lock.style.display = unlocked && hasTool ? DisplayStyle.None : DisplayStyle.Flex;
                bool showOwned = unlocked && action.Item != null;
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
            UpdateAmbientActivity();
            if (action != null && selected != null && action.Skill.Id == selected.Id)
                SetForecastAction(action);
            else
                QueueForecastRefresh();
        }

        /// <summary>
        /// Runs every frame. The worker and the forecast strip are only shown, hidden and laid out
        /// when the running skill changes; on other frames only the worker's pulse is updated
        /// (a scale change repaints, a display or size change re-lays out the panel).
        /// </summary>
        private void UpdateAmbientActivity()
        {
            if (actionActorStage == null) return;
            bool combatScreen = selected != null && IsCombatSkill(selected.Id);
            string shownFor = !combatScreen && IsAmbientActivityActive() ? selected.Id : null;
            if (shownFor != ambientShownFor)
            {
                ambientShownFor = shownFor;
                bool active = shownFor != null;
                skillDetail?.EnableInClassList("detail--activity-running", active);
                if (skillForecast != null) SetDisplay(skillForecast, active && !combatScreen);
                if (active) QueueForecastRefresh();

                Texture2D texture = null;
                if (active && actionActorImage != null && !ambientActorTextures.TryGetValue(shownFor, out texture))
                {
                    texture = Resources.Load<Texture2D>($"Pachari/SkillActors/{shownFor}");
                    if (texture == null) texture = selected.ActionCharacter;
                    if (texture != null) ambientActorTextures[shownFor] = texture;
                }
                if (texture != null)
                {
                    ConfigureAmbientActor(shownFor);
                    actionActorImage.image = texture;
                    actionActorImage.tintColor = new Color(0.9f, 0.87f, 0.8f, 0.94f);
                }
                else if (actionActorImage != null) actionActorImage.image = null;
                SetDisplay(actionActorStage, texture != null);
            }
            if (combatScreen && skillForecast != null) SetDisplay(skillForecast, false);
            if (ambientShownFor == null || actionActorStage.style.display != DisplayStyle.Flex) return;

            // A restrained pulse keeps the cutout alive without turning the scene into a UI panel.
            float phase = runner?.Current?.Skill?.Id == selected.Id
                ? runner.Progress * Mathf.PI * 2f
                : Time.unscaledTime * 2.8f;
            float breathe = Mathf.Sin(phase) * 0.012f;
            actionActorImage.style.scale = new Scale(new Vector2(1f + breathe, 1f - breathe));
        }

        private void ConfigureAmbientActor(string skillId)
        {
            float left = 68f;
            float top = 39f;
            float width = 24f;
            float height = 48f;
            switch (skillId)
            {
                case "fishing": left = 70f; top = 47f; width = 27f; height = 43f; break;
                case "woodcutting": left = 67f; top = 39f; width = 26f; height = 49f; break;
                case "mining": left = 69f; top = 38f; width = 25f; height = 50f; break;
                case "herbalism": left = 69f; top = 41f; width = 24f; height = 47f; break;
                case "farming": left = 61f; top = 43f; width = 25f; height = 45f; break;
                case "cooking": left = 65f; top = 38f; width = 25f; height = 50f; break;
                case "alchemy": left = 69f; top = 39f; width = 24f; height = 49f; break;
                case "smithing": left = 67f; top = 38f; width = 26f; height = 50f; break;
                case "woodworking": left = 67f; top = 40f; width = 26f; height = 48f; break;
                case "hunting": left = 66f; top = 40f; width = 27f; height = 48f; break;
                case "leatherworking": left = 67f; top = 39f; width = 25f; height = 49f; break;
                case "melee":
                case "ranged":
                case "magic":
                case "defence": left = 64f; top = 39f; width = 28f; height = 50f; break;
            }
            actionActorStage.style.left = Length.Percent(left);
            actionActorStage.style.top = Length.Percent(top);
            actionActorStage.style.width = Length.Percent(width);
            actionActorStage.style.height = Length.Percent(height);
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

        private void OnFoodBuffChanged() => bank?.RefreshFoodBuffStatus();

        private void RefreshGold()
        {
            if (goldBalance != null && currentSession != null) goldBalance.text = currentSession.Gold.ToString("N0");
        }

        private void OnInventoryChanged(string itemId, long count)
        {
            // One action can change several items at once: everything is redrawn once, next frame.
            bankDirty = true;
        }

        private void OnItemAdded(string itemId, long amount, long newCount)
        {
            var item = database?.FindItem(itemId);
            if (itemToastStack == null || item == null || amount <= 0) return;

            float now = Time.unscaledTime;
            if (itemToasts.TryGetValue(itemId, out var existing))
            {
                existing.AmountGained += amount;
                existing.Gain.text = $"+{existing.AmountGained:N0} {item.DisplayName}";
                existing.BankCount.text = $"{newCount:N0} in Bank";
                existing.ExpiresAt = now + 3.4f;
                existing.RemoveAt = 0f;
                existing.Root.RemoveFromClassList("item-toast--leaving");
                existing.Root.AddToClassList("item-toast--visible");
                return;
            }

            while (itemToastOrder.Count >= 4) DismissItemToast(itemToastOrder[0]);

            var toast = new VisualElement();
            toast.AddToClassList("item-toast");
            toast.pickingMode = PickingMode.Ignore;

            var iconFrame = new VisualElement();
            iconFrame.AddToClassList("item-toast__icon-frame");
            if (item.Icon != null)
            {
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("item-toast__icon");
                iconFrame.Add(icon);
            }
            else
            {
                string initial = string.IsNullOrWhiteSpace(item.DisplayName) ? "·" : item.DisplayName.Substring(0, 1).ToUpperInvariant();
                var fallback = new Label(initial);
                fallback.AddToClassList("item-toast__icon-fallback");
                iconFrame.Add(fallback);
            }

            var content = new VisualElement();
            content.AddToClassList("item-toast__content");
            var gain = new Label($"+{amount:N0} {item.DisplayName}");
            gain.AddToClassList("item-toast__gain");
            var bankCount = new Label($"{newCount:N0} in Bank");
            bankCount.AddToClassList("item-toast__bank-count");
            content.Add(gain);
            content.Add(bankCount);
            toast.Add(iconFrame);
            toast.Add(content);
            itemToastStack.Add(toast);
            var state = new ItemToastState
            {
                ItemId = itemId,
                Root = toast,
                Gain = gain,
                BankCount = bankCount,
                AmountGained = amount,
                ExpiresAt = now + 3.4f
            };
            itemToasts[itemId] = state;
            itemToastOrder.Add(state);
            toast.AddToClassList("item-toast--visible");
        }

        private void UpdateItemToasts()
        {
            if (itemToastOrder.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = itemToastOrder.Count - 1; i >= 0; i--)
            {
                var toast = itemToastOrder[i];
                if (toast.RemoveAt > 0f)
                {
                    if (now >= toast.RemoveAt) DismissItemToast(toast);
                }
                else if (now >= toast.ExpiresAt)
                {
                    toast.Root.AddToClassList("item-toast--leaving");
                    toast.RemoveAt = now + 0.22f;
                }
            }
        }

        private void DismissItemToast(ItemToastState toast)
        {
            if (toast == null) return;
            if (itemToasts.TryGetValue(toast.ItemId, out var current) && current == toast)
                itemToasts.Remove(toast.ItemId);
            itemToastOrder.Remove(toast);
            toast.Root?.RemoveFromHierarchy();
        }

        private void ClearItemToasts()
        {
            foreach (var toast in itemToastOrder) toast.Root?.RemoveFromHierarchy();
            itemToasts.Clear();
            itemToastOrder.Clear();
            itemToastStack?.Clear();
        }

        // Refresh -----------------------------------------------------------------------------

        private void OnXpChanged(string skillId, int oldLevel, int newLevel)
        {
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (newLevel > oldLevel) SoundEffects.PlayAction("levelup");
            if (selected != null && selected.Id == skillId)
            {
                RefreshDetail();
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
            if (!rows.TryGetValue(skill.Id, out var row)) return;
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
        }

        private void RefreshDetail()
        {
            if (selected == null) return;
            long xp = playerSkills.GetXp(selected.Id);
            int level = XpTable.LevelForXp(xp);
            detailLevel.text = $"{level} / {XpTable.MaxLevel}";
            detailBarFill.style.width = Length.Percent(XpTable.ProgressInLevel(xp) * 100f);
            long nextLevelXp = level >= XpTable.MaxLevel ? XpTable.MaxXp : XpTable.XpForLevel(level + 1);
            detailXp.text = $"{xp:N0} / {nextLevelXp:N0} XP";
            detailNext.text = level >= XpTable.MaxLevel
                ? "Max level"
                : $"{XpTable.XpToNextLevel(xp):N0} XP to level {level + 1}";
        }

        private void RefreshTotal()
        {
            if (database == null) return;
            int max = database.Skills.Count * XpTable.MaxLevel;
            totalLevel.text = $"Total level {playerSkills.TotalLevel(database.Skills)} / {max}";
        }

        // Debug -------------------------------------------------------------------------------

        private void SetUpDebugTools(VisualElement root)
        {
            var tools = root.Q("debug-tools");
            var campFill = root.Q<Button>("camp-debug-fill");
            if (!Debug.isDebugBuild)
            {
                tools.style.display = DisplayStyle.None;
                campFill.style.display = DisplayStyle.None;
                return;
            }
            // Lobbies don't exist yet: preview what a full camp looks like.
            campFill.clicked += () =>
            {
                campPreviewFull = !campPreviewFull;
                campFill.text = campPreviewFull ? "Just me" : "Preview full camp";
                RefreshCamp();
            };
            root.Q<Button>("debug-add-small").clicked += () => AddToSelected(100);
            root.Q<Button>("debug-add-large").clicked += () => AddToSelected(10_000);
            root.Q<Button>("debug-max").clicked += () => AddToSelected(XpTable.MaxXp);
            root.Q<Button>("debug-reset").clicked += ResetSelected;
            debugSpawnMerchantButton = root.Q<Button>("debug-spawn-merchant");
            if (debugSpawnMerchantButton != null) debugSpawnMerchantButton.clicked += SummonMerchant;
            debugTownLevelUp = root.Q<Button>("debug-town-level-up");
            debugTownReset = root.Q<Button>("debug-town-reset");
            debugTownResetAll = root.Q<Button>("debug-town-reset-all");
            if (debugTownLevelUp != null) debugTownLevelUp.clicked += LevelUpSelectedBuilding;
            if (debugTownReset != null) debugTownReset.clicked += ResetSelectedBuilding;
            if (debugTownResetAll != null) debugTownResetAll.clicked += () => currentSession?.Town.ResetAll();
            debugAddGoldButton = root.Q<Button>("debug-add-gold");
            if (debugAddGoldButton != null) debugAddGoldButton.clicked += () => currentSession?.AddTestGold(1_000_000);
            debugTitle = root.Q<Label>("debug-title");
            debugRow = tools.Q(className: "debug__row");
            RefreshDebugTools();
        }

        // The header's Debug row works on the last skill picked, so it keeps working while the
        // Bank, Camp, Quests or Shop is open. While the town is open it works on the selected
        // building instead.
        private SkillDefinition debugSkill;
        private Label debugTitle;
        private VisualElement debugRow;
        private Button debugTownLevelUp, debugTownReset, debugTownResetAll;

        private bool IsTownDebugButton(Button button) =>
            button == debugTownLevelUp || button == debugTownReset || button == debugTownResetAll;

        private void RefreshDebugTools()
        {
            if (debugTitle == null) return;
            bool atTown = town != null && town.Visible;
            if (debugRow != null)
                foreach (var button in debugRow.Children().OfType<Button>())
                    if (button != debugSpawnMerchantButton)
                        SetDisplay(button, IsTownDebugButton(button) == atTown);

            if (atTown)
            {
                var building = TownCatalog.Find(town.SelectedId);
                var state = currentSession?.Town;
                debugTitle.text = building != null ? $"DEBUG · {building.Name.ToUpperInvariant()}" : "DEBUG · PICK A BUILDING";
                int level = building != null && state != null ? state.GetLevel(building.Id) : 0;
                debugTownLevelUp?.SetEnabled(building != null && state != null && level < TownCatalog.MaxLevel);
                debugTownReset?.SetEnabled(building != null && state != null && level != building.StartLevel);
                debugTownResetAll?.SetEnabled(state != null);
                return;
            }

            debugTitle.text = debugSkill != null ? $"DEBUG · {debugSkill.DisplayName.ToUpperInvariant()}" : "DEBUG · PICK A SKILL";
            bool hasSkill = debugSkill != null;
            if (debugRow != null)
                foreach (var button in debugRow.Children().OfType<Button>())
                    if (button != debugSpawnMerchantButton && button != debugAddGoldButton && !IsTownDebugButton(button)) button.SetEnabled(hasSkill);
        }

        /// <summary>Debug: raises the selected building one level (the town redraws it).</summary>
        private void LevelUpSelectedBuilding()
        {
            var state = currentSession?.Town;
            string id = town?.SelectedId;
            if (state == null || id == null) return;
            state.SetLevel(id, state.GetLevel(id) + 1);
        }

        /// <summary>Debug: puts the selected building back to the level a new profile starts with.</summary>
        private void ResetSelectedBuilding()
        {
            string id = town?.SelectedId;
            if (id != null) currentSession?.Town.ResetLevel(id);
        }

        private void AddToSelected(long amount)
        {
            if (debugSkill != null && playerSkills != null) playerSkills.AddXp(debugSkill.Id, amount);
        }

        /// <summary>Debug: puts the skill back to level 1, stopping an action it can no longer do.</summary>
        private void ResetSelected()
        {
            if (debugSkill == null || playerSkills == null) return;
            playerSkills.SetXp(debugSkill.Id, 0);
            if (runner?.Current != null && !runner.Current.IsUnlocked(playerSkills)) runner.Stop();
        }

        private static string GroupClass(SkillGroup group) => $"group--{group.ToString().ToLowerInvariant()}";

        private static string Initial(SkillDefinition skill) =>
            string.IsNullOrEmpty(skill.DisplayName) ? "?" : skill.DisplayName.Substring(0, 1);
    }
}
