using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine.UIElements;
using static Pachari.UI.CombatPanel;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// What one has to know about an enemy, on the computer: its element, what it is weak to and what it resists of the kinds this class can do, and below a line the
    /// numbers. The same in a fight and where one is chosen. For a mage a click on the element opens the wheel of all six (<see cref="ElementWheel"/>).
    /// </summary>
    internal sealed class EnemyPanel : VisualElement
    {
        private readonly Button element;
        private readonly Image sign = new() { scaleMode = UnityEngine.ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        private readonly Label elementName;
        private readonly VisualElement weak, resists;
        private readonly Label health, hits, chance, defense, dodges;
        private readonly Action<CombatDamageType> pick;
        private (CombatEnemyDefinition enemy, WeakSpot spot, string style, CombatDamageType mine, string needed) shown;

        /// <param name="wheel">Opens the wheel.</param>
        /// <param name="pick">To take the points or the element with a click, where a fight is chosen. In a fight they stay as they are.</param>
        public EnemyPanel(Action wheel, Action<CombatDamageType> pick = null)
        {
            this.pick = pick;
            AddToClassList("enemy-panel");
            var top = Box("enemy-panel__top");
            top.Add(element = new Button(wheel) { name = "enemy-element" });
            element.AddToClassList("enemy-panel__element");
            sign.AddToClassList("enemy-panel__sign");
            element.Add(sign);
            var words = Box("enemy-panel__words");
            words.Add(Text("Element", "enemy-panel__label"));
            words.Add(elementName = Text("", "enemy-panel__name"));
            element.Add(words);
            var lines = Box("enemy-panel__lines");
            (weak, resists) = (Line(lines, "Weak to"), Line(lines, "Resists"));
            top.Add(lines);
            Add(top);
            Add(Box("enemy-panel__rule"));
            var facts = Box("enemy-panel__facts");
            health = Fact(facts, "Health");
            health.parent.AddToClassList("enemy-panel__fact--health");
            hits = Fact(facts, "Hits you for");
            chance = Fact(facts, "Chance to hit you");
            defense = Fact(facts, "Defense");
            dodges = Fact(facts, "Dodges");
            Add(facts);
            foreach (var part in new[] { top, words, lines, facts }) part.pickingMode = PickingMode.Ignore;
        }

        private static VisualElement Line(VisualElement lines, string name)
        {
            var line = Box("enemy-panel__line");
            line.Add(Text(name, "enemy-panel__label"));
            var kinds = Box("enemy-panel__kinds");
            line.Add(kinds);
            lines.Add(line);
            return kinds;
        }

        private static Label Fact(VisualElement facts, string name)
        {
            var fact = Box("enemy-panel__fact");
            fact.Add(Text(name, "enemy-panel__label"));
            var value = Text("", "enemy-panel__value");
            fact.Add(value);
            facts.Add(fact);
            return value;
        }

        public void Show(CombatManager combat, CombatEnemyDefinition enemy, string style)
        {
            var spot = enemy.Spot;
            var kinds = DamageTypes.Of(style);
            var mine = combat.DamageTypeOf(style);
            string needed = pick == null ? "" : string.Join("|", kinds.Select(type => combat.NeededFor(style, type)));
            string with = DamageWords.Of(enemy.AttackType);
            hits.text = combat.IncomingDamageFrom(enemy, style).ToString("N0");
            hits.parent.tooltip = with.Length > 0 ? $"With {with}." : "";
            chance.text = $"{combat.ChanceToHitYou(style)}%";
            chance.parent.tooltip = style == "melee" ? "The rest you block." : style == "ranged" ? "The rest you dodge." : "";
            if ((enemy, spot, style, mine, needed).Equals(shown)) return;
            shown = (enemy, spot, style, mine, needed);
            SetDisplay(element, spot.Element.HasValue);
            bool opens = style == "magic"; // the others have no element to choose
            element.pickingMode = opens ? PickingMode.Position : PickingMode.Ignore;
            element.focusable = opens;
            element.tooltip = opens ? "Shows which element beats which." : "";
            if (spot.Element is { } own)
            {
                sign.image = Signs.Of(own);
                elementName.text = DamageWords.Name(own);
                elementName.style.color = DamageColours.ForWords(own);
            }
            Fill(weak, spot.Right.Where(kinds.Contains).ToList(), combat, style, mine);
            Fill(resists, spot.Wrong.Where(kinds.Contains).ToList(), combat, style, mine);
            weak.parent.tooltip = spot.Why;
            resists.parent.tooltip = spot.WhyWrong;
            health.text = enemy.MaximumHealth.ToString("N0");
            defense.text = (style == "magic" ? enemy.MagicWard : enemy.Armour).ToString("N0");
            defense.parent.tooltip = style == "magic" ? "Its magic ward, against spells." : "Its armor, against weapons.";
            dodges.text = $"{spot.Dodge}%";
            dodges.parent.tooltip = $"Your hit chance is {combat.HitChance(enemy, style)}%.\n{DamageWords.WhatKindsDo}";
            SetDisplay(dodges.parent, spot.CanBeMissed);
        }

        private void Fill(VisualElement line, IReadOnlyList<CombatDamageType> kinds, CombatManager combat, string style, CombatDamageType mine)
        {
            line.Clear();
            if (kinds.Count == 0) { line.Add(Text("Nothing", "enemy-panel__nothing")); return; }
            bool all = kinds.Count > 3; // whoever is weak to every element
            foreach (var type in all ? kinds.Take(1) : kinds)
            {
                bool canPick = pick != null && !all && type != mine && style != "melee";
                VisualElement kind = canPick ? new Button(() => pick(type)) { name = "enemy-kind-" + DamageWords.Of(type) } : new VisualElement();
                kind.AddToClassList("enemy-panel__kind");
                kind.EnableInClassList("enemy-panel__kind--pick", canPick);
                kind.EnableInClassList("enemy-panel__kind--mine", pick != null && style != "melee" && (type == mine || all && kinds.Contains(mine)));
                if (canPick)
                {
                    string first = combat.NeededFor(style, type);
                    kind.tooltip = $"Click to take {(style == "magic" ? DamageWords.Of(type) : DamageWords.Tips(type))}.{(first.Length > 0 ? $" You need {first} for that." : "")}";
                }
                else kind.pickingMode = PickingMode.Ignore;
                kind.Add(Signs.Picture(all ? Signs.AnyMagic : Signs.Of(type), "enemy-panel__kind-sign"));
                kind.Add(Text(all ? "Any magic" : DamageWords.Name(type), "enemy-panel__kind-name"));
                line.Add(kind);
            }
        }
    }
}
