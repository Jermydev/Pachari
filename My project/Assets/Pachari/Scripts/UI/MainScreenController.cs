using System.Collections.Generic;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Main screen: every skill grouped on the left with its level out of 99,
    /// and the selected skill's details and XP bar on the right.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainScreenController : MonoBehaviour
    {
        [SerializeField] private SkillDatabase database;

        private readonly PlayerSkills playerSkills = new();
        private readonly Dictionary<string, SkillRow> rows = new();
        private SkillDefinition selected;

        private Label totalLevel;
        private ScrollView skillList;
        private VisualElement detailBadge;
        private Label detailBadgeLetter, detailName, detailGroup, detailDescription, detailLevel, detailXp, detailNext;
        private VisualElement detailBarFill;

        public PlayerSkills PlayerSkills => playerSkills;

        private sealed class SkillRow
        {
            public VisualElement Root;
            public Label Level;
            public VisualElement BarFill;
        }

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            totalLevel = root.Q<Label>("total-level");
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

            SetUpDebugTools(root);
            BuildSkillList();
            playerSkills.XpChanged += OnXpChanged;

            if (database != null && database.Skills.Count > 0)
                Select(database.Skills[0]);
            RefreshTotal();
        }

        private void OnDisable()
        {
            playerSkills.XpChanged -= OnXpChanged;
        }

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

            row.Add(CreateBadge(skill, out _));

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

            var bar = new VisualElement();
            bar.AddToClassList("bar");
            var fill = new VisualElement();
            fill.AddToClassList("bar__fill");
            bar.Add(fill);

            text.Add(top);
            text.Add(bar);
            row.Add(text);

            row.RegisterCallback<ClickEvent>(_ => Select(skill));

            rows[skill.Id] = new SkillRow { Root = row, Level = level, BarFill = fill };
            RefreshRow(skill);
            return row;
        }

        private static VisualElement CreateBadge(SkillDefinition skill, out Label letter)
        {
            var badge = new VisualElement();
            badge.AddToClassList("badge");
            badge.AddToClassList(GroupClass(skill.Group));
            letter = new Label(Initial(skill));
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
        }

        private void OnXpChanged(string skillId, int oldLevel, int newLevel)
        {
            var skill = database.Get(skillId);
            if (skill != null) RefreshRow(skill);
            if (selected != null && selected.Id == skillId) RefreshDetail();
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
