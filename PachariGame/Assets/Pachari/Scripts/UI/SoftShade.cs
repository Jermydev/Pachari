using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>A dark breath without an edge behind words that stand on a painting (soft-shade in Painted.uss, only on the computer).</summary>
    internal static class SoftShade
    {
        private const string ClassName = "soft-shade";

        /// <summary>Lays it behind everything in the part; one is enough.</summary>
        internal static void Behind(VisualElement part)
        {
            foreach (var child in part.Children()) if (child.ClassListContains(ClassName)) return;
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.AddToClassList(ClassName);
            part.Insert(0, shade);
        }
    }
}
