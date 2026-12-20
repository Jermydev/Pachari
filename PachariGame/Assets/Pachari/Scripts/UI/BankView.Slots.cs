using System.Collections.Generic;
using Pachari.Game;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// Draws the bank's slots. With hundreds of items, writing every slot in one frame made each letter of a search stutter
    /// (60 to 90 ms with 813 items), so the slots on screen are drawn at once and the others over the next frames.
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
            float top = all ? 0 : scroll.scrollOffset.y - Margin, bottom = all ? 0 : scroll.scrollOffset.y + scroll.contentViewport.layout.height + Margin;
            bool measured = !all && !float.IsNaN(bottom) && bottom > top + 2 * Margin && slotViews[0].Root.layout.height > 0;
            for (int i = 0; i < slotViews.Count; i++)
            {
                var place = slotViews[i].Root.layout;
                // A slot that has no place yet (hidden until now) counts as on screen when it is one of the first.
                bool near = all || (measured && place.height > 0 ? place.yMax > top && place.yMin < bottom : i < AllAtOnce);
                if (near) DrawSlot(i); else waiting.Enqueue(i);
            }
            if (waiting.Count == 0) { drawing?.Pause(); return; }
            if (drawing == null) drawing = root.schedule.Execute(DrawWaiting).Every(0); else drawing.Resume();
        }

        private void DrawWaiting()
        {
            for (int n = 0; n < PerFrame && waiting.Count > 0; n++) DrawSlot(waiting.Dequeue());
            if (waiting.Count == 0 || inventory == null) { waiting.Clear(); drawing.Pause(); }
        }

        private void DrawSlot(int index)
        {
            if (index >= slotViews.Count || inventory == null) return;
            var view = slotViews[index];
            if (index >= shown.Count)
            {
                SetGroupClass(view.Root, null);
                GearLook.Mark(view.Root, null);
                view.Root.AddToClassList("bank-slot--empty");
                view.Root.RemoveFromClassList("bank-slot--selected");
                view.Name.text = "";
                view.Count.text = "";
                SetIcon(view.Icon, null);
                SetShown(view.LockMark, false);
                SetShown(view.SellMark, false);
                return;
            }
            var entry = shown[index];
            var item = database?.FindItem(entry.Id);
            var skill = SkillFor(entry.Id, item);
            view.Root.RemoveFromClassList("bank-slot--empty");
            SetGroupClass(view.Root, skill != null ? GroupClass(skill.Group) : null);
            GearLook.Mark(view.Root, item);
            view.Root.EnableInClassList("bank-slot--selected", entry.Id == selectedItemId);
            view.Name.text = entry.Name;
            view.Count.text = ShortCount(entry.Count);
            SetIcon(view.Icon, item != null ? ImageFor(item) : null);
            SetShown(view.LockMark, inventory.IsLocked(entry.Id));
            SetShown(view.SellMark, inventory.Marks.IsAutoSell(entry.Id));
        }
    }
}
