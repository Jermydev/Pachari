using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Smithing, Woodworking and Runecarving make so many kinds of things that their tabs stand in groups: one row of tabs, and below it a small button for
    /// every kind of the open group. A tab with one kind has no such buttons. On the phone and with "Show everything" every kind is a tab.
    /// </summary>
    public partial class MainScreenController
    {
        /// <summary>The groups of a skill in their order, with the recipe categories of each.</summary>
        internal static readonly Dictionary<string, (string name, string[] kinds)[]> CraftingGroups = new(StringComparer.Ordinal)
        {
            ["smithing"] = new[]
            {
                ("Smelting", new[] { "Smelting", SkillAction.GlasswareCategory }),
                ("Ammunition", new[] { "Arrowheads", "Bolt Heads" }),
                ("Weapons", new[] { "Swords", "Greatswords", "Maces", "Shields" }), // the maces only once NewMaces is on
                ("Armor", new[] { "Armor" }),
                ("Jewelry", new[] { "Necklaces", "Rings" }),
                ("Tools", new[] { "Tools", "Work Gear", "Relics" }),
                ("Secret", new[] { "Secret" }),
            },
            ["woodworking"] = new[]
            {
                ("Bows", new[] { "Bows", "Crossbows" }),
                ("Ammunition", new[] { "Arrows", "Bolts" }),
                ("Spears", new[] { "Spears" }),
                ("Fishing", new[] { "Fishing" }),
                ("Town Parts", new[] { "Town Parts" }), // only once NewTrees is on
                ("Work Gear", new[] { "Work Gear" }),
                ("Secret", new[] { "Secret" }),
            },
            ["runecarving"] = new[]
            {
                ("Runes", new[] { "Fire Runes", "Water Runes", "Ice Runes", "Earth Runes", "Lightning Runes", "Wind Runes" }),
                ("Staffs and Wands", new[] { "Staves", "Wands" }),
                ("Work Gear", new[] { "Work Gear" }),
                ("Secret", new[] { "Secret" }),
            },
        };

        private const string TabChosen = "station-tab--selected";

        private sealed class TabGroup
        {
            public string Name;
            public Button Tab;
            public readonly List<(string kind, Button button, Action open)> Kinds = new();
        }

        private VisualElement stationKinds; // the small buttons below the tabs
        private readonly List<TabGroup> tabGroups = new();
        private readonly Dictionary<string, string> lastKind = new(StringComparer.Ordinal); // skill id and group -> the kind that was open last

        private bool HasTabGroups => !AllCardsLarge && selected != null && CraftingGroups.ContainsKey(selected.Id);

        private void ClearTabGroups()
        {
            tabGroups.Clear();
            stationKinds?.Clear();
            SetDisplay(stationKinds, false);
            stationTabs.EnableInClassList("station-tabs--grouped", HasTabGroups);
        }

        // Where a category stands in the row. One that no group names comes after all others.
        private int PlaceOfKind(string category)
        {
            if (!HasTabGroups) return 0;
            int place = CraftingGroups[selected.Id].SelectMany(g => g.kinds).ToList().IndexOf(category);
            return place < 0 ? int.MaxValue : place;
        }

        /// <summary>Puts the tab of a category in its place: in the row, or as a small button of its group.</summary>
        private void AddStationTab(string category, Button tab, Action open)
        {
            var (name, kinds) = HasTabGroups ? CraftingGroups[selected.Id].FirstOrDefault(g => g.kinds.Contains(category)) : default;
            if (kinds == null || kinds.Length < 2) { stationTabs.Add(tab); return; }

            var group = tabGroups.FirstOrDefault(g => g.Name == name);
            if (group == null)
            {
                group = new TabGroup { Name = name, Tab = StationTab(name, tab.Q<Image>()?.image as Texture2D) };
                group.Tab.tooltip = string.Join(", ", kinds.Select(KindName));
                var opened = group;
                group.Tab.clicked += () =>
                {
                    lastKind.TryGetValue(LastKindKey(opened), out string last);
                    (opened.Kinds.FirstOrDefault(k => k.kind == last).open ?? opened.Kinds[0].open)();
                };
                tabGroups.Add(group);
                stationTabs.Add(group.Tab);
            }
            tab.AddToClassList("station-kind");
            tab.Q<Label>(className: "station-tab__name").text = KindName(category);
            group.Kinds.Add((category, tab, open));
        }

        /// <summary>Marks the tab that is open, and shows the small buttons of its group.</summary>
        private void MarkStationTab(Button tab)
        {
            var group = tabGroups.FirstOrDefault(g => g.Kinds.Any(k => k.button == tab));
            foreach (var child in stationTabs.Children()) child.EnableInClassList(TabChosen, child == (group?.Tab ?? tab));
            SetDisplay(stationKinds, group != null);
            if (group == null || stationKinds == null) return;
            // The buttons only change with the group, so the one that was pressed keeps the keyboard and the controller.
            if (tab.parent != stationKinds)
            {
                stationKinds.Clear();
                foreach (var kind in group.Kinds) stationKinds.Add(kind.button);
            }
            foreach (var kind in group.Kinds)
            {
                kind.button.EnableInClassList(TabChosen, kind.button == tab);
                if (kind.button == tab) lastKind[LastKindKey(group)] = kind.kind;
            }
        }

        private string LastKindKey(TabGroup group) => $"{selected.Id}/{group.Name}";
        private static string KindName(string category) => category switch { "Smelting" => "Bars", "Staves" => "Staffs", _ => category };

        private static Button StationTab(string name, Texture2D art, string extraClass = null)
        {
            var button = new Button();
            button.AddToClassList("station-tab");
            if (extraClass != null) button.AddToClassList(extraClass);
            var icon = new Image { image = art, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            icon.AddToClassList("station-tab__art");
            button.Add(icon);
            var label = new Label(name) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("station-tab__name");
            button.Add(label);
            return button;
        }
    }
}
