using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Pachari.Desk
{
    /// <summary>What Windows asks of the game.</summary>
    public enum DeskCall { Open, Quit, WindowsCloses }

    /// <summary>
    /// The Windows messages, the game's window, and Windows shutting down, with nothing but what Windows itself offers. It has
    /// a thread and an invisible window of its own. What Windows asks waits in <see cref="Calls"/> until the game looks.
    /// Windows shows a message only for an icon next to the clock, so there is one while a message shows, and never otherwise.
    /// Only in a Windows build; elsewhere it does nothing.
    /// </summary>
    public static class WindowsDesk
    {
        public static readonly ConcurrentQueue<DeskCall> Calls = new();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        public static bool Available => true;
#else
        public static bool Available => false;
#endif

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const uint IconId = 1, FromIcon = 0x8001, Work = 0x8002;
        private const int MessageMilliseconds = 12000; // the icon of a message leaves after this at the latest
        private static readonly ConcurrentQueue<Action> orders = new();
        private static readonly ManualResetEventSlim saved = new(false);
        private static WindowProc proc; // kept, or the garbage collector takes it while Windows still calls it
        private static Thread thread;
        private static IntPtr window;
        private static uint taskbarCreated;
        private static volatile bool shown; // the icon is there
        private static string notePath, product = "Pachari";
        private static volatile bool ready;

        /// <summary>Once, when the game starts.</summary>
        /// <param name="noteFile">Where the icon is written down, so one left behind by a crash can be taken away.</param>
        public static void Prepare(string productName, string noteFile)
        {
            (product, notePath) = (productName, noteFile);
            Order(RemoveLeftover); // starts the thread too, so the game hears when Windows shuts down
        }

        /// <summary>A Windows message. Its icon goes with it.</summary>
        public static void Say(string title, string text) => Order(() =>
        {
            Add();
            var note = Note(0x10);
            note.szInfoTitle = Cut(title, 63);
            note.szInfo = Cut(text, 255);
            note.dwInfoFlags = 0x4 | 0x20 | 0x10 | 0x80; // the game's picture, large, no Windows sound (the game has its own), not in quiet hours
            note.hBalloonIcon = OwnIcon(small: false);
            Tell(1, note);
            SetTimer(window, (IntPtr)1, MessageMilliseconds, IntPtr.Zero);
        });

        /// <summary>The game is saved: Windows may close it now.</summary>
        public static void Saved() => saved.Set();

        /// <summary>The icon goes, and the thread with it. Waits a moment for both.</summary>
        public static void Close()
        {
            if (thread == null) return;
            Order(() => { Remove(); DestroyWindow(window); });
            thread.Join(1500);
            thread = null;
        }

        // ---- The game's own window ----

        private static IntPtr gameWindow;

        internal static IntPtr GameWindow()
        {
            if (gameWindow != IntPtr.Zero) return gameWindow;
            for (var found = IntPtr.Zero; (found = FindWindowEx(IntPtr.Zero, found, "UnityWndClass", null)) != IntPtr.Zero;)
            {
                GetWindowThreadProcessId(found, out uint owner);
                if (owner == GetCurrentProcessId()) return gameWindow = found;
            }
            return IntPtr.Zero;
        }

        /// <summary>Nothing of the window can be seen: it is minimized or hidden.</summary>
        public static bool IsWindowGone() => GameWindow() is var w && w != IntPtr.Zero && (!IsWindowVisible(w) || IsIconic(w));

        /// <summary>Brings the window back and to the front, from wherever it is.</summary>
        public static void OpenWindow()
        {
            if (GameWindow() == IntPtr.Zero) return;
            ShowWindowAsync(gameWindow, IsIconic(gameWindow) ? 9 : 5);
            SetForegroundWindow(gameWindow);
        }

        // ---- The thread ----

        internal static void Order(Action what)
        {
            orders.Enqueue(what);
            if (thread == null)
            {
                ready = false;
                thread = new Thread(Run) { IsBackground = true, Name = "Windows desk" };
                thread.Start();
            }
            if (ready) PostMessage(window, Work, IntPtr.Zero, IntPtr.Zero);
        }

        private static void Run()
        {
            try
            {
                proc = OnMessage;
                var kind = new WndClassEx { cbSize = (uint)Marshal.SizeOf<WndClassEx>(), lpfnWndProc = proc, hInstance = GetModuleHandle(null), lpszClassName = "PachariDesk_" + product };
                RegisterClassEx(ref kind);
                // An ordinary window that is never shown: Windows tells only those that it shuts down or that the taskbar is new.
                window = CreateWindowEx(0x80, kind.lpszClassName, product, 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, kind.hInstance, IntPtr.Zero);
                if (window == IntPtr.Zero) return;
                taskbarCreated = RegisterWindowMessage("TaskbarCreated");
                ready = true;
                DoOrders();
                while (GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref message);
                    DispatchMessage(ref message);
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
            finally { ready = false; }
        }

        private static void DoOrders()
        {
            while (orders.TryDequeue(out var order))
            {
                try { order(); } catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
        }

        [AOT.MonoPInvokeCallback(typeof(WindowProc))]
        private static IntPtr OnMessage(IntPtr hWnd, uint message, IntPtr w, IntPtr l)
        {
            switch (message)
            {
                case Work: DoOrders(); return IntPtr.Zero;
                case FromIcon: OnIcon((uint)(l.ToInt64() & 0xFFFF)); return IntPtr.Zero;
                case 0x0113: // timer: the message had its time
                    KillTimer(hWnd, (IntPtr)1);
                    Remove();
                    return IntPtr.Zero;
                case 0x0011: // Windows asks whether it may close: yes, and the game saves
                    saved.Reset();
                    Calls.Enqueue(DeskCall.WindowsCloses);
                    return (IntPtr)1;
                case 0x0016:
                    if (w == IntPtr.Zero) return IntPtr.Zero; // another program said no
                    Remove();
                    saved.Wait(4000);
                    Calls.Enqueue(DeskCall.Quit);
                    return IntPtr.Zero;
                case 0x0002: PostQuitMessage(0); return IntPtr.Zero;
            }
            if (message == taskbarCreated && message != 0) { bool again = shown; shown = false; if (again) Add(); TaskbarIcon.Forget(); } // Explorer started again
            return DefWindowProc(hWnd, message, w, l);
        }

        private static void OnIcon(uint what)
        {
            switch (what)
            {
                case 0x400: case 0x401: OpenNow(); break; // a click, or Enter
                case 0x405: OpenNow(); Remove(); break; // the message was clicked
                case 0x403: case 0x404: Remove(); break; // the message is gone
            }
        }

        private static void OpenNow()
        {
            OpenWindow(); // from here, because Windows lets only the program that was clicked come to the front
            Calls.Enqueue(DeskCall.Open);
        }

        private static void Add()
        {
            if (shown) return;
            var note = Note(0x1 | 0x2 | 0x4 | 0x80);
            if (!Tell(0, note)) { Tell(2, note); if (!Tell(0, note)) return; }
            shown = true;
            note.uVersion = 4;
            Tell(4, note);
            Try(() => File.WriteAllText(notePath, string.Format(CultureInfo.InvariantCulture, "{0} {1}", window.ToInt64(), GetCurrentProcessId())));
        }

        private static void Remove()
        {
            if (!shown) return;
            Tell(2, Note(0));
            shown = false;
            Try(() => File.Delete(notePath));
        }

        /// <summary>A crash during a message can leave its icon next to the clock until the mouse passes over it. The next start takes it away.</summary>
        private static void RemoveLeftover() => Try(() =>
        {
            if (!File.Exists(notePath)) return;
            var parts = File.ReadAllText(notePath).Split(' ');
            if (parts.Length < 1 || !long.TryParse(parts[0], out long old) ) { File.Delete(notePath); return; }
            if (IsWindow((IntPtr)old)) return; // that game still runs
            var note = Note(0);
            note.hWnd = (IntPtr)old;
            Tell(2, note);
            File.Delete(notePath);
        });

        private static void Try(Action what)
        {
            try { what(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }

        private static NotifyIconData Note(uint parts) => new()
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(), hWnd = window, uID = IconId, uFlags = parts, uCallbackMessage = FromIcon,
            hIcon = OwnIcon(small: true), szTip = Cut(product, 127), szInfo = "", szInfoTitle = "",
        };

        private static IntPtr largeIcon, smallIcon;
        // The picture of the exe itself.
        private static IntPtr OwnIcon(bool small)
        {
            if (smallIcon == IntPtr.Zero && Process.GetCurrentProcess().MainModule?.FileName is { } path) ExtractIconEx(path, 0, out largeIcon, out smallIcon, 1);
            return small ? smallIcon : largeIcon;
        }

        private static bool Tell(uint what, NotifyIconData note) => Shell_NotifyIcon(what, ref note);
        private static string Cut(string text, int most) => text.Length <= most ? text : text.Substring(0, most - 1) + "…";

        // ---- Windows ----

        private delegate IntPtr WindowProc(IntPtr hWnd, uint message, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr hWnd; public uint message; public IntPtr w, l; public uint time; public int x, y; public uint extra; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WndClassEx
        {
            public uint cbSize, style; public WindowProc lpfnWndProc; public int cbClsExtra, cbWndExtra; public IntPtr hInstance, hIcon, hCursor, hbrBackground;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszMenuName; [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName; public IntPtr hIconSm;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NotifyIconData
        {
            public uint cbSize; public IntPtr hWnd; public uint uID, uFlags, uCallbackMessage; public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public uint dwState, dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public uint uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public uint dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint what, ref NotifyIconData data);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconEx(string file, int index, out IntPtr large, out IntPtr small, uint count);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterClassExW")] private static extern ushort RegisterClassEx(ref WndClassEx kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")] private static extern IntPtr CreateWindowEx(uint extra, string kind, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern IntPtr DefWindowProc(IntPtr hWnd, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", EntryPoint = "GetMessageW")] private static extern int GetMessage(out Message message, IntPtr hWnd, uint from, uint to);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Message message);
        [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern IntPtr DispatchMessage(ref Message message);
        [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr hWnd, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] private static extern IntPtr SetTimer(IntPtr hWnd, IntPtr id, uint milliseconds, IntPtr function);
        [DllImport("user32.dll")] private static extern bool KillTimer(IntPtr hWnd, IntPtr id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint process);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hWnd, int how);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
#else
        public static void Prepare(string productName, string noteFile) { }
        public static void Say(string title, string text) { }
        public static void Saved() { }
        public static void Close() { }
        public static bool IsWindowGone() => false;
        public static void OpenWindow() { }
#endif
    }
}
