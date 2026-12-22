using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Pachari.Game
{
    /// <summary>
    /// Small window mode: the game becomes a thin strip along the top or bottom of the screen.
    /// This file holds the plain rules (sizes, the remembered window, the recent items text) so they can be
    /// tested. The Windows calls are in SmallWindowPlatform, and the drawing is in MainScreenController.SmallWindow.
    /// </summary>
    public static class SmallWindow
    {
        /// <summary>How tall the strip is, in pixels of the screen.</summary>
        public const int StripHeight = 96;
        /// <summary>The strip is never narrower than this, so every part of it still fits.</summary>
        public const int MinimumWidth = 1280;
        public const int MaximumWidth = 1920;

        /// <summary>The strip is as wide as the screen, but no wider than 1920 and no narrower than 1280.</summary>
        public static int StripWidth(int screenWidth) => Mathf.Clamp(screenWidth, MinimumWidth, MaximumWidth);

        /// <summary>
        /// Where Windows has to put the strip, so that all of it is on the screen and next to the taskbar, not under or over it.
        /// Everything is counted in the pixels of the screen, whatever the scaling, and a second screen can lie left of or above 0.
        /// </summary>
        /// <param name="window">The whole window with its title bar.</param>
        /// <param name="seen">What is seen of it: around that Windows keeps an invisible edge for the mouse.</param>
        /// <param name="room">The screen without the taskbar.</param>
        public static Vector2Int StripPlace(RectInt window, RectInt seen, RectInt room, bool atTop)
        {
            int top = atTop ? room.yMin : Mathf.Max(room.yMin, room.yMax - seen.height); // the title bar never leaves the screen
            return new Vector2Int(room.xMin, top) - (seen.min - window.min);
        }

        public static string Remember(int width, int height, FullScreenMode mode) =>
            string.Join(",", width.ToString(CultureInfo.InvariantCulture), height.ToString(CultureInfo.InvariantCulture), (int)mode);

        /// <summary>Reads a remembered window back. False when there is nothing sensible saved.</summary>
        public static bool TryRecall(string saved, out int width, out int height, out FullScreenMode mode)
        {
            width = height = 0;
            mode = FullScreenMode.Windowed;
            var parts = (saved ?? "").Split(',');
            if (parts.Length != 3
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out width)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out height)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int rawMode)
                || width < 640 || height < 360 || !Enum.IsDefined(typeof(FullScreenMode), rawMode)) return false;
            mode = (FullScreenMode)rawMode;
            return true;
        }

        /// <summary>
        /// The strip can only be used on a computer: not on a phone, and not on a phone-sized layout.
        /// </summary>
        public static bool Available(bool phoneLayout) => !phoneLayout && !Application.isMobilePlatform;
    }

    /// <summary>The last few items gained, newest first, with the same item counted once.</summary>
    public sealed class RecentGains
    {
        public const int Capacity = 4;
        private readonly List<(string name, long amount)> entries = new();

        public IReadOnlyList<(string name, long amount)> Entries => entries;

        public void Add(string name, long amount)
        {
            if (string.IsNullOrEmpty(name) || amount <= 0) return;
            int found = entries.FindIndex(e => e.name == name);
            if (found >= 0)
            {
                amount += entries[found].amount;
                entries.RemoveAt(found);
            }
            entries.Insert(0, (name, amount));
            if (entries.Count > Capacity) entries.RemoveAt(entries.Count - 1);
        }

        public void Clear() => entries.Clear();

        public static string Text((string name, long amount) entry) => $"+{entry.amount:N0} {entry.name}";
    }
}
