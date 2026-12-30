using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The window with all better gear from the bank, for one skill or for every skill: each change with what it gives and what
    /// is lost by it, and one button for all of them. A piece the player wants to keep on is unticked.
    /// </summary>
    public partial class MainScreenController
    {
        private void ShowBetterGear(SkillDefinition only = null)
        {
            if (currentSession == null) return;
            var swaps = only != null ? BetterGear.For(currentSession, database, only) : BetterGear.ForAll(currentSession, database);
            var panel = OpenFightWindow("better-gear", only != null ? $"Better {only.DisplayName} gear" : "Better gear for every skill", "gear");
            if (swaps.Count == 0)
                panel.Add(Words("You wear the best of what you have. Nothing better lies in your bank.", "better-gear__text"));
            else
                panel.Add(Words("This gear in your bank is better than what you wear. The old pieces go to the bank.", "better-gear__text"));
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("better-gear__list");
            panel.Add(list);
            var chosen = new HashSet<GearSwap>(swaps);
            var buttons = Div("better-gear__buttons");
            panel.Add(buttons);
            var wear = new Button(() => WearChosen(swaps.Where(chosen.Contains).ToList())) { name = "better-gear-wear" };
            wear.AddToClassList("button");
            wear.AddToClassList("button--primary");
            if (swaps.Count > 0) buttons.Add(wear);
            new KeptRows().Show(list, swaps.Select((swap, i) => new KeptRows.Row(i.ToString(), "", () => (SwapRow(swap, only == null, chosen, Count), null))).ToList(), KeptRows.FirstScreen);
            if (only != null)
            {
                var all = new Button(() => ShowBetterGear()) { text = "Show every skill", name = "better-gear-all" };
                all.AddToClassList("button");
                buttons.Add(all);
            }
            Count();

            void Count()
            {
                wear.text = chosen.Count == 1 ? "Put on 1 piece" : $"Put on {chosen.Count:N0} pieces";
                wear.SetEnabled(chosen.Count > 0);
            }
        }

        private VisualElement SwapRow(GearSwap swap, bool nameSkill, HashSet<GearSwap> chosen, System.Action changed)
        {
            var row = Div("better-gear__row");
            var pick = new Toggle { value = chosen.Contains(swap), tooltip = "Put this piece on" };
            pick.RegisterValueChangedCallback(e => { if (e.newValue) chosen.Add(swap); else chosen.Remove(swap); changed(); });
            row.Add(pick);
            var icon = new Image { image = ItemImage(swap.New), scaleMode = ScaleMode.ScaleToFit };
            GearPicture.ShowSmall(icon, ItemImage(swap.New));
            icon.AddToClassList("better-gear__icon");
            row.Add(icon);
            var words = Div("better-gear__words");
            var name = Words(swap.New.DisplayName, "better-gear__name");
            GearLook.MarkName(name, swap.New);
            words.Add(name);
            ItemHover.MarkRow(row, () => swap.New, icon, name);
            string place = nameSkill ? $"{swap.Skill.DisplayName}. " : "";
            words.Add(Words(place + ChangeText(swap), "better-gear__text"));
            if (swap.Lost.Count > 0) words.Add(Words($"You lose: {string.Join(", ", swap.Lost)}. Uncheck it to keep the old piece on.", "better-gear__lost"));
            row.Add(words);
            return row;
        }

        // What is gained may already end with a full stop, so there is never a second one before the set.
        internal static string ChangeText(GearSwap swap)
        {
            string change = $"{(swap.Old != null ? $"Instead of {swap.Old.DisplayName}" : "The slot is empty now")}: {GearLook.Difference(swap.Old, swap.New, withLost: swap.Lost.Count == 0)}";
            return swap.Set == null ? change : $"{change.TrimEnd('.')}. {swap.Set} with all of these";
        }

        /// <summary>"Yew Bow from the next enemy on." for each weapon and shield of these that waits. They are not on yet, so they no longer count.</summary>
        private string WaitingText(IEnumerable<(string style, ItemDefinition item)> pieces, ref int worn)
        {
            var combat = currentSession.Combat;
            var waiting = pieces.Where(p => p.item == combat.NextWeapon(p.style) || p.item == combat.NextWeapon("defence")).Select(p => p.item).ToList();
            worn = System.Math.Max(0, worn - waiting.Count);
            return string.Join(" ", waiting.Select(item => $"{item.DisplayName} {combat.WhenText}."));
        }

        private void WearChosen(List<GearSwap> swaps)
        {
            int worn = BetterGear.Wear(currentSession, swaps);
            string later = WaitingText(swaps.Select(s => (s.Skill.Id, s.New)), ref worn);
            CloseFightWindow();
            HideEquipmentTooltip();
            ShowNotice(later.Length > 0 ? $"{(worn == 0 ? "" : worn == 1 ? "Put on 1 piece. " : $"Put on {worn} pieces. ")}{later}" : worn == 0 ? "Nothing could be put on" : worn < swaps.Count ? $"Put on {worn} of {swaps.Count} pieces. Your bank has no room for the others"
                : worn == 1 ? "Put on 1 piece. The old one is in your bank" : $"Put on {worn} pieces. The old ones are in your bank");
            betterGearKey = "";
            RefreshBetterGear();
            RefreshNextGear();
            RefreshEquipment();
            combatPanel?.Refresh();
        }
    }
}
