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
    /// </summary>
    public static class SmallWindowPlatform
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Edges edges);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint otherwise);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int what, out Edges edges, int size);
        [StructLayout(LayoutKind.Sequential)] private struct Edges
        {
            public int left, top, right, bottom;
            public RectInt Rect => new(left, top, right - left, bottom - top);
        }
        [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int size; public Edges all, withoutTaskbar; public uint flags; }
        private const int SeenEdges = 9;
        private const uint NearestMonitor = 2;
        private static readonly IntPtr TopMost = new(-1), NotTopMost = new(-2);
        private const uint NoSize = 0x0001, ShowWindow = 0x0040;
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
            var screen = new MonitorInfo { size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetWindowRect(window, out var whole) || !GetMonitorInfo(MonitorFromWindow(window, NearestMonitor), ref screen)) return;
            if (DwmGetWindowAttribute(window, SeenEdges, out var seen, Marshal.SizeOf<Edges>()) != 0) seen = whole;
            var place = SmallWindow.StripPlace(whole.Rect, seen.Rect, screen.withoutTaskbar.Rect, atTop);
            SetWindowPos(window, TopMost, place.x, place.y, 0, 0, NoSize | ShowWindow);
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
