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
    /// The signs of an enemy: what it is weak to, and by how much. A ranger and a mage click one to take these points or this element. Words stand on them until
    /// their pictures are painted.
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
        public void Show(IReadOnlyList<DamageWeakness> weakTo, string style, CombatDamageType mine, Func<CombatDamageType, string> needed = null)
        {
            this.needed = needed;
            Clear();
            bool anyMagic = DamageTypes.IsAnyMagic(weakTo);
            foreach (var weak in weakTo.Where(w => !anyMagic || !DamageTypes.IsElement(w.Type)).OrderByDescending(w => w.Percent)) Add(Sign(weak, DamageWords.Name(weak.Type), style, mine));
            if (!anyMagic) return;
            var any = Sign(weakTo.First(w => DamageTypes.IsElement(w.Type)), "Any magic", "", mine);
            any.EnableInClassList("damage-sign--mine", style == "magic");
            Insert(0, any);
        }

        private Button Sign(DamageWeakness weak, string word, string style, CombatDamageType mine)
        {
            var sign = new Button { text = $"{word} +{weak.Percent}%", name = "damage-sign-" + word.ToLowerInvariant().Replace(' ', '-') };
            sign.AddToClassList("damage-sign");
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
            string first = needed?.Invoke(weak.Type) ?? "";
            sign.tooltip = $"Click to take {(style == "magic" ? DamageWords.Of(weak.Type) : DamageWords.Tips(weak.Type))}.{(first.Length > 0 ? $" You need {first} for that." : "")}";
            sign.clicked += () => pick(weak.Type);
            return sign;
        }
    }
}
