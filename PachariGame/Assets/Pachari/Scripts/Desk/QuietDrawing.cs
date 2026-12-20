using UnityEngine;
using UnityEngine.Rendering;

namespace Pachari.Desk
{
    /// <summary>Where the game's window is.</summary>
    public enum WindowPlace
    {
        /// <summary>In front: the player's own settings.</summary>
        Front,
        /// <summary>The small strip while the player does something else: it is seen all the time, so it stays smooth.</summary>
        Strip,
        /// <summary>Another window is in front.</summary>
        Behind,
        /// <summary>Minimized, or in the icon by the clock: nobody can see it.</summary>
        Hidden
    }

    /// <summary>
    /// How often the game runs and draws. Behind other windows it draws a few pictures a second, hidden none at all. The
    /// work, the clock and the sound do not depend on it: each step counts the time that went by.
    /// </summary>
    public static class QuietDrawing
    {
        public const int StripFrames = 30, BehindFrames = 10, HiddenFrames = 5;

        /// <summary>Frames a second in this place with the player's own cap (0 or less: none).</summary>
        public static int FramesFor(WindowPlace place, int cap)
        {
            int most = place switch { WindowPlace.Strip => StripFrames, WindowPlace.Behind => BehindFrames, WindowPlace.Hidden => HiddenFrames, _ => cap };
            return cap <= 0 ? most : Mathf.Min(cap, most);
        }

        /// <summary>Draw one of this many frames. Hidden: one in ten minutes, so as good as none.</summary>
        public static int DrawEvery(WindowPlace place) => place == WindowPlace.Hidden ? HiddenFrames * 600 : 1;

        public static void Apply(WindowPlace place) => OnDemandRendering.renderFrameInterval = DrawEvery(place);
    }
}
