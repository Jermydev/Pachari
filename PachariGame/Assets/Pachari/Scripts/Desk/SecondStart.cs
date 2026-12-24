using System;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Process = System.Diagnostics.Process;
#endif

namespace Pachari.Desk
{
    /// <summary>
    /// The game is started while it runs already (two clicks too many on a slow PC, or it was minimized). Two games would
    /// write the same saves, so the first one comes to the front and the second one ends before it has touched a file. One that
    /// cannot be seen (older versions could hide next to the clock, or it hangs) is only named. Only in a Windows build.
    /// </summary>
    public static class SecondStart
    {
        /// <summary>A start option for trying things out with two games on one PC.</summary>
        public const string Allow = "-second";

        private const int AlreadyThere = 183, Refused = 5; // Windows' numbers

        /// <summary>
        /// What Windows said about the mark means that a game holds it. One that was started as administrator lets nobody else
        /// at its mark. Any other error says nothing about a second game, and nobody is kept out for it.
        /// </summary>
        internal static bool IsTaken(bool hasMark, int error) => error == AlreadyThere || !hasMark && error == Refused;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int LongestWait = 5000, Step = 100;
        private static IntPtr mark; // Windows takes it away with the game, also after a crash

        /// <summary>Before anything reads or writes a save: ends this start if the game runs already.</summary>
        public static void EndIfRunning()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Allow) >= 0) return;
            string name = Application.productName;
            var first = Look(name);
            if (first == First.None) return;
            Debug.Log("The game runs already: this start ends.");
            if (first == First.Unseen && !Application.isBatchMode) MessageBox(IntPtr.Zero, name + " is already running. Quit it first.", name, 0x40 | 0x10000);
            Process.GetCurrentProcess().Kill(); // at once: an ordinary end would still open the title screen and the saves
        }

        private enum First { None, InFront, Unseen }

        private static First Look(string productName)
        {
            for (int waited = 0; ; waited += Step)
            {
                mark = CreateMutex(IntPtr.Zero, false, "Pachari_runs_" + productName);
                int error = Marshal.GetLastWin32Error();
                bool taken = IsTaken(mark != IntPtr.Zero, error);
                if (!taken && !IsHidden(productName)) { Application.quitting += Release; return First.None; }
                if (taken && Wake(productName)) { Release(); return First.InFront; }
                // No window: it is just closing, and its place is free in a moment. Or it is hidden, and stays.
                Release();
                if (waited >= LongestWait) return First.Unseen;
                Thread.Sleep(Step);
            }
        }

        /// <summary>Versions up to December 23, 2026 went on without a window when it was closed, behind an icon with this window of its own.</summary>
        private static bool IsHidden(string productName) => FindWindowEx(IntPtr.Zero, IntPtr.Zero, "PachariClockIcon_" + productName, null) != IntPtr.Zero;

        private static void Release()
        {
            if (mark != IntPtr.Zero) CloseHandle(mark);
            mark = IntPtr.Zero;
        }

        private static bool Wake(string productName)
        {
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
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")] private static extern int MessageBox(IntPtr owner, string text, string title, uint kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint process);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int how);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
#else
        public static void EndIfRunning() { }
#endif
    }
}
