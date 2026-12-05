using System.Collections.Generic;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Main screen: every skill grouped on the left with its level out of 99, and the selected
    /// skill's details, XP bar and actions (e.g. Mine stone, Mine coal) on the right.
    /// Clicking an unlocked action starts it; clicking it again stops it.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainScreenController : MonoBehaviour
    {
        [SerializeField] private SkillDatabase database;

        private readonly PlayerSkills playerSkills = new();
        private readonly Inventory inventory = new();
        private ActionRunner runner;

        private readonly Dictionary<string, SkillRow> rows = new();
        private readonly Dictionary<SkillAction, ActionCard> cards = new();
        private SkillDefinition selected;

        private Label totalLevel, statusText;
        private VisualElement statusBarFill;
        private ScrollView skillList;
        private VisualElement detailBadge;
        private Label detailBadgeLetter, detailName, detailGroup, detailDescription, detailLevel, detailXp, detailNext;
        private VisualElement detailBarFill;
        private VisualElement actionList;
        private Label actionsEmpty;

        public PlayerSkills PlayerSkills => playerSkills;
        public Inventory Inventory => inventory;
        public ActionRunner Runner => runner;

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

        private void Awake()
        {
            runner = new ActionRunner(playerSkills, inventory);
        }

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            totalLevel = root.Q<Label>("total-level");
            statusText = root.Q<Label>("status-text");
            statusBarFill = root.Q("status-bar-fill");
            skillList = root.Q<ScrollView>("skill-list");
            detailBadge = root.Q("detail-badge");
            detailBadgeLetter = root.Q<Label>("detail-badge-letter");
            detailName = root.Q<Label>("detail-name");
            detailGroup = root.Q<Label>("detail-group");
            detailDescription = root.Q<Label>("detail-description");
            detailLevel = root.Q<Label>("detail-level");
            detailXp = root.Q<Label>("detail-xp");
            detailNext = root.Q<Label>("detail-next");
            detailBarFill = root.Q("detail-bar-fill");
            actionList = root.Q("action-list");
            actionsEmpty = root.Q<Label>("actions-empty");

            SetUpDebugTools(root);
            BuildSkillList();
            playerSkills.XpChanged += OnXpChanged;
            inventory.Changed += OnInventoryChanged;
            runner.CurrentChanged += OnCurrentActionChanged;

            if (database != null && database.Skills.Count > 0)
                Select(database.Skills[0]);
            RefreshTotal();
            OnCurrentActionChanged(runner.Current);
        }

        private void OnDisable()
        {
            playerSkills.XpChanged -= OnXpChanged;
            inventory.Changed -= OnInventoryChanged;
            runner.CurrentChanged -= OnCurrentActionChanged;
        }

        private void Update()
        {
            runner.Tick(Time.deltaTime);

            float progress = runner.Progress * 100f;
            statusBarFill.style.width = Length.Percent(progress);
            if (runner.Current != null && cards.TryGetValue(runner.Current, out var card))
                card.BarFill.style.width = Length.Percent(progress);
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
            var letter = new Label(Initial(skill));
            letter.AddToClassList("badge__letter");
            badge.Add(letter);
            return badge;
        }

        private void Select(SkillDefinition skill)
        {
            if (selected != null && rows.TryGetValue(selected.Id, out var old))
                old.Root.RemoveFromClassList("skill-row--selected");
            selected = skill;
            if (rows.TryGetValue(skill.Id, out var row))
                row.Root.AddToClassList("skill-row--selected");

            foreach (SkillGroup g in System.Enum.GetValues(typeof(SkillGroup)))
                detailBadge.RemoveFromClassList(GroupClass(g));
            detailBadge.AddToClassList(GroupClass(skill.Group));
            detailBadgeLetter.text = Initial(skill);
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
            else runner.TryStart(action);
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
            if (!Debug.isDebugBuild)
            {
                tools.style.display = DisplayStyle.None;
                return;
            }
            root.Q<Button>("debug-add-small").clicked += () => AddToSelected(100);
            root.Q<Button>("debug-add-large").clicked += () => AddToSelected(10_000);
            root.Q<Button>("debug-max").clicked += () => AddToSelected(XpTable.MaxXp);
        }

        private void AddToSelected(long amount)
        {
            if (selected != null) playerSkills.AddXp(selected.Id, amount);
        }

        private static string GroupClass(SkillGroup group) => $"group--{group.ToString().ToLowerInvariant()}";

        private static string Initial(SkillDefinition skill) =>
            string.IsNullOrEmpty(skill.DisplayName) ? "?" : skill.DisplayName.Substring(0, 1);
    }
}
