using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>A button for every saved gear set and one to look after them. The combat, raid, dungeon and tower pages each have one.</summary>
    public sealed class GearSetStrip
    {
        public VisualElement Root { get; } = new();
        private readonly List<Button> buttons = new();
        private readonly Button edit;
        /// <summary>The button to look after the sets. A page can put it somewhere else.</summary>
        public Button Edit => edit;
        private readonly Action<GearSet> wear;
        private readonly Func<string> fightStyle;
        private GearSets sets;

        /// <param name="fightStyle">On a fighting page: the style the player fights in. Only a set of that style counts as on, as each style keeps its own gear.</param>
        public GearSetStrip(Action<GearSet> wear, Action openWindow, Func<string> fightStyle = null)
        {
            this.fightStyle = fightStyle;
            this.wear = wear;
            Root.AddToClassList("gear-sets");
            for (int i = 0; i < GearSets.MostSets; i++)
            {
                int index = i;
                buttons.Add(Add(new Button(() => { if (sets != null && index < sets.All.Count) this.wear(sets.All[index]); })));
            }
            edit = Add(new Button(openWindow) { name = "gear-sets-edit", tooltip = "Save what you wear as a set, or change your sets" });
            edit.AddToClassList("gear-sets__edit");
        }

        private Button Add(Button button)
        {
            button.AddToClassList("button");
            button.AddToClassList("gear-sets__button");
            Root.Add(button);
            return button;
        }

        public void Refresh(GearSets shown)
        {
            sets = shown;
            for (int i = 0; i < buttons.Count; i++)
            {
                var set = shown != null && i < shown.All.Count ? shown.All[i] : null;
                buttons[i].style.display = set != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (set == null) continue;
                bool worn = shown.IsWorn(set) && (fightStyle == null || fightStyle() == set.Style);
                buttons[i].text = set.Name;
                buttons[i].tooltip = worn ? $"A set for the {CombatManager.StyleName(set.Style)}. You wear it now." : $"A set for the {CombatManager.StyleName(set.Style)}. Click to wear it.";
                buttons[i].EnableInClassList("gear-sets__button--on", worn);
            }
            edit.text = shown == null || shown.All.Count == 0 ? "Save a gear set" : "Edit sets";
        }
    }
}
