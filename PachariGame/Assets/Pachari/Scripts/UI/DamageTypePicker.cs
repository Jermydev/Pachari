using System;
using System.Collections.Generic;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// What the class hits with, and the choice of it: a knight reads the kind of the weapon, a ranger has three buttons for the arrow points and a mage six
    /// for the elements. It stands under the gear, on the page of the tower and where a group gets ready.
    /// </summary>
    internal sealed class DamageTypePicker : VisualElement
    {
        public const string PointsHelp = "Every arrow and bolt can have them. Changing costs nothing.";

        private readonly Label line, note;
        private readonly VisualElement points = new(), elements = new();
        private readonly List<Button> pointButtons = new(), elementButtons = new();
        private readonly Action chosen;
        private CombatManager combat;

        /// <param name="chosen">The page to draw again after a click, where the fight does not do it.</param>
        public DamageTypePicker(Action chosen = null)
        {
            this.chosen = chosen;
            name = "damage-type";
            AddToClassList("damage-type");
            Add(line = new Label { name = "damage-type-line" });
            line.AddToClassList("damage-type__line");
            points.AddToClassList("damage-type__points");
            // "Blunt tips" says both already.
            foreach (var type in new[] { CombatDamageType.Piercing, CombatDamageType.Slashing, CombatDamageType.Blunt })
                MakeButton(points, pointButtons, type, "arrow-points-", type == CombatDamageType.Blunt ? DamageWords.Points(type).Replace(' ', '\n') : $"{DamageWords.Points(type)}\n{DamageWords.Of(type)}");
            Add(points);
            elements.AddToClassList("damage-type__elements");
            foreach (var type in DamageTypes.Elements) MakeButton(elements, elementButtons, type, "element-", DamageWords.Name(type)).style.color = DamageColours.ForWords(type);
            for (int i = 1; i < elementButtons.Count; i += 3) elementButtons[i].AddToClassList("damage-type__middle");
            Add(elements);
            Add(note = new Label { name = "damage-type-note" });
            note.AddToClassList("damage-type__note");
        }

        // The element, and how many runes of it there are, or the level that opens it.
        private void ShowRunes(Button button, CombatDamageType type)
        {
            long held = combat.RunesHeld(type);
            string text = $"{DamageWords.Name(type)}\n<size=85%>{(held > 0 ? BankView.ShortCount(held) : combat.IsOpen(type) ? "none" : $"level {combat.OpensAt(type)}")}</size>";
            if (button.text != text) button.text = text;
            button.EnableInClassList("damage-type__none", held == 0);
        }

        private Button MakeButton(VisualElement row, List<Button> buttons, CombatDamageType type, string name, string text)
        {
            var button = new Button(() => { combat?.ChooseType(type); chosen?.Invoke(); }) { name = name + DamageWords.Of(type), text = text, userData = type };
            button.AddToClassList("button");
            Signs.PutOn(button, buttons == pointButtons ? Signs.Points(type) : Signs.Of(type));
            row.Add(button);
            buttons.Add(button);
            return button;
        }

        public void Refresh(CombatManager combat, string style)
        {
            this.combat = combat;
            bool isMage = style == "magic", isArcher = style == "ranged", isFixed = combat.IsTypeFixed(style);
            var now = combat.DamageTypeOf(style);
            line.text = isArcher ? "Arrow points" : isMage ? "Element" : $"Type of damage: {DamageWords.Name(now)}";
            line.tooltip = isArcher ? PointsHelp : isMage ? AmmoWords.ElementHelp : "It comes from the weapon you hold.";
            SetDisplay(points, isArcher);
            SetDisplay(elements, isMage);
            foreach (var button in isMage ? elementButtons : pointButtons)
            {
                var type = (CombatDamageType)button.userData;
                button.EnableInClassList("damage-type__chosen", type == (isMage ? combat.Element : combat.ArrowPoints));
                bool isOpen = combat.IsOpen(type);
                button.SetEnabled(!isFixed && isOpen);
                button.tooltip = !isOpen ? AmmoWords.OpensAt(type, combat.OpensAt(type)) : isFixed ? combat.TypeStaysText(style) : isMage ? combat.NeededFor(style, type).Length > 0 ? $"{AmmoWords.NoRunes(type)} {AmmoWords.ElementHelp}" : AmmoWords.ElementHelp : PointsHelp;
                if (isMage) ShowRunes(button, type);
            }
            note.text = isMage ? $"{combat.BareText(style)}." : $"{combat.BareText(style)}, whatever you choose here.";
            SetDisplay(note, isArcher ? now != combat.ArrowPoints : combat.IsBare(style));
        }
    }
}
