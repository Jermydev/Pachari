using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>Saved gear sets: the buttons on the fighting pages (GearSetStrip) and the window to save, rename, replace and delete them.</summary>
    public partial class MainScreenController
    {
        private readonly List<GearSetStrip> gearStrips = new();
        private VisualElement gearWindow, gearWindowList;
        private Label gearWindowNote;
        private GearSet gearDeleteAsked;
        private bool gearRenaming;
        private bool IsGearWindowOpen => gearWindow != null;

        private void SetupGearSets(VisualElement root)
        {
            gearStrips.Clear();
            root.Query(className: "gear-sets").ToList().ForEach(old => old.RemoveFromHierarchy());
            // In the combat screen under the worn gear, and beside the ways into a dungeon.
            root.Q("combat-gear-more")?.Q("gear-sets-edit")?.RemoveFromHierarchy();
            if (root.Q("combat-equipment-slots") is { } slots)
            {
                slots.parent.Insert(slots.parent.IndexOf(slots) + 1, NewGearStrip());
                root.Q("combat-gear-more")?.Add(gearStrips[^1].Edit); // the sets are one click away, looking after them is behind "More"
            }
            raidView?.AddGearSets(() => NewGearStrip(() => currentSession?.Raids.Style));
            towerView?.AddGearSets(() => NewGearStrip(() => currentSession?.Tower.Style));
        }

        private VisualElement NewGearStrip(Func<string> fightStyle = null)
        {
            var strip = new GearSetStrip(set => WearGearSet(set, fightStyle != null), ShowGearSets, fightStyle);
            gearStrips.Add(strip);
            return strip.Root;
        }

        private void BindGearSets(GameSession session)
        {
            // The dungeon window is built by the combat panel, so its buttons are added once there is one.
            if (combatPanel?.DungeonExtras is { } extras && extras.Q(className: "gear-sets") == null) extras.Add(NewGearStrip());
            session.GearSets.Changed += OnGearSetsChanged;
            session.Equipment.Changed += OnGearWornChanged;
            RefreshGearSets();
        }

        private void UnbindGearSets()
        {
            CloseGearSets();
            CloseShortcuts();
            CloseLeaveQuestion();
            if (currentSession == null) return;
            currentSession.GearSets.Changed -= OnGearSetsChanged;
            currentSession.Equipment.Changed -= OnGearWornChanged;
        }

        private void OnGearWornChanged(string owner) { if (owner is "melee" or "ranged" or "magic" or "defence" or "combat") RefreshGearSets(); }
        private void OnGearSetsChanged() => RefreshGearSets();

        // Another style in a raid, dungeon or tower: another set is the one that is on.
        private void FollowGearStyle(ref string shown, string style)
        {
            if (shown == style) return;
            shown = style;
            RefreshGearSets();
        }

        private void RefreshGearSets()
        {
            foreach (var strip in gearStrips) strip.Refresh(currentSession?.GearSets);
            if (IsGearWindowOpen && !gearRenaming) DrawGearSets();
        }

        /// <summary>One click: everything in the set goes on. <paramref name="fight"/>: also fight in its style (raids, dungeons together, the tower).</summary>
        private void WearGearSet(GearSet set, bool fight)
        {
            if (currentSession == null || set == null) return;
            HideEquipmentTooltip();
            var report = currentSession.GearSets.Wear(set, fight);
            bool asks = fight && currentSession.Tower.IsRiskyChange(set.Style);
            bool classStays = fight && currentSession.Tower.IsFixed && currentSession.Tower.Style != set.Style;
            string text = classStays ? (report.Complete ? "" : report.Text + " ") + TowerView.ClassStays : fight && !asks && report.Complete && report.Changed == 0 ? $"You fight with {set.Name} now." : report.Text;
            if (gearWindowNote != null) gearWindowNote.text = text;
            else ShowNotice(text, listed: !report.Complete);
            if (fight)
            {
                // The set is on, but the fight goes on in the old style until the page has asked.
                if (currentSession.Tower.IsRiskyChange(set.Style)) towerView?.ChooseStyle(set.Style);
                raidView?.Refresh();
                towerView?.Refresh();
                return;
            }
            // The combat page shows one style's gear: go to the one just put on.
            if (IsGearWindowOpen || selected == null || !IsCombatSkill(selected.Id) || selected.Id == set.Style || (selected.Id == "defence" && set.Style == "melee")) return;
            bool choosingDungeon = combatPanel != null && combatPanel.IsChoosingDungeon;
            Select(database.Get(set.Style));
            if (choosingDungeon) combatPanel.ShowDungeons();
        }

        private void CloseGearSets()
        {
            gearWindow?.RemoveFromHierarchy();
            gearWindow = gearWindowList = null;
            gearWindowNote = null;
            gearDeleteAsked = null;
        }

        private void ShowGearSets()
        {
            CloseGearSets();
            if (uiRoot == null || currentSession == null) return;
            var shade = gearWindow = RecordElement(uiRoot, new VisualElement { name = "gear-sets-window", focusable = true }, "shade");
            shade.RegisterCallback<ClickEvent>(e => { if (e.target == shade) CloseGearSets(); });
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("gear-window");
            var header = RecordElement(panel, new VisualElement(), "header");
            RecordLabel(header, "Gear sets", "title");
            RecordButton(header, "Close", CloseGearSets).name = "gear-sets-close";
            gearWindowNote = RecordLabel(panel, "Save the gear you wear for a class, with rings, charm, potion, a shield for the Knight and ammo for the Ranger. Put it on again with one click.", "note");
            gearWindowNote.AddToClassList("gear-window__note");
            gearWindowList = RecordElement(panel, new ScrollView(ScrollViewMode.Vertical), "list");
            DrawGearSets();
            shade.Focus();
        }

        private void DrawGearSets()
        {
            var sets = currentSession?.GearSets;
            if (sets == null || gearWindowList == null) return;
            HideEquipmentTooltip();
            gearWindowList.Clear();
            foreach (var set in sets.All) gearWindowList.Add(GearSetRow(sets, set));
            if (sets.IsFull)
            {
                RecordLabel(gearWindowList, $"You have {GearSets.MostSets} sets. That is the most you can keep.", "empty");
                return;
            }
            RecordLabel(gearWindowList, $"Save what you wear now as set {sets.All.Count + 1} of {GearSets.MostSets}", "section");
            var row = RecordElement(gearWindowList, new VisualElement(), "row");
            row.AddToClassList("gear-window__save");
            foreach (string style in RaidFighter.Styles)
            {
                string chosen = style;
                RecordButton(row, $"{CombatManager.StyleName(style)} gear", () =>
                {
                    var saved = currentSession.GearSets.SaveNew(chosen);
                    if (gearWindowNote != null)
                        gearWindowNote.text = saved != null ? $"Saved as {saved.Name}. You can type another name." : $"You wear nothing as a {CombatManager.StyleName(chosen)} yet.";
                }).name = "gear-save-" + style;
            }
        }

        private VisualElement GearSetRow(GearSets sets, GearSet set)
        {
            var row = new VisualElement();
            row.AddToClassList("records-row");
            row.AddToClassList("gear-window__row");
            var top = new VisualElement();
            top.AddToClassList("gear-window__line");
            // On a computer the class stands at the left, its name and its things in the middle, and at the right what one can do with them.
            VisualElement middle = row, side = top;
            if (!phoneLayout)
            {
                var figure = new Image { image = ClassPicture(set.Style), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                figure.AddToClassList("gear-window__figure");
                row.Add(figure);
                row.Add(middle = Div("gear-window__middle"));
                row.Add(side = Div("gear-window__side"));
            }
            middle.Add(top);
            var name = new TextField { value = set.Name, maxLength = GearSets.LongestName, tooltip = "Click to type another name" };
            name.AddToClassList("gear-window__name");
            name.RegisterCallback<FocusOutEvent>(_ =>
            {
                gearRenaming = true; // the rows stay: the click that left the box may be on one of their buttons
                sets.Rename(set, name.value);
                gearRenaming = false;
                name.SetValueWithoutNotify(set.Name);
            });
            name.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { e.StopPropagation(); gearWindow?.Focus(); } }, TrickleDown.TrickleDown);
            top.Add(name);
            RecordLabel(top, CombatManager.StyleName(set.Style), "note").AddToClassList("gear-window__style");
            bool worn = sets.IsWorn(set);
            var wear = RecordButton(side, worn ? phoneLayout ? "Worn" : "Worn now" : "Wear", () => WearGearSet(set, false));
            wear.SetEnabled(!worn);
            wear.EnableInClassList("gear-window__worn", worn);
            var words = phoneLayout ? side : Div("gear-window__words");
            if (!phoneLayout) side.Add(words);
            var replace = RecordButton(words, "Replace", () =>
            {
                bool done = sets.Overwrite(set);
                if (gearWindowNote != null) gearWindowNote.text = done ? $"{set.Name} now holds what you wear." : $"You wear nothing as a {CombatManager.StyleName(set.Style)}.";
            });
            replace.tooltip = "Put what you wear now in this set instead";
            replace.SetEnabled(!worn);
            bool asked = gearDeleteAsked == set;
            replace.AddToClassList("word-button");
            var delete = RecordButton(words, asked ? "Click again to delete" : "Delete", () =>
            {
                if (gearDeleteAsked == set) { gearDeleteAsked = null; sets.Delete(set); return; }
                gearDeleteAsked = set;
                DrawGearSets();
            });
            delete.AddToClassList("word-button");
            delete.EnableInClassList("records-selected", asked);

            var icons = new VisualElement();
            icons.AddToClassList("gear-window__line");
            icons.AddToClassList("gear-window__things");
            middle.Add(icons);
            foreach (var piece in set.Pieces)
            {
                var item = database.FindItem(piece.itemId);
                if (item == null) continue;
                var icon = new Image { image = item.Icon, scaleMode = ScaleMode.ScaleToFit };
                GearPicture.ShowSmall(icon, item.Icon);
                icon.AddToClassList("gear-window__icon");
                bool have = inventory.Count(item.Id) > 0 || equipment.GetItemId(piece.skillId, piece.slot) == item.Id;
                icon.EnableInClassList("gear-window__icon--gone", !have);
                RegisterItemTooltip(icon, item);
                icons.Add(icon);
            }
            return row;
        }
    }
}
