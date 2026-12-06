using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Audio;
using Pachari.Camp;
using Pachari.Game;
using Pachari.Items;
using Pachari.Save;
using Pachari.Skills;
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

        [Header("Button icons (Art/Icons/build_icons.py)")]
        [SerializeField] private Texture2D campIcon;
        [SerializeField] private Texture2D bankIcon;

        // State of the loaded profile; null while on profile select.
        private PlayerSkills playerSkills;
        private Inventory inventory;
        private EquipmentLoadout equipment;
        private PassiveFarming farming;
        private ActionRunner runner;
        private CombatPanel combatPanel;

        private SkillDatabase database => game != null ? game.Database : null;

        private readonly Dictionary<string, SkillRow> rows = new();
        private readonly Dictionary<SkillAction, ActionCard> cards = new();
        private SkillDefinition selected;

        // The UI tree whose buttons are already hooked up: re-enabling this component must not
        // add the click handlers a second time (each click would then fire twice).
        private VisualElement wiredRoot;
        private VisualElement mainScreen, welcomeModal, skillDetail;
        private VisualElement equipmentDrawer, farmingPanel, farmingPlotList, actionsSection;
        private Button equipmentToggle;
        private Button soundButton, musicButton, sfxButton;
        private Slider musicVolume, sfxVolume;
        private VisualElement soundPanel;
        private BankView bank;
        private CampView camp;
        private VisualElement campRow;
        private Label campRowCount;
        private bool campPreviewFull;
        private string localName = "";
        private VisualElement bankRow;
        private Label bankRowCount;
        private Label profileName, welcomeTitle, welcomeBody;
        private Label totalLevel, statusText;
        private VisualElement statusBarFill;
        private ScrollView skillList;
        private VisualElement detailBadge;
        private Image detailBadgeIcon;
        private Label detailBadgeLetter, detailName, detailGroup, detailDescription, detailLevel, detailXp, detailNext;
        private Label equipmentBonuses;
        private VisualElement equipmentList;
        private readonly Dictionary<EquipmentSlot, EquipmentCard> equipmentCards = new();
        private VisualElement detailBarFill;
        private VisualElement actionList;
        private VisualElement actionActorStage, fishingLine, fishingLure;
        private Image actionActorImage;
        private Label actionActorCaption;
        private Label actionsEmpty;
        private float farmingRefreshTimer;
        // One action completion changes the bank several times (ingredients out, output in);
        // the panels that depend on it are refreshed once, on the next frame.
        private bool bankDirty;
        private float shownProgress = -1f;

        private sealed class SkillRow
        {
            public VisualElement Root;
            public Label Level;
            public VisualElement BarFill;
        }

        private sealed class EquipmentCard
        {
            public Button Button;
            public Label Bonus;
            public Label Preview;
        }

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
            public Label Lock;
            public Label Materials;
            public VisualElement BarFill;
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
            totalLevel = root.Q<Label>("total-level");
            statusText = root.Q<Label>("status-text");
            statusBarFill = root.Q("status-bar-fill");
            skillList = root.Q<ScrollView>("skill-list");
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
            detailName = root.Q<Label>("detail-name");
            detailGroup = root.Q<Label>("detail-group");
            detailDescription = root.Q<Label>("detail-description");
            detailLevel = root.Q<Label>("detail-level");
            detailXp = root.Q<Label>("detail-xp");
            detailNext = root.Q<Label>("detail-next");
            detailBarFill = root.Q("detail-bar-fill");
            actionList = root.Q("action-list");
            actionActorStage = root.Q("action-actor-stage");
            actionActorImage = root.Q<Image>("action-actor-image");
            fishingLine = root.Q("action-fishing-line");
            fishingLure = root.Q("action-fishing-lure");
            actionActorCaption = root.Q<Label>("action-actor-caption");
            actionsEmpty = root.Q<Label>("actions-empty");
            skillDetail = root.Q("skill-detail");
            soundButton = root.Q<Button>("sound-button");
            soundPanel = root.Q("sound-panel");
            musicButton = root.Q<Button>("music-button");
            musicVolume = root.Q<Slider>("music-volume");
            sfxButton = root.Q<Button>("sfx-button");
            sfxVolume = root.Q<Slider>("sfx-volume");
            bank = new BankView(root.Q("bank-view")) { Visible = false };
            camp?.Dispose();
            camp = new CampView(root.Q("camp-view"), campArt)
                { Visible = false };

            if (wiredRoot != root)
            {
                wiredRoot = root;
                combatPanel = new CombatPanel(root.Q("combat-panel-tabs"), root.Q<Button>("combat-areas-tab"),
                    root.Q<Button>("combat-dungeons-tab"), root.Q("combat-view"), root.Q("dungeon-view"), root.Q("dungeon-chest-modal"));
                root.Q<Button>("profiles-button").clicked += () => game.ExitToProfiles();
                if (soundButton != null) soundButton.clicked += () => SetSoundPanelOpen(!IsSoundPanelOpen);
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
                equipmentToggle.clicked += ToggleEquipmentDrawer;
                root.Q<Button>("equipment-close").clicked += ToggleEquipmentDrawer;
                SetUpDebugTools(root);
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
            MusicPlayer.AtCamp = false;
            Unbind();
            MusicPlayer.MutedChanged -= OnMusicMutedChanged;
            SoundEffects.MutedChanged -= OnSfxMutedChanged;
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= OnSessionEnded;
        }

        private void Update()
        {
            if (bankDirty && runner != null)
            {
                bankDirty = false;
                RefreshBankRow();
                RefreshEquipment();
                if (IsFarmingShown) RefreshFarmingPlots();
                RefreshCards();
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
            UpdateFishingAnimation();
            combatPanel?.UpdateAnimation(Time.unscaledTime, Time.unscaledDeltaTime);
            if (farming != null && IsFarmingShown)
            {
                farmingRefreshTimer += Time.unscaledDeltaTime;
                if (farmingRefreshTimer >= 1f)
                {
                    farmingRefreshTimer = 0f;
                    RefreshFarmingPlots();
                }
            }
        }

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
            playerSkills = session.Skills;
            inventory = session.Inventory;
            equipment = session.Equipment;
            farming = session.Farming;
            runner = session.Runner;
            playerSkills.XpChanged += OnXpChanged;
            inventory.Changed += OnInventoryChanged;
            equipment.Changed += OnEquipmentChanged;
            farming.Changed += OnFarmingChanged;
            runner.CurrentChanged += OnCurrentActionChanged;
            runner.Completed += OnActionCompleted;
            runner.BankFull += OnBankFull;
            runner.MaterialsMissing += OnMaterialsMissing;
            combatPanel?.Bind(session.Combat, database);

            profileName.text = session.ProfileName;
            localName = session.ProfileName;
            campPreviewFull = false;
            RefreshCamp();
            selected = null;
            bank.Bind(inventory, database);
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
            if (inventory != null) inventory.Changed -= OnInventoryChanged;
            if (equipment != null) equipment.Changed -= OnEquipmentChanged;
            if (farming != null) farming.Changed -= OnFarmingChanged;
            if (runner != null)
            {
                runner.CurrentChanged -= OnCurrentActionChanged;
                runner.Completed -= OnActionCompleted;
                runner.BankFull -= OnBankFull;
                runner.MaterialsMissing -= OnMaterialsMissing;
            }
            combatPanel?.Unbind();
            bank?.Unbind();
            bankDirty = false;
            playerSkills = null;
            inventory = null;
            equipment = null;
            farming = null;
            runner = null;
        }

        private void ShowWelcome(GameSession session, OfflineReport report)
        {
            welcomeTitle.text = $"Welcome back, {session.ProfileName}";
            var text = new System.Text.StringBuilder();
            text.Append($"You were away for {FormatDuration(report.TimeAway)}.");
            if (report.Action == null)
            {
                text.Append("\n\nNo action was running, so nothing was gathered.");
            }
            else
            {
                string skill = report.Action.Skill.DisplayName;
                text.Append($"\n\n{skill}: {report.Action.DisplayName} completed {report.Completions:N0} times.");
                text.Append($"\n+{report.XpGained:N0} {skill} XP");
                if (report.Action.Item != null)
                    text.Append($"\n+{report.ItemsGained:N0} {report.Action.Item.DisplayName}");
                if (report.LevelAfter > report.LevelBefore)
                    text.Append($"\n{skill} level {report.LevelBefore} to {report.LevelAfter}!");
            }
            if (report.BankFull && report.Action?.Item != null)
                text.Append($"\n\nYour bank was full, so {report.Action.DisplayName} stopped. Free a slot to gather {report.Action.Item.DisplayName} again.");
            if (report.WasCapped)
                text.Append($"\n\nOffline progress is limited to {OfflineProgress.MaxOfflineHours:0} hours.");
            welcomeBody.text = text.ToString();
            welcomeModal.style.display = DisplayStyle.Flex;
        }

        private static string FormatDuration(TimeSpan t)
        {
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes}m";
            if (t.TotalMinutes >= 1) return $"{(int)t.TotalMinutes}m";
            return "less than a minute";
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

            // Camp and Bank share one line so all twelve skills still fit without scrolling.
            var nav = new VisualElement();
            nav.AddToClassList("nav-pair");
            nav.Add(CreateCampRow());
            nav.Add(CreateBankRow());
            skillList.Add(nav);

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

            text.Add(top);
            text.Add(bar);
            row.Add(text);

            row.RegisterCallback<ClickEvent>(_ => Select(skill));

            rows[skill.Id] = new SkillRow { Root = row, Level = level, BarFill = fill };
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

        /// <summary>A Camp / Bank button: its icon (or a letter if there is none), title and a count.</summary>
        private static VisualElement CreateNavRow(string letterText, string badgeClass, string title, Texture2D icon,
            out Label right)
        {
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(badgeClass);
            if (icon != null)
            {
                badge.AddToClassList("badge--icon");
                var image = new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.AddToClassList("badge__icon");
                badge.Add(image);
            }
            else
            {
                var letter = new Label(letterText);
                letter.AddToClassList("badge__letter");
                badge.Add(letter);
            }
            row.Add(badge);
            var text = new VisualElement();
            text.AddToClassList("skill-row__text");
            var top = new VisualElement();
            top.AddToClassList("skill-row__top");
            top.style.marginBottom = 0;
            var name = new Label(title);
            name.AddToClassList("skill-row__name");
            right = new Label();
            right.AddToClassList("skill-row__level");
            top.Add(name);
            top.Add(right);
            text.Add(top);
            row.Add(text);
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
            skillDetail.style.display = DisplayStyle.None;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            bank.Visible = false;
            if (camp != null) camp.Visible = false;
            MusicPlayer.AtCamp = false;
            combatPanel?.Hide();
        }

        private void ShowCamp()
        {
            ClearNavSelection();
            campRow.AddToClassList("skill-row--selected");
            camp.Visible = true;
            MusicPlayer.AtCamp = true;      // the cave theme plays only by the fire
        }

        private void ShowBank()
        {
            ClearNavSelection();
            bankRow.AddToClassList("skill-row--selected");
            bank.Visible = true;
        }

        private void Select(SkillDefinition skill)
        {
            ClearNavSelection();
            skillDetail.style.display = DisplayStyle.Flex;
            equipmentDrawer.style.display = DisplayStyle.None;
            equipmentToggle.text = "Equipment";
            selected = skill;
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
            // Cleared for a skill without one, so the last skill's backdrop doesn't stay behind.
            skillDetail.style.backgroundImage = skill.Backdrop != null
                ? new StyleBackground(skill.Backdrop)
                : new StyleBackground(StyleKeyword.None);
            detailName.text = skill.DisplayName;
            detailGroup.text = skill.Group.ToString();
            detailDescription.text = skill.Description;
            RefreshDetail();
            BuildActionCards();
            bool isFarming = skill.Id == "farming";
            bool isCombatSkill = skill.Id == "melee" || skill.Id == "ranged" || skill.Id == "magic" || skill.Id == "defence";
            if (isCombatSkill) combatPanel?.ShowForSkill(skill.Id);
            UpdateFishingAnimation();
            actionsSection.style.display = isFarming || isCombatSkill ? DisplayStyle.None : DisplayStyle.Flex;
            farmingPanel.style.display = isFarming ? DisplayStyle.Flex : DisplayStyle.None;
            if (isFarming) BuildFarmingPlots();
            BuildEquipment();
            RefreshEquipment();
        }

        private void ToggleEquipmentDrawer()
        {
            if (selected == null || equipmentDrawer == null) return;
            bool open = equipmentDrawer.style.display != DisplayStyle.Flex;
            equipmentDrawer.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            equipmentToggle.text = open ? "Hide Equipment" : "Equipment";
        }

        private void BuildEquipment()
        {
            equipmentList.Clear();
            equipmentCards.Clear();
            foreach (EquipmentSlot slot in System.Enum.GetValues(typeof(EquipmentSlot)))
            {
                var tile = new VisualElement();
                tile.AddToClassList("equipment__slot");
                var name = new Label(SlotName(slot));
                name.AddToClassList("equipment__slot-name");
                var button = new Button(() => CycleEquipment(slot));
                button.AddToClassList("equipment__button");
                var bonus = new Label();
                bonus.AddToClassList("equipment__bonus");
                var preview = new Label();
                preview.AddToClassList("equipment__preview");
                tile.Add(name);
                tile.Add(button);
                tile.Add(bonus);
                tile.Add(preview);
                equipmentList.Add(tile);
                equipmentCards[slot] = new EquipmentCard { Button = button, Bonus = bonus, Preview = preview };
            }
        }

        private void CycleEquipment(EquipmentSlot slot)
        {
            if (selected == null || database == null) return;
            string currentId = equipment.GetItemId(selected.Id, slot);
            var owned = new List<ItemDefinition>();
            foreach (var item in database.EquipmentFor(selected.Id))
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
            if (index < 0) changed = equipment.TryEquip(selected.Id, slot, owned[0], inventory);
            else if (index + 1 < owned.Count) changed = equipment.TryEquip(selected.Id, slot, owned[index + 1], inventory);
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
                card.Button.text = current != null ? current.DisplayName : "Empty slot";
                card.Button.EnableInClassList("equipment__button--filled", current != null);
                card.Bonus.text = current == null ? "" : BonusText(current);
                card.Preview.text = current != null ? "Click to cycle gear" : preview != null ? $"Set piece: {preview.DisplayName}" : "No set piece yet";
                card.Button.tooltip = current != null ? "Click to cycle to another owned item or unequip." : preview != null ? $"This skill's kit includes {preview.DisplayName}. Find or craft gear to equip it." : "Find or craft gear for this slot.";
            }
            int xp = equipment.SkillXpBonusPercent(selected.Id, database);
            int speed = equipment.ActionSpeedBonusPercent(selected.Id, database);
            int yield = equipment.YieldBonusPercent(selected.Id, database);
            equipmentBonuses.text = xp + speed + yield == 0 ? "Six slots · gear is unique to each skill" : $"Equipped bonuses  ·  +{xp}% XP  ·  −{speed}% action time  ·  +{yield}% yield";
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
            if (IsFarmingShown) RefreshFarmingPlots();
        }

        private void OnEquipmentChanged(string skillId)
        {
            if (selected != null && selected.Id == skillId) RefreshEquipment();
            RefreshCards();
        }

        private static string SlotName(EquipmentSlot slot) => slot == EquipmentSlot.Tool ? "Weapon / Tool" : slot.ToString();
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
            bool hasActions = false;
            foreach (var action in selected.Actions)
            {
                if (action == null) continue;
                actionList.Add(CreateCard(action));
                hasActions = true;
            }
            if (!hasActions && (selected.Id == "melee" || selected.Id == "ranged" || selected.Id == "magic" || selected.Id == "defence"))
                actionsEmpty.text = "Combat XP is earned by fighting enemies in the Combat and Dungeons tabs.";
            else actionsEmpty.text = "Coming soon.";
            actionsEmpty.style.display = hasActions ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshCards();
        }

        private VisualElement CreateCard(SkillAction action)
        {
            var card = new VisualElement();
            card.AddToClassList("action-card");

            var top = new VisualElement();
            top.AddToClassList("action-card__top");
            var name = new Label(action.DisplayName);
            name.AddToClassList("action-card__name");
            var level = new Label($"Lv {action.RequiredLevel}");
            level.AddToClassList("action-card__level");
            top.Add(name);
            top.Add(level);

            string itemName = action.Item != null ? action.Item.DisplayName : "nothing";
            var info = new Label($"{action.Duration:0.#}s  ·  {action.Xp} XP  ·  {action.Quantity} {itemName}");
            info.AddToClassList("action-card__info");

            var heading = new VisualElement();
            heading.AddToClassList("action-card__heading");
            var icon = new Image { image = action.Item != null ? action.Item.Icon : null, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("action-card__icon");
            icon.style.display = action.Item != null && action.Item.Icon != null ? DisplayStyle.Flex : DisplayStyle.None;
            var labels = new VisualElement();
            labels.AddToClassList("action-card__labels");
            labels.Add(top);
            labels.Add(info);
            heading.Add(icon);
            heading.Add(labels);

            var owned = new Label();
            owned.AddToClassList("action-card__owned");
            var materials = new Label();
            materials.AddToClassList("action-card__materials");
            var lockLabel = new Label($"Requires level {action.RequiredLevel}");
            lockLabel.AddToClassList("action-card__lock");

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);

            card.Add(heading);
            card.Add(materials);
            card.Add(owned);
            card.Add(lockLabel);
            card.Add(bar);

            card.RegisterCallback<ClickEvent>(_ => OnCardClicked(action));

            cards[action] = new ActionCard { Root = card, Icon = icon, Owned = owned, Materials = materials, Lock = lockLabel, BarFill = fill };
            return card;
        }

        private void OnCardClicked(SkillAction action)
        {
            if (runner.Current == action) { runner.Stop(); return; }
            if (!action.IsUnlocked(playerSkills)) return;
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
                card.Lock.style.display = unlocked ? DisplayStyle.None : DisplayStyle.Flex;
                card.Owned.style.display = unlocked ? DisplayStyle.Flex : DisplayStyle.None;
                card.Owned.text = action.Item != null ? $"Output: {action.Quantity} {action.Item.DisplayName}  ·  Banked: {inventory.Count(action.Item.Id):N0}" : "";
                card.Materials.text = action.Ingredients.Count == 0 ? "" : $"Needs: {FormatIngredients(action, true)}";
                card.Materials.style.display = action.Ingredients.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                card.Materials.EnableInClassList("action-card__materials--missing", !runner.HasMaterials(action));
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
            UpdateFishingAnimation();
        }

        private void UpdateFishingAnimation()
        {
            if (actionActorStage == null) return;
            bool fishing = selected != null && selected.Id == "fishing" && runner?.Current?.Skill?.Id == "fishing";
            actionActorStage.style.display = fishing ? DisplayStyle.Flex : DisplayStyle.None;
            if (!fishing) return;
            if (actionActorImage != null) actionActorImage.image = selected.ActionCharacter;
            float progress = runner.Progress;
            float cast = Mathf.Clamp01(progress / 0.22f);
            float reel = Mathf.Clamp01((progress - 0.78f) / 0.22f);
            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 2f + reel * -7f;
            if (actionActorImage != null) actionActorImage.style.scale = new Scale(new Vector2(1f + Mathf.Abs(bob) * .001f, 1f + bob * .001f));
            if (fishingLine != null) fishingLine.style.width = Length.Percent(13f + cast * 24f - reel * 16f);
            if (fishingLure != null)
            {
                fishingLure.style.left = Length.Percent(62f + cast * 17f - reel * 13f);
                fishingLure.style.bottom = Length.Percent(18f + cast * 15f - reel * 9f);
            }
            if (actionActorCaption != null) actionActorCaption.text = reel > .5f ? "Reeling in the catch…" : cast < .75f ? "Casting into the water…" : "Waiting for a bite…";
        }

        private void OnInventoryChanged(string itemId, long count) => bankDirty = true;

        // Refresh -----------------------------------------------------------------------------

        private void OnXpChanged(string skillId, int oldLevel, int newLevel)
        {
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (selected != null && selected.Id == skillId)
            {
                RefreshDetail();
                if (oldLevel != newLevel) RefreshCards();
                if (skillId == "farming" && oldLevel != newLevel) BuildFarmingPlots();
            }
            if (oldLevel != newLevel) RefreshTotal();
        }

        private void RefreshRow(SkillDefinition skill)
        {
            if (!rows.TryGetValue(skill.Id, out var row)) return;
            long xp = playerSkills.GetXp(skill.Id);
            int level = XpTable.LevelForXp(xp);
            row.Level.text = $"{level} / {XpTable.MaxLevel}";
            row.Level.EnableInClassList("skill-row__level--max", level >= XpTable.MaxLevel);
            row.BarFill.style.width = Length.Percent(XpTable.ProgressInLevel(xp) * 100f);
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
        }

        private void AddToSelected(long amount)
        {
            if (selected != null && playerSkills != null) playerSkills.AddXp(selected.Id, amount);
        }

        private static string GroupClass(SkillGroup group) => $"group--{group.ToString().ToLowerInvariant()}";

        private static string Initial(SkillDefinition skill) =>
            string.IsNullOrEmpty(skill.DisplayName) ? "?" : skill.DisplayName.Substring(0, 1);
    }
}
