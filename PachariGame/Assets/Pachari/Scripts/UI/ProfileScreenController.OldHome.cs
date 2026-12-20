using Pachari.Save;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    public partial class ProfileScreenController
    {
        /// <summary>
        /// The saves of an older version could not be copied (a full disk, as a rule). Shown instead of the slots: empty ones
        /// would look as if everything was gone, and a new profile would take the old ones' place.
        /// </summary>
        private void ShowOldSavesWait()
        {
            var card = Box("slot");
            var top = Box();
            AddText(top, "Your saves are safe", "slot__name");
            AddText(top, "This version keeps saves in a new folder, but copying your old ones did not work. Make some room on your disk and try again.", "slot__note");
            AddText(top, OldHome.OldSaves, "slot__note");
            card.Add(top);
            var buttons = Box("slot__buttons");
            var again = new Button(() => { OldHome.Move(); Refresh(); }) { text = "Try again" };
            again.AddToClassList("button");
            again.AddToClassList("button--primary");
            buttons.Add(again);
            buttons.Add(SureButton("Play without them", "Sure? Play without them", false, () => { OldHome.LeaveThem(); Refresh(); }));
            card.Add(buttons);
            slotList.Add(card);
        }
    }
}
