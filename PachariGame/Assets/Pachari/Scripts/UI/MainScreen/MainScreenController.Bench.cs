using System.Collections.Generic;
using System.Linq;
using Pachari.Game;
using Pachari.Items;
using Pachari.Localization;
using Pachari.Skills;
using UnityEngine;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// On a computer everything a craft can make stands on shelves, and the chosen thing stands large on the workbench in front, with what it takes beside it
    /// and the button at the right. The parts are the same as in the panel of a phone and of "Show everything"; they only stand elsewhere.
    /// </summary>
    public partial class MainScreenController
    {
        private VisualElement bench, benchWords, benchGoods, benchDo, benchBar;
        private readonly List<(VisualElement part, VisualElement home, int at)> benchParts = new();
        private bool BenchInUse => bench != null && bench.ClassListContains("bench--on");
        private bool HasBench => bench != null && !AllCardsLarge && IsCraftingSkill(selected);

        private void SetupBench()
        {
            UseBench(false); // the screen can be set up again on the same root
            bench?.RemoveFromHierarchy();
            bench = null;
            if (skillDetailHost == null || craftingSelectedIcon == null || craftingCreateButton == null) return;
            bench = Div("bench");
            bench.name = "bench";
            bench.pickingMode = PickingMode.Ignore;
            bench.Add(Still(Div("bench__plank")));
            bench.Add(benchWords = Div("bench__words"));
            var track = Div("bench__bar");
            track.Add(benchBar = Div("bench__bar-fill"));
            benchWords.Add(track);
            bench.Add(benchGoods = Div("bench__goods"));
            bench.Add(benchDo = Div("bench__do"));
            SetDisplay(bench, false);
            skillDetailHost.Insert(skillDetailHost.IndexOf(skillDetail) + 1, bench);
        }

        /// <summary>Takes the parts of the panel to the bench, or brings them back.</summary>
        private void UseBench(bool on)
        {
            if (bench == null || on == BenchInUse) return;
            if (!on)
            {
                if (skillDetail.style.marginBottom.keyword != StyleKeyword.Null) skillDetail.style.marginBottom = StyleKeyword.Null;
                PlaceBench(false);
            }
            bench.EnableInClassList("bench--on", on);
            SetDisplay(bench, on);
            skillDetailHost.EnableInClassList("skill-detail-host--bench", on);
            craftingSelectedIcon.pickingMode = on ? PickingMode.Position : PickingMode.Ignore; // here it stands apart from its words, and has to answer the mouse itself
            if (on)
            {
                Take(craftingSelectedIcon.parent, benchWords, 0);
                Take(craftingInputs, benchGoods, 0);
                Take(craftingSelectedStatus, benchGoods, 1);
                Take(craftingCreateButton, benchDo, 0);
                Take(craftingStopAfter, benchDo, 1);
                Take(craftingStopButton, benchDo, 2);
            }
            else
            {
                for (int i = benchParts.Count - 1; i >= 0; i--) benchParts[i].home.Insert(benchParts[i].at, benchParts[i].part);
                benchParts.Clear();
                SetDisplay(craftingStopButton, true);
                craftingStopButton.text = "Stop";
            }
            foreach (var button in new[] { craftingStopAfter, craftingStopButton }) button?.EnableInClassList("word-button", on);

            void Take(VisualElement part, VisualElement to, int place)
            {
                if (part?.parent == null) return;
                benchParts.Add((part, part.parent, part.parent.IndexOf(part)));
                to.Insert(place, part);
            }
        }

        /// <summary>The bench stands at the foot of the page. Among the potions it stands in the middle and scrolls with the page, because the cauldrons are below it.</summary>
        private void PlaceBench(bool among)
        {
            var home = among ? actionsSection.parent : skillDetailHost;
            if (bench.parent != home || among && home.IndexOf(bench) != home.IndexOf(actionsSection) + 1)
            {
                bench.RemoveFromHierarchy();
                home.Insert(home.IndexOf(among ? actionsSection : skillDetail) + 1, bench);
                bench.EnableInClassList("bench--among", among);
            }
            PlaceCauldrons(among);
        }

        private void PlaceCauldrons(bool below)
        {
            if (cauldronPanel?.parent == null) return;
            var home = actionsSection.parent;
            VisualElement next = below ? bench : cauldronPanel;
            if (below ? home.IndexOf(cauldronPanel) == home.IndexOf(bench) + 1 : home.IndexOf(actionsSection) == home.IndexOf(cauldronPanel) + 1) return;
            cauldronPanel.RemoveFromHierarchy();
            home.Insert(below ? home.IndexOf(next) + 1 : home.IndexOf(actionsSection), cauldronPanel);
        }

        /// <summary>What the chosen recipe gives, in lines: its XP, what it is worth, and what the thing is for.</summary>
        private string BenchText(SkillAction action, ItemDefinition made, long quantity, SmithingArmourSet set)
        {
            var lines = new List<string> { $"<b>{runner.ExperienceFor(action):N0} XP</b> every {ActionTime(runner.DurationFor(action))}" };
            if (made != null)
            {
                string gold = $"<color=#F3B650>{SellsFor(made, quantity):N0} gold</color>";
                lines.Add(quantity > 1 ? $"Makes {quantity:N0}, worth {gold}" : $"Worth {gold}");
            }
            string also = string.Join(", ", action.Byproducts.Where(d => d.item != null).Select(d => $"{runner.OutputQuantityFor(action, System.Math.Max(1, d.quantity))} {d.item.DisplayName}"));
            if (also.Length > 0) lines.Add($"Also gives {also}");
            if (made != null && action.Category == "Armor") lines.Add($"{ClassDefence.ArmourText(made, ", ")}, for {ItemDefinition.ClassName(made.EquipmentSkillId)} level {made.RequiredSkillLevel}");
            if (made != null && made.HasSkillBuff) lines.Add(BuffText(made));
            if (set != null) lines.Add($"{set.Name} set, {set.CountWorn(equipment)} of 4 worn: {set.Effect}");
            if (made != null && ItemRoutes.UsedInLine(database, made) is { Length: > 0 } uses) lines.Add(uses);
            return string.Join("\n", lines);
        }

        private void MoveBenchBar(float progress)
        {
            if (!BenchInUse) return;
            bool runs = runner?.Current != null && runner.Current == selectedCraftingRecipe;
            var seen = runs ? Visibility.Visible : Visibility.Hidden;
            if (benchBar.parent.style.visibility != seen) benchBar.parent.style.visibility = seen;
            if (runs) SetMovingFill(benchBar, progress);
        }

        /// <summary>While another recipe of this page is made, a word under the button stops it.</summary>
        private void RefreshBenchStop()
        {
            if (!BenchInUse) return;
            var made = runner?.Current;
            bool other = made != null && made != selectedCraftingRecipe && made.Skill == selected;
            SetDisplay(craftingStopButton, other);
            if (other && craftingStopButton.text != $"Stop {made.DisplayName}") craftingStopButton.text = $"Stop {made.DisplayName}";
        }

        // ---- The shelves ----

        private const float BenchHigh = 192f, BenchWide = 1250f, GoodsHigh = 84f, PlankHigh = 28f, ShelfWords = 46f, ShelfStep = 136f, ShelfStepMost = 176f, ShelfPictureLeast = 66f, ShelfPictureMost = 116f;

        /// <summary>As many rows as are needed, each on its own plank, right of the chosen thing. The pieces of armor stand in columns, one for each metal, with its name below them.</summary>
        private void LayOutShelves(VisualElement container, float width)
        {
            var things = container.Children().Where(c => c.ClassListContains("action-card")).ToList();
            float host = skillDetailHost.layout.height;
            if (things.Count == 0 || float.IsNaN(host) || host <= 0f) return;
            bool among = IsAlchemyShown;
            PlaceBench(among);
            float page = skillDetailHost.layout.width, larger = LettersLarger;
            float high = Mathf.Ceil(BenchHigh * (1f + larger * (among ? .4f : .8f))), wide = Mathf.Min(page, Mathf.Max(BenchWide, page * .7f));
            float thing = among && larger > .2f ? 120f : Mathf.Clamp(host * (among ? .17f : .22f), 120f, 190f);
            if (among) wide = Mathf.Min(width, Mathf.Max(1060f, page * .67f));
            bench.style.height = high;
            bench.style.width = wide;
            bench.style.marginTop = among ? thing + 4f : 0f;
            craftingSelectedIcon.style.width = craftingSelectedIcon.style.height = thing;
            float foot = among ? 0f : high + 6f;
            if (skillDetail.style.marginBottom != foot) skillDetail.style.marginBottom = foot;

            float begins = skillDetail is ScrollView scroll ? scroll.contentContainer.WorldToLocal(container.worldBound.position).y : 0f;
            if (float.IsNaN(begins)) begins = 0f;
            float left = Mathf.Max(0f, page - wide + thing + 34f - container.worldBound.x + skillDetailHost.worldBound.x);
            float room = host - begins - high - GoodsHigh, across = width - left;
            float words = Mathf.Ceil(ShelfWords * (1f + larger * (larger > .2f ? 1.9f : 1f))), small = Mathf.Max(ShelfPictureLeast, 96f * (1f - larger * 1.3f)); // large letters need a third line for the longest names
            var heads = container.Children().Where(c => c.ClassListContains(SetHead)).ToList();
            if (heads.Count > 0) LayOutArmorColumns(container, heads, left, across, room);
            else
            {
                // In the middle of the painting, if the shelves end above the chosen thing; else beside it.
                float middle = page * (among ? .74f : .62f), aside = (width - middle) / 2f;
                int Fit(float span) => Mathf.Clamp(Mathf.FloorToInt(span / ((among ? 104f : ShelfStep) * (1f + larger * .5f))), 1, among ? 10 : 8);
                int central = Mathf.CeilToInt(things.Count / (float)Fit(middle));
                if (among || central * (ShelfPictureLeast + PlankHigh + words) <= host - begins - high - thing - 8f)
                {
                    (left, across) = (aside, middle);
                    room = among ? central * (small + PlankHigh + words) : host - begins - high - thing - 8f;
                }
                int rows = Mathf.CeilToInt(things.Count / (float)Fit(across)), inARow = Mathf.CeilToInt(things.Count / (float)rows);
                float step = Mathf.Floor(Mathf.Min(across / inARow, ShelfStepMost));
                float picture = Mathf.Floor(Mathf.Clamp(Mathf.Min(step - 18f, room / rows - PlankHigh - words), ShelfPictureLeast, ShelfPictureMost));
                float start = left + Mathf.Floor((across - inARow * step) / 2f), each = picture + PlankHigh + words;
                for (int i = 0; i < things.Count; i++)
                {
                    int row = i / inARow;
                    SetPlace(things[i], start + i % inARow * step, row * each);
                    PutOnShelf(things[i], step, picture, words);
                    if (i % inARow == 0) Plank(row, start, Mathf.Min(inARow, things.Count - i) * step, row * each + picture);
                }
                EndShelves(container, rows, rows * each, start, inARow * step);
            }

            void Plank(int row, float x, float w, float y)
            {
                var plank = RidgeOf(row, container);
                SetSize(plank, w + 28f, PlankHigh);
                SetPlace(plank, x - 14f, y);
            }
        }

        private void LayOutArmorColumns(VisualElement container, List<VisualElement> heads, float left, float across, float room)
        {
            var children = container.Children().ToList();
            var sets = heads.Select(h => (head: h, pieces: children.SkipWhile(c => c != h).Skip(1).TakeWhile(c => !c.ClassListContains(SetHead)).ToList())).ToList();
            var slots = selected.Actions.Where(a => a != null && a.Category == "Armor" && a.Item != null).Select(a => a.Item.EquipmentSlot).Distinct().OrderBy(s => s).ToList();
            float step = Mathf.Floor(Mathf.Min(across / sets.Count, 130f)), words = Mathf.Ceil(ShelfWords * (1f + LettersLarger));
            // Names that would touch each other stand on two lines.
            bool two = step < 92f * (1f + LettersLarger);
            float picture = Mathf.Floor(Mathf.Clamp(Mathf.Min(step - 6f, (room - words * (two ? 1.9f : 1f)) / slots.Count - PlankHigh), 48f, 100f));
            float start = left + Mathf.Floor((across - sets.Count * step) / 2f), each = picture + PlankHigh;
            for (int i = 0; i < sets.Count; i++)
            {
                foreach (var piece in sets[i].pieces)
                {
                    int row = Mathf.Max(0, slots.IndexOf(((SkillAction)piece.userData)?.Item?.EquipmentSlot ?? slots[0]));
                    SetPlace(piece, start + i * step, row * each);
                    PutOnShelf(piece, step, picture, 0f);
                }
                SetSize(sets[i].head, step, words);
                SetPlace(sets[i].head, start + i * step, slots.Count * each + (two && i % 2 == 1 ? words * .9f : 0f));
            }
            for (int row = 0; row < slots.Count; row++)
            {
                var plank = RidgeOf(row, container);
                SetSize(plank, sets.Count * step + 28f, PlankHigh);
                SetPlace(plank, start - 14f, row * each + picture);
            }
            EndShelves(container, slots.Count, slots.Count * each + words * (two ? 1.9f : 1f), start, sets.Count * step);
        }

        private void EndShelves(VisualElement container, int rows, float high, float from, float across)
        {
            // The names have to be read in front of the brightest parts of a painting as well.
            SoftShade.Behind(container);
            var shade = container.Children().First(c => c.ClassListContains("soft-shade"));
            shade.SendToBack();
            float begin = Mathf.Max(0f, from - 80f), end = Mathf.Min(container.layout.width, from + across + 80f);
            SetPlace(shade, begin, 0f);
            SetSize(shade, end - begin, high);
            for (int i = rows; i < ridges.Count; i++) ridges[i].RemoveFromHierarchy();
            if (container.style.height != high) container.style.height = high;
        }

        // The picture stands on the plank, the number is written on its edge, and the name stands below it.
        private static void PutOnShelf(VisualElement card, float width, float picture, float words)
        {
            SetSize(card, width, picture + PlankHigh + words);
            if (card.Q(className: "action-card__icon-frame") is { } frame && frame.style.height != picture) frame.style.height = picture;
            if (card.Q(className: "action-card__corner") is { } count && count.style.top != picture) count.style.top = picture;
        }
    }
}
