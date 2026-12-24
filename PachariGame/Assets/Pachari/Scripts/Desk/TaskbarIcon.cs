using System;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
#endif

namespace Pachari.Desk
{
    /// <summary>
    /// The game's icon on the taskbar while a skill runs. Windows shows there the big icon of the window (WM_SETICON), and looks
    /// at it again only when the small one changes too. A game that is pinned to the taskbar always keeps its pinned picture:
    /// there the same picture comes as a small badge on it. Everything happens on the thread of <see cref="WindowsDesk"/>, and
    /// only when the picture changes. Only in a Windows build; elsewhere it does nothing.
    /// </summary>
    public static class TaskbarIcon
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const double LookAgainSeconds = 5; // another screen, pinned or not pinned any more, Explorer started again
        private static LevelLook? asked;
        private static bool everAsked;
        private static double nextLook;

        /// <summary>Shows this level, or the game's own icon for null. Meant to be called about once a second.</summary>
        public static void Show(LevelLook? look, double now)
        {
            bool isNew = !Nullable.Equals(look, asked);
            if (!isNew && (!everAsked || now < nextLook)) return;
            nextLook = now + LookAgainSeconds;
            (asked, everAsked) = (look, true);
            WindowsDesk.Order(() => Put(look));
        }

        // ---- On the thread of WindowsDesk ----

        private static LevelLook? there;
        private static int thereDpi;
        private static bool therePinned;
        private static IntPtr big, small, oldBig, oldSmall; // the old ones live one change longer: Explorer may still be copying them

        /// <summary>Explorer started again and knows nothing of the badge.</summary>
        internal static void Forget() => thereDpi = 0;

        private static void Put(LevelLook? look)
        {
            var game = WindowsDesk.GameWindow();
            if (game == IntPtr.Zero) return;
            int dpi = (int)GetDpiForWindow(game);
            if (dpi <= 0) dpi = 96;
            bool pinned = IsPinned();
            if (dpi == thereDpi && pinned == therePinned && Nullable.Equals(look, there)) return;
            if (thereDpi == 0 && look == null && big == IntPtr.Zero) return; // nothing was ever changed

            // The very sizes the taskbar and the title bar draw, so nothing gets scaled and blurred.
            int bigSize = (24 * dpi + 48) / 96, smallSize = (16 * dpi + 48) / 96;
            IntPtr newBig = look is { } l ? Make(bigSize, l) : FromExe(bigSize), newSmall = look is { } s ? Make(smallSize, s) : FromExe(smallSize);
            bool heard = Send(game, 1, newBig) & Send(game, 0, newSmall); // the small one last: it makes the taskbar look
            if (pinned || therePinned) Badge(game, pinned && look != null ? newSmall : IntPtr.Zero, look is { } level ? "Level " + level.Level : null);

            Drop(oldBig); Drop(oldSmall);
            (oldBig, oldSmall, big, small) = (big, small, newBig, newSmall);
            (there, thereDpi, therePinned) = (look, heard ? dpi : 0, pinned); // not heard (the game was busy): once more in a moment
        }

        private static bool Send(IntPtr game, int which, IntPtr icon) => SendMessageTimeout(game, 0x80, (IntPtr)which, icon, 2, 500, out _) != IntPtr.Zero;
        private static void Drop(IntPtr icon) { if (icon != IntPtr.Zero) DestroyIcon(icon); }

        private static IntPtr FromExe(int size) =>
            Process.GetCurrentProcess().MainModule?.FileName is { } exe && PrivateExtractIcons(exe, 0, size, size, out var icon, out _, 1, 0) == 1 ? icon : IntPtr.Zero;

        /// <summary>An icon as Windows keeps it in a file: a header, the picture from the bottom up, and a mask that says nothing.</summary>
        private static IntPtr Make(int size, LevelLook look)
        {
            var pixels = LevelIcon.Draw(size, look);
            int row = size * 4, maskRow = (size + 31) / 32 * 4;
            var data = new byte[40 + row * size + maskRow * size];
            void Int(int at, int value) => BitConverter.GetBytes(value).CopyTo(data, at);
            Int(0, 40); Int(4, size); Int(8, size * 2); data[12] = 1; data[14] = 32;
            for (int y = 0; y < size; y++) Array.Copy(pixels, y * row, data, 40 + (size - 1 - y) * row, row);
            return CreateIconFromResourceEx(data, (uint)data.Length, true, 0x00030000, size, size, 0);
        }

        // ---- Pinned? ----

        private static DateTime pinsAt;
        private static bool pinnedThen;

        /// <summary>Windows keeps a shortcut for every pinned program in a folder. The one of this game has its path in it.</summary>
        private static bool IsPinned()
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
                if (!Directory.Exists(folder)) return pinnedThen = false;
                var changed = Directory.GetLastWriteTimeUtc(folder);
                if (changed == pinsAt) return pinnedThen;
                pinsAt = changed;
                pinnedThen = false;
                string exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (exe == null) return false;
                foreach (char c in exe) if (c > 126) { exe = Path.GetFileName(exe); break; } // letters a shortcut may write in another way
                foreach (string file in Directory.GetFiles(folder, "*.lnk"))
                {
                    var bytes = File.ReadAllBytes(file);
                    if (Has(Encoding.ASCII.GetString(bytes)) || Has(Encoding.Unicode.GetString(bytes)) || Has(Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1))) return pinnedThen = true;
                }
                bool Has(string text) => text.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
            return pinnedThen;
        }

        // ---- The badge (ITaskbarList3) ----

        private static IntPtr taskbar;
        private static SetOverlayIcon setOverlay;

        private static void Badge(IntPtr game, IntPtr icon, string words)
        {
            if (setOverlay == null)
            {
                CoInitializeEx(IntPtr.Zero, 2);
                Guid list = new("56FDF344-FD6D-11d0-958A-006097C9A090"), list3 = new("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf");
                if (CoCreateInstance(ref list, IntPtr.Zero, 1, ref list3, out taskbar) != 0 || taskbar == IntPtr.Zero) return;
                if (Method<HrInit>(3)(taskbar) != 0) return;
                setOverlay = Method<SetOverlayIcon>(18);
            }
            setOverlay(taskbar, game, icon, words);
        }

        // The methods of a COM object stand in a fixed order in its table.
        private static T Method<T>(int place) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(taskbar), place * IntPtr.Size));

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int HrInit(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetOverlayIcon(IntPtr self, IntPtr hWnd, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string words);

        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint kind);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid what, IntPtr outer, uint where, ref Guid as_, out IntPtr made);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint message, IntPtr w, IntPtr l, uint flags, uint milliseconds, out IntPtr answer);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconFromResourceEx(byte[] data, uint length, bool icon, uint version, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")] private static extern uint PrivateExtractIcons(string file, int index, int width, int height, out IntPtr icon, out uint id, uint count, uint flags);
#else
        public static void Show(LevelLook? look, double now) { }
#endif
    }
}
