using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Combat: one button in the top bar and one page. On top of it the three classes, Knight, Ranger and Mage, and Defense beside them,
    /// which is a level and no class. Each class is the skill it always was, so whatever opened a fighting skill opens that class here.
    /// A phone has no button: there the four stay in the menu of the skills.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement combatRow;
        private Label combatRowCount;
        private VisualElement combatMates;
        private string lastClass; // the class looked at last; null until a page of one was open

        private VisualElement CreateCombatRow()
        {
            combatRow = CreateNavRow("X", "badge--combat", "Combat", database.Get("melee")?.Icon, out combatRowCount);
            combatRow.AddToClassList("nav-half");
            combatRow.name = "nav-combat";
            combatRow.RegisterCallback<ClickEvent>(_ => ShowCombatPage());
            LoadWhenPointedAt(combatRow, () => database.Get(ClassNow) ?? database.Get("melee"));
            combatRow.Add(combatMates = Still(Div("nav-combat__mates")));
            RefreshCombatMates();
            MarkCombatSurge();
            return combatRow;
        }

        /// <summary>P1 to P4 of everybody who fights, on the Combat button; the class of each is on its button on the page.</summary>
        private void RefreshCombatMates()
        {
            if (combatMates != null) FillCampTags(combatMates, IsCombatSkill);
        }

        /// <summary>The Combat page as the player left it: in the class of the fight that runs, else the one looked at last, else the one fought with last.</summary>
        private void ShowCombatPage()
        {
            string looked = lastClass;
            Select(database.Get(ClassNow) ?? database.Get("melee"));
            if (phoneLayout || !IsBeforeFirstFight) return;
            lastClass = looked; // the page behind the three cards is no choice of the player
            ShowClassPage(true);
        }

        private string ClassNow => combat?.CurrentEnemy != null ? combat.ActiveSkillId : lastClass ?? combat?.LastFight.style ?? currentSession.CampStyle;

        /// <summary>The three classes and Defense on top of the page. They take the place of the four rows in the list of skills, with every sign those had.</summary>
        private void BuildClassStrip()
        {
            if (combatPanel?.ClassStrip is not { } strip) return;
            strip.Clear();
            foreach (var skill in database.Skills)
                if (skill != null && RaidFighter.Styles.Contains(skill.Id)) strip.Add(CreateClassButton(skill));
            if (database.Get("defence") is { } defence) strip.Add(CreateClassButton(defence));
        }

        private Button CreateClassButton(SkillDefinition skill)
        {
            bool isClass = RaidFighter.Styles.Contains(skill.Id);
            var button = new Button(() =>
            {
                HideSkillHoverTooltip(skill);
                if (isClass) Select(skill); else OpenMasteryOf(skill);
            }) { name = "class-" + skill.Id };
            button.AddToClassList("class-button");
            button.EnableInClassList("class-button--defence", !isClass);
            button.RegisterCallback<PointerEnterEvent>(_ => ShowSkillHoverTooltip(skill, button));
            button.RegisterCallback<PointerLeaveEvent>(_ => LeaveSkillRow(skill));
            if (isClass) LoadWhenPointedAt(button, () => skill);

            var picture = new Image { image = isClass ? ClassPicture(skill.Id) : skill.Icon, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.AddToClassList("class-button__picture");
            if (isClass) picture.uv = ClassHead;
            button.Add(picture);
            var words = Still(Div("class-button__words"));
            var top = Still(Div("class-button__top"));
            var name = Still(Words(skill.DisplayName, "class-button__name"));
            var tags = Still(Div("skill-row__camp", "class-button__camp"));
            var level = Still(Words("", "class-button__level"));
            top.Add(name);
            top.Add(tags);
            top.Add(level);
            words.Add(top);
            var bar = Still(Div("bar", "class-button__bar"));
            var fill = Still(Div("bar__fill"));
            bar.Add(fill);
            words.Add(bar);
            button.Add(words);
            if (!isClass && combatPanel.HealthLine is { } health) button.Add(health);

            var percent = new Label(); // how far the next level is stands on the card under the mouse
            rows[skill.Id] = new SkillRow { Skill = skill, Root = button, Name = name, Level = level, BarFill = fill, Percent = percent, CampTags = tags };
            RefreshRow(skill);
            RefreshCampTags(rows[skill.Id]);
            return button;
        }

        /// <summary>Knight, Ranger, Mage and Defense in a row, for a window that tells about one of them; null for any other skill, and on a phone, where each has a page.</summary>
        private VisualElement ClassTabs(SkillDefinition now, System.Action<SkillDefinition> open)
        {
            if (phoneLayout || !IsCombatSkill(now.Id)) return null;
            var tabs = Div("raid-styles", "class-tabs");
            foreach (var skill in database.Skills)
            {
                if (skill == null || !IsCombatSkill(skill.Id)) continue;
                var tab = new Button(() => open(skill)) { text = skill.DisplayName, name = "class-tab-" + skill.Id };
                foreach (var look in new[] { "button", "raid-styles__button", "class-tab" }) tab.AddToClassList(look);
                tab.EnableInClassList("raid-styles__button--on", skill == now);
                tabs.Add(tab);
            }
            return tabs;
        }

        /// <summary>The figure of a class as it stands in a fight.</summary>
        private static Texture2D ClassPicture(string style) => Resources.Load<Texture2D>($"Pachari/Frontier/{style}_1");
        // Head and shoulders of it: the whole figure is too small to know on a button.
        private static readonly Rect ClassHead = new(.32f, .45f, .42f, .42f);

        // The button is pressed, not the things on it.
        private static T Still<T>(T element) where T : VisualElement { element.pickingMode = PickingMode.Ignore; return element; }

        /// <summary>Defense is no page: whatever leads to it shows the page of the class and lights up its box. False on a phone, where it has its row.</summary>
        private bool ShowDefence()
        {
            if (phoneLayout) return false;
            ShowCombatPage();
            debugSkill = database.Get("defence");
            RefreshDebugTools();
            if (rows.TryGetValue("defence", out var row)) LightUp(row.Root);
            return true;
        }

        private bool IsClassStripShown => combatPanel?.ClassStrip is { } strip && LivelyTouches.IsShown(strip);

        /// <summary>Where a fighting skill is on the screen now: its button on the page of Combat, from anywhere else the Combat button. On a phone its row in the list.</summary>
        private VisualElement PlaceOfClass(string skillId) =>
            IsClassPageShown && LivelyTouches.IsShown(classPage) ? classPage.Q("class-card-" + skillId)
            : !phoneLayout && !IsClassStripShown && combatRow != null ? combatRow : rows.TryGetValue(skillId, out var row) ? row.Root : null;

        // The gold border of a surge is on the button of the class, which is seen on its own page only. So the Combat button has a dot.
        private void MarkCombatSurge()
        {
            if (combatRowCount == null) return;
            bool on = surgeRowSkillId != null && IsCombatSkill(surgeRowSkillId);
            SetNavCount(combatRowCount, "", "Combat\nChoose a class and a fight" + (on ? $"\nSkill surge: {database.Get(surgeRowSkillId)?.DisplayName}" : ""));
            ShowNavDot(combatRowCount, on);
        }
    }
}
