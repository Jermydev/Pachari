using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The signs of an enemy: what it is weak to, and what it resists. A ranger and a mage click one to take these points or this element.
    /// </summary>
    internal sealed class DamageSigns : VisualElement
    {
        private readonly Action<CombatDamageType> pick;
        private Func<CombatDamageType, string> needed;

        public DamageSigns(Action<CombatDamageType> pick)
        {
            this.pick = pick;
            AddToClassList("damage-signs");
        }

        /// <param name="mine">What this class hits with now: its sign has the gold edge.</param>
        /// <param name="needed">What the player has to get first for a kind: arrows, or the runes of that element. Without them the choice does nothing.</param>
        public void Show(WeakSpot spot, string style, CombatDamageType mine, Func<CombatDamageType, string> needed = null)
        {
            this.needed = needed;
            Clear();
            if (spot.CanBeMissed) Add(Word("Weak to:"));
            // Where all elements are right but one at most, one sign says so: the wrong one stands behind it.
            bool anyMagic = DamageTypes.Elements.Count(spot.Right.Contains) >= DamageTypes.Elements.Count - 1;
            if (anyMagic)
            {
                var any = Sign(spot, spot.Right.First(DamageTypes.IsElement), "Any magic", "", mine);
                any.EnableInClassList("damage-sign--mine", style == "magic" && spot.Right.Contains(mine));
                Signs.PutOn(any, Signs.AnyMagic);
                Add(any);
            }
            foreach (var type in spot.Right.Where(t => !anyMagic || !DamageTypes.IsElement(t)).OrderByDescending(spot.Bonus)) Add(Sign(spot, type, DamageWords.Name(type), style, mine));
            if (spot.Wrong.Count == 0) return;
            Add(Word("Resists:"));
            foreach (var type in spot.Wrong)
            {
                var sign = Sign(spot, type, DamageWords.Name(type), "", mine);
                (sign.pickingMode, sign.tooltip) = (PickingMode.Position, spot.WhyWrong);
                sign.AddToClassList("damage-sign--wrong");
                sign.EnableInClassList("damage-sign--mine", type == mine && DamageTypes.Of(style).Contains(type));
                Add(sign);
            }
        }

        private static Label Word(string text)
        {
            var word = new Label(text);
            word.AddToClassList("damage-signs__word");
            return word;
        }

        private Button Sign(WeakSpot spot, CombatDamageType type, string word, string style, CombatDamageType mine)
        {
            // Without misses the kinds do not all do the same, so the sign says how much.
            var sign = new Button { text = spot.CanBeMissed ? word : $"{word} +{spot.Bonus(type)}%", name = "damage-sign-" + word.ToLowerInvariant().Replace(' ', '-') };
            sign.AddToClassList("damage-sign");
            Signs.PutOn(sign, Signs.Of(type));
            sign.EnableInClassList("damage-sign--small", !spot.CanBeMissed && spot.Bonus(type) < WeakSpots.Strong);
            sign.style.color = DamageColours.ForWords(type);
            bool isMine = style.Length > 0 && type == mine;
            sign.EnableInClassList("damage-sign--mine", isMine);
            // A knight's kind is that of the weapon: that is what "Take my best" is for.
            bool canPick = !isMine && (style == "magic" && DamageTypes.IsElement(type) || style == "ranged" && DamageTypes.IsHit(type));
            sign.EnableInClassList("damage-sign--pick", canPick);
            sign.focusable = canPick;
            sign.pickingMode = canPick ? PickingMode.Position : PickingMode.Ignore;
            if (!canPick) return sign;
            string first = needed?.Invoke(type) ?? "";
            sign.tooltip = $"Click to take {(style == "magic" ? DamageWords.Of(type) : DamageWords.Tips(type))}.{(first.Length > 0 ? $" You need {first} for that." : "")}";
            sign.clicked += () => pick(type);
            return sign;
        }
    }
}
