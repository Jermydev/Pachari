using System;
using System.Collections.Generic;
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

        // State of the loaded profile; null while on profile select.
        private PlayerSkills playerSkills;
        private Inventory inventory;
        private ActionRunner runner;

        private SkillDatabase database => game != null ? game.Database : null;

        private readonly Dictionary<string, SkillRow> rows = new();
        private readonly Dictionary<SkillAction, ActionCard> cards = new();
        private SkillDefinition selected;

        // The UI tree whose buttons are already hooked up: re-enabling this component must not
        // add the click handlers a second time (each click would then fire twice).
        private VisualElement wiredRoot;
        private VisualElement mainScreen, welcomeModal, skillDetail;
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
        private VisualElement detailBarFill;
        private VisualElement actionList;
        private Label actionsEmpty;

        private sealed class SkillRow
        {
            public VisualElement Root;
            public Label Level;
            public VisualElement BarFill;
        }

        private sealed class ActionCard
        {
            public VisualElement Root;
            public Label Owned;
            public Label Lock;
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
            detailName = root.Q<Label>("detail-name");
            detailGroup = root.Q<Label>("detail-group");
            detailDescription = root.Q<Label>("detail-description");
            detailLevel = root.Q<Label>("detail-level");
            detailXp = root.Q<Label>("detail-xp");
            detailNext = root.Q<Label>("detail-next");
            detailBarFill = root.Q("detail-bar-fill");
            actionList = root.Q("action-list");
            actionsEmpty = root.Q<Label>("actions-empty");
            skillDetail = root.Q("skill-detail");
            bank = new BankView(root.Q("bank-view")) { Visible = false };
            camp?.Dispose();
            camp = new CampView(root.Q("camp-view"), campArt)
                { Visible = false };

            if (wiredRoot != root)
            {
                wiredRoot = root;
                root.Q<Button>("profiles-button").clicked += () => game.ExitToProfiles();
                root.Q<Button>("welcome-close").clicked += () => welcomeModal.style.display = DisplayStyle.None;
                SetUpDebugTools(root);
            }

            welcomeModal.style.display = DisplayStyle.None;
            game.SessionStarted += OnSessionStarted;
            game.SessionEnded += OnSessionEnded;

            if (game.Current != null) Bind(game.Current);
            else mainScreen.style.display = DisplayStyle.None;
        }

        private void OnDisable()
        {
            camp?.Dispose();
            camp = null;
            Unbind();
            if (game == null) return;
            game.SessionStarted -= OnSessionStarted;
            game.SessionEnded -= OnSessionEnded;
        }

        private void Update()
        {
            if (runner == null) return;
            float progress = runner.Progress * 100f;
            statusBarFill.style.width = Length.Percent(progress);
            if (runner.Current != null && cards.TryGetValue(runner.Current, out var card))
                card.BarFill.style.width = Length.Percent(progress);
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
            welcomeModal.style.display = DisplayStyle.None;
            mainScreen.style.display = DisplayStyle.None;
        }

        private void Bind(GameSession session)
        {
            Unbind();
            playerSkills = session.Skills;
            inventory = session.Inventory;
            runner = session.Runner;
            playerSkills.XpChanged += OnXpChanged;
            inventory.Changed += OnInventoryChanged;
            runner.CurrentChanged += OnCurrentActionChanged;
            runner.BankFull += OnBankFull;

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
            if (runner != null)
            {
                runner.CurrentChanged -= OnCurrentActionChanged;
                runner.BankFull -= OnBankFull;
            }
            bank?.Unbind();
            playerSkills = null;
            inventory = null;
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
            bankRow = new VisualElement();
            bankRow.AddToClassList("skill-row");
            bankRow.AddToClassList("nav-half");

            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList("badge--bank");
            var letter = new Label("B");
            letter.AddToClassList("badge__letter");
            badge.Add(letter);
            bankRow.Add(badge);

            var text = new VisualElement();
            text.AddToClassList("skill-row__text");
            var top = new VisualElement();
            top.AddToClassList("skill-row__top");
            top.style.marginBottom = 0;
            var name = new Label("Bank");
            name.AddToClassList("skill-row__name");
            bankRowCount = new Label();
            bankRowCount.AddToClassList("skill-row__level");
            top.Add(name);
            top.Add(bankRowCount);
            text.Add(top);
            bankRow.Add(text);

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
            campRow = CreateNavRow("C", "badge--camp", "Camp", out campRowCount);
            campRow.AddToClassList("nav-half");
            campRow.AddToClassList("nav-half--left");
            campRow.RegisterCallback<ClickEvent>(_ => ShowCamp());
            RefreshCamp();
            return campRow;
        }

        private static VisualElement CreateNavRow(string letterText, string badgeClass, string title, out Label right)
        {
            var row = new VisualElement();
            row.AddToClassList("skill-row");
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(badgeClass);
            var letter = new Label(letterText);
            letter.AddToClassList("badge__letter");
            badge.Add(letter);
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
            bank.Visible = false;
            if (camp != null) camp.Visible = false;
        }

        private void ShowCamp()
        {
            ClearNavSelection();
            campRow.AddToClassList("skill-row--selected");
            camp.Visible = true;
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
            detailName.text = skill.DisplayName;
            detailGroup.text = skill.Group.ToString();
            detailDescription.text = skill.Description;
            RefreshDetail();
            BuildActionCards();
        }

        // Action cards ------------------------------------------------------------------------

        private void BuildActionCards()
        {
            actionList.Clear();
            cards.Clear();
            bool hasActions = false;
            foreach (var action in selected.Actions)
            {
                if (action == null) continue;
                actionList.Add(CreateCard(action));
                hasActions = true;
            }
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

            var owned = new Label();
            owned.AddToClassList("action-card__owned");
            var lockLabel = new Label($"Requires level {action.RequiredLevel}");
            lockLabel.AddToClassList("action-card__lock");

            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            bar.Add(fill);

            card.Add(top);
            card.Add(info);
            card.Add(owned);
            card.Add(lockLabel);
            card.Add(bar);

            card.RegisterCallback<ClickEvent>(_ => OnCardClicked(action));

            cards[action] = new ActionCard { Root = card, Owned = owned, Lock = lockLabel, BarFill = fill };
            return card;
        }

        private void OnCardClicked(SkillAction action)
        {
            if (runner.Current == action) runner.Stop();
            else if (!runner.TryStart(action) && action.IsUnlocked(playerSkills) && !runner.HasRoomFor(action))
                OnBankFull(action);
        }

        private void OnBankFull(SkillAction action)
        {
            string item = action.Item != null ? action.Item.DisplayName : action.DisplayName;
            statusText.text = $"Bank full: no free slot for {item}";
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
                card.Owned.text = action.Item != null ? $"Owned: {inventory.Count(action.Item.Id):N0}" : "";
                if (!active) card.BarFill.style.width = Length.Percent(0);
            }
        }

        private void OnCurrentActionChanged(SkillAction action)
        {
            statusText.text = action == null ? "Idle" : $"{action.Skill.DisplayName}: {action.DisplayName}";
            foreach (var (id, row) in rows)
                row.Root.EnableInClassList("skill-row--active", action != null && action.Skill.Id == id);
            RefreshCards();
        }

        private void OnInventoryChanged(string itemId, long count)
        {
            foreach (var (action, card) in cards)
                if (action.Item != null && action.Item.Id == itemId)
                    card.Owned.text = $"Owned: {count:N0}";
            RefreshBankRow();
        }

        // Refresh -----------------------------------------------------------------------------

        private void OnXpChanged(string skillId, int oldLevel, int newLevel)
        {
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (selected != null && selected.Id == skillId)
            {
                RefreshDetail();
                if (oldLevel != newLevel) RefreshCards();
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
            detailLevel.text = $"Level {level} / {XpTable.MaxLevel}";
            detailBarFill.style.width = Length.Percent(XpTable.ProgressInLevel(xp) * 100f);
            detailXp.text = $"{xp:N0} XP";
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
