using System;
using System.Collections.Generic;
using Pachari.Game;
using UnityEngine.UIElements;
using static Pachari.UI.ElementDisplay;

namespace Pachari.UI
{
    /// <summary>
    /// Draws the bank's slots. With hundreds of items, writing every slot in one frame made each letter of a search stutter
    /// (60 to 90 ms with 813 items), so the slots on screen are drawn at once and the others over the next frames. A slot that
    /// already shows the right thing is left alone: while a skill runs, one count of a thousand changes every few seconds.
    /// Laying out the grid takes as long for one slot as for forty. So while the page is scrolled, some rows ahead are laid out at once and stay so until the page is opened
    /// again; what leaves the screen is only made invisible, and that costs nothing.
    /// </summary>
    public sealed partial class BankView
    {
        private const int AllAtOnce = 120, PerFrame = 60;
        private const float Margin = 160f; // a row more than what is on screen, so a small scroll finds them drawn
        private const float Ahead = 520f; // four rows
        private bool opensNow; // whatever was laid out by scrolling is put away again, or the page would open more slowly each time
        private (int first, int last) near; // the slots with their content on
        private readonly List<BankEntry> shown = new();
        private readonly Queue<int> waiting = new();
        private IVisualElementScheduledItem drawing;

        private void DrawSlots()
        {
            waiting.Clear();
            bool all = slotViews.Count <= AllAtOnce;
            var scroll = all ? null : root.Q<ScrollView>("bank-scroll");
            if (!all) WatchScrolling(scroll);
            var onScreen = all ? default : OnScreen(scroll);
            near = (int.MaxValue, -1);
            for (int i = 0; i < slotViews.Count; i++)
            {
                bool isNear = all || IsNear(i, onScreen);
                ShowContent(slotViews[i], isNear);
                if (isNear) { near = (Math.Min(near.first, i), i); DrawSlot(i); continue; }
                bool isOld = slotViews[i].Drawn != StateOf(i);
                if (isOld) waiting.Enqueue(i);
                if (isOld || opensNow) LayOut(slotViews[i], false);
            }
            opensNow = false;
            if (waiting.Count == 0) { drawing?.Pause(); return; }
            if (drawing == null) drawing = root.schedule.Execute(DrawWaiting).Every(0); else drawing.Resume();
        }

        private static (bool measured, float top, float bottom) OnScreen(ScrollView scroll)
        {
            float top = scroll.scrollOffset.y - Margin, bottom = scroll.scrollOffset.y + scroll.contentViewport.layout.height + Margin;
            return (!float.IsNaN(bottom) && bottom > top + 2 * Margin, top, bottom);
        }

        // A slot that has no place yet (hidden until now) counts as on screen when it is one of the first.
        private bool IsNear(int index, (bool measured, float top, float bottom) onScreen)
        {
            var place = slotViews[index].Root.layout;
            return onScreen.measured && place.height > 0 ? place.yMax > onScreen.top && place.yMin < onScreen.bottom : index < AllAtOnce;
        }

        // Every slot keeps its place, but only those on screen are drawn and have their picture and words laid out.
        private static void ShowContent(SlotView view, bool shown)
        {
            if (view.HasContent == shown) return;
            view.HasContent = shown;
            view.Root.style.visibility = shown ? StyleKeyword.Null : Visibility.Hidden;
            if (shown) LayOut(view, true);
        }

        private static void LayOut(SlotView view, bool isLaidOut)
        {
            if (view.IsLaidOut == isLaidOut) return;
            view.IsLaidOut = isLaidOut;
            SetDisplay(view.Icon, isLaidOut);
            SetDisplay(view.Name, isLaidOut);
            SetDisplay(view.Count, isLaidOut);
        }

        private ScrollView watched;
        private void WatchScrolling(ScrollView scroll)
        {
            if (watched == scroll) return;
            watched = scroll;
            scroll.verticalScroller.valueChanged += _ => ShowWhatIsOnScreen();
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => ShowWhatIsOnScreen());
            grid.RegisterCallback<GeometryChangedEvent>(_ => ShowWhatIsOnScreen());
        }

        private void ShowWhatIsOnScreen()
        {
            if (slotViews.Count <= AllAtOnce) return;
            var (measured, top, bottom) = OnScreen(watched);
            if (!measured || slotViews[0].Root.layout.height <= 0) return;
            var (first, last) = (FirstBelow(top), FirstBelow(bottom, true) - 1);
            for (int i = first; i <= last; i++)
            {
                if (slotViews[i].IsLaidOut) continue;
                bool isDown = i > near.first; // the way it is scrolled
                int from = isDown ? i : FirstBelow(top - Ahead), to = isDown ? FirstBelow(bottom + Ahead, true) - 1 : last;
                for (int k = from; k <= to; k++) LayOut(slotViews[k], true);
                break;
            }
            for (int i = Math.Max(0, near.first); i <= near.last && i < slotViews.Count; i++) if (i < first || i > last) ShowContent(slotViews[i], false);
            for (int i = first; i <= last; i++) ShowContent(slotViews[i], true);
            near = (first, last);
        }

        // The slots stand row after row, so the first one that reaches below this height is found without looking at all of them; or the first one that begins there.
        private int FirstBelow(float height, bool begins = false)
        {
            int low = 0, high = slotViews.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                var place = slotViews[middle].Root.layout;
                if ((begins ? place.yMin >= height : place.yMax > height)) high = middle; else low = middle + 1;
            }
            return low;
        }

        private void DrawWaiting()
        {
            for (int n = 0; n < PerFrame && waiting.Count > 0; n++) DrawSlot(waiting.Dequeue());
            if (waiting.Count == 0 || inventory == null) { waiting.Clear(); drawing.Pause(); }
        }

        /// <summary>Everything a slot shows. A free slot has no id.</summary>
        private (string Id, string Name, long Count, bool Selected, bool Locked, bool AutoSell) StateOf(int index)
        {
            if (index >= shown.Count) return default;
            var entry = shown[index];
            return (entry.Id, entry.Name, entry.Count, entry.Id == selectedItemId, inventory.IsLocked(entry.Id), inventory.Marks.IsAutoSell(entry.Id));
        }

        private void DrawSlot(int index)
        {
            if (index >= slotViews.Count || inventory == null) return;
            var view = slotViews[index];
            var state = StateOf(index);
            if (view.Drawn == state) return;
            view.Drawn = state;
            if (index >= shown.Count)
            {
                SetGroupClass(view.Root, null);
                GearLook.Mark(view.Root, null);
                view.Root.AddToClassList("bank-slot--empty");
                view.Root.RemoveFromClassList("bank-slot--selected");
                view.Name.text = "";
                view.Count.text = "";
                SetIcon(view.Icon, null, view.IsLaidOut);
                ShowMark(view, ref view.LockMark, "bank-slot__lock", "LOCK", false);
                ShowMark(view, ref view.SellMark, "bank-slot__autosell", "GOLD", false);
                return;
            }
            var item = database?.FindItem(state.Id);
            var skill = SkillOf(state.Id, item);
            view.Root.RemoveFromClassList("bank-slot--empty");
            SetGroupClass(view.Root, skill != null ? GroupClass(skill.Group) : null);
            GearLook.Mark(view.Root, item);
            view.Root.EnableInClassList("bank-slot--selected", state.Selected);
            view.Name.text = state.Name;
            view.Name.EnableInClassList("bank-slot__name--long", state.Name.Length > 18); // "Ancient Lightning Rune"
            view.Count.text = state.Count == 1 && item?.IsEquipment == true ? "" : ShortCount(state.Count); // one sword needs no "1"
            SetIcon(view.Icon, item != null ? ImageFor(item) : null, view.IsLaidOut);
            ShowMark(view, ref view.LockMark, "bank-slot__lock", "LOCK", state.Locked);
            ShowMark(view, ref view.SellMark, "bank-slot__autosell", "GOLD", state.AutoSell);
        }

        // Few slots ever have a mark, so one is made when it is first needed: five parts less in each of a thousand slots.
        private static void ShowMark(SlotView view, ref VisualElement mark, string className, string name, bool shown)
        {
            if (mark == null)
            {
                if (!shown) return;
                view.Root.Add(mark = NewMark(className, name));
            }
            SetDisplay(mark, shown);
        }

        // While another page is open the slots are made a few per frame, so neither loading a profile nor opening the bank waits for all of them.
        private const int MadePerFrame = 40;
        private IVisualElementScheduledItem making;

        private void MakeSlotsInAdvance()
        {
            if (making == null) making = root.schedule.Execute(MakeSome).Every(0); else making.Resume();
        }

        private void MakeSome()
        {
            if (inventory != null) GrowGrid(MadePerFrame);
            if (inventory == null || slotViews.Count >= SlotsNeeded) making.Pause();
        }
    }
}
