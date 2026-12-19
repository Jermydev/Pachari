using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>One calm line under the top bar while the game cannot be saved. It goes away by itself when a save works again.</summary>
    public partial class MainScreenController
    {
        private Label saveProblem;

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

        private void ShowSaveProblem() => SetDisplay(saveProblem, game != null && currentSession != null && game.IsSaveFailing);
    }
}
