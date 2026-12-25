using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>The tabs above the cards of Hunting and Herbalism (GatherAreas), with a dot on the one where work runs or something new can be done.</summary>
    public partial class MainScreenController
    {
        private string areaShown; // null: the page chooses, which it does whenever it is opened
        private readonly Dictionary<string, string> lastArea = new(StringComparer.Ordinal); // skill id -> the tab looked at last
        private readonly HashSet<string> newAreas = new(StringComparer.Ordinal); // tabs with something a new level opened, until one looks
        private readonly Dictionary<string, VisualElement> areaDots = new(StringComparer.Ordinal);

        private static string AreaKey(string skillId, string area) => $"{skillId}/{area}";

        private void ForgetAreas()
        {
            areaShown = null;
            lastArea.Clear();
            newAreas.Clear();
        }

        // What a link or the search asked for comes first, then what runs, then the tab looked at last, then the one with the best the player can do.
        private string ShownArea()
        {
            var areas = GatherAreas.Of(selected.Id);
            if (areas.Count == 0) return null;
            if (areaShown == null || !areas.Contains(areaShown))
            {
                var goal = openedCard?.Skill == selected ? openedCard : runner?.Current?.Skill == selected ? runner.Current : null;
                if (goal != null) areaShown = GatherAreas.AreaOf(database, goal);
                else if (!lastArea.TryGetValue(selected.Id, out areaShown))
                    areaShown = selected.Actions.Where(a => a != null && a.IsUnlocked(playerSkills)).OrderByDescending(a => a.RequiredLevel).FirstOrDefault() is { } best
                        ? GatherAreas.AreaOf(database, best) : areas[0];
            }
            lastArea[selected.Id] = areaShown;
            newAreas.Remove(AreaKey(selected.Id, areaShown));
            return areaShown;
        }

        /// <summary>Draws the tabs and says which one is open, or null for a skill without them.</summary>
        private string BuildAreaTabs()
        {
            areaDots.Clear();
            string shown = ShownArea();
            if (shown == null || actionTabs == null) return shown;
            actionTabs.Clear();
            actionTabs.style.display = DisplayStyle.Flex;
            int level = playerSkills.GetLevel(selected.Id);
            foreach (string area in GatherAreas.Of(selected.Id))
            {
                int begins = selected.Actions.Where(a => a != null && GatherAreas.AreaOf(database, a) == area).Select(a => a.RequiredLevel).DefaultIfEmpty(0).Min();
                var tab = new Button(() => OpenArea(area)) { text = begins > level ? $"{area}  ·  Lv {begins}" : area };
                tab.AddToClassList("shop-category");
                tab.AddToClassList("area-tab");
                tab.EnableInClassList("shop-category--selected", area == shown);
                if (PictureOfArea(area) is { } picture)
                {
                    var image = new Image { image = picture, scaleMode = selected.Id == "hunting" ? ScaleMode.ScaleAndCrop : ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    image.AddToClassList("area-tab__picture");
                    image.EnableInClassList("area-tab__picture--place", selected.Id == "hunting");
                    tab.AddToClassList("area-tab--picture");
                    tab.Add(image);
                }
                var dot = Div("area-tab__dot");
                dot.pickingMode = PickingMode.Ignore;
                tab.Add(dot);
                areaDots[area] = dot;
                actionTabs.Add(tab);
            }
            RefreshAreaDots();
            return shown;
        }

        // A bottle and a spool say what the plants become. An area of the hunt shows its place, never one of its animals.
        private Texture2D PictureOfArea(string area) => area switch
        {
            GatherAreas.PotionPlants => ItemImage(database.FindItem("minor_health_potion")),
            GatherAreas.ThreadPlants => ItemImage(database.FindItem("cotton_thread")),
            _ => Resources.Load<Texture2D>("Pachari/Frontier/" + LandscapeOf(area))
        };

        private void OpenArea(string area)
        {
            openedCard = null;
            areaShown = area;
            int place = GatherAreas.Of(selected.Id).ToList().IndexOf(area);
            BuildActionCards();
            PlaceBestXp();
            // The tabs were drawn anew: the keyboard and the controller stay on the one that was pressed.
            if (place < 0 || place >= actionTabs.childCount) return;
            actionTabs[place].Focus();
            if (pad?.Active == true) pad.Go(actionTabs[place]);
        }

        private void RefreshAreaDots()
        {
            if (areaDots.Count == 0 || selected == null) return;
            string runs = runner?.Current?.Skill == selected ? GatherAreas.AreaOf(database, runner.Current) : null;
            foreach (var (area, dot) in areaDots)
            {
                bool isNew = area != runs && newAreas.Contains(AreaKey(selected.Id, area));
                ElementDisplay.SetDisplay(dot, area == runs || isNew);
                dot.EnableInClassList("area-tab__dot--new", isNew);
                dot.parent.tooltip = $"{GatherAreas.About(area)} {(area == runs ? "Your work runs here." : isNew ? "Something new here." : "")}".Trim();
            }
        }

        // A new level opened something: its tab says so until the player looks at it.
        private void MarkNewAreas(SkillDefinition skill, int oldLevel, int newLevel)
        {
            if (skill == null || GatherAreas.Of(skill.Id).Count == 0) return;
            foreach (var action in skill.Actions)
                if (action != null && action.RequiredLevel > oldLevel && action.RequiredLevel <= newLevel) newAreas.Add(AreaKey(skill.Id, GatherAreas.AreaOf(database, action)));
        }
    }
}
