using UnityEditor;

namespace Pachari.Editor
{
    /// <summary>Pachari > Phone Layout Preview: shows the phone layout in the editor's Game view, even in Play Mode.</summary>
    public static class PhoneLayoutPreview
    {
        private const string MenuPath = "Pachari/Phone Layout Preview";

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            bool on = !EditorPrefs.GetBool(global::Pachari.UI.MainScreenController.PhonePreviewPref, false);
            EditorPrefs.SetBool(global::Pachari.UI.MainScreenController.PhonePreviewPref, on);
            Menu.SetChecked(MenuPath, on);
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(global::Pachari.UI.MainScreenController.PhonePreviewPref, false));
            return true;
        }
    }
}
