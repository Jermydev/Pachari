using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Pachari.Desk
{
    /// <summary>What the player (or Windows) did with the icon.</summary>
    public enum IconClick { Open, MuteMusic, Quit, WindowsCloses }

    /// <summary>
    /// The icon next to the Windows clock and the Windows messages, with nothing but what Windows itself offers
    /// (Shell_NotifyIcon). It has a thread and an invisible window of its own, so the game goes on while its menu is open.
    /// What is clicked waits in <see cref="Clicks"/> until the game asks. Only in a Windows build; elsewhere it does nothing.
    /// </summary>
    public static class ClockIcon
    {
        public static readonly ConcurrentQueue<IconClick> Clicks = new();
        /// <summary>For the tick in the icon's menu. Set by the game.</summary>
        public static volatile bool MusicMuted;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        public static bool Available => true;
#else
        public static bool Available => false;
#endif

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const uint IconId = 1, FromIcon = 0x8001, Work = 0x8002, OpenPlease = 0x8003;
        private const int AloneMilliseconds = 12000; // an icon that only came for a message leaves after this
        private static readonly ConcurrentQueue<Action> orders = new();
        private static readonly ManualResetEventSlim saved = new(false);
        private static WindowProc proc; // kept, or the garbage collector takes it while Windows still calls it
        private static Thread thread;
        private static IntPtr window, picture;
        private static uint taskbarCreated;
        private static volatile bool shown; // the icon is there
        private static bool wanted; // the player wants it there
        private static string tip = "", notePath;
        private static volatile bool ready, gameHidden;

        private static string ClassName => "PachariClockIcon_" + product;
        private static string product = "Pachari";

        /// <summary>Once, when the game starts.</summary>
        /// <param name="productName">Copies with another name never answer for each other.</param>
        /// <param name="noteFile">Where the icon is written down, so one left behind by a crash can be taken away.</param>
        public static void Prepare(string productName, string noteFile)
        {
            (product, notePath) = (productName, noteFile);
            RemoveLeftover();
        }

        /// <summary>The player started the game while it was hidden in the icon: that one opens. True if this one should go.</summary>
        public static bool WakeHiddenGame()
        {
            for (var other = IntPtr.Zero; (other = FindWindowEx(IntPtr.Zero, other, ClassName, null)) != IntPtr.Zero;)
            {
                GetWindowThreadProcessId(other, out uint owner);
                if (owner == GetCurrentProcessId()) continue;
                AllowSetForegroundWindow(owner);
                if (SendMessageTimeout(other, OpenPlease, IntPtr.Zero, IntPtr.Zero, 2, 3000, out var answer) != IntPtr.Zero && answer == (IntPtr)1) return true;
            }
            return false;
        }

        /// <param name="png">A square picture; null or unreadable shows the game's own icon.</param>
        public static void SetPicture(byte[] png) => Order(() =>
        {
            if (png != null) picture = CreateIconFromResourceEx(png, (uint)png.Length, true, 0x00030000, 32, 32, 0);
            if (shown) Tell(1, Note(0x2));
        });

        /// <summary>The icon stays next to the clock, or goes.</summary>
        public static void Show(bool on) => Order(() => { wanted = on; if (on) Add(); else Remove(); });

        public static void SetTip(string text) => Order(() => { tip = text ?? ""; if (shown) Tell(1, Note(0x4 | 0x80)); });

        /// <summary>A Windows message. Without the icon, one comes along for as long as the message is there.</summary>
        public static void Say(string title, string text) => Order(() =>
        {
            Add();
            var note = Note(0x10);
            note.szInfoTitle = Cut(title, 63);
            note.szInfo = Cut(text, 255);
            note.dwInfoFlags = 0x4 | 0x20 | 0x10 | 0x80; // the game's picture, large, no Windows sound (the game has its own), not in quiet hours
            note.hBalloonIcon = picture != IntPtr.Zero ? picture : OwnIcon();
            Tell(1, note);
            if (!wanted) SetTimer(window, (IntPtr)1, AloneMilliseconds, IntPtr.Zero);
        });

        public static bool IsShown => shown;

        /// <summary>The game is saved: Windows may close it now.</summary>
        public static void Saved() => saved.Set();

        /// <summary>The icon goes, and the thread with it. Waits a moment for both.</summary>
        public static void Close()
        {
            if (thread == null) return;
            Order(() => { wanted = false; Remove(); DestroyWindow(window); });
            thread.Join(1500);
            thread = null;
        }

        // ---- The game's own window ----

        private static IntPtr gameWindow;

        private static IntPtr GameWindow()
        {
            if (gameWindow != IntPtr.Zero) return gameWindow;
            for (var found = IntPtr.Zero; (found = FindWindowEx(IntPtr.Zero, found, "UnityWndClass", null)) != IntPtr.Zero;)
            {
                GetWindowThreadProcessId(found, out uint owner);
                if (owner == GetCurrentProcessId()) return gameWindow = found;
            }
            return IntPtr.Zero;
        }

        /// <summary>Nothing of the window can be seen: it is hidden or minimized.</summary>
        public static bool IsWindowGone() => GameWindow() is var w && w != IntPtr.Zero && (!IsWindowVisible(w) || IsIconic(w));

        public static void HideWindow()
        {
            if (GameWindow() == IntPtr.Zero) return;
            gameHidden = true;
            ShowWindow(gameWindow, 0);
        }

        /// <summary>Brings the window back and to the front, from wherever it is.</summary>
        public static void OpenWindow()
        {
            gameHidden = false;
            if (GameWindow() == IntPtr.Zero) return;
            ShowWindowAsync(gameWindow, IsIconic(gameWindow) ? 9 : 5);
            SetForegroundWindow(gameWindow);
        }

        /// <summary>Windows is being shut down or the user signs out.</summary>
        public static bool WindowsIsClosing => windowsCloses || GetSystemMetrics(0x2000) != 0;
        private static volatile bool windowsCloses;

        // ---- The icon's thread ----

        private static void Order(Action what)
        {
            orders.Enqueue(what);
            if (thread == null)
            {
                ready = false;
                thread = new Thread(Run) { IsBackground = true, Name = "Clock icon" };
                thread.Start();
            }
            if (ready) PostMessage(window, Work, IntPtr.Zero, IntPtr.Zero);
        }

        private static void Run()
        {
            try
            {
                proc = OnMessage;
                var kind = new WndClassEx { cbSize = (uint)Marshal.SizeOf<WndClassEx>(), lpfnWndProc = proc, hInstance = GetModuleHandle(null), lpszClassName = ClassName };
                RegisterClassEx(ref kind);
                // An ordinary window that is never shown: Windows tells only those that it shuts down or that the taskbar is new.
                window = CreateWindowEx(0x80, ClassName, product, 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, kind.hInstance, IntPtr.Zero);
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
            while (orders.TryDequeue(out var order)) order();
        }

        [AOT.MonoPInvokeCallback(typeof(WindowProc))]
        private static IntPtr OnMessage(IntPtr hWnd, uint message, IntPtr w, IntPtr l)
        {
            switch (message)
            {
                case Work: DoOrders(); return IntPtr.Zero;
                case FromIcon: OnIcon((uint)(l.ToInt64() & 0xFFFF)); return IntPtr.Zero;
                case OpenPlease:
                    if (!gameHidden) return IntPtr.Zero;
                    OpenNow();
                    return (IntPtr)1;
                case 0x0113: // timer: the message had its time
                    KillTimer(hWnd, (IntPtr)1);
                    if (!wanted) Remove();
                    return IntPtr.Zero;
                case 0x0011: // Windows asks whether it may close: yes, and the game saves
                    saved.Reset();
                    windowsCloses = true;
                    Clicks.Enqueue(IconClick.WindowsCloses);
                    return (IntPtr)1;
                case 0x0016:
                    if (w == IntPtr.Zero) { windowsCloses = false; return IntPtr.Zero; } // another program said no
                    Remove();
                    saved.Wait(4000);
                    Clicks.Enqueue(IconClick.Quit);
                    return IntPtr.Zero;
                case 0x0002: PostQuitMessage(0); return IntPtr.Zero;
            }
            if (message == taskbarCreated && message != 0) { bool again = shown; shown = false; if (again) Add(); } // Explorer started again
            return DefWindowProc(hWnd, message, w, l);
        }

        private static void OnIcon(uint what)
        {
            switch (what)
            {
                case 0x400: case 0x401: OpenNow(); break; // a click, or Enter
                case 0x405: OpenNow(); Leave(); break; // the message was clicked
                case 0x403: case 0x404: Leave(); break; // the message is gone
                case 0x7B: Menu(); break;
            }
            static void Leave() { if (!wanted) Remove(); }
        }

        private static void OpenNow()
        {
            OpenWindow(); // from here, because Windows lets only the program that was clicked come to the front
            Clicks.Enqueue(IconClick.Open);
        }

        private static void Menu()
        {
            var menu = CreatePopupMenu();
            AppendMenu(menu, 0, (IntPtr)1, "Open");
            AppendMenu(menu, MusicMuted ? 0x8u : 0, (IntPtr)2, "Mute music");
            AppendMenu(menu, 0x800, IntPtr.Zero, null);
            AppendMenu(menu, 0, (IntPtr)3, "Quit");
            SetMenuDefaultItem(menu, 1, 0);
            GetCursorPos(out var at);
            SetForegroundWindow(window); // or the menu would stay open when the player clicks elsewhere
            int picked = TrackPopupMenu(menu, 0x0100 | 0x0002, at.x, at.y, 0, window, IntPtr.Zero);
            PostMessage(window, 0, IntPtr.Zero, IntPtr.Zero);
            DestroyMenu(menu);
            if (picked == 1) OpenNow();
            else if (picked == 2) Clicks.Enqueue(IconClick.MuteMusic);
            else if (picked == 3) Clicks.Enqueue(IconClick.Quit);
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

        /// <summary>A crash can leave the icon next to the clock until the mouse passes over it. The next start takes it away.</summary>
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
            hIcon = picture != IntPtr.Zero ? picture : OwnIcon(), szTip = Cut(tip.Length > 0 ? tip : product, 127), szInfo = "", szInfoTitle = "",
        };

        private static IntPtr ownIcon;
        private static IntPtr OwnIcon()
        {
            if (ownIcon == IntPtr.Zero && Process.GetCurrentProcess().MainModule?.FileName is { } path) ExtractIconEx(path, 0, out _, out ownIcon, 1);
            return ownIcon;
        }

        private static bool Tell(uint what, NotifyIconData note) => Shell_NotifyIcon(what, ref note);
        private static string Cut(string text, int most) => text.Length <= most ? text : text.Substring(0, most - 1) + "…";

        // ---- Windows ----

        private delegate IntPtr WindowProc(IntPtr hWnd, uint message, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] private struct Point { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr hWnd; public uint message; public IntPtr w, l; public uint time; public Point at; public uint extra; }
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
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint message, IntPtr w, IntPtr l, uint flags, uint milliseconds, out IntPtr answer);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] private static extern IntPtr SetTimer(IntPtr hWnd, IntPtr id, uint milliseconds, IntPtr function);
        [DllImport("user32.dll")] private static extern bool KillTimer(IntPtr hWnd, IntPtr id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint process);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint process);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int how);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hWnd, int how);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int what);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point at);
        [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "AppendMenuW")] private static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);
        [DllImport("user32.dll")] private static extern bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);
        [DllImport("user32.dll")] private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hWnd, IntPtr area);
        [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconFromResourceEx(byte[] data, uint size, bool icon, uint version, int width, int height, uint flags);
#else
        public static void Prepare(string productName, string noteFile) { }
        public static bool WakeHiddenGame() => false;
        public static void SetPicture(byte[] png) { }
        public static void Show(bool on) { }
        public static void SetTip(string text) { }
        public static void Say(string title, string text) { }
        public static void Saved() { }
        public static void Close() { }
        public static bool IsShown => false;
        public static bool IsWindowGone() => false;
        public static void HideWindow() { }
        public static void OpenWindow() { }
        public static bool WindowsIsClosing => false;
#endif
    }
}
