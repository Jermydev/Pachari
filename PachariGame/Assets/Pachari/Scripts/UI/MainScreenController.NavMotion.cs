using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The pictures in the top bar come alive under the mouse: the fire flickers, the chest bounces, the awning sways.
    /// Two classes take turns and the stylesheet (WoodTheme.uss, only with "Screen effects" on) glides between them,
    /// so nothing runs and nothing is made while the mouse is elsewhere.
    /// </summary>
    public partial class MainScreenController
    {
        private const string NavMoveA = "nav-move--a", NavMoveB = "nav-move--b";
        private const long NavMoveMs = 150;

        internal static void AddNavMotion(VisualElement tile, VisualElement icon)
        {
            bool first = false;
            var timer = icon.schedule.Execute(() =>
            {
                first = !first;
                icon.EnableInClassList(NavMoveA, first);
                icon.EnableInClassList(NavMoveB, !first);
            }).Every(NavMoveMs);
            timer.Pause();
            tile.RegisterCallback<PointerEnterEvent>(_ => { if (Pachari.Game.GameSettings.ScreenEffects) timer.Resume(); });
            tile.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                timer.Pause();
                icon.RemoveFromClassList(NavMoveA);
                icon.RemoveFromClassList(NavMoveB);
            });
        }
    }
}
