using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Pachari.Game
{
    /// <summary>
    /// Makes the real window a strip and keeps it on top of other windows. The Windows calls only exist in a
    /// Windows game build, never in the editor, and no extra packages are used. Elsewhere it only changes the size.
    /// NEEDS A CHECK IN A REAL BUILD: the editor cannot test any of this.
    /// </summary>
    public static class SmallWindowPlatform
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        private static readonly IntPtr TopMost = new(-1), NotTopMost = new(-2);
        private const uint NoSize = 0x0001, ShowWindow = 0x0040;
#endif

        /// <summary>True when "always on top" can work (a Windows game build).</summary>
        public static bool CanStayOnTop =>
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>Turns the window into the strip. Remembers the window it was.</summary>
        public static void Enter(bool atTop)
        {
            if (Application.isEditor) return; // the editor only previews the layout
            if (string.IsNullOrEmpty(GameSettings.PreviousWindow))
                GameSettings.PreviousWindow = SmallWindow.Remember(Screen.width, Screen.height, Screen.fullScreenMode);
            int monitorWidth = Screen.currentResolution.width, monitorHeight = Screen.currentResolution.height;
            Screen.SetResolution(SmallWindow.StripWidth(monitorWidth), SmallWindow.StripHeight, FullScreenMode.Windowed);
        }

        /// <summary>Puts the strip at its edge and on top. Run a moment after Enter, once the window has its new size.</summary>
        public static void Place(bool atTop)
        {
            if (Application.isEditor) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var window = GetActiveWindow();
            if (window == IntPtr.Zero) return;
            int top = SmallWindow.StripTop(Screen.currentResolution.height, atTop);
            SetWindowPos(window, TopMost, 0, top, 0, 0, NoSize | ShowWindow);
#endif
        }

        /// <summary>Brings back the window as it was before the strip, and stops staying on top.</summary>
        public static void Leave()
        {
            if (Application.isEditor) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var window = GetActiveWindow();
            if (window != IntPtr.Zero) SetWindowPos(window, NotTopMost, 0, 0, 0, 0, 0x0001 | 0x0002 | ShowWindow);
#endif
            if (SmallWindow.TryRecall(GameSettings.PreviousWindow, out int w, out int h, out var mode))
                Screen.SetResolution(w, h, mode);
            else
                GameSettings.ApplyDisplayMode();
            GameSettings.PreviousWindow = "";
        }
    }
}
