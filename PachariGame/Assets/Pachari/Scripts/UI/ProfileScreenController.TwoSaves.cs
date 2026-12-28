using System;
using System.Collections.Generic;
using System.Linq;
using Pachari.Save;
using Pachari.Skills;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// One profile played on two PCs without Steam Cloud keeping up: the slot says so, and a window shows both saves
    /// with their time and levels. Nothing is overwritten until the player picks (see SaveSystem.FindClash).
    /// </summary>
    public partial class ProfileScreenController
    {
        private VisualElement twoSaves;
        private int notWritten = -1; // the slot whose pick did not reach the disk just now

        private void FillClashCard(int slot, SaveClash clash, VisualElement top, VisualElement buttons)
        {
            AddText(top, clash.Other.profileName, "slot__name");
            AddText(top, clash.DeletedElsewhere ? "Deleted on another PC" : "Played on two PCs", "slot__stats");
            if (slot == notWritten) AddText(top, "Your game cannot be saved right now. Check that your disk is not full.", "slot__note");
            else AddText(top, clash.DeletedElsewhere ? "This PC still has it." : "The two saves do not match.", "slot__line");
            var choose = new Button(() => ShowTwoSaves(slot, clash)) { text = "Choose a save" };
            choose.AddToClassList("button");
            choose.AddToClassList("button--primary");
            buttons.Add(choose);
        }

        private void ShowTwoSaves(int slot, SaveClash clash)
        {
            CloseTwoSaves();
            twoSaves = Box("modal");
            var panel = Box("modal__panel", "two-saves");
            AddText(panel, clash.DeletedElsewhere ? "Keep this profile?" : "Which save do you want to keep?", "modal__title");
            AddText(panel, clash.DeletedElsewhere
                ? "This profile was deleted on another PC, but this PC still has it."
                : "This profile was played on two PCs and the saves went different ways. Pick the one to go on with. The other one is replaced on all your PCs.", "modal__body");

            var row = Box("two-saves__row");
            var here = clash.InSlot != null && game.Saves.IsFromHere(clash.InSlot) && !game.Saves.IsFromHere(clash.Other) ? clash.InSlot : clash.Other;
            row.Add(SaveBox(slot, clash, here, true));
            if (!clash.DeletedElsewhere) row.Add(SaveBox(slot, clash, here == clash.Other ? clash.InSlot : clash.Other, false));
            panel.Add(row);

            var later = new Button(CloseTwoSaves) { text = "Decide later", name = "two-saves-close" };
            later.AddToClassList("button");
            later.AddToClassList("modal__button");
            var foot = Box("two-saves__foot");
            if (clash.DeletedElsewhere) foot.Add(SureButton("Delete it here too", "Really delete it?", false, () => Pick(slot, false)));
            foot.Add(later);
            panel.Add(foot);
            twoSaves.Add(panel);
            profileScreen.Add(twoSaves);
            later.Focus();
        }

        private void CloseTwoSaves()
        {
            twoSaves?.RemoveFromHierarchy();
            twoSaves = null;
        }

        private VisualElement SaveBox(int slot, SaveClash clash, SaveData data, bool here)
        {
            var box = Box("two-saves__save");
            bool last = clash.InSlot == null || data.lastSavedUtcTicks == Math.Max(clash.InSlot.lastSavedUtcTicks, clash.Other.lastSavedUtcTicks);
            AddText(box, here ? "ON THIS PC" : "FROM ANOTHER PC", "slot__label");
            AddText(box, data.profileName, "slot__name");
            AddText(box, $"Total level {TotalLevel(data, out _):N0}   ·   {data.gold:N0} gold", "slot__stats");
            AddText(box, $"Played {data.LastSavedUtc.ToLocalTime().ToString("MMM d, yyyy, h:mm tt", System.Globalization.CultureInfo.InvariantCulture)}{(last && clash.InSlot != null ? "  (the last one)" : "")}", "slot__line");
            if (data.statistics != null) AddText(box, $"{PlayTime(data.statistics.playtimeSeconds)} played in all", "slot__line");
            foreach (string line in BestSkills(data, 4)) AddText(box, line, "slot__line");
            box.Add(SureButton("Keep this one", "Sure? Keep this one", true, () => Pick(slot, data == clash.Other)));
            return box;
        }

        private void Pick(int slot, bool takeOther)
        {
            notWritten = -1;
            try { game.Saves.Settle(slot, takeOther); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                notWritten = slot; // both saves are still there, and the card asks again
                UnityEngine.Debug.LogError($"Could not settle the two saves of slot {slot + 1}: {e}");
            }
            CloseTwoSaves();
            Refresh();
            slotList[slot].Q<Button>(className: "button--primary")?.Focus(); // not on Delete, for whoever presses A once more
        }

        /// <summary>Two clicks, like deleting a profile: the first arms it for 3 seconds.</summary>
        private static Button SureButton(string text, string sure, bool primary, Action action)
        {
            var button = new Button { text = text };
            button.AddToClassList("button");
            if (primary) button.AddToClassList("button--primary");
            bool armed = false;
            button.clicked += () =>
            {
                if (armed) { action(); return; }
                armed = true;
                button.text = sure;
                button.AddToClassList("button--danger");
                button.schedule.Execute(() =>
                {
                    armed = false;
                    button.text = text;
                    button.RemoveFromClassList("button--danger");
                }).ExecuteLater(3000);
            };
            return button;
        }

        private IEnumerable<string> BestSkills(SaveData data, int count)
        {
            if (game.Database == null || data.skills == null) yield break;
            foreach (var entry in data.skills.Where(s => s.xp > 0).OrderByDescending(s => s.xp).Take(count))
            {
                var skill = game.Database.Get(entry.id);
                if (skill != null) yield return $"{skill.DisplayName}  {XpTable.LevelForXp(entry.xp)}";
            }
        }

        private static string PlayTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return time.TotalHours >= 1 ? $"{(long)time.TotalHours:N0} h {time.Minutes} min" : $"{time.Minutes} min";
        }

        private static VisualElement Box(params string[] classes)
        {
            var box = new VisualElement();
            foreach (string name in classes) box.AddToClassList(name);
            return box;
        }
    }
}
