using System;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>One calm line under the top bar while the game cannot be saved. It goes away by itself when a save works again.</summary>
    public partial class MainScreenController
    {
        private Label saveProblem;
        private VisualElement leaveQuestion;

        private void SetupSaveProblem(VisualElement root)
        {
            saveProblem?.RemoveFromHierarchy();
            saveProblem = null;
            var header = root.Q("header");
            if (header?.parent == null) return;
            saveProblem = new Label("Your game cannot be saved right now. Check that your disk is not full. Pachari keeps trying.")
                { name = "save-problem", pickingMode = PickingMode.Ignore };
            saveProblem.AddToClassList("save-problem");
            header.parent.Insert(header.parent.IndexOf(header) + 1, saveProblem);
            ShowSaveProblem();
            saveProblem.schedule.Execute(ShowSaveProblem).Every(500);
        }

        /// <summary>Back to the title screen. Leaving drops what is not on the disk, so when saving fails the player decides.</summary>
        private void LeaveProfile()
        {
            if (game == null) return;
            if (currentSession == null || game.TrySave()) { game.ExitToProfiles(); return; }
            AskFirst("Your progress can't be saved right now. Leave anyway?",
                "Everything since the last time it worked would be lost. Check that your disk is not full. Pachari keeps trying while you stay.",
                "Stay", "Leave anyway", () => game.ExitToProfiles());
        }

        /// <summary>A question in the middle of the screen, about something that cannot be taken back. Escape is a no.</summary>
        private void AskFirst(string question, string note, string no, string yes, Action onYes)
        {
            CloseLeaveQuestion();
            SetMoreMenuOpen(false);
            var shade = leaveQuestion = RecordElement(uiRoot, new VisualElement { name = "leave-question", focusable = true }, "shade");
            var panel = RecordElement(shade, new VisualElement(), "panel");
            panel.AddToClassList("leave-question");
            RecordLabel(panel, question, "title").AddToClassList("leave-question__title");
            RecordLabel(panel, note, "note")
                .AddToClassList("leave-question__text");
            var buttons = new VisualElement();
            buttons.AddToClassList("leave-question__buttons");
            panel.Add(buttons);
            var stay = RecordButton(buttons, no, CloseLeaveQuestion);
            stay.name = "leave-stay";
            stay.AddToClassList("button--primary");
            RecordButton(buttons, yes, () => { CloseLeaveQuestion(); onYes(); }).name = "leave-anyway";
            shade.Focus();
        }

        private void CloseLeaveQuestion()
        {
            leaveQuestion?.RemoveFromHierarchy();
            leaveQuestion = null;
        }

        private void ShowSaveProblem() => SetDisplay(saveProblem, game != null && currentSession != null && game.IsSaveFailing);
    }
}
