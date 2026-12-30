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
    /// The signs of an enemy: what it is weak to, and by how much. A ranger and a mage click one to take these points or this element.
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
        public void Show(IReadOnlyList<DamageWeakness> weakTo, string style, CombatDamageType mine, string needed = "")
        {
            this.needed = needed;
            Clear();
            bool anyMagic = DamageTypes.IsAnyMagic(weakTo);
            foreach (var weak in weakTo.Where(w => !anyMagic || !DamageTypes.IsElement(w.Type)).OrderByDescending(w => w.Percent)) Add(Sign(weak, DamageWords.Name(weak.Type), style, mine));
            if (!anyMagic) return;
            var any = Sign(weakTo.First(w => DamageTypes.IsElement(w.Type)), "Any magic", "", mine);
            any.EnableInClassList("damage-sign--mine", style == "magic");
            Signs.PutOn(any, Signs.AnyMagic);
            Insert(0, any);
        }

        private Button Sign(DamageWeakness weak, string word, string style, CombatDamageType mine)
        {
            var sign = new Button { text = $"{word} +{weak.Percent}%", name = "damage-sign-" + word.ToLowerInvariant().Replace(' ', '-') };
            sign.AddToClassList("damage-sign");
            Signs.PutOn(sign, Signs.Of(weak.Type));
            sign.EnableInClassList("damage-sign--small", weak.Percent < DamageTypes.Strong);
            sign.style.color = DamageColours.ForWords(weak.Type);
            bool isMine = style.Length > 0 && weak.Type == mine;
            sign.EnableInClassList("damage-sign--mine", isMine);
            // A knight's kind is that of the weapon: that is what "Take my best" is for.
            bool canPick = !isMine && (style == "magic" && DamageTypes.IsElement(weak.Type) || style == "ranged" && DamageTypes.IsHit(weak.Type));
            sign.EnableInClassList("damage-sign--pick", canPick);
            sign.focusable = canPick;
            sign.pickingMode = canPick ? PickingMode.Position : PickingMode.Ignore;
            if (!canPick) return sign;
            sign.tooltip = style == "magic" ? $"Click to take {DamageWords.Of(weak.Type)}." : $"Click to take {DamageWords.Tips(weak.Type)}.{(needed.Length > 0 ? $" You need {needed} for that." : "")}";
            sign.clicked += () => pick(weak.Type);
            return sign;
        }
    }
}
