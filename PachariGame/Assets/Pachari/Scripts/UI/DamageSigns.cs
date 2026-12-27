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
    /// The signs of an enemy: what is right for it, and what is wrong. A ranger and a mage click one to take these points or this element. Words stand on them until
    /// their pictures are painted.
    /// </summary>
    internal sealed class DamageSigns : VisualElement
    {
        private readonly Action<CombatDamageType> pick;
        private string needed = "";

        public DamageSigns(Action<CombatDamageType> pick)
        {
            this.pick = pick;
            AddToClassList("damage-signs");
        }

        /// <param name="mine">What this class hits with now: its sign has the gold edge.</param>
        /// <param name="needed">"arrows" or "bolts" when a ranger has none: points do nothing then.</param>
        public void Show(WeakSpot spot, string style, CombatDamageType mine, string needed = "")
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
                Add(any);
            }
            foreach (var type in spot.Right.Where(t => !anyMagic || !DamageTypes.IsElement(t)).OrderByDescending(spot.Bonus)) Add(Sign(spot, type, DamageWords.Name(type), style, mine));
            if (spot.Wrong.Count == 0) return;
            Add(Word("Wrong:"));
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
            sign.tooltip = style == "magic" ? $"Click to take {DamageWords.Of(type)}." : $"Click to take {DamageWords.Tips(type)}.{(needed.Length > 0 ? $" You need {needed} for that." : "")}";
            sign.clicked += () => pick(type);
            return sign;
        }
    }
}
