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
    /// </summary>
    public sealed partial class BankView
    {
        private const int AllAtOnce = 120, PerFrame = 60;
        private const float Margin = 160f; // a row more than what is on screen, so a small scroll finds them drawn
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
            for (int i = 0; i < slotViews.Count; i++)
            {
                bool near = all || IsNear(i, onScreen);
                ShowContent(slotViews[i], near);
                if (near) DrawSlot(i); else if (slotViews[i].Drawn != StateOf(i)) waiting.Enqueue(i);
            }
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
            SetDisplay(view.Icon, shown);
            SetDisplay(view.Name, shown);
            SetDisplay(view.Count, shown);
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
            var onScreen = OnScreen(watched);
            if (!onScreen.measured) return;
            for (int i = 0; i < slotViews.Count; i++) ShowContent(slotViews[i], IsNear(i, onScreen));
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
                SetIcon(view.Icon, null);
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
            view.Count.text = state.Count == 1 && item?.IsEquipment == true ? "" : ShortCount(state.Count); // one sword needs no "1"
            SetIcon(view.Icon, item != null ? ImageFor(item) : null);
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
