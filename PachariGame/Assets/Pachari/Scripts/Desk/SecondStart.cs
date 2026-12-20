using System;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
#endif

namespace Pachari.Desk
{
    /// <summary>
    /// The game is started while it runs already (two clicks too many on a slow PC, or it was minimized). Two games would
    /// write the same saves, so the first one comes to the front and the second one goes. Only in a Windows build.
    /// </summary>
    public static class SecondStart
    {
        /// <summary>A start option for trying things out with two games on one PC.</summary>
        public const string Allow = "-second";

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int AlreadyThere = 183, LongestWait = 5000, Step = 100;
        private static IntPtr mark; // Windows takes it away with the game, also after a crash

        /// <summary>True if this start should end because the game runs already.</summary>
        public static bool ShouldGo(string productName)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Allow) >= 0) return false;
            for (int waited = 0; ; waited += Step)
            {
                mark = CreateMutex(IntPtr.Zero, false, "Pachari_runs_" + productName);
                if (Marshal.GetLastWin32Error() != AlreadyThere) { Application.quitting += Release; return false; }
                if (Wake(productName)) { Release(); return true; }
                // No window: it is just closing. Its place is free in a moment.
                if (waited >= LongestWait) return false;
                Release();
                Thread.Sleep(Step);
            }
        }

        private static void Release()
        {
            if (mark != IntPtr.Zero) CloseHandle(mark);
            mark = IntPtr.Zero;
        }

        private static bool Wake(string productName)
        {
            if (ClockIcon.WakeHiddenGame()) return true;
            for (var window = IntPtr.Zero; (window = FindWindowEx(IntPtr.Zero, window, "UnityWndClass", productName)) != IntPtr.Zero;)
            {
                GetWindowThreadProcessId(window, out uint owner);
                if (owner == GetCurrentProcessId() || !IsWindowVisible(window)) continue;
                AllowSetForegroundWindow(owner);
                if (IsIconic(window)) ShowWindowAsync(window, 9);
                SetForegroundWindow(window);
                return true;
            }
            return false;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateMutexW")] private static extern IntPtr CreateMutex(IntPtr security, bool own, string name);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint process);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
#else
        public static bool ShouldGo(string productName) => false;
#endif
    }
}
