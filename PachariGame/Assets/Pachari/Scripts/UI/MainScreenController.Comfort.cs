using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Comfort and screen fixes: the skill list that squeezes itself to fit, and the Library page's
    /// "Crafted from this" and "Produced by" lines as buttons.
    /// </summary>
    public partial class MainScreenController
    {
        private bool skillListTightChecking;
        private Label forecastWillLast;
        private SkillAction willLastAction;
        private string willLastText;
        private float willLastAt;

        private void SetupComfort(VisualElement root)
        {
            forecastWillLast = root.Q<Label>("forecast-will-last");
            SetupGuide(root);
            SetupSmallWindow(root);
            if (skillList == null) return;
            // Each time the list changes size, go back to the roomy look and measure again.
            skillList.UnregisterCallback<GeometryChangedEvent>(OnSkillListGeometry);
            skillList.RegisterCallback<GeometryChangedEvent>(OnSkillListGeometry);
        }

        private void OnSkillListGeometry(GeometryChangedEvent _) => CheckSkillListFit();

        private void CheckSkillListFit()
        {
            if (skillListTightChecking || skillList == null) return;
            skillListTightChecking = true;
            skillList.RemoveFromClassList("skill-list--tight");
            skillList.RemoveFromClassList("skill-list--tighter");
            skillList.schedule.Execute(() => TightenSkillList(0)).StartingIn(30);
        }

        // Roomy, then a little tighter, then tighter still, until the rows fit or there is nothing left to squeeze.
        private void TightenSkillList(int step)
        {
            bool overflows = skillList.contentContainer.layout.height > skillList.contentViewport.layout.height + 1f
                && !skillList.ClassListContains("skill-list--collapsed");
            if (!overflows || step >= 2) { skillListTightChecking = false; return; }
            skillList.AddToClassList(step == 0 ? "skill-list--tight" : "skill-list--tighter");
            skillList.schedule.Execute(() => TightenSkillList(step + 1)).StartingIn(30);
        }


        // Will last: under the running action in the bottom bar.
        private void RefreshWillLast()
        {
            if (forecastWillLast == null) return;
            var running = runner?.Current;
            string text = !phoneLayout && running != null && selected != null && running.Skill?.Id == selected.Id
                ? WillLast.Line(runner, running) : null;
            forecastWillLast.text = text ?? "";
            SetDisplay(forecastWillLast, text != null);
            if (forecastWillLast.parent != null) SetDisplay(forecastWillLast.parent, !phoneLayout);
            var time = running != null ? WillLast.Time(runner, running, out _) : null;
            forecastWillLast.EnableInClassList("skill-forecast__last--low", time != null && time.Value.TotalMinutes < 10);
        }

        // Will last on the recipe page and the crafting panel. Worked out at most twice a second.
        private string WillLastLine(SkillAction action)
        {
            if (action == null) return null;
            if (action != willLastAction || Time.unscaledTime >= willLastAt)
            {
                willLastAction = action;
                willLastText = WillLast.Line(runner, action);
                willLastAt = Time.unscaledTime + 0.5f;
            }
            return willLastText;
        }

        // Library page: the skills that make an item and the things made from it, as buttons.
        private void AddLibraryLinkSections(VisualElement page, ItemDefinition item, Action<ItemDefinition> read, Action closeLibrary)
        {
            if (database == null) return;
            var makers = LibraryProducers(item);
            if (makers.Count > 0)
            {
                AddLibraryHeading(page, "Produced by skills");
                var row = NewChipRow(page);
                foreach (var skill in makers)
                {
                    var target = skill;
                    var chip = new Button(() => { closeLibrary(); Select(target); }) { text = skill.DisplayName, tooltip = "Open this skill" };
                    chip.AddToClassList("archives-chip");
                    row.Add(chip);
                }
            }
            var results = LibraryCraftedFrom(item);
            if (results.Count > 0)
            {
                AddLibraryHeading(page, "Crafted from this");
                var row = NewChipRow(page);
                foreach (var result in results)
                {
                    var target = result;
                    var chip = new Button(() => read(target)) { text = result.DisplayName, tooltip = "Open this entry" };
                    chip.AddToClassList("archives-chip");
                    row.Add(chip);
                }
            }
        }

        private static void AddLibraryHeading(VisualElement page, string text)
        {
            var label = new Label(text);
            label.AddToClassList("archives-title");
            page.Add(label);
        }

        private static VisualElement NewChipRow(VisualElement page)
        {
            var box = new VisualElement();
            box.AddToClassList("archives-copy");
            var row = new VisualElement();
            row.AddToClassList("archives-chips");
            box.Add(row);
            page.Add(box);
            return row;
        }

        private List<SkillDefinition> LibraryProducers(ItemDefinition item)
        {
            var found = new List<SkillDefinition>();
            void Add(SkillDefinition skill) { if (skill != null && !found.Contains(skill)) found.Add(skill); }
            if (item.IsEquipment) Add(database.Get(item.EquipmentSkillId));
            foreach (var skill in database.Skills.Where(s => s != null))
            {
                if (skill.Actions.Any(a => a != null && (a.Item == item || a.Byproducts.Any(b => b.item == item)))
                    || skill.Crops.Any(c => c != null && (c.ProduceItem == item || c.SeedItem == item)))
                    Add(skill);
            }
            return found;
        }

        private List<ItemDefinition> LibraryCraftedFrom(ItemDefinition item)
        {
            var found = new List<ItemDefinition>();
            foreach (var skill in database.Skills.Where(s => s != null))
                foreach (var action in skill.Actions.Where(a => a != null && a.Ingredients.Any(i => i.Accepts(item))))
                {
                    if (action.Item != null && action.Item != item && !found.Contains(action.Item)) found.Add(action.Item);
                    foreach (var b in action.Byproducts.Where(b => b.item != null && b.item != item && !found.Contains(b.item))) found.Add(b.item);
                }
            return found.OrderBy(i => i.DisplayName).ToList();
        }
    }
}
