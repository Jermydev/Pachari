using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// What the class hits with, and the choice of it: a knight reads the kind of the weapon, a ranger has three buttons for the arrow points and a mage one with the
    /// element of now, which opens the wheel of all six (<see cref="ElementWheel"/>). On a phone the six are buttons. It stands under the gear, on the page of the tower
    /// and where a group gets ready.
    /// </summary>
    internal sealed class DamageTypePicker : VisualElement
    {
        public const string PointsHelp = "Every arrow and bolt can have them. Changing costs nothing.";

        private readonly Label line, note;
        private readonly VisualElement points = new(), elements = new();
        private readonly List<Button> pointButtons = new(), elementButtons = new();
        private readonly Action chosen;
        private readonly Button element;
        private readonly Image elementSign = new() { scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly Label elementName = new() { pickingMode = PickingMode.Ignore }, elementRunes = new() { pickingMode = PickingMode.Ignore }, nextName = new() { pickingMode = PickingMode.Ignore }, nextWhen = new(DamageWords.Next) { pickingMode = PickingMode.Ignore };
        private readonly Image nextSign = new() { scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly VisualElement nextLine = new() { pickingMode = PickingMode.Ignore };
        private readonly Label switchLine = new() { name = "damage-type-switch", pickingMode = PickingMode.Ignore };
        private string[] switches = Array.Empty<string>(); // what waits, in the longest words first
        private CombatDamageType? waited; // what waited for the next enemy when it was drawn last
        private readonly ElementWheel wheel;
        private CombatManager combat;

        /// <summary>The enemy on the page now, whose rings the wheel shows, or null.</summary>
        public Func<WeakSpot> Foe;
        /// <summary>What was chosen in a fight counts from now on: told with the part that changed.</summary>
        public Action<VisualElement> Settled;

        /// <param name="chosen">The page to draw again after a click, where the fight does not do it.</param>
        public DamageTypePicker(Action chosen = null)
        {
            this.chosen = chosen;
            name = "damage-type";
            AddToClassList("damage-type");
            var head = new VisualElement();
            head.Add(line = new Label { name = "damage-type-line" });
            line.AddToClassList("damage-type__line");
            head.Add(switchLine);
            switchLine.AddToClassList("damage-type__switch");
            switchLine.RegisterCallback<GeometryChangedEvent>(_ => ShowSwitch());
            Add(head);
            points.AddToClassList("damage-type__points");
            foreach (var type in new[] { CombatDamageType.Piercing, CombatDamageType.Slashing, CombatDamageType.Blunt })
                MakeButton(points, pointButtons, type, "arrow-points-", PointText(type, false));
            Add(points);
            elements.AddToClassList("damage-type__elements");
            foreach (var type in DamageTypes.Elements) MakeButton(elements, elementButtons, type, "element-", DamageWords.Name(type)).style.color = DamageColours.ForWords(type);
            for (int i = 1; i < elementButtons.Count; i += 3) elementButtons[i].AddToClassList("damage-type__middle");
            Add(elements);
            Add(element = new Button(ToggleWheel) { name = "element-now", tooltip = AmmoWords.ElementHelp });
            element.AddToClassList("button");
            element.AddToClassList("element-now");
            elementSign.AddToClassList("element-now__sign");
            elementName.AddToClassList("element-now__name");
            elementRunes.AddToClassList("element-now__runes");
            nextLine.AddToClassList("element-now__next");
            nextSign.AddToClassList("element-now__next-sign");
            nextName.AddToClassList("element-now__next-name");
            var switchTo = new Label("Switching to") { pickingMode = PickingMode.Ignore };
            foreach (var word in new[] { switchTo, nextWhen }) word.AddToClassList("element-now__next-word");
            foreach (var part in new VisualElement[] { switchTo, nextSign, nextName, nextWhen }) nextLine.Add(part);
            var now = new VisualElement { pickingMode = PickingMode.Ignore };
            now.AddToClassList("element-now__now");
            now.Add(elementName);
            now.Add(elementRunes);
            element.Add(elementSign);
            element.Add(now);
            element.Add(nextLine);
            wheel = new ElementWheel(element, chosen);
            Add(note = new Label { name = "damage-type-note" });
            note.AddToClassList("damage-type__note");
        }

        /// <summary>For a mage on the computer: opens the wheel of the six elements at the button, or closes it.</summary>
        public void ToggleWheel()
        {
            if (wheel.IsOpen) wheel.Close();
            else if (combat != null && element.style.display != DisplayStyle.None) wheel.Open(combat, Foe?.Invoke());
        }

        private void ShowElement()
        {
            var now = combat.Element;
            long held = combat.RunesHeld(now);
            elementSign.image = Signs.Of(now);
            elementName.text = DamageWords.Name(now);
            elementName.style.color = DamageColours.ForWords(now);
            elementRunes.text = held > 0 ? $"{BankView.ShortCount(held)} {(held == 1 ? "rune" : "runes")}" : $"No {AmmoWords.Runes(now)}";
            element.EnableInClassList("element-now--none", held == 0);
            var next = combat.NextType("magic");
            if (next is not { } then) return;
            nextSign.image = Signs.Of(then);
            nextName.text = DamageWords.Name(then);
            nextName.style.color = DamageColours.ForWords(then);
        }

        // In the place of the heading, so that nothing moves: the longest sentence that has room there. Without any the heading stays, and the slot shows what waits.
        private void ShowSwitch()
        {
            float room = switchLine.contentRect.width;
            switchLine.text = switches.FirstOrDefault(s => !(room > 0f) || switchLine.MeasureTextSize(s, 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x <= room) ?? "";
            line.visible = switchLine.text.Length == 0;
            bool onButton = combat?.NextType("magic") != null && !(combat.WaitsForTheEnd && !line.visible);
            SetDisplay(nextLine, onButton);
            SetDisplay(nextWhen, onButton && !combat.WaitsForTheEnd);
            element.EnableInClassList("element-now--waits", onButton);
            // Where a group gets ready there is no room for a sentence: then the button of the points itself says "next".
            var next = line.visible ? combat?.NextType("ranged") : null;
            foreach (var button in pointButtons)
                if (PointText((CombatDamageType)button.userData, next.Equals(button.userData)) is var text && button.text != text) button.text = text;
        }

        // "Blunt tips" says both already.
        private static string PointText(CombatDamageType type, bool waits) => waits ? $"{DamageWords.Points(type).Split(' ')[0]}\n{DamageWords.Next}"
            : type == CombatDamageType.Blunt ? DamageWords.Points(type).Replace(' ', '\n') : $"{DamageWords.Points(type)}\n{DamageWords.Of(type)}";

        private bool IsOnPhone
        {
            get
            {
                for (VisualElement e = this; e != null; e = e.parent) if (e.ClassListContains("phone")) return true;
                return false;
            }
        }

        // The element, and how many runes of it there are, or the level that opens it.
        private void ShowRunes(Button button, CombatDamageType type)
        {
            long held = combat.RunesHeld(type);
            string text = $"{DamageWords.Name(type)}\n<size=85%>{(combat.NextType("magic") == type ? DamageWords.Next : held > 0 ? BankView.ShortCount(held) : combat.IsOpen(type) ? "none" : $"level {combat.OpensAt(type)}")}</size>";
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
            bool isMage = style == "magic", isArcher = style == "ranged";
            var now = combat.DamageTypeOf(style);
            var next = combat.NextType(style);
            line.text = isArcher ? "Arrow points" : isMage ? "Element" : $"Type of damage: {DamageWords.Name(now)}";
            line.tooltip = isArcher ? PointsHelp : isMage ? AmmoWords.ElementHelp : "It comes from the weapon you hold.";
            switches = combat.SwitchTexts(style).ToArray();
            ShowSwitch();
            SetDisplay(points, isArcher);
            bool phone = isMage && IsOnPhone;
            SetDisplay(elements, phone);
            SetDisplay(element, isMage && !phone);
            if (isMage) ShowElement();
            if (!isMage || phone) wheel.Close(); else if (wheel.IsOpen) wheel.Show(combat, Foe?.Invoke());
            foreach (var button in isMage ? elementButtons : pointButtons)
            {
                var type = (CombatDamageType)button.userData;
                button.EnableInClassList("damage-type__chosen", type == (isMage ? combat.Element : combat.ArrowPoints));
                button.EnableInClassList("damage-type__next", type == next);
                bool isOpen = combat.IsOpen(type);
                button.SetEnabled(isOpen);
                button.tooltip = !isOpen ? AmmoWords.OpensAt(type, combat.OpensAt(type)) : isMage ? combat.NeededFor(style, type).Length > 0 ? $"{AmmoWords.NoRunes(type)} {AmmoWords.ElementHelp}" : AmmoWords.ElementHelp : PointsHelp;
                if (isMage) ShowRunes(button, type);
            }
            if (waited != null && next == null && waited == (isMage ? combat.Element : combat.ArrowPoints))
                Settled?.Invoke(isMage && !phone ? elementSign : (isMage ? elementButtons : pointButtons).Find(b => waited.Equals(b.userData)));
            waited = next;
            note.text = isMage ? $"{combat.BareText(style)}." : $"{combat.BareText(style)}, whatever you choose here.";
            SetDisplay(note, isArcher ? now != combat.ArrowPoints : combat.IsBare(style));
        }
    }
}
