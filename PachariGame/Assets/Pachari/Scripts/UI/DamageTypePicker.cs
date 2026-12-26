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
    /// What the class hits with, and the choice of it: a knight reads the kind of the weapon, a ranger has three buttons for the arrow points and a mage one
    /// that opens the six elements. It stands under the gear and on the page of the tower.
    /// </summary>
    internal sealed class DamageTypePicker : VisualElement
    {
        public const string PointsHelp = "Every arrow and bolt can have them. Changing costs nothing.", ElementHelp = "All your spells use it. Changing costs nothing.",
            NoArrows = "Without arrows your bow pierces, whatever you choose here.";

        private readonly Label line, note;
        private readonly VisualElement points = new();
        private readonly List<Button> pointButtons = new();
        private readonly Button element;
        private CombatManager combat;

        public DamageTypePicker(Action elementWanted)
        {
            name = "damage-type";
            AddToClassList("damage-type");
            Add(line = new Label { name = "damage-type-line" });
            line.AddToClassList("damage-type__line");
            points.AddToClassList("damage-type__points");
            foreach (var type in new[] { CombatDamageType.Piercing, CombatDamageType.Slashing, CombatDamageType.Blunt })
            {
                var button = new Button(() => combat?.ChooseType(type)) { name = "arrow-points-" + DamageWords.Of(type), text = $"{DamageWords.Points(type)}\n{DamageWords.Of(type)}" };
                button.AddToClassList("button");
                button.userData = type;
                points.Add(button);
                pointButtons.Add(button);
            }
            Add(points);
            Add(note = new Label(NoArrows) { name = "damage-type-note" });
            note.AddToClassList("damage-type__note");
            Add(element = new Button(elementWanted) { name = "choose-element" });
            element.AddToClassList("button");
            element.AddToClassList("damage-type__element");
        }

        public void Refresh(CombatManager combat, string style)
        {
            this.combat = combat;
            bool isMage = style == "magic", isArcher = style == "ranged", isFixed = combat.IsTypeFixed(style);
            var now = combat.DamageTypeOf(style);
            line.text = isArcher ? "Arrow points" : $"Type of damage: {DamageWords.Name(now)}";
            line.tooltip = isArcher ? PointsHelp : "It comes from the weapon you hold.";
            SetDisplay(line, !isMage);
            SetDisplay(points, isArcher);
            foreach (var button in pointButtons)
            {
                button.EnableInClassList("damage-type__chosen", (CombatDamageType)button.userData == combat.ArrowPoints);
                button.SetEnabled(!isFixed);
                button.tooltip = isFixed ? combat.TypeStaysText(style) : PointsHelp;
            }
            SetDisplay(note, isArcher && now != combat.ArrowPoints);
            SetDisplay(element, isMage);
            element.text = $"Element: {DamageWords.Name(combat.Element)}";
            element.SetEnabled(!isFixed);
            element.tooltip = isFixed ? combat.TypeStaysText(style) : ElementHelp;
        }
    }
}
